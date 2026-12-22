using OneOf;

namespace Tols.StorageDb;

public interface IStorageDbReader<T>
{
    Task<T> ReadOrThrow(CancellationToken cancellationToken = default);
    Task<OneOf<T, ReadError>> Read(CancellationToken cancellationToken = default);
}
