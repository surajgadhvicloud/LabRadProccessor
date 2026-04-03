using System.Security.Cryptography;
using System.Text;
using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Application.Models;
using LabRadProcessor.Domain;
using Microsoft.Extensions.Logging;

namespace LabRadProcessor.Application.Services;

public class Hl7ProcessingService
{
    private readonly IFileStorageService _storage;
    private readonly IHl7Parser _parser;
    private readonly IHl7Validator _validator;
    private readonly IMessageRepository _repository;
    private readonly ILogger<Hl7ProcessingService> _logger;

    public Hl7ProcessingService(
        IFileStorageService storage,
        IHl7Parser parser,
        IHl7Validator validator,
        IMessageRepository repository,
        ILogger<Hl7ProcessingService> logger)
    {
        _storage = storage;
        _parser = parser;
        _validator = validator;
        _repository = repository;
        _logger = logger;
    }

    public async Task ProcessAsync(S3FileReference fileRef, string correlationId, CancellationToken cancellationToken = default)
    {
        var idempotencyKey = $"{fileRef.Bucket}/{fileRef.Key}";
        var messageId = ComputeMessageId(idempotencyKey);

        _logger.LogInformation("Starting processing for {IdempotencyKey} (MessageId: {MessageId})", idempotencyKey, messageId);

        // --- Idempotency check ---
        var alreadyProcessed = await _repository.IsAlreadyProcessedAsync(idempotencyKey, cancellationToken);
        if (alreadyProcessed)
        {
            _logger.LogInformation("Duplicate detected — skipping {IdempotencyKey}", idempotencyKey);
            await MoveToFolderAsync(fileRef, "errors", cancellationToken);
            return;
        }

        // --- Claim processing slot ---
        var message = new Hl7Message
        {
            MessageId = messageId,
            IdempotencyKey = idempotencyKey,
            CorrelationId = correlationId,
            BucketName = fileRef.Bucket,
            ObjectKey = fileRef.Key,
            UploadedAt = DateTime.UtcNow,
            Status = ProcessingStatus.Processing,
            CurrentStage = "Download"
        };

        await _repository.SaveAsync(message, cancellationToken);

        // --- Download ---
        string rawHl7;
        try
        {
            rawHl7 = await _storage.DownloadFileAsync(fileRef.Bucket, fileRef.Key, cancellationToken);
            _logger.LogInformation("Downloaded {Key} ({Length} bytes)", fileRef.Key, rawHl7.Length);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to download {Key} from {Bucket}", fileRef.Key, fileRef.Bucket);
            message.Status = ProcessingStatus.FailedProcessing;
            message.CurrentStage = "Download";
            message.ErrorMessage = ex.Message;
            await _repository.SaveAsync(message, cancellationToken);
            throw; // re-throw → SQS retry → eventual DLQ
        }

        // --- Parse ---
        try
        {
            var parsed = _parser.Parse(rawHl7);

            // Copy parsed fields into tracking message
            message.Metadata = parsed.Metadata;
            message.Patient = parsed.Patient;
            message.Order = parsed.Order;
            message.Observations = parsed.Observations;
            message.Status = ProcessingStatus.Parsed;
            message.CurrentStage = "Validation";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse HL7 for {Key}", fileRef.Key);
            message.Status = ProcessingStatus.FailedProcessing;
            message.CurrentStage = "Parse";
            message.ErrorMessage = ex.Message;
            await _repository.SaveAsync(message, cancellationToken);
            throw;
        }

        // --- Validate ---
        var validation = _validator.Validate(message);
        message.Validation = validation;

        if (!validation.IsValid)
        {
            _logger.LogWarning("Validation failed for {Key}: {Errors}", fileRef.Key, string.Join("; ", validation.Errors));
            message.Status = ProcessingStatus.FailedValidation;
            message.CurrentStage = "Validation";
            message.ProcessedAt = DateTime.UtcNow;
            await _repository.SaveAsync(message, cancellationToken);
            await MoveToFolderAsync(fileRef, "errors", cancellationToken);
            return; // business failure — do NOT re-throw; SQS will ack and delete the message
        }

        // --- Persist final result ---
        message.Status = ProcessingStatus.Persisted;
        message.CurrentStage = "DynamoDbWrite";
        message.ProcessedAt = DateTime.UtcNow;
        await _repository.SaveAsync(message, cancellationToken);
        await MoveToFolderAsync(fileRef, "processed", cancellationToken);

        _logger.LogInformation("Successfully persisted {Key} as MessageId {MessageId}", fileRef.Key, messageId);
    }

    private async Task MoveToFolderAsync(S3FileReference fileRef, string folder, CancellationToken cancellationToken)
    {
        // Strip any existing folder prefix so files always land at processed/<filename> or errors/<filename>
        var filename = fileRef.Key.Contains('/') ? fileRef.Key[(fileRef.Key.LastIndexOf('/') + 1)..] : fileRef.Key;
        var destinationKey = $"{folder}/{filename}";
        try
        {
            await _storage.MoveFileAsync(fileRef.Bucket, fileRef.Key, destinationKey, cancellationToken);
            _logger.LogInformation("Moved {Key} \u2192 {Dest}", fileRef.Key, destinationKey);
        }
        catch (Exception ex)
        {
            // Log but don't fail the Lambda — DynamoDB was already updated, the move is best-effort
            _logger.LogError(ex, "Failed to move {Key} to {Dest}", fileRef.Key, destinationKey);
        }
    }

    /// <summary>
    /// Deterministic MessageId derived from the S3 path.
    /// Same file always produces the same MessageId — safe for idempotent writes.
    /// </summary>
    public static string ComputeMessageId(string idempotencyKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
