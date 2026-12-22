using Microsoft.Extensions.Logging;
using System.IO.Abstractions;
using System.Text.Json;

namespace Tols.Storage.FileSystem;

internal class MetaFileTransaction : IAsyncDisposable
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger _logger;
    private readonly ITransactionSynchronizer _transactionSynchronizer;
    private readonly string _metaFileFullPath;
    private readonly string _tempMetaFileFullPath;

    private Stream? _tempFileStream;

    private IDisposable? _activeTransaction;

    public MetaFileTransaction(
        string rootPath,
        IFileSystem fileSystem,
        ILogger logger,
        ITransactionSynchronizer transactionSynchronizer,
        FileIdent fileIdent)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _transactionSynchronizer = transactionSynchronizer;
        _metaFileFullPath = _fileSystem.Path.Combine(
            rootPath, GetMetaFileName(fileIdent));
        _tempMetaFileFullPath = _fileSystem.Path.Combine(
            rootPath, GetTempMetaFileName(fileIdent));
    }

    public async Task<bool> TryBeginReadOnly(
        CancellationToken cancellationToken)
    {
        return await TryBeginReadWrite(cancellationToken);
    }

    public async Task<bool> TryBeginReadWrite(
        CancellationToken cancellationToken)
    {
        if (_tempFileStream is not null)
            throw new InvalidOperationException(
                "Transaction already in progress.");

        try
        {
            _activeTransaction = _transactionSynchronizer.BeginTransaction(_tempMetaFileFullPath);

            _tempFileStream = _fileSystem.FileStream.New(
                _tempMetaFileFullPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None);
        }

        catch (Exception)
        {
            _logger.LogDebug("Unable to start new metadata transaction");

            return false;
        }

        finally
        {
            _activeTransaction?.Dispose();
            _activeTransaction = null;
        }

        _logger.LogDebug("Started new metadata transaction");

        return true;
    }

    public async Task<MetaFileData?> ReadMetaDataJson(
        CancellationToken cancellationToken)
    {
        if (_tempFileStream is null)
        {
            throw new InvalidOperationException("ReadMetaData(): Transaction has not been started.");
        }

        var bytes = await ReadFileBytesAtomically(
            _metaFileFullPath,
            cancellationToken);

        var currentMetaData = JsonSerializer.Deserialize<MetaFileData>(
            bytes);

        return currentMetaData;
    }

    public async Task WriteMetaDataJson(
        MetaFileData metaData,
        CancellationToken cancellationToken)
    {
        if (_tempFileStream is null)
        {
            throw new InvalidOperationException("WriteMetaDataJson(): Transaction has not been started.");
        }

        JsonSerializer.Serialize(
            _tempFileStream,
            metaData);
    }

    public async Task<StorageError?> Commit(
        bool fileMustBeNew,
        CancellationToken cancellationToken)
    {
        if (_tempFileStream is null)
        {
            throw new InvalidOperationException("Commit(): Transaction has not been started.");
        }

        _logger.LogDebug("Committing metadata transaction.");

        _tempFileStream.Close();
        _tempFileStream.Dispose();

        var result = await PromoteTempMeta(
            _tempMetaFileFullPath,
            _metaFileFullPath,
            fileMustBeNew,
            cancellationToken);

        _tempFileStream = null;

        return result;
    }

    public async ValueTask DisposeAsync()
    {
        if (_tempFileStream is not null)
        {
            _tempFileStream.Dispose();
            _fileSystem.File.Delete(_tempMetaFileFullPath);
            _tempFileStream = null;
        }
    }

    private Task<StorageError?> PromoteTempMeta(
        string tempMetaFileFullPath,
        string metaFileFullPath,
        bool fileMustBeNew,
        CancellationToken cancellationToken)
    {
        _activeTransaction = _transactionSynchronizer.BeginTransaction(tempMetaFileFullPath);

        try
        {
            _fileSystem.File.Move(
                tempMetaFileFullPath,
                metaFileFullPath,
                overwrite: !fileMustBeNew);
        }

        catch (IOException) when (fileMustBeNew && _fileSystem.File.Exists(metaFileFullPath))
        {
            // TODO: There is a very small race condition here. Hard to get rid of without very platform specific code.
            if (_fileSystem.File.Exists(metaFileFullPath))
            {
                return Task.FromResult<StorageError?>(new StorageError(false, ErrorCode.AlreadyExists));
            }
        }

        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during promotion of temp meta file. Attempted to " +
                "move '{From}' to '{To}'. Synchronizer='{Sync}'.",
                tempMetaFileFullPath,
                metaFileFullPath,
                _transactionSynchronizer.GetType().Name);

            return Task.FromResult<StorageError?>(new StorageError(false, ErrorCode.Unknown));
        }

        finally
        {
            _activeTransaction?.Dispose();
            _activeTransaction = null;
        }

        return Task.FromResult<StorageError?>(null);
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

    private string GetTempMetaFileName(FileIdent ident)
    {
        return ident.Name.Name + "_tmp_meta";
    }

    private string GetMetaFileName(FileIdent ident)
    {
        return ident.Name.Name + "_meta";
    }
}
