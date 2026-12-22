namespace Tols.Storage.Tests.TestInfrastructure;

[CollectionDefinition(FileSystemCollectionName)]
public class FileSystemCollection :
    ICollectionFixture<StorageFileSystemGenericTestFixture>
{
    public const string FileSystemCollectionName = "FileSystem collection";

    // This class has no code, and is never created. Its purpose is simply
    // to be the place to apply [CollectionDefinition] and all the
    // ICollectionFixture<> interfaces.
}
