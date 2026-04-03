namespace LabRadProcessor.Domain;

public class Hl7Metadata
{
    public string MessageType { get; set; } = string.Empty;
    public string TriggerEvent { get; set; } = string.Empty;
    public string MessageControlId { get; set; } = string.Empty;
    public string SendingApplication { get; set; } = string.Empty;
    public string SendingFacility { get; set; } = string.Empty;
    public string Hl7Version { get; set; } = string.Empty;
}
