using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.Telemetry;
using Microsoft.Extensions.Logging;
using System.IO.Abstractions;

namespace Tols.Storage.Tests.TestInfrastructure;

internal class FileSystemStorageTestHelper : IStorageTestHelper
{
    private readonly IFileSystem _fileSystem;
    private readonly TimeProvider _timeProvider;
    private readonly TelemetryProvider _telemetryProvider;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly string _tenantPath;

    public FileSystemStorageTestHelper(
        IFileSystem fileSystem,
        TimeProvider timeProvider,
        TelemetryProvider telemetryProvider,
        ITransactionSynchronizer transactionSynchronizer,
        string tenantPath)
    {
        _fileSystem = fileSystem;
        _timeProvider = timeProvider;
        _telemetryProvider = telemetryProvider;
        _transactionSynchronizer = transactionSynchronizer;
        _tenantPath = tenantPath;
    }

    public string TenantPath => _tenantPath;

    public async ValueTask DisposeAsync()
    {
        await _telemetryProvider.DisposeAsync();
    }

    public async Task<IStorageReader> GetReader(
        CancellationToken cancellationToken = default)
    {
        var logger = _telemetryProvider.LoggerFactory.CreateLogger<FileSystemStorageTestHelper>();

        return new FileSystemStorage(
            _fileSystem,
            _telemetryProvider.LoggerFactory.CreateLogger<FileSystemStorage>(),
            _timeProvider,
            _transactionSynchronizer,
            _tenantPath);
    }

    public TelemetryProvider GetTelemetryProvider()
    {
        return _telemetryProvider;
    }

    public async Task<IStorageWriter> GetWriter(
        CancellationToken cancellationToken = default)
    {
        return new FileSystemStorage(
            _fileSystem,
            _telemetryProvider.LoggerFactory.CreateLogger<FileSystemStorage>(),
            _timeProvider,
            _transactionSynchronizer,
            _tenantPath);
    }
}