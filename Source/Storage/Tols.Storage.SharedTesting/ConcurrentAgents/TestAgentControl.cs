using System.Diagnostics;

namespace Tols.Storage.SharedTesting.ConcurrentAgents;

public class TestAgentControl : ITestAgent
{
    private Func<CancellationToken, Task>? _execute;
    private readonly Random _random;
    private readonly ActivitySource _activitySource;

    public TestAgentControl(
        ActivitySource activitySource,
        int randomSeed,
        int identity)
    {
        Identity = identity;

        _random = new Random(randomSeed + identity);
        _activitySource = activitySource;
    }

    public int Identity { get; }

    public Exception? ThrownException { get; private set; }
    public Random Random => _random;

    public async Task Execute(CancellationToken cancellationToken)
    {
        if (_execute is null)
            return;

        using var activity = _activitySource.StartActivity($"Worker thread {Identity}");
        activity?.SetTag("ThreadIdentity", Identity.ToString());
        activity?.SetBaggage("identity.id", Identity.ToString());

        try
        {
            await _execute(cancellationToken);
        }

        catch (Exception ex)
        {
            ThrownException = ex;

            activity?.AddException(ex);
        }
    }

    public void RegisterInnerExecute(Func<CancellationToken, Task> func)
    {
        if (_execute is not null)
            throw new InvalidOperationException("Inner execute function already registered.");

        _execute = func;
    }
}
