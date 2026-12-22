namespace Tols.Storage;

public class StorageError
{
    public StorageError(bool isTransient,
        ErrorCode? errorCode)
    {
        IsTransient = isTransient;
        ErrorCode = errorCode;
    }

    public bool IsTransient { get; }
    public ErrorCode? ErrorCode { get; }
}
