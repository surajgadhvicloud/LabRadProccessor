using System.Text.Json;
using LabRadProcessor.Application.Models;

namespace LabRadProcessor.Application.Services;

/// <summary>
/// Parses an SQS message body (which contains an S3 event notification JSON)
/// and extracts the S3 bucket name, object key, and event time.
/// This is a pure static helper — no AWS SDK dependency, fully unit-testable.
/// </summary>
public static class SqsMessageExtractor
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Returns null when the message is an S3 infrastructure test event (s3:TestEvent).
    /// Callers should skip null results — do not throw or send to DLQ.
    /// </summary>
    public static S3FileReference? Extract(string sqsMessageBody)
    {
        if (string.IsNullOrWhiteSpace(sqsMessageBody))
            throw new ArgumentException("SQS message body is empty.", nameof(sqsMessageBody));

        var notification = JsonSerializer.Deserialize<S3EventNotification>(sqsMessageBody, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize S3 event notification from SQS message body.");

        // S3 sends a test event when a new notification config is saved. It has no Records.
        if (notification.Event == "s3:TestEvent")
            return null;

        if (notification.Records == null || notification.Records.Count == 0)
            throw new InvalidOperationException("S3 event notification contains no records.");

        var record = notification.Records[0];

        var bucket = record.S3?.Bucket?.Name;
        var key = record.S3?.Object?.Key;

        if (string.IsNullOrWhiteSpace(bucket))
            throw new InvalidOperationException("S3 event notification is missing bucket name.");

        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("S3 event notification is missing object key.");

        // URL-decode the key — S3 encodes spaces and special chars in event notifications
        key = Uri.UnescapeDataString(key);

        return new S3FileReference(bucket, key, record.EventTime);
    }
}
