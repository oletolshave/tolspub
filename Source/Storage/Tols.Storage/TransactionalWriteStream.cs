namespace Tols.Storage;

public abstract class TransactionalWriteStream : Stream
{
    public abstract Task<StorageError?> Commit(CancellationToken cancellationToken);
    public abstract Task<StorageError?> Rollback(CancellationToken cancellationToken);
}
