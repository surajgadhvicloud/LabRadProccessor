using Amazon.DynamoDBv2;
using Amazon.S3;
using LabRadProcessor.Application.Interfaces;
using LabRadProcessor.Application.Services;
using LabRadProcessor.Infrastructure.Aws;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LabRadProcessor.Lambda;

public static class Startup
{
    public static IServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();

        // Logging
        services.AddLogging(builder =>
        {
            builder.AddLambdaLogger();
            builder.SetMinimumLevel(ParseLogLevel(Environment.GetEnvironmentVariable("LOG_LEVEL")));
        });

        // AWS SDK clients — Lambda runtime provides credentials via IAM role
        services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client());
        services.AddSingleton<IAmazonDynamoDB>(_ => new AmazonDynamoDBClient());

        // Configuration from environment
        var tableName = Environment.GetEnvironmentVariable("DYNAMODB_TABLE_NAME")
            ?? throw new InvalidOperationException("Environment variable DYNAMODB_TABLE_NAME is not set.");

        // Application services
        services.AddSingleton<IFileStorageService, S3FileStorageService>();
        services.AddSingleton<IHl7Parser, Hl7Parser>();
        services.AddSingleton<IHl7Validator, Hl7Validator>();
        services.AddSingleton<IMessageRepository>(sp =>
            new DynamoDbMessageRepository(
                sp.GetRequiredService<IAmazonDynamoDB>(),
                tableName,
                sp.GetRequiredService<ILogger<DynamoDbMessageRepository>>()));

        services.AddSingleton<Hl7ProcessingService>();

        return services.BuildServiceProvider();
    }

    private static LogLevel ParseLogLevel(string? value) => value?.ToLowerInvariant() switch
    {
        "debug" => LogLevel.Debug,
        "warning" => LogLevel.Warning,
        "error" => LogLevel.Error,
        _ => LogLevel.Information
    };
}
