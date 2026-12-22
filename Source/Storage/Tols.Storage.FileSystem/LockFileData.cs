namespace Tols.Storage.FileSystem;

internal class MetaFileData
{
    public required string ETag { get; init; }
    public required MetaLockData? Lock { get; init; }
    public required MetaFileContentTransaction? ContentTransaction { get; init; }
}

internal class MetaFileContentTransaction
{
    public required string TempFileName { get; init; }
}

internal class MetaLockData
{
    public required string LockTag { get; init; }
    public required DateTimeOffset Expires { get; init; }
}