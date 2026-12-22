namespace Tols.Storage;

public class ReadContent
{
    public required ReadOnlyMemory<byte> Content { get; init; }
    public required ETag ETag { get; init; }
}
