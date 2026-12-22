using Tols.Storage;

namespace Tols.StorageDb;

public class ReadError
{
    public ReadError(StorageError? storageError,
        DeserializationError? deserializationError)
    {
        StorageError = storageError;
        DeserializationError = deserializationError;
    }

    public StorageError? StorageError { get; }
    public DeserializationError? DeserializationError { get; }
}
