using Tols.Storage;

namespace Tols.StorageDb;

public class StorageDbReaderFactory : IStorageDbReaderFactory
{
    private readonly IStorageReader _storageReader;

    public StorageDbReaderFactory(
        IStorageReader storageReader)
    {
        _storageReader = storageReader;
    }

    public IStorageDbReader<T> NewReader<T>(
        FileIdent fileIdent, 
        StorageDbOptions? options = null, 
        StorageDbTypedOptions<T>? typedOptions = null)
    {
        var deserializer = typedOptions?.Deserializer
            ?? StorageDbJsonSerializer<T>.Instance.Deserialize;

        return new StorageDbReader<T>(
            _storageReader,
            deserializer,
            fileIdent);
    }
}
