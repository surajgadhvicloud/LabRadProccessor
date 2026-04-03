using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Domain;

namespace LabRadProcessor.Application.Services;

/// <summary>
/// Custom pipe-delimited HL7 v2 parser.
/// Supports ORU^R01 messages with MSH, PID, OBR, OBX segments.
/// No external library dependency — fully unit-testable.
/// </summary>
public class Hl7Parser : IHl7Parser
{
    private const char FieldSeparator = '|';
    private const char ComponentSeparator = '^';

    public Hl7Message Parse(string rawHl7)
    {
        if (string.IsNullOrWhiteSpace(rawHl7))
            throw new ArgumentException("Raw HL7 content is null or empty.", nameof(rawHl7));

        var lines = rawHl7
            .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        var message = new Hl7Message();

        foreach (var line in lines)
        {
            if (line.Length < 3) continue;

            var segmentId = line[..3];

            switch (segmentId)
            {
                case "MSH":
                    ParseMsh(line, message);
                    break;
                case "PID":
                    ParsePid(line, message);
                    break;
                case "OBR":
                    ParseObr(line, message);
                    break;
                case "OBX":
                    ParseObx(line, message);
                    break;
            }
        }

        return message;
    }

    private static void ParseMsh(string line, Hl7Message message)
    {
        // MSH uses MSH-1 as the field separator character itself, so fields shift by one.
        // MSH|^~\&|SendApp|SendFac|RecvApp|RecvFac|DateTime||MsgType|CtrlId|ProcId|Version
        // Index:  0  1      2       3       4       5         6       7      8      9      10     11
        var fields = line.Split(FieldSeparator);

        message.Metadata.SendingApplication = GetField(fields, 2);
        message.Metadata.SendingFacility = GetField(fields, 3);
        message.Metadata.Hl7Version = GetField(fields, 11);
        message.Metadata.MessageControlId = GetField(fields, 9);

        var msgTypeField = GetField(fields, 8);
        var msgTypeParts = msgTypeField.Split(ComponentSeparator);
        message.Metadata.MessageType = GetComponent(msgTypeParts, 0);
        message.Metadata.TriggerEvent = GetComponent(msgTypeParts, 1);
    }

    private static void ParsePid(string line, Hl7Message message)
    {
        // PID|SetId||PatientId^^^Assigning||Name^First||DOB|Gender
        // Index: 0   1   2                  3    4             5   6  7
        var fields = line.Split(FieldSeparator);

        var patientIdField = GetField(fields, 3);
        message.Patient.PatientId = patientIdField.Split(ComponentSeparator)[0];

        var nameField = GetField(fields, 5);
        var nameParts = nameField.Split(ComponentSeparator);
        message.Patient.LastName = GetComponent(nameParts, 0);
        message.Patient.FirstName = GetComponent(nameParts, 1);

        message.Patient.DateOfBirth = GetField(fields, 7);
        message.Patient.Gender = GetField(fields, 8);
    }

    private static void ParseObr(string line, Hl7Message message)
    {
        // OBR|SetId|PlacerOrderNum|FillerOrderNum|UniversalServiceId|||ObservationDateTime
        // Index: 0  1              2               3                    4  5  6
        var fields = line.Split(FieldSeparator);

        var placerOrderField = GetField(fields, 2);
        message.Order.OrderNumber = placerOrderField.Split(ComponentSeparator)[0];

        var serviceIdField = GetField(fields, 4);
        var serviceIdParts = serviceIdField.Split(ComponentSeparator);
        message.Order.TestCode = GetComponent(serviceIdParts, 0);
        message.Order.TestName = GetComponent(serviceIdParts, 1);

        message.Order.ObservationDateTime = GetField(fields, 7);
    }

    private static void ParseObx(string line, Hl7Message message)
    {
        // OBX|SetId|ValueType|ObsIdentifier||ObsValue|Units|RefRange|AbnormalFlag|||ResultStatus
        // Index: 0  1         2               3    4    5     6       7              8  9  10
        var fields = line.Split(FieldSeparator);

        var identifierField = GetField(fields, 3);
        var identifierParts = identifierField.Split(ComponentSeparator);

        var observation = new ObservationResult
        {
            ObservationCode = GetComponent(identifierParts, 0),
            ObservationName = GetComponent(identifierParts, 1),
            Value = GetField(fields, 5),
            Units = GetField(fields, 6).Split(ComponentSeparator)[0],
            ReferenceRange = GetField(fields, 7),
            AbnormalFlag = GetField(fields, 8),
            ResultStatus = GetField(fields, 11)
        };

        message.Observations.Add(observation);
    }

    private static string GetField(string[] fields, int index)
        => index < fields.Length ? fields[index].Trim() : string.Empty;

    private static string GetComponent(string[] components, int index)
        => index < components.Length ? components[index].Trim() : string.Empty;
}
