using Tols.Storage.SharedTesting.ConcurrentAgents;
using Tols.Storage.SharedTesting.TestInfrastructure;
using Microsoft.Extensions.Logging;
using OneOf;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Tols.Storage.Tests.ConcurrentAgents;

public record Content(int counter);

public class Increaser
{
    private readonly TestAgentControl _control;
    private readonly IStorageTestHelper _testHelper;
    private readonly FileIdent _fileIdent;
    private readonly int _increaseCount;
    private readonly TestTimeRange _iterationWait;
    private readonly TestTimeRange _waitWithLockHeld;

    public Increaser(
        TestAgentControl control,
        IStorageTestHelper testHelper,
        FileIdent fileIdent,
        int increaseCount,
        TestTimeRange iterationWait,
        TestTimeRange waitWithLockHeld)
    {
        _control = control;
        _testHelper = testHelper;
        _fileIdent = fileIdent;
        _increaseCount = increaseCount;
        _iterationWait = iterationWait;
        _waitWithLockHeld = waitWithLockHeld;
        control.RegisterInnerExecute(Execute);
    }

    public TestAgentControl Control => _control;

    public async Task Initialize(CancellationToken cancellationToken)
    {
        var writer = await _testHelper.GetWriter(cancellationToken);
        var content = GetContent(0);

        await writer.CreateNewFileAsync(_fileIdent, content, cancellationToken);
    }

    private async Task Execute(CancellationToken cancellationToken)
    {
        var source = _testHelper.GetTelemetryProvider().ActivitySource;

        using var activity = source.StartActivity("Increaser");

        var logger = _testHelper.GetTelemetryProvider()
            .LoggerFactory.CreateLogger<Increaser>();

        //logger.LogInformation("Thread init: " + _control.Identity);

        var reader = await _testHelper.GetReader(cancellationToken);
        var writer = await _testHelper.GetWriter(cancellationToken);

        var lockManager = writer.TryGetLockManager();
        if (lockManager is null)
            throw new NotImplementedException();
        var ttl = GetSmallTimeSpan(lockManager);

        var seen = new HashSet<int>();

        for (var i=0; i<_increaseCount; i++)
        {
            using var iterationActivity = source.StartActivity($"Iteration {i}", 
                ActivityKind.Internal, parentContext: default);
            //threadActivity?.SetBaggage("identity.id", i.ToString());
            iterationActivity?.SetTag("iteration", i);

            using (var scope = logger.BeginScope(new Dictionary<string, object>
            {
                ["iteration"] = i
            }))
            {
                await Wait(_iterationWait, cancellationToken);

                var lockHandle = await AcquireLockWithRetry(
                    writer, 
                    lockManager,
                    _fileIdent, ttl, cancellationToken);

                //var result = (await reader.ReadAsync(
                //    _fileIdent, cancellationToken)).AsT0;
                var result = await ExecuteWithRetry(ct => reader.ReadAsync(
                    _fileIdent,
                    cancellationToken),
                    cancellationToken);

                var currentCounter = ReadCounter(result.Content);
                var newContent = GetContent(currentCounter + 1);

                if (seen.Contains(currentCounter))
                {
                    logger.LogWarning("Counter {Counter} seen again.",
                        currentCounter);
                }

                seen.Add(currentCounter);

                var _ = await ExecuteWithRetry(ct => writer.UpdateFileAsync(
                    _fileIdent,
                    newContent,
                    result.ETag,
                    lockHandle,
                    ct),
                    cancellationToken);

                await Wait(_waitWithLockHeld, cancellationToken);

                await ReleaseLockWithRetry(lockManager, lockHandle, cancellationToken);

                activity?.AddEvent(new ActivityEvent(
                    $"Increase ({i}) from {currentCounter} to {currentCounter + 1}."));
            }
        }
    }

    private async Task Wait(TestTimeRange testTimeRange, CancellationToken cancellationToken)
    {
        var time = testTimeRange.Generate(_control.Random);
        if (time.Ticks == 0)
            return;

        await Task.Delay(time, cancellationToken);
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

    private static async Task<FileLockHandle> AcquireLockWithRetry(
        IStorageWriter writer, 
        IStorageLockManager lockManager,
        FileIdent lockIdent,
        TimeSpan ttl,
        CancellationToken cancellationToken)
    {
        return await ExecuteWithRetry<FileLockHandle>(async ct =>
        {
            var result = await lockManager.TryAcquireLockAsync(
                lockIdent,
                ttl,
                ct);
            if (result is not null)
                return result;

            return new StorageError(true, null);
        },
        cancellationToken);
    }

    private static async Task ReleaseLockWithRetry(
        //IStorageWriter writer,
        IStorageLockManager lockManager,
        FileLockHandle lockHandle,
        CancellationToken cancellationToken)
    {
        await ExecuteWithRetry<bool>(async ct =>
        {
            var result = await lockManager.TryReleaseLockAsync(
                lockHandle,
                ct);
            if (result is not null)
                return result;

            return true;
        },
        cancellationToken);
    }

    private static async Task<T> ExecuteWithRetry<T>(
        Func<CancellationToken, Task<OneOf<T, StorageError>>> execute,
        CancellationToken cancellationToken)
    {
        var startTime = DateTimeOffset.Now;

        while (true)
        {
            var result = await execute(cancellationToken);
            if (result.TryPickT0(out T value, out var error))
                return value;

            if (!error.IsTransient)
                throw new InvalidOperationException(
                    "Non-transient error during execution.");

            var waited = DateTimeOffset.Now - startTime;
            if (waited > TimeSpan.FromSeconds(5))
                throw new InvalidOperationException(
                    "Wait for too long.");

            // Wait a bit before retrying to avoid busy waiting.
            await Task.Delay(10, cancellationToken);
            //await Task.Delay(1, cancellationToken);
        }
    }


    private ReadOnlyMemory<byte> GetContent(int counter)
    {
        var content = new Content(counter);
        var json = JsonSerializer.Serialize(content);
        return Encoding.UTF8.GetBytes(json);
    }

    public static int ReadCounter(ReadOnlyMemory<byte> content)
    {
        var json = Encoding.UTF8.GetString(content.Span);
        var deserialized = JsonSerializer.Deserialize<Content>(json);
        return deserialized?.counter ?? throw new InvalidOperationException("Failed to deserialize content.");
    }
}
