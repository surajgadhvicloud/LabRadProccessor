using LabRadProcessor.Application.Services;
using LabRadProcessor.Tests.Fixtures;
using Xunit;

namespace LabRadProcessor.Tests.Mapping;

public class SqsMessageExtractorTests
{
    [Fact]
    public void Extract_ValidS3Event_ReturnsBucketAndKey()
    {
        var result = SqsMessageExtractor.Extract(Hl7TestData.ValidS3EventJson);

        Assert.Equal("lab-and-radiology-hl7-files", result.Bucket);
        Assert.Equal("lab1.hl7", result.Key);
    }

    [Fact]
    public void Extract_ValidS3Event_ReturnsEventTime()
    {
        var result = SqsMessageExtractor.Extract(Hl7TestData.ValidS3EventJson);

        Assert.Equal("2026-04-03T10:00:00Z", result.EventTime);
    }

    [Fact]
    public void Extract_UrlEncodedKey_DecodesKey()
    {
        var result = SqsMessageExtractor.Extract(Hl7TestData.S3EventWithEncodedKey);

        Assert.Equal("lab 1.hl7", result.Key);
    }

    [Fact]
    public void Extract_EmptyBody_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => SqsMessageExtractor.Extract(string.Empty));
    }

    [Fact]
    public void Extract_EmptyRecords_ThrowsInvalidOperationException()
    {
        var body = """{ "Records": [] }""";
        Assert.Throws<InvalidOperationException>(() => SqsMessageExtractor.Extract(body));
    }

    [Fact]
    public void Extract_MissingBucketName_ThrowsInvalidOperationException()
    {
        var body = """
            {
              "Records": [
                { "eventName": "ObjectCreated:Put", "eventTime": "2026-04-03T10:00:00Z",
                  "s3": { "bucket": { "name": "" }, "object": { "key": "lab1.hl7" } } }
              ]
            }
            """;
        Assert.Throws<InvalidOperationException>(() => SqsMessageExtractor.Extract(body));
    }

    [Fact]
    public void Extract_MissingObjectKey_ThrowsInvalidOperationException()
    {
        var body = """
            {
              "Records": [
                { "eventName": "ObjectCreated:Put", "eventTime": "2026-04-03T10:00:00Z",
                  "s3": { "bucket": { "name": "lab-and-radiology-hl7-files" }, "object": { "key": "" } } }
              ]
            }
            """;
        Assert.Throws<InvalidOperationException>(() => SqsMessageExtractor.Extract(body));
    }
}
