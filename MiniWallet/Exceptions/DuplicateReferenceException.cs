namespace MiniWallet.Exceptions;

public class DuplicateReferenceException : Exception
{
    public DuplicateReferenceException(string message)
        : base(message)
    {
    }
}