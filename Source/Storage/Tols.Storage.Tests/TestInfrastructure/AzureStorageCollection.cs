namespace Tols.Storage.Tests.TestInfrastructure;

[CollectionDefinition(AzureBlobCollectionName)]
public class AzureStorageCollection :
    ICollectionFixture<AzureBlobTestFixture>
{
    public const string AzureBlobCollectionName = "AzureBlob collection";

    // This class has no code, and is never created. Its purpose is simply
    // to be the place to apply [CollectionDefinition] and all the
    // ICollectionFixture<> interfaces.
}
