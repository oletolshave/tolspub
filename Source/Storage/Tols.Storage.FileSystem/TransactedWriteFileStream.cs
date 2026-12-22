using Microsoft.Extensions.Logging;
using System.IO.Abstractions;

namespace Tols.Storage.FileSystem;

// Use a ,ulti stage write with a "meta" (log) file. Something like:
//Phase 1:  write mydata.json.tmp        (new data)
// Phase 2:  write mydata.json.meta.tmp(phase: "pending", newEtag, tempFileName)
// Phase 3:  rename meta.tmp → meta       ← COMMIT POINT (single atomic rename)
// Phase 4:  rename data.tmp → data       ← cleanup (best-effort)

internal class TransactedWriteFileStream : TransactionalWriteStream
{
    private readonly FileSystemStorage _fileSystemStorage;
    private readonly IFileSystem _fileSystem;
    private readonly FileIdent _fileIdent;
    private readonly bool _fileMustBeNew;
    private readonly ILogger _logger;
    private FileSystemStream? _tempFileStream;
    private string? _tempContentFileName;

    public TransactedWriteFileStream(
        FileSystemStorage fileSystemStorage,
        IFileSystem fileSystem,
        FileIdent fileIdent,
        bool fileMustBeNew,
        ILogger logger)
    {
        _fileSystemStorage = fileSystemStorage;
        _fileSystem = fileSystem;
        _fileIdent = fileIdent;
        _fileMustBeNew = fileMustBeNew;
        _logger = logger;
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotImplementedException();

    public override long Position { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    public override void Flush()
    {
        throw new NotImplementedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            // TODO: Handle completion of the transaction.
            if (_tempFileStream is not null)
            {
                await _tempFileStream.DisposeAsync();
                _tempFileStream = null;
            }

            if (_tempContentFileName is not null)
            {
                string folder = _fileSystemStorage.GetFolderPath(_fileIdent);
                string tempContentFullPath = _fileSystem.Path.Combine(folder, _tempContentFileName);
                _fileSystem.File.Delete(tempContentFullPath);

                _tempContentFileName = null;
            }
        }

        finally
        {
            await base.DisposeAsync();
        }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        var stream = GetTempFileStream();

        stream.Write(buffer, offset, count);
    }

    private Stream GetTempFileStream()
    {
        if (_tempFileStream is not null)
            return _tempFileStream;

        string folder = _fileSystemStorage.GetFolderPath(_fileIdent);
        FileMode openFileMode;
        if (_tempContentFileName is null)
        {
            _tempContentFileName = _fileSystemStorage.GetNewTempContentFileName(_fileIdent);
            openFileMode = FileMode.Create;
        }
        else
        {
            openFileMode = FileMode.Append;
        }
        
        string tempContentFullPath = _fileSystem.Path.Combine(folder, _tempContentFileName);

        _tempFileStream = _fileSystem.FileStream.New(
            tempContentFullPath,
            openFileMode,
            FileAccess.Write);

        return _tempFileStream;
    }

    //public async Task<StorageError?> TryBeginMetadataTransaction(
    //    CancellationToken cancellationToken)
    //{
    //    await using var metaDataTransaction = _fileSystemStorage.NewMetaFileTransation(
    //        _fileIdent);
        
    //    // Phase 2 - write temp meta file with pending state, new etag and temp content file name.
    //    var started = await metaDataTransaction.TryBeginReadWrite(cancellationToken);
    //    if (!started)
    //    {
    //        _logger.LogWarning("Attempted to begin meta data transaction, but unable to.");

    //        return new StorageError(true, ErrorCode.TransactionInProgress);
    //    }


    //    //metaDataTransaction.

    //    return null;
    //}

    public override async Task<StorageError?> Commit(CancellationToken cancellationToken)
    {
        if (_tempContentFileName is null)
        {
            // Nothing in progress, so just return.
            return null;
        }

        string folder = _fileSystemStorage.GetFolderPath(_fileIdent);
        string tempContentFileName = _fileSystem.Path.GetFileName(_tempContentFileName) 
            ?? string.Empty;

        string tempContentFullPath = _fileSystem.Path.Combine(folder, tempContentFileName);
        string finalContentFileFullPath = _fileSystemStorage.GetFullPath(_fileIdent);

        bool removeTempFile = true;

        try
        {
            await using var metaDataTransaction = _fileSystemStorage.NewMetaFileTransation(
                _fileIdent);

            // Phase 1 - write content to temp file.
            if (_tempFileStream is not null)
            {
                await _tempFileStream.DisposeAsync();
                _tempFileStream = null;
            }

            var bytes = await _fileSystem.File.ReadAllBytesAsync(
                tempContentFullPath, cancellationToken);

            var etag = FileSystemStorage.CalculateETag(bytes);

            // Phase 2 - write temp meta file with pending state, new etag and temp content file name.
            var started = await metaDataTransaction.TryBeginReadWrite(cancellationToken);
            if (!started)
            {
                _logger.LogWarning("Attempted to Commit content transation, but unable to start metadata transaction.");

                return new StorageError(true, ErrorCode.TransactionInProgress);
            }

            await WriteTempMetadata(
                metaDataTransaction, 
                etag,
                tempContentFileName,
                cancellationToken);

            // Phase 3 - commit point.
            var result = await metaDataTransaction.Commit(
                _fileMustBeNew,
                cancellationToken);
            
            if (result is not null)
            {
                _logger.LogWarning("Error during commit of content transaction. Error is {Error}.", result.ErrorCode);

                // TODO: We need to rollback the transaction
                return result;
            }

            // At this point the transaction should be considered committed.
            removeTempFile = false;
        }

        finally
        {
            if (removeTempFile)
            {
                _fileSystem.File.Delete(tempContentFullPath);
                _tempContentFileName = null;
            }
        }


        //// Phase 4 - Move temp data into final position.
        //_fileSystem.File.Move(tempContentFullPath, finalContentFileFullPath);

        // Phase 5 - Cleanup (best effort) - remove current transaction from meta file.
        await CleanUpCurrentTransaction(
            tempContentFileName,
            tempContentFullPath,
            finalContentFileFullPath,
            cancellationToken);

        return null;
    }

    public override Task<StorageError?> Rollback(CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    private async Task WriteTempMetadata(
        MetaFileTransaction transaction,
        ETag etag,
        string tempContentFileName,
        CancellationToken cancellationToken)
    {
        var metaContent = new MetaFileData {
            ETag = etag.TagValue,
            Lock = null,
            ContentTransaction = new MetaFileContentTransaction { 
                TempFileName = tempContentFileName 
            } 
        };

        await transaction.WriteMetaDataJson(
            metaContent, cancellationToken);
    }

    private async Task CleanUpCurrentTransaction(
        string transactionTempContentFileName,
        string tempContentFullPath,
        string finalContentFileFullPath,
        CancellationToken cancellationToken)
    {
        await using var metaFileTransaction = _fileSystemStorage.NewMetaFileTransation(
            _fileIdent);

        var started = await metaFileTransaction.TryBeginReadWrite(cancellationToken);
        if (!started)
        {
            _logger.LogWarning("Error during clean up of content transaction after commit. Metadata transaction might have been in progress.");

            // TODO: Should probably just be logged as info.
            //throw new NotImplementedException("Unable to clean up after transaction.");
            return;
        }

        var currentMetaFileData = await metaFileTransaction.ReadMetaDataJson(
            cancellationToken);
        if (currentMetaFileData is null)
            return;

        if (currentMetaFileData.Lock is not null)
            return;

        if (currentMetaFileData.ContentTransaction is null)
            return;

        if (currentMetaFileData.ContentTransaction.TempFileName != transactionTempContentFileName)
            return;

        // Phase 4 - Move temp data into final position.
        _fileSystem.File.Move(
            tempContentFullPath,
            finalContentFileFullPath,
            overwrite: true);

        var updatedMetaFileData = new MetaFileData
        {
            ETag = currentMetaFileData.ETag,
            Lock = null,
            ContentTransaction = null
        };

        await metaFileTransaction.WriteMetaDataJson(
            updatedMetaFileData, cancellationToken);

        await metaFileTransaction.Commit(false, cancellationToken);
    }
}
