using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Application.Models;
using LabRadProcessor.Application.Services;
using LabRadProcessor.Domain;
using LabRadProcessor.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace LabRadProcessor.Tests.Application;

public class Hl7ProcessingServiceTests
{
    private readonly Mock<IFileStorageService> _storageMock = new();
    private readonly Mock<IHl7Parser> _parserMock = new();
    private readonly Mock<IHl7Validator> _validatorMock = new();
    private readonly Mock<IMessageRepository> _repoMock = new();
    private readonly Hl7ProcessingService _sut;

    private static readonly S3FileReference FileRef = new("lab-and-radiology-hl7-files", "lab1.hl7", "2026-04-03T10:00:00Z");
    private const string CorrelationId = "sqs-test-message-id";

    public Hl7ProcessingServiceTests()
    {
        _sut = new Hl7ProcessingService(
            _storageMock.Object,
            _parserMock.Object,
            _validatorMock.Object,
            _repoMock.Object,
            NullLogger<Hl7ProcessingService>.Instance);
    }

    // ----- Idempotency tests -----

    [Fact]
    public async Task ProcessAsync_AlreadyProcessed_SkipsWithoutCallingStorage()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default))
                 .ReturnsAsync(true);

        await _sut.ProcessAsync(FileRef, CorrelationId);

        _storageMock.Verify(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Never);
        _repoMock.Verify(r => r.SaveAsync(It.IsAny<Hl7Message>(), default), Times.Never);
    }

    // ----- Happy path tests -----

    [Fact]
    public async Task ProcessAsync_ValidMessage_SavesWithPersistedStatus()
    {
        SetupHappyPath();

        await _sut.ProcessAsync(FileRef, CorrelationId);

        _repoMock.Verify(r => r.SaveAsync(
            It.Is<Hl7Message>(m => m.Status == ProcessingStatus.Persisted),
            default), Times.AtLeastOnce);
    }

    [Fact]
    public async Task ProcessAsync_ValidMessage_CallsDownloadWithCorrectBucketAndKey()
    {
        SetupHappyPath();

        await _sut.ProcessAsync(FileRef, CorrelationId);

        _storageMock.Verify(s => s.DownloadFileAsync("lab-and-radiology-hl7-files", "lab1.hl7", default), Times.Once);
    }

    [Fact]
    public async Task ProcessAsync_ValidMessage_SetsProcessedAt()
    {
        SetupHappyPath();
        Hl7Message? saved = null;
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default))
                 .Callback<Hl7Message, CancellationToken>((m, _) => saved = m)
                 .Returns(Task.CompletedTask);

        await _sut.ProcessAsync(FileRef, CorrelationId);

        Assert.NotNull(saved?.ProcessedAt);
    }

    // ----- Validation failure tests -----

    [Fact]
    public async Task ProcessAsync_ValidationFails_SavesWithFailedValidationStatus()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default)).ReturnsAsync(false);
        _storageMock.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default))
                    .ReturnsAsync(Hl7TestData.ValidLabOruR01);
        _parserMock.Setup(p => p.Parse(It.IsAny<string>())).Returns(new Hl7Message());
        _validatorMock.Setup(v => v.Validate(It.IsAny<Hl7Message>()))
                      .Returns(new ValidationResult { IsValid = false, Errors = { "PID segment not found." } });
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default)).Returns(Task.CompletedTask);

        await _sut.ProcessAsync(FileRef, CorrelationId); // must NOT throw

        _repoMock.Verify(r => r.SaveAsync(
            It.Is<Hl7Message>(m => m.Status == ProcessingStatus.FailedValidation),
            default), Times.AtLeastOnce);
    }

    [Fact]
    public async Task ProcessAsync_ValidationFails_DoesNotThrow()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default)).ReturnsAsync(false);
        _storageMock.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default))
                    .ReturnsAsync(Hl7TestData.ValidLabOruR01);
        _parserMock.Setup(p => p.Parse(It.IsAny<string>())).Returns(new Hl7Message());
        _validatorMock.Setup(v => v.Validate(It.IsAny<Hl7Message>()))
                      .Returns(new ValidationResult { IsValid = false, Errors = { "Missing segment." } });
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default)).Returns(Task.CompletedTask);

        // Business failure must not propagate — SQS must ack normally
        var exception = await Record.ExceptionAsync(() => _sut.ProcessAsync(FileRef, CorrelationId));
        Assert.Null(exception);
    }

    // ----- Transient failure tests -----

    [Fact]
    public async Task ProcessAsync_S3DownloadFails_RethrowsException()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default)).ReturnsAsync(false);
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default)).Returns(Task.CompletedTask);
        _storageMock.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default))
                    .ThrowsAsync(new IOException("S3 network error"));

        await Assert.ThrowsAsync<IOException>(() => _sut.ProcessAsync(FileRef, CorrelationId));
    }

    [Fact]
    public async Task ProcessAsync_S3DownloadFails_SavesFailedProcessingStatus()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default)).ReturnsAsync(false);
        _storageMock.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default))
                    .ThrowsAsync(new IOException("S3 network error"));

        Hl7Message? savedOnFailure = null;
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default))
                 .Callback<Hl7Message, CancellationToken>((m, _) => savedOnFailure = m)
                 .Returns(Task.CompletedTask);

        await Assert.ThrowsAsync<IOException>(() => _sut.ProcessAsync(FileRef, CorrelationId));

        Assert.Equal(ProcessingStatus.FailedProcessing, savedOnFailure?.Status);
    }

    // ----- MessageId determinism test -----

    [Fact]
    public void ComputeMessageId_SameInput_ReturnsSameId()
    {
        var id1 = Hl7ProcessingService.ComputeMessageId("lab-and-radiology-hl7-files/lab1.hl7");
        var id2 = Hl7ProcessingService.ComputeMessageId("lab-and-radiology-hl7-files/lab1.hl7");

        Assert.Equal(id1, id2);
    }

    [Fact]
    public void ComputeMessageId_DifferentInputs_ReturnsDifferentIds()
    {
        var id1 = Hl7ProcessingService.ComputeMessageId("bucket/lab1.hl7");
        var id2 = Hl7ProcessingService.ComputeMessageId("bucket/lab2.hl7");

        Assert.NotEqual(id1, id2);
    }

    // ----- Helpers -----

    private void SetupHappyPath()
    {
        _repoMock.Setup(r => r.IsAlreadyProcessedAsync(It.IsAny<string>(), default)).ReturnsAsync(false);
        _storageMock.Setup(s => s.DownloadFileAsync(It.IsAny<string>(), It.IsAny<string>(), default))
                    .ReturnsAsync(Hl7TestData.ValidLabOruR01);
        _parserMock.Setup(p => p.Parse(It.IsAny<string>())).Returns(new Hl7Message
        {
            Metadata = new() { MessageType = "ORU", TriggerEvent = "R01" },
            Patient = new() { PatientId = "P100001" },
            Order = new() { OrderNumber = "ORD1001", TestCode = "718-7" },
            Observations = [new() { ObservationCode = "718-7", Value = "13.8" }]
        });
        _validatorMock.Setup(v => v.Validate(It.IsAny<Hl7Message>()))
                      .Returns(new ValidationResult { IsValid = true });
        _repoMock.Setup(r => r.SaveAsync(It.IsAny<Hl7Message>(), default)).Returns(Task.CompletedTask);
    }
}
