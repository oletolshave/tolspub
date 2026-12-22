//using Amazon.Runtime.Internal;
using Amazon.S3;
using Amazon.S3.Model;
using OneOf;
using System.Net;

namespace Tols.Storage.S3;

public class S3Storage : IStorageReaderAndWriter
{
    private readonly Func<CancellationToken, Task<AmazonS3Client>> _s3ClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly string _bucketName;
    private readonly string _keyPrefix;

    public S3Storage(
        Func<CancellationToken, Task<AmazonS3Client>> s3ClientFactory,
        TimeProvider timeProvider,
        string bucketName,
        string keyPrefix)
    {
        _s3ClientFactory = s3ClientFactory;
        _timeProvider = timeProvider;
        _bucketName = bucketName;
        _keyPrefix = keyPrefix;
    }


    public async Task<OneOf<ETag, StorageError>> CreateNewFileAsync(
        FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        CancellationToken cancellationToken = default)
    {
        var client = await _s3ClientFactory(cancellationToken);

        using var memStream = new MemoryStream(content.ToArray());

        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = GetKeyName(ident),
            InputStream = memStream
        };

        var response = await client.PutObjectAsync(request, cancellationToken);

        return new ETag(response.ETag);
    }

    public Task<TransactionalWriteStream> CreateStream(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task DeleteFile(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task<Stream> OpenStreamAsync(FileIdent ident, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public async Task<OneOf<ReadContent, StorageError>> ReadAsync(
        FileIdent ident, 
        CancellationToken cancellationToken = default)
    {
        var client = await _s3ClientFactory(cancellationToken);

        var request = new GetObjectRequest
        {
            BucketName = _bucketName,
            Key = GetKeyName(ident)
        };

        var response = await client.GetObjectAsync(request, cancellationToken);

        using var memStream = new MemoryStream();

        await response.ResponseStream.CopyToAsync(memStream, cancellationToken);

        var bytes = memStream.ToArray();

        return new ReadContent
        {
            Content = bytes,
            ETag = new ETag(response.ETag)
        };
    }

    public IStorageLockManager? TryGetLockManager()
    {
        // Can be implemented by something like DynamoDB.

        return null;
    }

    public async Task<OneOf<ETag, StorageError>> UpdateFileAsync(
        FileIdent ident, 
        ReadOnlyMemory<byte> content, 
        ETag ifMatchEtag, 
        FileLockHandle? lockHandle = null, 
        CancellationToken cancellationToken = default)
    {
        var client = await _s3ClientFactory(cancellationToken);

        using var memStream = new MemoryStream(content.ToArray());

        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = GetKeyName(ident),
            InputStream = memStream,
            IfMatch = ifMatchEtag.TagValue
        };

        try
        {
            var response = await client.PutObjectAsync(request, cancellationToken);

            return new ETag(response.ETag);
        }

        catch (AmazonS3Exception ex)
            when (ex.StatusCode == HttpStatusCode.PreconditionFailed)
        {

            return new StorageError(false, ErrorCode.ETagMismatch);
        }
    }

    private string GetKeyName(FileIdent ident)
    {
        var appendElems = new List<PathElem>();
        appendElems.Add(new PathElem(_keyPrefix));
        appendElems.AddRange(ident.Path);
        appendElems.Add(ident.Name);

        return string.Join("/", appendElems);
    }
}
