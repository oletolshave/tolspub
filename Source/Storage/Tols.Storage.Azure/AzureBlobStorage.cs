using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using OneOf;
using System.Net;

namespace Tols.Storage.Azure;

public class AzureBlobStorage : IStorageReaderAndWriter
{
    private readonly Func<CancellationToken, Task<BlobServiceClient>> _blobServiceClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string _containerName;

    public AzureBlobStorage(
        Func<CancellationToken, Task<BlobServiceClient>> blobServiceClientFactory,
        TimeProvider timeProvider,
        string containerName)
    {
        _blobServiceClientFactory = blobServiceClientFactory;
        _timeProvider = timeProvider;
        _containerName = containerName;
    }

    public async Task<OneOf<ETag, StorageError>> CreateNewFileAsync(
        FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(GetBlobBlobName(ident));

        using var memStream = new MemoryStream(content.ToArray());
        try
        {
            var result = await blobClient.UploadAsync(memStream, cancellationToken);
            var etag = GetETag(result.Value.ETag);

            return etag;
        }

        catch (RequestFailedException rfe)
            when (
                rfe.Status == (int) HttpStatusCode.Conflict
                && rfe.ErrorCode == "BlobAlreadyExists")
        {
            return new StorageError(false, ErrorCode.AlreadyExists);
        }
    }

    public async Task<TransactionalWriteStream> CreateStream(FileIdent ident, 
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(GetBlobBlobName(ident));

        var stream = await blobClient.OpenWriteAsync(true, cancellationToken: cancellationToken);

        return new AzureBlobTransactionalWriteStream(stream);
    }

    public async Task DeleteFile(FileIdent ident, 
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(GetBlobBlobName(ident));

        await blobClient.DeleteAsync(cancellationToken: cancellationToken);
    }

    public async Task<Stream> OpenStreamAsync(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public async Task<OneOf<ReadContent, StorageError>> ReadAsync(
        FileIdent ident,
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(GetBlobBlobName(ident));

        try
        {
            var result = await blobClient.DownloadContentAsync(cancellationToken);

            var bytes = result.Value.Content.ToMemory();
            var etag = GetETag(result.Value.Details.ETag);

            return new ReadContent { 
                Content = bytes,
                ETag = etag
            };
        }

        catch (RequestFailedException rfe)
            when (rfe.Status == 404)
        {
            return new StorageError(false, ErrorCode.NotFound);
        }
    }

    public async Task<OneOf<ETag, StorageError>> UpdateFileAsync(
        FileIdent ident,
        ReadOnlyMemory<byte> content,
        ETag ifMatchEtag,
        FileLockHandle? lockHandle = null,
        CancellationToken cancellationToken = default)
    {
        var client = await _blobServiceClientFactory(cancellationToken);

        var blobContainerClient = client.GetBlobContainerClient(_containerName);

        var blobClient = blobContainerClient.GetBlobClient(GetBlobBlobName(ident));

        var conditions = new BlobRequestConditions
        {
            IfMatch = new global::Azure.ETag(ifMatchEtag.TagValue),
            LeaseId = lockHandle?.LockTag
        };

        try
        {
            var response = await blobClient.UploadAsync(
                new BinaryData(content),
                new BlobUploadOptions
                {
                    Conditions = conditions
                },
                cancellationToken: cancellationToken);
            if (response.Value is null)
                return new StorageError(true, null);

            return new ETag(response.Value.ETag.ToString());
        }

        catch (RequestFailedException rfe)
            when (rfe.Status == (int)HttpStatusCode.PreconditionFailed
                && rfe.ErrorCode == "LeaseIdMismatchWithBlobOperation")
        {
            return new StorageError(false, ErrorCode.LockTagMismatch);
        }

        catch (RequestFailedException rfe)
            when (rfe.Status == (int)HttpStatusCode.PreconditionFailed
        && rfe.ErrorCode == "LeaseIdMissing")
        {
            return new StorageError(false, ErrorCode.Locked);
        }

        catch (RequestFailedException rfe) 
            when (rfe.Status == (int) HttpStatusCode.PreconditionFailed)
        {
            return new StorageError(false, ErrorCode.ETagMismatch);
        }
    }

    internal static string GetBlobBlobName(FileIdent ident)
    {
        return string.Join("/", ident.Path.Append(ident.Name));
    }

    internal static ETag GetETag(global::Azure.ETag azureEtag)
    {
        return new ETag(azureEtag.ToString());
    }

    public IStorageLockManager? TryGetLockManager()
    {
        return new AzureBlobLockManager(
            _blobServiceClientFactory,
            _timeProvider,
            _containerName);
    }
}
