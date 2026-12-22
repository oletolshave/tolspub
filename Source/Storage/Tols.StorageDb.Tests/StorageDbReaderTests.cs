using Tols.Storage;
using Tols.Storage.FileSystem;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO.Abstractions.TestingHelpers;

namespace Tols.StorageDb.Tests;

public record TestData(int Data);

public record AdvTestData(TestDataPerThread[] DataPerThread);
public record TestDataPerThread(int ThreadId, int Data);

public class StorageDbReaderTests
{
    [Fact]
    public async Task ItThrowsExceptionIfFileDoesNotExist()
    {
        var sut = NewStorageDbFactory();

        var reader = sut.NewReader<TestData>(new FileIdent([], new PathElem("test")));

        Func<Task> readFile = () => reader.ReadOrThrow(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<StorageDbException>(readFile);
    }

    [Fact]
    public async Task ItReturnsErrorIfFileDoesNotExist()
    {
        var sut = NewStorageDbFactory();

        var reader = sut.NewReader<TestData>(new FileIdent([], new PathElem("test")));

        var result = await reader.Read(TestContext.Current.CancellationToken);

        Assert.True(result.IsT1);
    }

    private static StorageDbReaderFactory NewStorageDbFactory()
    {
        var loggerFactory = NullLoggerFactory.Instance;

        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/files");

        var storageReader = new FileSystemStorage(
            mockFileSystem,
            loggerFactory.CreateLogger<FileSystemStorage>(),
            TimeProvider.System,
            new TransactionSynchronizer(),
            "/files");

        return new StorageDbReaderFactory(storageReader);
    }
}
