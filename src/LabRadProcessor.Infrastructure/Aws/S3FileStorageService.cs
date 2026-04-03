using Amazon.S3;
using Amazon.S3.Model;
using LabRadProcessor.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace LabRadProcessor.Infrastructure.Aws;

public class S3FileStorageService : IFileStorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly ILogger<S3FileStorageService> _logger;

    public S3FileStorageService(IAmazonS3 s3Client, ILogger<S3FileStorageService> logger)
    {
        _s3Client = s3Client;
        _logger = logger;
    }

    public async Task<string> DownloadFileAsync(string bucket, string key, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Downloading s3://{Bucket}/{Key}", bucket, key);

        var request = new GetObjectRequest { BucketName = bucket, Key = key };
        using var response = await _s3Client.GetObjectAsync(request, cancellationToken);
        using var reader = new StreamReader(response.ResponseStream);

        return await reader.ReadToEndAsync(cancellationToken);
    }

    public async Task MoveFileAsync(string bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Moving s3://{Bucket}/{Source} → {Dest}", bucket, sourceKey, destinationKey);

        await _s3Client.CopyObjectAsync(new CopyObjectRequest
        {
            SourceBucket = bucket,
            SourceKey = sourceKey,
            DestinationBucket = bucket,
            DestinationKey = destinationKey
        }, cancellationToken);

        await _s3Client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = bucket,
            Key = sourceKey
        }, cancellationToken);
    }
}
