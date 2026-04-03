using LabRadProcessor.Application.Services;
using LabRadProcessor.Domain;
using Xunit;

namespace LabRadProcessor.Tests.Validation;

public class Hl7ValidatorTests
{
    private readonly Hl7Validator _validator = new();
    private readonly Hl7Parser _parser = new();

    [Fact]
    public void Validate_ValidLabMessage_ReturnsValid()
    {
        var message = _parser.Parse(Fixtures.Hl7TestData.ValidLabOruR01);
        var result = _validator.Validate(message);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_WrongMessageType_ReturnsError()
    {
        var message = _parser.Parse(Fixtures.Hl7TestData.WrongMessageType);
        var result = _validator.Validate(message);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("ORU^R01"));
    }

    [Fact]
    public void Validate_MissingPid_ReturnsError()
    {
        var message = _parser.Parse(Fixtures.Hl7TestData.MissingPid);
        var result = _validator.Validate(message);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("PID"));
    }

    [Fact]
    public void Validate_MissingObx_ReturnsError()
    {
        var message = _parser.Parse(Fixtures.Hl7TestData.MissingObx);
        var result = _validator.Validate(message);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("OBX"));
    }

    [Fact]
    public void Validate_EmptyMessage_ReturnsMultipleErrors()
    {
        var message = new Hl7Message(); // no segments parsed
        var result = _validator.Validate(message);

        Assert.False(result.IsValid);
        Assert.True(result.Errors.Count >= 3); // MSH, PID, OBR/OBX all missing
    }

    [Fact]
    public void Validate_ValidRadReport_ReturnsValid()
    {
        var message = _parser.Parse(Fixtures.Hl7TestData.ValidRadOruR01);
        var result = _validator.Validate(message);

        Assert.True(result.IsValid);
    }
}
