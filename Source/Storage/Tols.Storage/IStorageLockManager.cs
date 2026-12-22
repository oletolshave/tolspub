namespace Tols.Storage;

public interface IStorageLockManager
{
    public StorageCapabilities GetCapabilities();

    public Task<FileLockHandle?> TryAcquireLockAsync(
        FileIdent fileIdent,
        TimeSpan tll,
        CancellationToken cancellationToken = default);

    public Task<StorageError?> TryReleaseLockAsync(
        FileLockHandle handle,
        CancellationToken cancellationToken = default);
}
