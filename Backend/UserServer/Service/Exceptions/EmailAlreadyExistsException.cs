namespace Exceptions;

public class EmailAlreadyExistsException(string email, Exception? innerException = null)
    : Exception($"Email '{email}' is already registered", innerException);
