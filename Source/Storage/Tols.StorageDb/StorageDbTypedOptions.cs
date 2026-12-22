using OneOf;

namespace Tols.StorageDb;

public delegate Task StorageDbSerializer<T>(Stream stream, T content, CancellationToken cancellationToken);
public delegate Task<OneOf<T, DeserializationError>> StorageDbDeserializer<T>(Stream stream, CancellationToken cancellationToken);


public class StorageDbTypedOptions<T>
{
    public StorageDbDeserializer<T>? Deserializer { get; set; }
    public StorageDbSerializer<T>? Serializer { get; set; }
}
