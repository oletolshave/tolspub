using OneOf;

namespace Tols.Storage;

public interface IStorageWriter
{
    public IStorageLockManager? TryGetLockManager();

    // Will fail if the file already exists. Use UpdateFileAsync to update an existing file.
    public Task<TransactionalWriteStream> CreateStream(
        FileIdent ident,
        CancellationToken cancellationToken = default);
    
    // TODO: Should this require an ETag?
    public Task DeleteFile(
        FileIdent ident,
        CancellationToken cancellationToken = default);

    public Task<OneOf<ETag, StorageError>> CreateNewFileAsync(FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        CancellationToken cancellationToken = default);

    public Task<OneOf<ETag, StorageError>> UpdateFileAsync(FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        ETag ifMatchEtag,
        FileLockHandle? lockHandle = null,
        CancellationToken cancellationToken = default);
}
