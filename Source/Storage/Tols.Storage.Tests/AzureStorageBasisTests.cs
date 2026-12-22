using Tols.Storage.Tests.TestInfrastructure;

namespace Tols.Storage.Tests;

[Collection(AzureStorageCollection.AzureBlobCollectionName)]
public class AzureStorageBasisTests : BasisStorageTests
{
    private readonly AzureBlobTestFixture _testFixture;
    public AzureStorageBasisTests(
        AzureBlobTestFixture testFixture)
    {
        _testFixture = testFixture;
    }
    
    protected override async Task<IStorageTestHelper> GetTestDataHelper()
    {
        return await _testFixture.GetNewTestArea();
    }
}