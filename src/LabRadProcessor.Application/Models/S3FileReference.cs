namespace LabRadProcessor.Application.Models;

public record S3FileReference(string Bucket, string Key, string EventTime);
