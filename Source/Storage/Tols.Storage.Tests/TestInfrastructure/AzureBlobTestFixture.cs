using Tols.Storage.SharedTesting.Telemetry;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;

namespace Tols.Storage.Tests.TestInfrastructure;

public class AzureBlobTestFixture : IAsyncDisposable
{
    private readonly string? _connectionString;
    private readonly List<string> _createdContainers = new();
    private readonly Lock _containerLock = new();

    public AzureBlobTestFixture()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<AzureBlobTestFixture>()
            .Build();

        _connectionString = configuration["AzureBlobConnectionString"];
    }

    public async Task<IStorageTestHelper> GetNewTestArea(
        CancellationToken cancellationToken = default)
    {   
        if (string.IsNullOrEmpty(_connectionString))
        {
            throw new InvalidOperationException("Azure Blob Storage connection string is not configured. Please set the 'AzureBlobConnectionString' user secret.");
        }

        string containerName = Guid.NewGuid().ToString();

        var blobServiceClient = new BlobServiceClient(_connectionString);
        var blobContainerClient = await blobServiceClient.CreateBlobContainerAsync(containerName, cancellationToken: cancellationToken);

        lock (_containerLock) 
        {
            _createdContainers.Add(containerName);
        }

        // TODO: Enable proper telemetry
        var telemetryProvider = TelemetryProvider.WithNoLogging();

        return new AzureBlobStorageTestHelper(
            telemetryProvider,
            _connectionString, 
            containerName);
    }

    public async ValueTask DisposeAsync()
    {
        var blobServiceClient = new BlobServiceClient(_connectionString);

        foreach (var container in _createdContainers)
        {
            await blobServiceClient.DeleteBlobContainerAsync(container);
        }
    }
}
