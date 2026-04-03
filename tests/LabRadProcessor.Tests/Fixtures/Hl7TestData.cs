namespace LabRadProcessor.Tests.Fixtures;

/// <summary>
/// Raw HL7 strings mirroring the real .hl7 files in the workspace.
/// Used across all test classes as canonical input.
/// </summary>
public static class Hl7TestData
{
    /// <summary>Lab ORU^R01 — lab1.hl7 (Hemoglobin result)</summary>
    public const string ValidLabOruR01 =
        "MSH|^~\\&|LabSystem|CentralLab|EHR|CityHospital|202604031000||ORU^R01|LAB0001|P|2.3\r" +
        "PID|1||P100001^^^CityHospital||Sharma^Rahul||19880510|M\r" +
        "PV1|1|O|OPD||||D1001^Mehta^Anil\r" +
        "ORC|RE|ORD1001||FILL1001\r" +
        "OBR|1|ORD1001|FILL1001|718-7^Hemoglobin^LN|||202604030930||||||||D1001^Mehta^Anil\r" +
        "OBX|1|NM|718-7^Hemoglobin^LN||13.8|g/dL|13.0-17.0|N|||F";

    /// <summary>Radiology ORU^R01 — rad1.hl7 (Chest X-Ray)</summary>
    public const string ValidRadOruR01 =
        "MSH|^~\\&|RIS|RadiologyDept|EHR|CityHospital|202604031130||ORU^R01|RAD0001|P|2.3\r" +
        "PID|1||P200001^^^CityHospital||Khan^Imran||19780620|M\r" +
        "PV1|1|O|RAD||||D2001^Malhotra^Vikas\r" +
        "ORC|RE|RADORD1001||RADFILL1001\r" +
        "OBR|1|RADORD1001|RADFILL1001|XR-CHEST^Chest X-Ray|||202604031050||||||||D2001^Malhotra^Vikas\r" +
        "OBX|1|TX|RADRPT^Radiology Report||No focal consolidation.|||N|||F";

    /// <summary>MSH with wrong message type (ADT^A01 instead of ORU^R01)</summary>
    public const string WrongMessageType =
        "MSH|^~\\&|HIS|Hospital|EHR|CityHospital|202604031000||ADT^A01|ADT0001|P|2.3\r" +
        "PID|1||P999999^^^CityHospital||Test^Patient||19900101|F\r" +
        "OBR|1|ORD999|FILL999|99999^TestCode|||202604030930\r" +
        "OBX|1|NM|99999^TestCode||42.0|unit|0-100|N|||F";

    /// <summary>Missing PID segment</summary>
    public const string MissingPid =
        "MSH|^~\\&|LabSystem|CentralLab|EHR|CityHospital|202604031000||ORU^R01|LAB9999|P|2.3\r" +
        "OBR|1|ORD9999|FILL9999|718-7^Hemoglobin^LN|||202604030930\r" +
        "OBX|1|NM|718-7^Hemoglobin^LN||13.8|g/dL|13.0-17.0|N|||F";

    /// <summary>Missing OBX segment</summary>
    public const string MissingObx =
        "MSH|^~\\&|LabSystem|CentralLab|EHR|CityHospital|202604031000||ORU^R01|LAB9998|P|2.3\r" +
        "PID|1||P100001^^^CityHospital||Sharma^Rahul||19880510|M\r" +
        "OBR|1|ORD9998|FILL9998|718-7^Hemoglobin^LN|||202604030930";

    /// <summary>Valid S3 event notification JSON as it arrives from SQS</summary>
    public const string ValidS3EventJson = """
        {
          "Records": [
            {
              "eventName": "ObjectCreated:Put",
              "eventTime": "2026-04-03T10:00:00Z",
              "s3": {
                "bucket": { "name": "lab-and-radiology-hl7-files" },
                "object": { "key": "lab1.hl7" }
              }
            }
          ]
        }
        """;

    /// <summary>S3 event with URL-encoded key (space encoded as +)</summary>
    public const string S3EventWithEncodedKey = """
        {
          "Records": [
            {
              "eventName": "ObjectCreated:Put",
              "eventTime": "2026-04-03T10:00:00Z",
              "s3": {
                "bucket": { "name": "lab-and-radiology-hl7-files" },
                "object": { "key": "lab%201.hl7" }
              }
            }
          ]
        }
        """;
}
