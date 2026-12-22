using OneOf;

namespace Tols.Storage;

public interface IStorageReader
{
    Task<OneOf<ReadContent, StorageError>> ReadAsync(
        FileIdent ident,
        CancellationToken cancellationToken = default);


    public Task<Stream> OpenStreamAsync(
       FileIdent ident,
       CancellationToken cancellationToken = default);

    // Add methods to list files, check for file existence, etc., as needed.
}
