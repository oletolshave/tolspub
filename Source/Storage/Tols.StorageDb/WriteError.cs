using Tols.Storage;

namespace Tols.StorageDb;

public class WriteError
{
    public WriteError(StorageError? storageError,
        DeserializationError? deserializationError)
    {
        StorageError = storageError;
        DeserializationError = deserializationError;
    }

    public StorageError? StorageError { get; }
    public DeserializationError? DeserializationError { get; }
}
