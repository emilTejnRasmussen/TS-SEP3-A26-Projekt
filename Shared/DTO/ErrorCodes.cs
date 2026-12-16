namespace DTO;

public static class ErrorCodes
{
    public const string EmailTaken = "auth.email_taken";
    public const string InvalidCredentials = "auth.invalid_credentials";
    public const string InvalidIdentity = "auth.invalid_identity";
    public const string InvalidCurrentPassword = "auth.invalid_current_password";
    public const string Forbidden = "auth.forbidden";
    public const string UserNotFound = "auth.user_not_found";


    public const string EventInvalid = "event.invalid";
    public const string EventNotFound = "event.not_found";
    public const string EventConflict = "event.conflict";


    public const string ValidationFailed = "validation.failed";
    public const string Required = "validation.required";
    public const string InvalidEmail = "validation.invalid_email";
    public const string MinLength = "validation.min_length";
    public const string MinValue = "validation.min_value";
    public const string FutureDate = "validation.future_date";
    public const string Invalid = "validation.invalid";


    public const string ServerUnavailable = "server.unavailable";
    public const string ServerTimeout = "server.timeout";
    public const string ServerError = "server.error";
    public const string UnexpectedError = "server.unexpected";


    public static string With(string code, object argument) => $"{code}|{argument}";

    public static IEnumerable<string> All() => typeof(ErrorCodes)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f is { IsLiteral: true, IsInitOnly: false } && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!);
}

public record ApiError
(
    int Status,
    string Code,
    string Message,
    Dictionary<string, string[]>? Errors = null);