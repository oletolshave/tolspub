namespace Tols.Storage.FileSystem;

public class NoTransactionSynchronization : ITransactionSynchronizer
{
    private readonly NoOpTrans _singleDummy = new();

    public IDisposable BeginTransaction(string key)
    {
        return _singleDummy;
    }

    class NoOpTrans : IDisposable
    {
        public void Dispose()
        {            
        }
    }
}
