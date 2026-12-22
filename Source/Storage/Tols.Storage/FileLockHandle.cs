namespace Tols.Storage;

public class FileLockHandle
{
    public FileLockHandle(
        FileIdent lockIdent,
        ETag eTag,
        string lockTag,
        DateTimeOffset expiresOn)
    {
        LockIdent = lockIdent;
        ETag = eTag;
        LockTag = lockTag;
        ExpiresOn = expiresOn;
    }

    public FileIdent LockIdent { get; }
    public ETag ETag { get; }
    public string LockTag { get; }
    public DateTimeOffset ExpiresOn { get; }
}
