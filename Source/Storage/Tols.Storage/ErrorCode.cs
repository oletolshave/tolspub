namespace Tols.Storage;

public enum ErrorCode { 
    Unknown = 0, 
    NotFound = 1, 
    TransactionInProgress = 2,
    InvalidMetaData = 3, 
    Locked = 4,
    ETagMismatch = 5,
    LockTagMismatch = 6,
    NotLocked = 7,
    AlreadyExists = 8
}
