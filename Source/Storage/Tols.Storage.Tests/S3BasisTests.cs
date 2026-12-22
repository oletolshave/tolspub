using Tols.Storage.Tests.TestInfrastructure;

namespace Tols.Storage.Tests;

[Collection(S3Collection.S3CollectionName)]
public class S3BasisTests : BasisStorageTests
{
    private readonly S3TestFixture _testFixture;
    public S3BasisTests(
        S3TestFixture testFixture)
    {
        _testFixture = testFixture;
    }

    protected override async Task<IStorageTestHelper> GetTestDataHelper()
    {
        return await _testFixture.GetNewTestArea();
    }
}
