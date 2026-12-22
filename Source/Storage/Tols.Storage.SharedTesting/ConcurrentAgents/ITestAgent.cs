namespace Tols.Storage.SharedTesting.ConcurrentAgents;

public interface ITestAgent
{
    Task Execute(CancellationToken cancellationToken);
    Exception? ThrownException { get; }
}
