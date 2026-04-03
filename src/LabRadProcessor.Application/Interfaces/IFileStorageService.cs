namespace LabRadProcessor.Application.Interfaces;

public interface IFileStorageService
{
    /// <summary>
    /// Downloads the content of a file from S3 as a UTF-8 string.
    /// </summary>
    Task<string> DownloadFileAsync(string bucket, string key, CancellationToken cancellationToken = default);
}
