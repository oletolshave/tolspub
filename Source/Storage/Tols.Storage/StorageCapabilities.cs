namespace Tols.Storage;

public class StorageCapabilities
{
    public required TimeSpan? MinimumLockTime { get; init; }
    public required TimeSpan? MaximumLockTime { get; init; }
}
