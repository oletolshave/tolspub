using Tols.Storage;
using OneOf;

namespace Tols.StorageDb;

internal class StorageDbReader<T> : IStorageDbReader<T>
{
    private readonly IStorageReader _reader;
    private readonly StorageDbDeserializer<T> _deserializer;
    private readonly FileIdent _fileIdent;

    public StorageDbReader(
        IStorageReader reader,
        StorageDbDeserializer<T> deserializer,
        FileIdent fileIdent)
    {
        _reader = reader;
        _deserializer = deserializer;
        _fileIdent = fileIdent;
    }

    public async Task<OneOf<T, ReadError>> Read(CancellationToken cancellationToken = default)
    {
        var result = await _reader.ReadAsync(_fileIdent, cancellationToken);
        if (result.TryPickT1(out var error, out var readContent))
        {
            return TranslateStorageError(error);
        }

        OneOf<T, DeserializationError> deserializationResult;
        using (var memStream = new MemoryStream(readContent.Content.ToArray()))
        {
            deserializationResult = await _deserializer(memStream, cancellationToken);
        }
        
        if (deserializationResult.TryPickT1(out var deserializationError, out var okResult))
        {
            return new ReadError(storageError: null, deserializationError: deserializationError);
        }

        return okResult;
    }

    public async Task<T> ReadOrThrow(CancellationToken cancellationToken = default)
    {
        var result = await Read(cancellationToken);
        if (result.TryPickT0(out var value, out var error))
            return value;

        var ex = StorageDbException.Create(error: error);
        throw ex;
    }

    private static ReadError TranslateStorageError(StorageError error)
    {
        return new ReadError(storageError: error, deserializationError: null);
    }
}