using Tols.Storage.Azure;
using Tols.Storage.SharedTesting.Telemetry;
using Azure.Storage.Blobs;

namespace Tols.Storage.Tests.TestInfrastructure;

internal class AzureBlobStorageTestHelper : IStorageTestHelper
{
    private readonly TelemetryProvider _telemetryProvider;
    private readonly string _connectionString;
    private readonly string _containerName;

    public AzureBlobStorageTestHelper(
        TelemetryProvider telemetryProvider,
        string connectionString,
        string containerName)
    {
        _telemetryProvider = telemetryProvider;
        _connectionString = connectionString;
        _containerName = containerName;
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public async Task<IStorageReader> GetReader(CancellationToken cancellationToken = default)
    {
        return NewAzureStorage();
    }

    public TelemetryProvider GetTelemetryProvider()
    {
        return _telemetryProvider;
    }

    public async Task<IStorageWriter> GetWriter(CancellationToken cancellationToken = default)
    {
        return NewAzureStorage();
    }

    private AzureBlobStorage NewAzureStorage()
    {
        return new AzureBlobStorage(
            ct => Task.FromResult(new BlobServiceClient(_connectionString)), 
            TimeProvider.System,
            _containerName);
    }
}

