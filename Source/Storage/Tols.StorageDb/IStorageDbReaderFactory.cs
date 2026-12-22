using Tols.Storage;

namespace Tols.StorageDb;

public interface IStorageDbReaderFactory
{
    IStorageDbReader<T> NewReader<T>(FileIdent fileIdent, 
        StorageDbOptions? options = null,
        StorageDbTypedOptions<T>? typedOptions = null);
}
