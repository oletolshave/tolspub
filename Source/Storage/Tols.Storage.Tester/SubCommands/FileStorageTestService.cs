using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.ConcurrentAgents;
using Tols.Storage.SharedTesting.Telemetry;
using Tols.Storage.SharedTesting.TestInfrastructure;
using Tols.Storage.Tests.ConcurrentAgents;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO.Abstractions;

namespace Tols.Storage.Tester.SubCommands;

public class FileStorageTestService
{
    private readonly IFileSystem _fileSystem;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly ILogger<FileStorageTestService> _logger;

    public FileStorageTestService(
        IFileSystem fileSystem,
        ILoggerFactory loggerFactory,
        ITransactionSynchronizer transactionSynchronizer)
    {
        _fileSystem = fileSystem;
        _loggerFactory = loggerFactory;
        _transactionSynchronizer = transactionSynchronizer;
        _logger = loggerFactory.CreateLogger<FileStorageTestService>();
    }

    public async Task Execute(
        DirectoryInfo path,
        bool useExactPath,
        int threads,
        int iterationsPerThread,
        string? telemetryExportUrl,
        CancellationToken cancellationToken)
    {
        int randomSeed = 98345634;

        var fileIdent = MakeSimpleIdent("file.txt");

        var fileSystem = new System.IO.Abstractions.FileSystem();

        string folderPath;
        if (useExactPath)
        {
            folderPath = path.FullName;
        }
        else
        {
            string tenantId = Guid.NewGuid().ToString();
            folderPath = fileSystem.Path.Combine(
                path.FullName,
                tenantId);
        }

        var sw = Stopwatch.StartNew();

        _logger.LogInformation("Execute test from {Path}. # of threads: {Threads}. " +
            "Iterations per thread: {Iterations}. " +
            "sync: {TransactionSynchronizer}.", 
            folderPath,
            threads,
            iterationsPerThread,
            _transactionSynchronizer.GetType().Name);

        fileSystem.Directory.CreateDirectory(folderPath);

        await using var telemetryProvider = GetTelemetryProvider(telemetryExportUrl);

        var loggerFactory = telemetryProvider.LoggerFactory;
        var activitySource = telemetryProvider.ActivitySource;

        var fileSystemStorage = new FileSystemStorage(
            _fileSystem,
            _loggerFactory.CreateLogger<FileSystemStorage>(),
            TimeProvider.System,
            _transactionSynchronizer,
            folderPath);

        var agents = Enumerable.Range(0, threads)
          .Select(i => new FileSystemMetaDataTransactor(
              new TestAgentControl(
                  activitySource,
                  randomSeed,
                  i),
              loggerFactory,
              fileSystem,
              _transactionSynchronizer,
              folderPath,
              activitySource,
              fileIdent,
              iterationsPerThread))
          .ToArray();

        var first = agents.First();
        await using (var runner = new MultiThreadTest(agents.Select(a => a.Control)))
        {
            await first.Initialize(cancellationToken);

            await runner.Execute(cancellationToken);
        }

        var elapsed = sw.Elapsed;
        int expectedFinalCount = threads * iterationsPerThread;

        var finalCount = await first.TryReadCurrentCount(cancellationToken);
        if (finalCount is null)
        {
            _logger.LogWarning("Unable to read final count (Expected {Expected}). Elapsed is {Elapsed}.",
                expectedFinalCount, elapsed);
            return;
        }

        if (finalCount < expectedFinalCount)
        {
            _logger.LogError("Expected final count to be {Expected} but it was {Actal}. Elapsed is {Elapsed}.", expectedFinalCount, finalCount,
                elapsed);
            return;
        }

        if (finalCount > expectedFinalCount)
        {
            _logger.LogWarning(
                "Expected final count is {Expected}, but Actual was {Actual}. Elapsed is {Elapsed}.",
                expectedFinalCount, finalCount,
                elapsed);
            return;
        }

        _logger.LogInformation("Test complete after {Elapsed}. Final count was {Actual} as expected.", 
            elapsed,
            finalCount);
    }

    internal static FileIdent MakeSimpleIdent(string name)
    {
        return new FileIdent([], new PathElem(name));
    }

    internal TelemetryProvider GetTelemetryProvider(
        string? openTelemetryExportUrl)
    {
        if (! string.IsNullOrEmpty(openTelemetryExportUrl))
        {
            return TelemetryProvider.WithOpenTelemetry(
                openTelemetryExportUrl,
                FileSystemConstants.ActivityName);
        }
            
        return TelemetryProvider.WithNoLogging();
    }
}
