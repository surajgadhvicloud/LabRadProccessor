using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using LabRadProcessor.Application.Models;
using LabRadProcessor.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace LabRadProcessor.Lambda;

public class Function
{
    private readonly IServiceProvider _services;

    /// <summary>
    /// Default constructor. Called by Lambda runtime.
    /// Builds the DI container once per cold start — shared across warm invocations.
    /// </summary>
    public Function() : this(Startup.BuildServiceProvider()) { }

    /// <summary>
    /// Constructor for testing — accepts a pre-built service provider.
    /// </summary>
    internal Function(IServiceProvider services)
    {
        _services = services;
    }

    /// <summary>
    /// Lambda entry point. Triggered by SQS with batch size 1.
    /// Business failures are swallowed (stored in DynamoDB).
    /// Transient failures are re-thrown so SQS can retry and eventually route to DLQ.
    /// </summary>
    public async Task FunctionHandler(SQSEvent evnt, ILambdaContext context)
    {
        foreach (var sqsRecord in evnt.Records)
        {
            await ProcessRecordAsync(sqsRecord, context);
        }
    }

    private async Task ProcessRecordAsync(SQSEvent.SQSMessage sqsRecord, ILambdaContext context)
    {
        var logger = _services.GetRequiredService<ILogger<Function>>();
        var processingService = _services.GetRequiredService<Hl7ProcessingService>();

        logger.LogInformation(
            "Received SQS message {MessageId} (approx receive count: {ReceiveCount})",
            sqsRecord.MessageId,
            sqsRecord.Attributes.TryGetValue("ApproximateReceiveCount", out var count) ? count : "unknown");

        S3FileReference? fileRef;
        try
        {
            fileRef = SqsMessageExtractor.Extract(sqsRecord.Body);
        }
        catch (Exception ex)
        {
            // Malformed SQS body — log and re-throw so message goes to DLQ
            logger.LogError(ex,
                "Failed to extract S3 reference from SQS message {MessageId}. Body: {Body}",
                sqsRecord.MessageId, sqsRecord.Body);
            throw;
        }

        if (fileRef is null)
        {
            logger.LogInformation("Skipping S3 test event in SQS message {MessageId}", sqsRecord.MessageId);
            return;
        }

        logger.LogInformation("Processing s3://{Bucket}/{Key}", fileRef.Bucket, fileRef.Key);

        await processingService.ProcessAsync(fileRef, sqsRecord.MessageId);

        logger.LogInformation("Completed processing for s3://{Bucket}/{Key}", fileRef.Bucket, fileRef.Key);
    }
}