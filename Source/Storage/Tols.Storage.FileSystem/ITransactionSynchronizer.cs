namespace Tols.Storage.FileSystem;

public interface ITransactionSynchronizer
{
    public IDisposable BeginTransaction(string key);
}
