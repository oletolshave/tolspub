namespace Tols.Storage.FileSystem;

internal class UpdateMetaDataError
{
    public UpdateMetaDataError(
        string reason,
        MetaFileData? metaData,
        StorageError error)
    {
        Reason = reason;
        MetaData = metaData;
        Error = error;
    }

    public string Reason { get; }
    public MetaFileData? MetaData { get; }
    public StorageError Error { get; }
}
