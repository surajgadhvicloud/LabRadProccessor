using LabRadProcessor.Domain;

namespace LabRadProcessor.Application.Interfaces;

public interface IHl7Parser
{
    /// <summary>
    /// Parses raw HL7 pipe-delimited text into a structured Hl7Message domain object.
    /// Does not perform validation — only extracts fields.
    /// </summary>
    Hl7Message Parse(string rawHl7);
}
