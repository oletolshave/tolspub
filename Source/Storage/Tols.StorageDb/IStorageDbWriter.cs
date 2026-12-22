using OneOf;

namespace Tols.StorageDb;

public interface IStorageDbWriter<T>
{
    Task<WriteError?> Update(Func<T?, T> modify, CancellationToken cancellationToken = default);
    Task UpdateOrThrow(Func<T?, T> modify, CancellationToken cancellationToken = default);
}
