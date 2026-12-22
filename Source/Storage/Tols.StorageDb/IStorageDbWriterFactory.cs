using Tols.Storage;

namespace Tols.StorageDb;

public interface IStorageDbWriterFactory
{
    IStorageDbWriter<T> NewWriter<T>(FileIdent fileIdent, 
        StorageDbOptions? options = null,
        StorageDbTypedOptions<T>? typedOptions = null);
}
