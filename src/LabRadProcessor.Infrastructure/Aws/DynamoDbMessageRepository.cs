using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Domain;
using Microsoft.Extensions.Logging;

namespace LabRadProcessor.Infrastructure.Aws;

public class DynamoDbMessageRepository : IMessageRepository
{
    private readonly IAmazonDynamoDB _dynamoDb;
    private readonly string _tableName;
    private readonly ILogger<DynamoDbMessageRepository> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null
    };

    public DynamoDbMessageRepository(IAmazonDynamoDB dynamoDb, string tableName, ILogger<DynamoDbMessageRepository> logger)
    {
        _dynamoDb = dynamoDb;
        _tableName = tableName;
        _logger = logger;
    }

    public async Task<bool> IsAlreadyProcessedAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        // Query GSI by IdempotencyKey to find terminal-status items
        var request = new QueryRequest
        {
            TableName = _tableName,
            IndexName = "GSI-IdempotencyKey",
            KeyConditionExpression = "IdempotencyKey = :ik",
            FilterExpression = "#s IN (:persisted, :duplicate)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#s"] = "Status"
            },
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":ik"] = new AttributeValue { S = idempotencyKey },
                [":persisted"] = new AttributeValue { S = nameof(ProcessingStatus.Persisted) },
                [":duplicate"] = new AttributeValue { S = nameof(ProcessingStatus.DuplicateIgnored) }
            },
            Limit = 1
        };

        var response = await _dynamoDb.QueryAsync(request, cancellationToken);
        return response.Count > 0;
    }

    public async Task SaveAsync(Hl7Message message, CancellationToken cancellationToken = default)
    {
        var item = MapToAttributes(message);

        var request = new PutItemRequest
        {
            TableName = _tableName,
            Item = item
        };

        await _dynamoDb.PutItemAsync(request, cancellationToken);
        _logger.LogDebug("Saved MessageId {MessageId} with status {Status}", message.MessageId, message.Status);
    }

    public async Task UpdateStatusAsync(string messageId, ProcessingStatus status, string stage, CancellationToken cancellationToken = default)
    {
        var request = new UpdateItemRequest
        {
            TableName = _tableName,
            Key = new Dictionary<string, AttributeValue>
            {
                ["MessageId"] = new AttributeValue { S = messageId }
            },
            UpdateExpression = "SET #s = :status, CurrentStage = :stage",
            ExpressionAttributeNames = new Dictionary<string, string> { ["#s"] = "Status" },
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":status"] = new AttributeValue { S = status.ToString() },
                [":stage"] = new AttributeValue { S = stage }
            }
        };

        await _dynamoDb.UpdateItemAsync(request, cancellationToken);
    }

    private static Dictionary<string, AttributeValue> MapToAttributes(Hl7Message msg)
    {
        var item = new Dictionary<string, AttributeValue>
        {
            ["MessageId"] = Str(msg.MessageId),
            ["IdempotencyKey"] = Str(msg.IdempotencyKey),
            ["CorrelationId"] = Str(msg.CorrelationId),
            ["BucketName"] = Str(msg.BucketName),
            ["ObjectKey"] = Str(msg.ObjectKey),
            ["RawS3Path"] = Str(msg.RawS3Path),
            ["FileName"] = Str(msg.FileName),
            ["UploadedAt"] = Str(msg.UploadedAt.ToString("O")),
            ["Status"] = Str(msg.Status.ToString()),
            ["CurrentStage"] = Str(msg.CurrentStage),
            ["RetryCount"] = new AttributeValue { N = msg.RetryCount.ToString() },
            ["Metadata"] = MapObject(msg.Metadata),
            ["Patient"] = MapObject(msg.Patient),
            ["Order"] = MapObject(msg.Order),
            ["Observations"] = new AttributeValue
            {
                L = msg.Observations.Select(MapObject).ToList()
            },
            ["Validation"] = new AttributeValue
            {
                M = new Dictionary<string, AttributeValue>
                {
                    ["IsValid"] = new AttributeValue { BOOL = msg.Validation.IsValid },
                    ["Errors"] = new AttributeValue { L = msg.Validation.Errors.Select(Str).ToList() },
                    ["Warnings"] = new AttributeValue { L = msg.Validation.Warnings.Select(Str).ToList() }
                }
            }
        };

        if (msg.ProcessedAt.HasValue)
            item["ProcessedAt"] = Str(msg.ProcessedAt.Value.ToString("O"));

        if (!string.IsNullOrWhiteSpace(msg.ErrorMessage))
            item["ErrorMessage"] = Str(msg.ErrorMessage);

        return item;
    }

    private static AttributeValue MapObject(object obj)
        => new() { S = JsonSerializer.Serialize(obj, JsonOptions) };

    private static AttributeValue Str(string value)
        => new() { S = value ?? string.Empty };
}
