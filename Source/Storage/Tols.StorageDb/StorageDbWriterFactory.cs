using Tols.Storage;
using Microsoft.Extensions.Logging;
using OneOf;
using System.Text.Json;

namespace Tols.StorageDb;

public class StorageDbWriterFactory : IStorageDbWriterFactory, IStorageDbReaderFactory
{
    private readonly IStorageReader _reader;
    private readonly IStorageWriter _writer;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IStorageDbReaderFactory _storageDbReaderFactory;

    public StorageDbWriterFactory(
        IStorageReaderAndWriter readerAndWriter,
        ILoggerFactory loggerFactory)
        : this(readerAndWriter, readerAndWriter, loggerFactory)
    {

    }

    public StorageDbWriterFactory(
        IStorageReader reader,
        IStorageWriter writer,
        ILoggerFactory loggerFactory)
    {
        _reader = reader;
        _writer = writer;
        _loggerFactory = loggerFactory;
        _storageDbReaderFactory = new StorageDbReaderFactory(reader);
    }

    public IStorageDbReader<T> NewReader<T>(FileIdent fileIdent, 
        StorageDbOptions? options = null, 
        StorageDbTypedOptions<T>? typedOptions = null)
    {
        return _storageDbReaderFactory.NewReader(
            fileIdent,
            options,
            typedOptions);
    }

    public IStorageDbWriter<T> NewWriter<T>(
        FileIdent fileIdent, 
        StorageDbOptions? options = null, 
        StorageDbTypedOptions<T>? typedOptions = null)
    {
        var serializer = typedOptions?.Serializer
            ?? StorageDbJsonSerializer<T>.Instance.Serialize;
        var deserializer = typedOptions?.Deserializer
            ?? StorageDbJsonSerializer<T>.Instance.Deserialize;

        return new StorageDbWriter<T>(
            _reader,
            _writer,
            fileIdent,
            serializer,
            deserializer,
            _loggerFactory.CreateLogger<StorageDbWriter<T>>());
    }
}

//public delegate Task StorageDbSerializer<T>(Stream stream, Task content, CancellationToken cancellationToken);
//public delegate Task<OneOf<T, DeserializationError>> StorageDbDeserializer<T>(Stream stream, CancellationToken cancellationToken);

internal class StorageDbJsonSerializer<T>
{
    public static readonly StorageDbJsonSerializer<T> Instance = new();

    public async Task Serialize(Stream stream, T content, CancellationToken cancellationToken)
    {
        await JsonSerializer.SerializeAsync(stream, content, cancellationToken: cancellationToken);
    }

    public async Task<OneOf<T, DeserializationError>> Deserialize(
        Stream stream, CancellationToken cancellationToken)
    {
        MemoryStream memStream;
        if (stream is MemoryStream originalMemStream)
            memStream = originalMemStream;
        else
        {
            memStream = new MemoryStream();
            await stream.CopyToAsync(memStream, cancellationToken);
            memStream.Position = 0;
        }

        if (memStream.Length == 0)
            return new DeserializationError { Type = DeserializationErrorType.EmptyInput };

        var result = await JsonSerializer.DeserializeAsync<T>(memStream, cancellationToken: cancellationToken);
        if (result is null)
            return new DeserializationError { Type = DeserializationErrorType.Unknown };

        return result;
    }
}