namespace LabRadProcessor.Domain;

public class Hl7Message
{
    // Tracking
    public string MessageId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;

    // S3 location
    public string BucketName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string RawS3Path => $"s3://{BucketName}/{ObjectKey}";
    public string FileName => ObjectKey.Contains('/') ? ObjectKey[(ObjectKey.LastIndexOf('/') + 1)..] : ObjectKey;

    // Processing timestamps
    public DateTime UploadedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }

    // Status
    public ProcessingStatus Status { get; set; } = ProcessingStatus.Uploaded;
    public string CurrentStage { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }

    // HL7 content
    public Hl7Metadata Metadata { get; set; } = new();
    public PatientInfo Patient { get; set; } = new();
    public OrderInfo Order { get; set; } = new();
    public List<ObservationResult> Observations { get; set; } = new();
    public ValidationResult Validation { get; set; } = new();
}
