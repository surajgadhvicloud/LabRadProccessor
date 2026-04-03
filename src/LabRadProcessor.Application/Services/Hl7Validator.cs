using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Domain;

namespace LabRadProcessor.Application.Services;

/// <summary>
/// MVP validation rules for HL7 ORU^R01 messages.
/// Checks presence of required segments and correct message type.
/// Business validation failures are stored in DynamoDB — not exceptions.
/// </summary>
public class Hl7Validator : IHl7Validator
{
    public ValidationResult Validate(Hl7Message message)
    {
        var result = new ValidationResult();
        var errors = result.Errors;

        // Rule 1: MSH must have been parsed (MessageType is populated)
        if (string.IsNullOrWhiteSpace(message.Metadata.MessageType))
            errors.Add("MSH segment not found or could not be parsed.");

        // Rule 2: Message type must be ORU^R01
        if (!string.IsNullOrWhiteSpace(message.Metadata.MessageType) &&
            (message.Metadata.MessageType != "ORU" || message.Metadata.TriggerEvent != "R01"))
        {
            errors.Add($"Message type is not ORU^R01 — found: {message.Metadata.MessageType}^{message.Metadata.TriggerEvent}");
        }

        // Rule 3: PID must exist (patient ID required)
        if (string.IsNullOrWhiteSpace(message.Patient.PatientId))
            errors.Add("PID segment not found or PatientId is missing.");

        // Rule 4: OBR must exist (order info required)
        if (string.IsNullOrWhiteSpace(message.Order.OrderNumber) &&
            string.IsNullOrWhiteSpace(message.Order.TestCode))
        {
            errors.Add("OBR segment not found or order information is missing.");
        }

        // Rule 5: At least one OBX must exist
        if (message.Observations.Count == 0)
            errors.Add("No OBX segments found — at least one observation result is required.");

        result.IsValid = errors.Count == 0;
        return result;
    }
}
