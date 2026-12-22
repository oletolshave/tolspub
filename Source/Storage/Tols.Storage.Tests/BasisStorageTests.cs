using Tols.Storage.SharedTesting.ConcurrentAgents;
using Tols.Storage.SharedTesting.TestInfrastructure;
using Tols.Storage.Tests.ConcurrentAgents;
using System.Text;

namespace Tols.Storage.Tests;

public abstract class BasisStorageTests
{
    [Fact]
    public async Task ItCanWriteASmallFile()
    {
        string name = Guid.NewGuid().ToString();
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer = Encoding.UTF8.GetBytes(text);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);

        var eTag = await writer.CreateNewFileAsync(MakeSimpleIdent(name), buffer, cancellationToken);

        Assert.NotEmpty(eTag.AsT0.TagValue);
    }

    [Fact]
    public async Task ItCanUpdateAFile()
    {
        string name = Guid.NewGuid().ToString();
        string text1 = Guid.NewGuid().ToString();
        string text2 = Guid.NewGuid().ToString();
        
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer1 = Encoding.UTF8.GetBytes(text1);
        byte[] buffer2 = Encoding.UTF8.GetBytes(text2);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);

        var fileIdent = MakeSimpleIdent(name);

        var eTag1 = (await writer.CreateNewFileAsync(fileIdent, buffer1, 
            cancellationToken: cancellationToken)).AsT0;

        var eTag2 = await writer.UpdateFileAsync(
            fileIdent, buffer2, eTag1, 
            cancellationToken: cancellationToken);

        FileLockHandle? fileLockHandle = null;
        var lockManager = writer.TryGetLockManager();
        if (lockManager is not null)
        {
            fileLockHandle = await lockManager.TryAcquireLockAsync(
                fileIdent, GetSmallTimeSpan(lockManager), cancellationToken);
        }

        Assert.True(eTag2.IsT0);
        Assert.NotEmpty(eTag1.TagValue);
        Assert.NotEqual(eTag1.TagValue, eTag2.AsT0.TagValue);

        if (fileLockHandle is not null)
        {
            Assert.NotNull(fileLockHandle);
            Assert.Equal(eTag2.AsT0.TagValue, fileLockHandle.ETag.TagValue);
        }
    }

    [Fact]
    public async Task ItRejectsUpdatesIfEtagDoesNotMatch()
    {
        string name = Guid.NewGuid().ToString();
        string text1 = Guid.NewGuid().ToString();
        string text2 = Guid.NewGuid().ToString();
        string text3 = Guid.NewGuid().ToString();

        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer1 = Encoding.UTF8.GetBytes(text1);
        byte[] buffer2 = Encoding.UTF8.GetBytes(text2);
        byte[] buffer3 = Encoding.UTF8.GetBytes(text3);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);

        var fileIdent = MakeSimpleIdent(name);

        var eTag1 = (await writer.CreateNewFileAsync(fileIdent, buffer1,
            cancellationToken: cancellationToken)).AsT0;

        var eTag2 = await writer.UpdateFileAsync(fileIdent, buffer2, eTag1,
            cancellationToken: cancellationToken);

        var result = await writer.UpdateFileAsync(fileIdent, buffer3, eTag1,
            cancellationToken: cancellationToken);


        Assert.True(eTag2.IsT0);
        Assert.NotEmpty(eTag1.TagValue);
        Assert.NotEqual(eTag1.TagValue, eTag2.AsT0.TagValue);

        Assert.True(result.IsT1);
        var error = result.AsT1;

        Assert.False(error.IsTransient);
        Assert.Equal(ErrorCode.ETagMismatch, error.ErrorCode);
    }

    [Fact]
    public async Task ItRejectsUpdatesIfFileIsLocked()
    {
        string name = Guid.NewGuid().ToString();
        string text1 = Guid.NewGuid().ToString();
        string text2 = Guid.NewGuid().ToString();

        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer1 = Encoding.UTF8.GetBytes(text1);
        byte[] buffer2 = Encoding.UTF8.GetBytes(text2);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);

        var fileIdent = MakeSimpleIdent(name);

        var eTag1 = (await writer.CreateNewFileAsync(fileIdent, buffer1,
            cancellationToken: cancellationToken)).AsT0;

        var lockManager = writer.TryGetLockManager();
        if (lockManager is null)
            throw new NotImplementedException();
        var ttl = GetSmallTimeSpan(lockManager);

        var lockHandle = await lockManager.TryAcquireLockAsync(
            fileIdent, ttl, cancellationToken);

        var result = await writer.UpdateFileAsync(
            fileIdent, buffer2, eTag1,
            cancellationToken: cancellationToken);

        Assert.NotEmpty(eTag1.TagValue);
        
        Assert.NotNull(lockHandle);
        
        Assert.True(result.IsT1);
        Assert.False(result.AsT1.IsTransient);
        Assert.Equal(ErrorCode.Locked, result.AsT1.ErrorCode);
    }

    [Fact]
    public async Task ItCanCreateANewFileUsingStream()
    {
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);
        var reader = await testHelper.GetReader(cancellationToken);

        var fileIdent = new FileIdent(
                [], new PathElem("file.txt"));

        await using (var stream = await writer.CreateStream(
            fileIdent, 
            cancellationToken))
        {
            byte[] buffer = Encoding.UTF8.GetBytes(text);

            await stream.WriteAsync(buffer, cancellationToken);

            await stream.Commit(cancellationToken);
        }

        var result = await reader.ReadAsync(fileIdent, cancellationToken);

        var readText = Encoding.UTF8.GetString(result.AsT0.Content.Span);

        Assert.Equal(text, readText);
    }

    [Fact]
    public async Task ItReturnsCorrectErrorCodeWhenFileDoesNotExist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var testHelper = await GetTestDataHelper();

        var reader = await testHelper.GetReader(cancellationToken);

        var result = await reader.ReadAsync(
            MakeSimpleIdent(Guid.NewGuid().ToString()), 
            cancellationToken);

        Assert.True(result.IsT1);
        Assert.Equal(result.AsT1.ErrorCode, ErrorCode.NotFound);
    }

    [Fact]
    public async Task ItCanWriteAndThenReadASmallFile()
    {
        string name = Guid.NewGuid().ToString();
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer = Encoding.UTF8.GetBytes(text);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);
        var reader = await testHelper.GetReader(cancellationToken);

        var eTag = await writer.CreateNewFileAsync(MakeSimpleIdent(name), buffer, cancellationToken);

        var result = await reader.ReadAsync(MakeSimpleIdent(name), cancellationToken);
        var okResult = result.AsT0;

        Assert.Equal(buffer, okResult.Content.ToArray());
        Assert.Equal(eTag.AsT0.TagValue, okResult.ETag.TagValue);
    }

    [Fact]
    public async Task ItCanLockAndThenUnlock()
    {
        string name = Guid.NewGuid().ToString();
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer = Encoding.UTF8.GetBytes(text);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);
        var reader = await testHelper.GetReader(cancellationToken);

        var lockManager = writer.TryGetLockManager();
        if (lockManager is null)
            throw new NotImplementedException();
        var ttl = GetSmallTimeSpan(lockManager);

        //var ttl = GetSmallTimeSpan(writer);

        var fileIdent = MakeSimpleIdent(name);
        var eTag = await writer.CreateNewFileAsync(fileIdent, buffer, cancellationToken);

        StorageError? releaseLockError1 = null, releaseLockError2 = null;

        var lockHandle = await lockManager.TryAcquireLockAsync(
            fileIdent, ttl, cancellationToken);
        if (lockHandle is not null)
        {
            releaseLockError1 = await lockManager.TryReleaseLockAsync(
                lockHandle, cancellationToken);
        }

        var lockHandle2 = await lockManager.TryAcquireLockAsync(fileIdent, ttl, cancellationToken);
        if (lockHandle2 is not null)
        {
            releaseLockError2 = await lockManager.TryReleaseLockAsync(
                lockHandle2, cancellationToken);
        }

        Assert.NotNull(lockHandle);
        Assert.NotNull(lockHandle2);
        Assert.Null(releaseLockError1);
        Assert.Null(releaseLockError2);
        Assert.Equal(eTag, lockHandle.ETag);
        Assert.Equal(eTag, lockHandle2.ETag);
    }

    // Test: Returns "NotLock" if attempting to unlock a file that is no longer locked.

    [Fact]
    public async Task ItCanOnlyUnlockIfCorrectLockHandleIsProvided()
    {
        string name = Guid.NewGuid().ToString();
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer = Encoding.UTF8.GetBytes(text);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);
        var reader = await testHelper.GetReader(cancellationToken);

        var lockManager = writer.TryGetLockManager();
        if (lockManager is null)
            throw new NotImplementedException();
        var ttl = GetSmallTimeSpan(lockManager);

        //var ttl = GetSmallTimeSpan(writer);

        var fileIdent = MakeSimpleIdent(name);
        var eTag = await writer.CreateNewFileAsync(fileIdent, buffer, cancellationToken);

        var lockHandle = await lockManager.TryAcquireLockAsync(fileIdent, ttl, cancellationToken);

        string wrongLockTag = MutateString(lockHandle?.LockTag ?? string.Empty);

        var releaseLockError = await lockManager.TryReleaseLockAsync(new FileLockHandle(
            fileIdent,
            eTag.AsT0,
            wrongLockTag,
            lockHandle?.ExpiresOn ?? DateTimeOffset.MinValue),
            cancellationToken);

        Assert.NotNull(lockHandle);

        Assert.NotNull(releaseLockError);
        Assert.False(releaseLockError.IsTransient);
        Assert.Equal(ErrorCode.LockTagMismatch, releaseLockError.ErrorCode);
    }

    [Fact]
    public async Task ItUsesTheSameETagValuesForLocks()
    {
        string name = Guid.NewGuid().ToString();
        string text = Guid.NewGuid().ToString();
        var cancellationToken = TestContext.Current.CancellationToken;
        byte[] buffer = Encoding.UTF8.GetBytes(text);

        await using var testHelper = await GetTestDataHelper();

        var writer = await testHelper.GetWriter(cancellationToken);
        var reader = await testHelper.GetReader(cancellationToken);
        var lockManager = writer.TryGetLockManager();
        if (lockManager is null)
            throw new NotImplementedException();

        var eTag = await writer.CreateNewFileAsync(MakeSimpleIdent(name), buffer, cancellationToken);

        var lockHandle = await lockManager.TryAcquireLockAsync(MakeSimpleIdent(name), TimeSpan.FromSeconds(30), cancellationToken);

        Assert.NotNull(lockHandle);
        Assert.Equal(eTag.AsT0.TagValue, lockHandle.ETag.TagValue);
    }

    [Fact]
    public async Task ItReturnsCorrectErrorCodeIfNewFileAlreadyExist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var testHelper = await GetTestDataHelper();

        var reader = await testHelper.GetReader(cancellationToken);
        var writer = await testHelper.GetWriter(cancellationToken);

        var fileIdent = MakeSimpleIdent(Guid.NewGuid().ToString());

        ReadOnlyMemory<byte> content = new byte[] { 1, 2, 3 };

        var etag = await writer.CreateNewFileAsync(fileIdent, content, cancellationToken);

        var result = await writer.CreateNewFileAsync(fileIdent, content, cancellationToken);

        Assert.True(result.IsT1);

        var error = result.AsT1;
        Assert.Equal(ErrorCode.AlreadyExists, error.ErrorCode);
        Assert.False(error.IsTransient);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    public async Task ItCanCreateANewFileWithMultipleThreads(
        int threads)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        int randomSeed = 0xcafeb0b;

        await using var testHelper = await GetTestDataHelper();

        var fileIdent = MakeSimpleIdent("file.txt");

        var agents = Enumerable.Range(0, threads)
           .Select(i => new NewFileCreator(
               new TestAgentControl(
                   testHelper.GetTelemetryProvider().ActivitySource,
                   randomSeed,
                   i),
               testHelper,
               fileIdent))
           .ToArray();

        await using var runner = new MultiThreadTest(agents.Select(a => a.Control));

        await runner.Execute(cancellationToken);

        var winnerCount = agents.Count(a => a.Winner.HasValue && a.Winner.Value);
        var loserCounter = agents.Count(a => a.Winner.HasValue && !a.Winner.Value);

        var reader = await testHelper.GetReader(cancellationToken);
        var result = (await reader.ReadAsync(fileIdent, cancellationToken));

        string? storageError = null;
        if (result.IsT1)
        {
            storageError = result.AsT1.ErrorCode?.ToString();
        }

        Assert.Equal(1, winnerCount);
        Assert.Equal(threads - 1, loserCounter);
        Assert.True(result.IsT0, "ReadResult was a storage error: " + storageError);

        var readContent = result.AsT0.Content;
        Assert.Equal(1, readContent.Length);

        Assert.True(agents[readContent.Span[0]].Winner ?? false, "Agent was not a winner");
    }

    // Test that update fails, if file is locked.
    // API change to update: Optional lock id and also

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(7, 2)]
    //[InlineData(3, 20)]
    //[InlineData(2, 500)]
    //[InlineData(4, 1000)]
    //[InlineData(7, 700)]
    //[InlineData(1, 500)]
    public async Task ItEnforcesAtomicity(
        int threads,
        int increasePerThread)
    {
        var iterationWait = new TestTimeRange(0.75, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(2));
        var waitWithLockHeld = new TestTimeRange(0.80, TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
        int randomSeed = 0xcafeb0b;

        var cancellationToken = TestContext.Current.CancellationToken;

        await using var testHelper = await GetTestDataHelper();

        var fileIdent = MakeSimpleIdent("file.txt");

        var agents = Enumerable.Range(0, threads)
            .Select(i => new Increaser(
                new TestAgentControl(
                    testHelper.GetTelemetryProvider().ActivitySource,
                    randomSeed,
                    i),
                testHelper,
                fileIdent, 
                increasePerThread,
                iterationWait,
                waitWithLockHeld))
            .ToArray();

        await using var runner = new MultiThreadTest(agents.Select(a => a.Control));

        await agents.First().Initialize(cancellationToken);


        await runner.Execute(cancellationToken);

        var reader = await testHelper.GetReader(cancellationToken);
        var result = (await reader.ReadAsync(fileIdent, cancellationToken)).AsT0;

        var finalCounter = Increaser.ReadCounter(result.Content);

        Assert.Equal(threads * increasePerThread, finalCounter);
    }

    protected abstract Task<IStorageTestHelper> GetTestDataHelper();

    internal static FileIdent MakeSimpleIdent(string name)
    {
        return new FileIdent([], new PathElem(name));
    }

    private static TimeSpan GetSmallTimeSpan(
        IStorageLockManager lockManager)
    {
        var timeSpan = TimeSpan.FromSeconds(10);
        var caps = lockManager.GetCapabilities();
        if (caps.MinimumLockTime is null)
            return timeSpan;

        if (caps.MinimumLockTime.Value > timeSpan)
            return caps.MinimumLockTime.Value;

        return timeSpan;
    }

    private static string MutateString(string input)
    {
        if (string.IsNullOrEmpty(input))
            return "(INPUT-STRING-IS-EMPTY)";

        char firstChar = 'X';
        if (input[0] == firstChar)
            firstChar = 'Y';

        return $"{firstChar}{input.Substring(1)}";
    }
}
