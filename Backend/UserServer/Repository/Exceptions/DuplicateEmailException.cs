namespace Repository.Exceptions;

public class DuplicateEmailException : Exception
{
    public DuplicateEmailException(string email, Exception innerException)
        : base($"User with email: {email} already exists", innerException)
    {
    }

}