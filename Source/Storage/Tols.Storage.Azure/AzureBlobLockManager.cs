using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Specialized;

namespace Tols.Storage.Azure;

internal class AzureBlobLockManager : IStorageLockManager
{
    private readonly Func<CancellationToken, Task<BlobServiceClient>> _blobServiceClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string _containerName;

    public AzureBlobLockManager(
        Func<CancellationToken, Task<BlobServiceClient>> blobServiceClientFactory,
        TimeProvider timeProvider,
        string containerName)
    {
        _blobServiceClientFactory = blobServiceClientFactory;
        _timeProvider = timeProvider;
        _containerName = containerName;
    }

    public StorageCapabilities GetCapabilities()
    {
        return new StorageCapabilities
        {
            MinimumLockTime = TimeSpan.FromSeconds(15),
            MaximumLockTime = TimeSpan.FromSeconds(60)
        };
    }

    public async Task<StorageError?> TryReleaseLockAsync(
        FileLockHandle handle,
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(
            AzureBlobStorage.GetBlobBlobName(handle.LockIdent));

        var leaseClient = blobClient.GetBlobLeaseClient(handle.LockTag);

        try
        {
            var response = await leaseClient.ReleaseAsync(
                cancellationToken: cancellationToken);

            if (response.Value is not null)
            {
                // Lock released just fine.

                return null;
            }

            throw new NotImplementedException();
        }

        catch (RequestFailedException rfe)
            when (rfe.Status == 400)
        {
            // A bit of a stretch
            return new StorageError(false, ErrorCode.LockTagMismatch);
        }
    }

    public async Task<FileLockHandle?> TryAcquireLockAsync(
        FileIdent fileIdent,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(
            AzureBlobStorage.GetBlobBlobName(fileIdent));

        var leaseClient = blobClient.GetBlobLeaseClient(null);

        try
        {
            var response = await leaseClient.AcquireAsync(
                ttl, cancellationToken: cancellationToken);

            var leaseTime = response.Value.LeaseTime;
            DateTimeOffset now = _timeProvider.GetUtcNow();
            DateTimeOffset expires = leaseTime is null
                ? now.Add(ttl)
                : now.AddSeconds(leaseTime.Value);

            return new FileLockHandle(
                fileIdent,
                AzureBlobStorage.GetETag(response.Value.ETag),
                response.Value.LeaseId,
                expires);
        }

        catch (RequestFailedException)
        {
            return null;
        }
    }
}
