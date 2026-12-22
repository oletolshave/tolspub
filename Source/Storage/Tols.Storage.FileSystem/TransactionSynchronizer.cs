namespace Tols.Storage.FileSystem;


//var mutexName = "Global\\" + Convert.ToHexString(
//    SHA256.HashData(Encoding.UTF8.GetBytes(_tempMetaFileFullPath)));

//using var mutex = new Mutex(false, mutexName);
//mutex.WaitOne();


/// <summary>
/// This is an experiment. The file system ought to be enough synchronization.
/// </summary>
public class TransactionSynchronizer : ITransactionSynchronizer
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Transaction> _dict = new();

    public IDisposable BeginTransaction(string key)
    {
        Transaction transaction;
        lock (_lock)
        {
            if (! _dict.TryGetValue(key, out var trans))
            {
                trans = new Transaction();
                _dict[key] = trans;
            }

            transaction = trans;
        }

        transaction.Enter();

        return transaction;
    }

    internal class Transaction : IDisposable
    {
        private readonly Lock _lock = new();

        public void Enter()
        {
            _lock.Enter();
        }

        public void Dispose()
        {
            _lock.Exit();
        }
    }
}
