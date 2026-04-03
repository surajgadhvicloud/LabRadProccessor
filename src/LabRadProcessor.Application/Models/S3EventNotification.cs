namespace LabRadProcessor.Application.Models;

/// <summary>
/// Represents the S3 event notification embedded in an SQS message body.
/// Matches the JSON structure of a real S3 → SQS event notification.
/// </summary>
public class S3EventNotification
{
    /// <summary>Present on S3 test events (value: "s3:TestEvent"). Absent on real notifications.</summary>
    public string? Event { get; set; }
    public List<S3EventRecord> Records { get; set; } = new();
}

public class S3EventRecord
{
    public string EventName { get; set; } = string.Empty;
    public string EventTime { get; set; } = string.Empty;
    public S3Detail S3 { get; set; } = new();
}

public class S3Detail
{
    public S3BucketDetail Bucket { get; set; } = new();
    public S3ObjectDetail Object { get; set; } = new();
}

public class S3BucketDetail
{
    public string Name { get; set; } = string.Empty;
}

public class S3ObjectDetail
{
    public string Key { get; set; } = string.Empty;
}
