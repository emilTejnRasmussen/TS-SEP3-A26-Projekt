namespace Exceptions;

// The message is sent to the client (GlobalExceptionHandler), so it does not include the email.
public class EmailAlreadyExistsException(Exception? innerException = null)
    : Exception("Email is already registered", innerException);
