using Microsoft.Extensions.Logging;
using OneOf;
using System.Diagnostics;
using System.IO.Abstractions;

namespace Tols.Storage.FileSystem;

public class FileSystemStorage : IStorageReaderAndWriter
{
    private static readonly ActivitySource Source = new(FileSystemConstants.ActivityName);

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<FileSystemStorage> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string _rootPath;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly MetaDataUpdater _metaDataUpdater;

    public FileSystemStorage(
        IFileSystem fileSystem,
        ILogger<FileSystemStorage> logger,
        TimeProvider timeProvider,
        ITransactionSynchronizer transactionSynchronizer,
        string rootPath)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _timeProvider = timeProvider;
        _transactionSynchronizer = transactionSynchronizer;
        _rootPath = rootPath;

        _metaDataUpdater = new MetaDataUpdater(
            fileSystem,
            logger,
            transactionSynchronizer,
            rootPath);
    }

    public StorageCapabilities GetCapabilities()
    {
        return new StorageCapabilities
        {
            MinimumLockTime = null,
            MaximumLockTime = null
        };
    }

    public async Task<OneOf<ETag, StorageError>> CreateNewFileAsync(
        FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        CancellationToken cancellationToken = default)
    {
        var etag = CalculateETag(content.Span);
        
        using var activity = Source.StartActivity("CreateNewFile");
        activity?.SetTag("FileIdent", ident.Name.ToString());
        activity?.SetTag("ETag", etag.ToString());

        await using var metaDataTransaction = NewMetaFileTransation(ident);
        
        var started = await metaDataTransaction.TryBeginReadWrite(cancellationToken);
        if (!started)
        {
            _logger.LogWarning("Attempted to begin meta data transaction, but unable to.");

            return new StorageError(true, ErrorCode.TransactionInProgress);
        }

        string contentFullPath = GetFullPath(ident);
        if (_fileSystem.File.Exists(contentFullPath))
        {
            _logger.LogWarning("Attempted to create new file '{File}', but it already exists.",
                ident.Name.ToString());
            return new StorageError(false, ErrorCode.AlreadyExists);
        }

        await using var contentStream = _fileSystem.FileStream.New(
            contentFullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);

        await contentStream.WriteAsync(content, cancellationToken);

        await metaDataTransaction.WriteMetaDataJson(new MetaFileData
        {
            ContentTransaction = null,
            ETag = etag.TagValue,
            Lock = null
        }, cancellationToken);

        await metaDataTransaction.Commit(false, cancellationToken);

        return etag;
    }

    public async Task<TransactionalWriteStream> CreateStream(
        FileIdent ident, 
        CancellationToken cancellationToken = default)
    {
        var stream = await CreateStreamInner(ident, false, cancellationToken);
        return stream;
    }

    public Task DeleteFile(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task<Stream> OpenStreamAsync(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public async Task<OneOf<ReadContent, StorageError>> ReadAsync(
        FileIdent ident,
        CancellationToken cancellationToken = default)
    {
        await using var metaDataTransaction = NewMetaFileTransation(ident);

        var started = await metaDataTransaction.TryBeginReadOnly(cancellationToken);
        if (!started)
        {
            return new StorageError(true, ErrorCode.TransactionInProgress);
        }

        try
        {
            var metaData = await metaDataTransaction.ReadMetaDataJson(cancellationToken);
            if (metaData is null)
            {
                throw new InvalidOperationException("Meta data is invalid.");
            }

            var bytes = await ReadFileBytesAtomically(
                GetFullPath(ident),
                cancellationToken);

            var etagString = metaData.ETag;
            var etag = new ETag(etagString);

            return new ReadContent 
            { 
                Content = bytes, 
                ETag = etag
            };
        }

        catch (FileNotFoundException)
        {
            return new StorageError(false, ErrorCode.NotFound);
        }
    }

    public async Task<OneOf<ETag, StorageError>> UpdateFileAsync(
        FileIdent fileIdent,
        ReadOnlyMemory<byte> content,
        ETag ifMatchEtag,
        FileLockHandle? lockHandle = null,
        CancellationToken cancellationToken = default)
    {
        var contentFileFullPath = GetFullPath(fileIdent);

        var updatedETag = CalculateETag(content.Span);

        using var activity = Source.StartActivity("UpdateFile");
        activity?.SetTag("FileIdent", fileIdent.Name.ToString());
        activity?.SetTag("ExpectedETag", ifMatchEtag.ToString());
        activity?.SetTag("UpdatedETag", updatedETag.ToString());

        await using var metaFileTransaction = NewMetaFileTransation(
            fileIdent);
            
        var started = await metaFileTransaction.TryBeginReadWrite(cancellationToken);
        if (! started)
        {
            // A transaction is in progress.
            return new StorageError(true, ErrorCode.TransactionInProgress);
        }

        var currentMetaData = await metaFileTransaction.ReadMetaDataJson(
            cancellationToken);
        if (currentMetaData is null)
            return new StorageError(false, ErrorCode.InvalidMetaData);

        var etagValue = currentMetaData?.ETag ?? string.Empty;
        if (etagValue != ifMatchEtag.TagValue)
        {
            // ETag does not match.
            return new StorageError(false, ErrorCode.ETagMismatch);
        }

        // ETag does match.
        if (currentMetaData?.Lock is not null)
        {
            if (lockHandle is null)
            {
                _logger.LogWarning("File '{ident}' is locked and no lockHandle is provided.",
                    fileIdent.Name.ToString());

                return new StorageError(false, ErrorCode.Locked);
            }

            // Check the lock handle
            if (currentMetaData?.Lock?.LockTag != lockHandle.LockTag)
            {
                activity?.AddEvent(new ActivityEvent("LockTagMismatch", tags: new ActivityTagsCollection(
                    [
                        KeyValuePair.Create<string, object?>("ActualLockTag",
                        currentMetaData?.Lock.LockTag),
                    KeyValuePair.Create<string, object?>("ExpectedLockTag",
                        lockHandle?.LockTag),
                    KeyValuePair.Create<string, object?>("ETag",
                        currentMetaData?.ETag.ToString())
                    ])));

                return new StorageError(false, ErrorCode.Locked);
            }
        }

        var updatedMetaData = new MetaFileData
        {
            ContentTransaction = null,
            ETag = updatedETag.TagValue,
            Lock = currentMetaData?.Lock
        };
        await metaFileTransaction.WriteMetaDataJson(updatedMetaData, cancellationToken);

        // TODO: Implement the writing of the new content by the multi phased protocol.
        await _fileSystem.File.WriteAllBytesAsync(contentFileFullPath, content, cancellationToken);

        // Commit the transaction
        await metaFileTransaction.Commit(false, cancellationToken);

        return updatedETag;
    }

    public IStorageLockManager? TryGetLockManager()
    {
        return GetLockManager();
    }

    internal string GetFolderPath(FileIdent ident)
    {
        return GetFullPathStatic(_fileSystem, _rootPath, ident.Path);
    }

    internal string GetFullPath(FileIdent ident)
    {
        return GetFullPathStatic(_fileSystem, _rootPath, ident);
    }

    internal string GetNewTempContentFileName(FileIdent ident)
    {
        return ident.Name.Name + "_tmp_" + Guid.NewGuid().ToString("N");
    }

    internal static string GetFullPathStatic(
        IFileSystem fileSystem,
        string rootPath,
        FileIdent ident)
    {
        return GetFullPathStatic(fileSystem, rootPath, ident.Path.Append(ident.Name));
    }

    internal static string GetFullPathStatic(
        IFileSystem fileSystem,
        string rootPath,
        IEnumerable<PathElem> path)
    {
        var currentPath = rootPath;
        foreach (var pathElem in path)
        {
            currentPath = fileSystem.Path.Combine(currentPath, pathElem.Name);
        }

        return currentPath;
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

    private FileSystemLockManager GetLockManager()
    {
        return new FileSystemLockManager(
            Source,
            _metaDataUpdater,
            _timeProvider);
    }

    private async Task<TransactedWriteFileStream> CreateStreamInner(
        FileIdent ident,
        bool fileMustBeNew,
        CancellationToken cancellationToken = default)
    {
        using var activity = Source.StartActivity("CreateStream");
        activity?.SetTag("FileIdent", ident.Name.ToString());

        var stream2 = new TransactedWriteFileStream(
            this,
            _fileSystem,
            ident,
            fileMustBeNew,
            _logger);

        return stream2;
    }

    private async Task<byte[]> ReadFileBytesAtomically(
        string fileFullPath,
        CancellationToken cancellationToken)
    {
        using var stream = _fileSystem.FileStream.New(
            fileFullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        using var memStream = new MemoryStream();
        await stream.CopyToAsync(memStream, cancellationToken);

        var bytes = memStream.ToArray();

        return bytes;
    }

    internal static ETag CalculateETag(ReadOnlySpan<byte> bytes)
    {
        // Very hacky - use instead:
        var hash = System.IO.Hashing.XxHash64.HashToUInt64(bytes);

        var asStr = $"{hash:x16}";

        return new ETag(asStr);
    }
}
