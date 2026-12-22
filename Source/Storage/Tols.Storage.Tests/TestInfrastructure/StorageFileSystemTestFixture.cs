using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.Telemetry;
using System.IO.Abstractions;

namespace Tols.Storage.Tests.TestInfrastructure;

public class StorageFileSystemGenericTestFixture : /*ITestDataManger,*/ IAsyncDisposable
{
    private readonly IFileSystem _fileSystem = new System.IO.Abstractions.FileSystem();
    private readonly ITransactionSynchronizer _transactionSynchronizer = new TransactionSynchronizer();
    //private readonly ITransactionSynchronizer _transactionSynchronizer = new NoTransactionSynchronization();
    private readonly StorageFileSystemTestContext _fileSystemTestContext;

    public StorageFileSystemGenericTestFixture()
    {
        _fileSystemTestContext = new StorageFileSystemTestContext(
            _fileSystem);
    }

    public async Task<IStorageTestHelper> GetNewTestArea(
        bool useAspireDashboard = false,
        CancellationToken cancellationToken = default)
    {
        TestSettings testSettings = TestSettings.Default;

        TelemetryProvider telemetryProvider;
        if (useAspireDashboard)
        {
            telemetryProvider = TelemetryProvider.WithOpenTelemetry(
                testSettings.OpenTelemetryExportUrl,
                FileSystemConstants.ActivityName);
        }
        else
            telemetryProvider = TelemetryProvider.WithNoLogging();

        var tenantPath = _fileSystemTestContext.GetNewTenantPath();

        return new FileSystemStorageTestHelper(
            _fileSystem,
            TimeProvider.System,
            telemetryProvider,
            _transactionSynchronizer,
            tenantPath);
    }

    public async ValueTask DisposeAsync()
    {
        await _fileSystemTestContext.DisposeAsync();
    }
}
