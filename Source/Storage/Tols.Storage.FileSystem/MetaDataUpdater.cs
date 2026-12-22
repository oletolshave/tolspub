using Microsoft.Extensions.Logging;
using OneOf;
using System.IO.Abstractions;

namespace Tols.Storage.FileSystem;

internal class MetaDataUpdater
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<FileSystemStorage> _logger;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly string _rootPath;

    public MetaDataUpdater(
        IFileSystem fileSystem,
        ILogger<FileSystemStorage> logger,
        ITransactionSynchronizer transactionSynchronizer,
        string rootPath)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _transactionSynchronizer = transactionSynchronizer;
        _rootPath = rootPath;
    }


    internal async Task<OneOf<T, UpdateMetaDataError>> TryUpdateMetadata<T>(
        FileIdent fileIdent,
        Func<MetaFileData, OneOf<(MetaFileData updatedMetaData, T updatedValue), StorageError>> updateMetadata,
        CancellationToken cancellationToken)
    {
        await using var metaDataTransaction = NewMetaFileTransation(fileIdent);

        var started = await metaDataTransaction.TryBeginReadWrite(cancellationToken);
        if (!started)
        {
            return new UpdateMetaDataError(
                "Temp meta file exists.",
                null,
                new StorageError(true, ErrorCode.TransactionInProgress));
        }

        var currentMeta = await metaDataTransaction.ReadMetaDataJson(
            cancellationToken);
        if (currentMeta is null)
        {
            return new UpdateMetaDataError(
                "Unable to deserialize meta data.",
                null,
                new StorageError(false, ErrorCode.InvalidMetaData));
        }

        var updated = updateMetadata(currentMeta);
        if (updated.IsT1)
        {
            return new UpdateMetaDataError(
                "updateMetadata() failed.",
                currentMeta,
                updated.AsT1);
        }

        var success = updated.AsT0;

        await metaDataTransaction.WriteMetaDataJson(
            success.updatedMetaData, cancellationToken);

        // Commit the transaction
        await metaDataTransaction.Commit(
            false,
            cancellationToken);

        // Transaction is now committed.

        return success.updatedValue;
    }

    internal MetaFileTransaction NewMetaFileTransation(
        FileIdent fileIdent)
    {
        return new MetaFileTransaction(
            _rootPath,
            _fileSystem,
            _logger,
            _transactionSynchronizer,
            fileIdent);
    }
}
