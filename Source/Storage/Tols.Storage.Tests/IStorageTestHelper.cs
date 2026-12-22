using Tols.Storage.SharedTesting.Telemetry;

namespace Tols.Storage.Tests;

public interface IStorageTestHelper : IAsyncDisposable
{
    Task<IStorageWriter> GetWriter(
        CancellationToken cancellationToken = default);
    Task<IStorageReader> GetReader(
        CancellationToken cancellationToken = default);

    TelemetryProvider GetTelemetryProvider();
}
