namespace Tols.Storage.Tests.TestInfrastructure;

[CollectionDefinition(S3CollectionName)]
public class S3Collection :
    ICollectionFixture<S3TestFixture>
{
    public const string S3CollectionName = "S3 collection";

    // This class has no code, and is never created. Its purpose is simply
    // to be the place to apply [CollectionDefinition] and all the
    // ICollectionFixture<> interfaces.
}