using Tols.Storage.SharedTesting.ConcurrentAgents;
using System.Threading.Channels;

namespace Tols.Storage.SharedTesting.TestInfrastructure;

public class MultiThreadTest : IAsyncDisposable
{
    private readonly IReadOnlyCollection<ITestAgent> _agents;
    private readonly List<Thread> _threads = [];
    private readonly Channel<int> _channel;

    private readonly HashSet<ITestAgent> _activeThreads = [];
    private readonly Lock _activeThreadLock = new();

    public MultiThreadTest(IEnumerable<ITestAgent> agents)
    {
        _agents = [.. agents];
        _channel = Channel.CreateUnbounded<int>();
    }

    public async Task Execute(CancellationToken cancellationToken)
    {
        _threads.AddRange(_agents.Select(a =>
        {
            var threadStart = MakeAgentThreadStart(a, cancellationToken);

            return new Thread(threadStart);
        }));

        lock (_activeThreadLock)
        {
            foreach (var agent in _agents)
            {
                _activeThreads.Add(agent);
            }
        }

        foreach (var thread in _threads)
        {
            thread.Start();
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            bool anyRunning = false;
            lock (_activeThreadLock)
            {
                anyRunning = _activeThreads.Count > 0;
                if (!anyRunning)
                    break;
            }
            
            _ = await _channel.Reader.ReadAsync(cancellationToken);
        }

        // Ensure all threads are actually terminated.
        foreach (var thread in _threads)
        {
            thread.Join();
        }

        foreach (var agent in _agents)
        {
            if (agent.ThrownException is not null)
                throw new InvalidOperationException("Agent threw an exception.", agent.ThrownException);
        }
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private ThreadStart MakeAgentThreadStart(
        ITestAgent control, 
        CancellationToken cancellationToken)
    {
        return () =>
        {
            try
            {
                var controlTask = control.Execute(cancellationToken);
                controlTask.GetAwaiter().GetResult();
            }

            catch
            {
                // Do not propagte exceptions.
            }


            finally
            {
                MarkThreadCompleted(control);
            }
        };
    }

    private void MarkThreadCompleted(ITestAgent control)
    {
        lock (_activeThreadLock)
        {
            _activeThreads.Remove(control);
            if (! _channel.Writer.TryWrite(1))
            {
                // This should not happen.
                Math.Abs(0);
            }
        }
    }
}
