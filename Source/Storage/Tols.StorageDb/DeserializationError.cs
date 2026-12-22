namespace Tols.StorageDb;

public enum DeserializationErrorType { Unknown = 0, EmptyInput = 1}

public class DeserializationError
{
    public required DeserializationErrorType Type { get; init; }
}
