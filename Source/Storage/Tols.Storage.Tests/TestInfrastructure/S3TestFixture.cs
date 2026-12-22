using Tols.Storage.SharedTesting.Telemetry;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;

namespace Tols.Storage.Tests.TestInfrastructure;

public class S3TestFixture : IAsyncDisposable
{
    private readonly string? _accessKey;
    private readonly string? _secretKey;
    private readonly string? _bucketName;

    public S3TestFixture()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<AzureBlobTestFixture>()
            .Build();

        _accessKey = configuration["ScwAccessKey"];
        _secretKey = configuration["ScwSecret"];
        _bucketName = configuration["ScwBucket"];
    }


    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public async Task<IStorageTestHelper> GetNewTestArea(
        CancellationToken cancellationToken = default)
    {
        //if (string.IsNullOrEmpty(_connectionString))
        //{
        //    throw new InvalidOperationException("Azure Blob Storage connection string is not configured. Please set the 'AzureBlobConnectionString' user secret.");
        //}

        string keyPrefix = Guid.NewGuid().ToString();

        //var blobServiceClient = new BlobServiceClient(_connectionString);
        //var blobContainerClient = await blobServiceClient.CreateBlobContainerAsync(containerName, cancellationToken: cancellationToken);

        //lock (_containerLock)
        //{
        //    _createdContainers.Add(containerName);
        //}

        // TODO: Enable proper telemetry
        var telemetryProvider = TelemetryProvider.WithNoLogging();

        return new S3StorageTestHelper(
            telemetryProvider,
            _accessKey ?? string.Empty,
            _secretKey ?? string.Empty,
            _bucketName ?? string.Empty,
            keyPrefix);
    }
}
