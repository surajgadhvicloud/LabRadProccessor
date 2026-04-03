namespace LabRadProcessor.Domain;

public class ObservationResult
{
    public string ObservationCode { get; set; } = string.Empty;
    public string ObservationName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Units { get; set; } = string.Empty;
    public string ReferenceRange { get; set; } = string.Empty;
    public string AbnormalFlag { get; set; } = string.Empty;
    public string ResultStatus { get; set; } = string.Empty;
}
