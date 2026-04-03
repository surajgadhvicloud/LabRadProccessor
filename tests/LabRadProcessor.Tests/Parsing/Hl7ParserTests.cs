using LabRadProcessor.Application.Services;
using LabRadProcessor.Tests.Fixtures;
using Xunit;

namespace LabRadProcessor.Tests.Parsing;

public class Hl7ParserTests
{
    private readonly Hl7Parser _parser = new();

    [Fact]
    public void Parse_ValidLabOruR01_ExtractsMshFields()
    {
        var message = _parser.Parse(Hl7TestData.ValidLabOruR01);

        Assert.Equal("ORU", message.Metadata.MessageType);
        Assert.Equal("R01", message.Metadata.TriggerEvent);
        Assert.Equal("LAB0001", message.Metadata.MessageControlId);
        Assert.Equal("LabSystem", message.Metadata.SendingApplication);
        Assert.Equal("CentralLab", message.Metadata.SendingFacility);
        Assert.Equal("2.3", message.Metadata.Hl7Version);
    }

    [Fact]
    public void Parse_ValidLabOruR01_ExtractsPidFields()
    {
        var message = _parser.Parse(Hl7TestData.ValidLabOruR01);

        Assert.Equal("P100001", message.Patient.PatientId);
        Assert.Equal("Sharma", message.Patient.LastName);
        Assert.Equal("Rahul", message.Patient.FirstName);
        Assert.Equal("19880510", message.Patient.DateOfBirth);
        Assert.Equal("M", message.Patient.Gender);
    }

    [Fact]
    public void Parse_ValidLabOruR01_ExtractsObrFields()
    {
        var message = _parser.Parse(Hl7TestData.ValidLabOruR01);

        Assert.Equal("ORD1001", message.Order.OrderNumber);
        Assert.Equal("718-7", message.Order.TestCode);
        Assert.Equal("Hemoglobin", message.Order.TestName);
        Assert.Equal("202604030930", message.Order.ObservationDateTime);
    }

    [Fact]
    public void Parse_ValidLabOruR01_ExtractsObxFields()
    {
        var message = _parser.Parse(Hl7TestData.ValidLabOruR01);

        Assert.Single(message.Observations);
        var obs = message.Observations[0];
        Assert.Equal("718-7", obs.ObservationCode);
        Assert.Equal("Hemoglobin", obs.ObservationName);
        Assert.Equal("13.8", obs.Value);
        Assert.Equal("g/dL", obs.Units);
        Assert.Equal("13.0-17.0", obs.ReferenceRange);
        Assert.Equal("N", obs.AbnormalFlag);
        Assert.Equal("F", obs.ResultStatus);
    }

    [Fact]
    public void Parse_ValidRadOruR01_ExtractsSendingApplication()
    {
        var message = _parser.Parse(Hl7TestData.ValidRadOruR01);

        Assert.Equal("RIS", message.Metadata.SendingApplication);
        Assert.Equal("P200001", message.Patient.PatientId);
    }

    [Fact]
    public void Parse_MessageWithMultipleObx_ReturnsAllObservations()
    {
        var raw =
            "MSH|^~\\&|Lab|Fac|EHR|Hosp|20260403||ORU^R01|CTRL1|P|2.3\r" +
            "PID|1||P001^^^H||Doe^John||19900101|M\r" +
            "OBR|1|ORD001|FILL001|TEST^TestName|||20260403\r" +
            "OBX|1|NM|CODE1^Name1||10.0|u|5-15|N|||F\r" +
            "OBX|2|NM|CODE2^Name2||20.0|u|10-30|N|||F";

        var message = _parser.Parse(raw);

        Assert.Equal(2, message.Observations.Count);
        Assert.Equal("CODE1", message.Observations[0].ObservationCode);
        Assert.Equal("CODE2", message.Observations[1].ObservationCode);
    }

    [Fact]
    public void Parse_UnknownSegments_AreIgnoredGracefully()
    {
        // PV1 and ORC should be skipped without throwing
        var message = _parser.Parse(Hl7TestData.ValidLabOruR01);

        Assert.NotNull(message);
        Assert.Equal("ORU", message.Metadata.MessageType);
    }

    [Fact]
    public void Parse_EmptyString_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _parser.Parse(string.Empty));
    }

    [Fact]
    public void Parse_NullString_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _parser.Parse(null!));
    }
}
