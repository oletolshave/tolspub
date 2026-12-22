using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.ConcurrentAgents;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

//using Microsoft.Testing.Platform.Logging;
using System.IO.Abstractions;

namespace Tols.Storage.Tests.ConcurrentAgents;

public class FileSystemMetaDataTransactor
{
    private readonly TestAgentControl _control;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IFileSystem _fileSystem;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly string _tenantPath;
    private readonly ActivitySource _activitySource;
    private readonly FileIdent _fileIdent;
    private readonly int _increaseCount;

    public TestAgentControl Control => _control;

    public FileSystemMetaDataTransactor(
        TestAgentControl control,
        ILoggerFactory loggerFactory,
        IFileSystem fileSystem,
        ITransactionSynchronizer transactionSynchronizer,
        string tenantPath,
        ActivitySource activitySource,
        FileIdent fileIdent,
        int increaseCount)
    {
        _control = control;
        _loggerFactory = loggerFactory;
        _fileSystem = fileSystem;
        _transactionSynchronizer = transactionSynchronizer;
        _tenantPath = tenantPath;
        _activitySource = activitySource;
        _fileIdent = fileIdent;
        _increaseCount = increaseCount;
        control.RegisterInnerExecute(Execute);
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
        var logger = _loggerFactory.CreateLogger<FileSystemMetaDataTransactor>();

        await using var transaction = NewTransaction();

        var started = await transaction.TryBeginReadWrite(cancellationToken);
        if (!started)
        {
            logger.LogWarning("Unable to initializae. Assuming multiple runners.");
            return;
        }

        var metaData = new MetaFileData
        {
            ContentTransaction = null,
            ETag = "0",
            Lock = null
        };

        await transaction.WriteMetaDataJson(metaData, cancellationToken);

        await transaction.Commit(false, cancellationToken);

        logger.LogInformation("Test meta data has been initialized");
    }

    public async Task<int?> TryReadCurrentCount(CancellationToken cancellationToken)
    {
        await using var transaction = NewTransaction();

        if (! await transaction.TryBeginReadOnly(cancellationToken))
            return null;

        var currentMeta = await transaction.ReadMetaDataJson(cancellationToken);

        if (int.TryParse(currentMeta?.ETag ?? string.Empty, out var value))
            return value;

        return null;
    }

    private MetaFileTransaction NewTransaction()
    {
        var logger = _loggerFactory.CreateLogger<FileSystemMetaDataTransactor>();

        return new MetaFileTransaction(
            _tenantPath,
            _fileSystem,
            logger,
            _transactionSynchronizer,
            _fileIdent);
    }

    private async Task Execute(CancellationToken cancellationToken)
    {
        using var activity = _activitySource.StartActivity("FileSystemMetaDataTransactor");

        var logger = _loggerFactory.CreateLogger<FileSystemMetaDataTransactor>();

        var fileSystem = new System.IO.Abstractions.FileSystem();
        var folderPath = _tenantPath;

        for (var i = 0; i < _increaseCount; i++)
        {
            // Add a minor wait every once in a while.
            var rnd = _control.Random.Next(100);
            if (rnd >= 10 && rnd <= 20)
            {
                await Task.Delay(rnd, cancellationToken);
            }

            await using var transaction = NewTransaction();

            int attempts = 0;
            while (true)
            {
                var started = await transaction.TryBeginReadWrite(cancellationToken);
                if (started)
                    break;

                if (attempts > 1000)
                    await Task.Delay(attempts / 1000, cancellationToken);

                attempts++;
                if (attempts > 10000)
                {
                    //var restarted = await transaction.TryBeginReadWrite(
                    //    cancellationToken);

                    throw new InvalidOperationException($"Unable to start transaction. Have tried {attempts} times.");
                }
            }

            var currentMeta = (await transaction.ReadMetaDataJson(cancellationToken))
                ?? throw new InvalidOperationException("Missing meta data");
            //var currentMeta = new MetaFileData
            //{
            //    ContentTransaction = null,
            //    ETag = string.Empty,
            //    Lock = null
            //};

            int currentValue = int.Parse(currentMeta.ETag);

            var updatedMeta = new MetaFileData
            {
                ContentTransaction = currentMeta.ContentTransaction,
                ETag = (currentValue + 1).ToString(),
                Lock = new MetaLockData
                {
                    Expires = DateTimeOffset.UtcNow.AddHours(1),
                    LockTag = _control.Identity.ToString()
                }
            };
            await transaction.WriteMetaDataJson(updatedMeta, cancellationToken);

            await transaction.Commit(false, cancellationToken);
        }
    }
}
