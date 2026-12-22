using Tols.Storage.S3;
using Tols.Storage.SharedTesting.Telemetry;
using Amazon.S3;

namespace Tols.Storage.Tests.TestInfrastructure;

internal class S3StorageTestHelper : IStorageTestHelper
{
    private readonly TelemetryProvider _telemetryProvider;

    private readonly string _accessKey;
    private readonly string _secretKey;
    private readonly string _bucketName;
    private readonly string _keyPrefix;

    public S3StorageTestHelper(
        TelemetryProvider telemetryProvider,
        string accessKey,
        string secretKey,
        string containerName,
        string keyPrefix)
    {
        _telemetryProvider = telemetryProvider;
        _accessKey = accessKey;
        _secretKey = secretKey;
        _bucketName = containerName;
        _keyPrefix = keyPrefix;
    }


    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public TelemetryProvider GetTelemetryProvider()
    {
        return _telemetryProvider;
    }

    public async Task<IStorageReader> GetReader(CancellationToken cancellationToken = default)
    {
        return NewS3Storage();
    }


    public async Task<IStorageWriter> GetWriter(CancellationToken cancellationToken = default)
    {
        return NewS3Storage();
    }

    private S3Storage NewS3Storage()
    {
        string accessKey = _accessKey;
        string secretKey = _secretKey;

        var config = new AmazonS3Config()
        {
            ServiceURL = "https://s3.nl-ams.scw.cloud",
            ForcePathStyle = true,
        };

        return new S3Storage(
            ct => Task.FromResult(new AmazonS3Client(
                accessKey,
                secretKey,
                config)),
            TimeProvider.System,
            _bucketName,
            _keyPrefix);
    }

}
