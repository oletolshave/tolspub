using Tols.Storage;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Tols.StorageDb;

public interface IStorageDbWriteContext
{
    CancellationToken CancellationToken { get; }
    void RegisterSuccess();
    void RegisterRetryableError();

}


public class StorageDbWriteContext : IStorageDbWriteContext
{
    public StorageDbWriteContext(
        CancellationToken cancellationToken)
    {
        CancellationToken = cancellationToken;
    }

    public CancellationToken CancellationToken { get; }
    public bool ShouldRetry { get; private set; }

    public void RegisterSuccess()
    {
        ShouldRetry = false;
    }

    public void RegisterRetryableError()
    {
        ShouldRetry = true;
    }
}

public interface IStorageDbWritePolicy
{
    Task<T> Execute<T>(Func<IStorageDbWriteContext, CancellationToken, Task<T>> execute,
        CancellationToken cancellationToken);
}

public class DefaultStorageDbWritePolicy : IStorageDbWritePolicy
{
    private readonly Random _random;
    private readonly TimeSpan _maxRetryTime;
    private readonly ILogger _logger;

    public DefaultStorageDbWritePolicy(Random random,
        TimeSpan maxRetryTime,
        ILogger logger)
    {
        _random = random;
        _maxRetryTime = maxRetryTime;
        _logger = logger;
    }

    public async Task<T> Execute<T>(
        Func<IStorageDbWriteContext, CancellationToken, Task<T>> execute, 
        CancellationToken cancellationToken)
    {
        Stopwatch sw = Stopwatch.StartNew();
        int iterations = 1;

        while (true)
        {
            var context = new StorageDbWriteContext(cancellationToken);

            var result = await execute(context, cancellationToken);
            if (!context.ShouldRetry)
            {
                return result;
            }

            // Do one more round after a short while.
            var waitTime = (int)(iterations * 5 * (_random.NextDouble() + 0.5));

            _logger.LogWarning("Unable to perform operation. Should wait {WaitTime} ms.", waitTime);

            var elapsed = sw.Elapsed;
            if (elapsed > _maxRetryTime)
            {
                _logger.LogError("Unable to perform more retries after {Iterations} iterations taking waiting {WaitTime} (maximum {MaxWaitTime}.", 
                    iterations,
                    elapsed, _maxRetryTime);


                throw new InvalidOperationException("No more retries.");
            }

            await Task.Delay(waitTime, cancellationToken);

            iterations++;
        }      
    }
}

internal class StorageDbWriter<T> : IStorageDbWriter<T>
{
    private readonly IStorageReader _reader;
    private readonly IStorageWriter _writer;
    private readonly IStorageDbWritePolicy _writePolicy;
    private readonly FileIdent _fileIdent;
    private readonly StorageDbSerializer<T> _serializer;
    private readonly StorageDbDeserializer<T> _deserializer;
    private readonly ILogger _logger;

    public StorageDbWriter(
        IStorageReader reader,
        IStorageWriter writer,        
        FileIdent fileIdent,
        StorageDbSerializer<T> serializer,
        StorageDbDeserializer<T> deserializer,
        ILogger logger)
    {
        _reader = reader;
        _writer = writer;
        _writePolicy = new DefaultStorageDbWritePolicy(
            new Random(),
            TimeSpan.FromSeconds(10),
            logger);
        _fileIdent = fileIdent;
        _serializer = serializer;
        _deserializer = deserializer;
        _logger = logger;
    }

    public async Task<WriteError?> Update(Func<T?, T> modify, 
        CancellationToken cancellationToken = default)
    {
        var result = await _writePolicy.Execute(
            async (ctx, ct) =>
            {
                var lockManager = _writer.TryGetLockManager();
                FileLockHandle? lockHandle = null;
                if (lockManager is not null)
                {
                    //lockHandle = await lockManager.TryAcquireLockAsync(
                    //    _fileIdent, lockManager.GetCapabilities().MinimumLockTime ?? TimeSpan.FromSeconds(30), cancellationToken);
                }

                try
                {
                    var result = await UpdateWithoutRetry(ctx, modify, ct);

                    return result;
                }

                finally
                {
                    if (lockHandle is not null && lockManager is not null)
                    {
                        var releaseResult = await lockManager.TryReleaseLockAsync(lockHandle, cancellationToken);
                        if (releaseResult is not null)
                        {
                            _logger.LogError("Error during release of lock: {Error}.", releaseResult.ErrorCode);
                        }
                    }
                }
            },
            cancellationToken);

        return result;
    }

    public async Task UpdateOrThrow(Func<T?, T> modify, 
        CancellationToken cancellationToken = default)
    {
        var result = await Update(modify, cancellationToken);
        if (result is null)
            return;

        throw new InvalidOperationException("Unable to perform operation: " + result.ToString());
    }

    private async Task<WriteError?> UpdateWithoutRetry(
        IStorageDbWriteContext writeContext,
        Func<T?, T> modify,
        CancellationToken cancellationToken = default)
    {       
        var result = await _reader.ReadAsync(_fileIdent, cancellationToken);
        if (result.TryPickT1(out var storageError, out var content))
        {
            if (storageError.ErrorCode == ErrorCode.NotFound)
            {
                // File does not exist.

                var newData = modify(default);

                ReadOnlyMemory<byte> bytes;
                using (var memStream = new MemoryStream())
                {
                    await _serializer(memStream, newData, cancellationToken);
                    bytes = memStream.ToArray();
                }

                _logger.LogDebug("Creating new file {File}.", _fileIdent.Name);

                var newFileResult = await _writer.CreateNewFileAsync(_fileIdent, bytes, cancellationToken);
                if (newFileResult.TryPickT1(out var newFileStorageError, out _))
                {
                    _logger.LogInformation("Failed to create new file {File}.", _fileIdent.Name);

                    writeContext.RegisterRetryableError();
                    return new WriteError(newFileStorageError, null);
                }
                writeContext.RegisterSuccess();

                return null;
            }
            else
            {
                if (storageError.IsTransient)
                {
                    _logger.LogInformation("Transient error during read of file: {Erorr}.", storageError.ErrorCode);
                    writeContext.RegisterRetryableError();
                }

                // TODO: Handle error by retrying.
                return new WriteError(storageError, null);
            }
        }

        T? initialData;
        using (var memStream = new MemoryStream(content.Content.ToArray()))
        {
            var initialValue = await _deserializer(memStream, cancellationToken);
            if (initialValue.TryPickT1(out var deserializationError, out var initialContent))
            {
                _logger.LogError("Error during deserialization of file.");
                return new WriteError(null, deserializationError);
            }

            initialData = initialContent;
        }

        var updatedData = modify(initialData);

        ReadOnlyMemory<byte> updatedBytes;
        using (var memStream = new MemoryStream())
        {
            await _serializer(memStream, updatedData, cancellationToken);
            updatedBytes = memStream.ToArray();
        }

        var updateResult = await _writer.UpdateFileAsync(
            _fileIdent, updatedBytes, content.ETag, null, cancellationToken);
        if (updateResult.TryPickT1(out var updateError, out var updatedETag))
        {

            if (updateError.IsTransient)
            {
                _logger.LogInformation("Transient error during update of file: {Error}.", updateError.ErrorCode);
                writeContext.RegisterRetryableError();
            }
            else
            {
                _logger.LogWarning("Error during update of file: {Error}.", updateError.ErrorCode);
            }

            return new WriteError(updateError, null);
        }

        writeContext.RegisterSuccess();
        // Update was successful.
        return null;
    }
}
