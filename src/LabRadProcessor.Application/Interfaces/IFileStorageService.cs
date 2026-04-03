namespace LabRadProcessor.Application.Interfaces;

public interface IFileStorageService
{
    /// <summary>
    /// Downloads the content of a file from S3 as a UTF-8 string.
    /// </summary>
    Task<string> DownloadFileAsync(string bucket, string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a file within the same bucket by copying to the destination key then deleting the source.
    /// </summary>
    Task MoveFileAsync(string bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken = default);
}
