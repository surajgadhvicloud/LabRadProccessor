using LabRadProcessor.Domain;

namespace LabRadProcessor.Application.Interfaces;

public interface IHl7Validator
{
    /// <summary>
    /// Validates MVP rules: MSH present, message type ORU^R01, PID/OBR/OBX present.
    /// Returns a ValidationResult with errors and warnings.
    /// </summary>
    ValidationResult Validate(Hl7Message message);
}
