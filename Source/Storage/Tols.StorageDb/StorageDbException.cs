using Tols.Storage;

namespace Tols.StorageDb;

public class StorageDbException : Exception
{
    public static StorageDbException Create(string? message = null,
        ReadError? error = null,
        StorageError? storageError = null)
    {
        return new StorageDbException();
    }
}
