namespace LabRadProcessor.Domain;

public enum ProcessingStatus
{
    Uploaded,
    Processing,
    Parsed,
    FailedValidation,
    FailedProcessing,
    Persisted,
    DuplicateIgnored
}
