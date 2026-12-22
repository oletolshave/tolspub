using System.Diagnostics;

namespace Tols.Storage.FileSystem;

internal class FileSystemLockManager : IStorageLockManager
{
    private readonly ActivitySource _activitySource;
    private readonly MetaDataUpdater _metaDataUpdater;
    private readonly TimeProvider _timeProvider;

    public FileSystemLockManager(
        ActivitySource activitySource,
        MetaDataUpdater metaDataUpdater,
        TimeProvider timeProvider)
    {
        _activitySource = activitySource;
        _metaDataUpdater = metaDataUpdater;
        _timeProvider = timeProvider;
    }

    public StorageCapabilities GetCapabilities()
    {
        return new StorageCapabilities
        {
            MinimumLockTime = null,
            MaximumLockTime = null
        };
    }

    public async Task<StorageError?> TryReleaseLockAsync(
        FileLockHandle lockHandle,
        CancellationToken cancellationToken = default)
    {
        using var activity = _activitySource.StartActivity("ReleaseLock");
        activity?.SetTag("LockIdent", lockHandle.LockIdent.Name.ToString());
        activity?.SetTag("LockTag", lockHandle.LockTag);
        activity?.SetTag("ETag", lockHandle.ETag.ToString());

        var result = await _metaDataUpdater.TryUpdateMetadata<bool>(
            lockHandle.LockIdent,
            metaData =>
            {
                if (metaData.Lock is null)
                {
                    activity?.AddEvent(new ActivityEvent("ReleaseLockFailed", tags: new ActivityTagsCollection(
                        [
                            KeyValuePair.Create<string, object?>("LockTag", metaData.Lock?.LockTag),
                            KeyValuePair.Create<string, object?>("ETag", metaData.ETag.ToString())
                        ])));

                    return new StorageError(false, ErrorCode.NotLocked);
                }

                if (metaData.Lock.LockTag != lockHandle.LockTag)
                {
                    activity?.AddEvent(new ActivityEvent("ReleaseLockFailed", tags: new ActivityTagsCollection(
                        [
                            KeyValuePair.Create<string, object?>("LockTag", metaData.Lock?.LockTag),
                            KeyValuePair.Create<string, object?>("ETag", metaData.ETag.ToString())
                        ])));

                    return new StorageError(false, ErrorCode.LockTagMismatch);
                }

                activity?.AddEvent(new ActivityEvent("ReleaseLockSucceeded", tags: new ActivityTagsCollection(
                        [
                            KeyValuePair.Create<string, object?>("LockTag", metaData.Lock?.LockTag),
                            KeyValuePair.Create<string, object?>("ETag", metaData.ETag.ToString())
                        ])));

                var updatedMetaData = new MetaFileData
                {
                    ETag = metaData.ETag,
                    ContentTransaction = null,
                    Lock = null
                };

                return (updatedMetaData, true);
            },
            cancellationToken);
        if (result.IsT1)
        {
            var error = result.AsT1;
            var metaData = error.MetaData;

            activity?.AddEvent(new ActivityEvent("ReleaseLockFailed", tags: new ActivityTagsCollection(
                [
                    KeyValuePair.Create<string, object?>("Reason", error.Reason),
                    KeyValuePair.Create<string, object?>("LockTag", metaData?.Lock?.LockTag),
                    KeyValuePair.Create<string, object?>("ETag", metaData?.ETag.ToString())
                ])));

            return error.Error;
        }

        return null;
    }

    public async Task<FileLockHandle?> TryAcquireLockAsync(
        FileIdent lockIdent,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        var expires = _timeProvider.GetUtcNow() + ttl;
        var lockTag = Guid.NewGuid().ToString();

        using var activity = _activitySource.StartActivity("TryAcquireLock");
        activity?.SetTag("LockIdent", lockIdent.Name.ToString());

        var result =
            await _metaDataUpdater.TryUpdateMetadata<FileLockHandle>(
            lockIdent,
            metaData =>
            {
                if (metaData.ContentTransaction is not null
                    || metaData.Lock is not null)
                {
                    activity?.AddEvent(new ActivityEvent("LockAcquisitionFailed", tags: new ActivityTagsCollection(
                        [
                            KeyValuePair.Create<string, object?>("LockTag", metaData.Lock?.LockTag),
                            KeyValuePair.Create<string, object?>("ETag", metaData.ETag.ToString()),
                            KeyValuePair.Create<string, object?>("ContentTransactionTempFileName", metaData.ContentTransaction?.TempFileName)
                        ])));

                    return new StorageError(false, ErrorCode.Locked); ;
                }

                var etag = new ETag(metaData.ETag);

                // The lock can be taken
                var updatedMeta = new MetaFileData
                {
                    ETag = etag.TagValue,
                    ContentTransaction = null,
                    Lock = new MetaLockData
                    {
                        Expires = expires,
                        LockTag = lockTag
                    }
                };

                activity?.AddEvent(new ActivityEvent("LockAcquisitionSucceeded", tags: new ActivityTagsCollection(
                    [
                        KeyValuePair.Create<string, object?>("LockTag", updatedMeta.Lock?.LockTag),
                        KeyValuePair.Create<string, object?>("ETag", updatedMeta.ETag.ToString()),
                    ])));

                return (updatedMeta, new FileLockHandle(
                    lockIdent,
                    etag,
                    lockTag,
                    expires));
            },
            cancellationToken);
        if (!result.IsT0)
            return null;

        return result.AsT0;
    }
}
