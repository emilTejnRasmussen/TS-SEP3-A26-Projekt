using System.Net;
using DTO;

namespace WebApp.Services;

public static class ErrorMessages
{
    private static readonly Dictionary<string, string> Messages = new()
    {
        [ErrorCodes.EmailTaken] = "E-mailen er allerede i brug. Log ind, eller brug en anden e-mail.",
        [ErrorCodes.InvalidCredentials] = "Forkert e-mail eller adgangskode.",
        [ErrorCodes.InvalidIdentity] = "Din session er udløbet. Log ind igen.",
        [ErrorCodes.InvalidCurrentPassword] = "Den nuværende adgangskode er forkert.",
        [ErrorCodes.Forbidden] = "Du har ikke adgang til at gøre dette.",
        [ErrorCodes.UserNotFound] = "Brugeren findes ikke.",

        [ErrorCodes.EventInvalid] = "Eventets oplysninger er ikke gyldige. Tjek dem og prøv igen.",
        [ErrorCodes.EventNotFound] = "Eventet findes ikke.",
        [ErrorCodes.EventConflict] = "Det kan ikke lade sig gøre på eventet lige nu.",

        [ErrorCodes.ValidationFailed] = "Oplysningerne er ikke gyldige. Tjek dem og prøv igen.",
        [ErrorCodes.Required] = "{field} er påkrævet",
        [ErrorCodes.InvalidEmail] = "Ugyldig email",
        [ErrorCodes.MinLength] = "{field} skal være mindst {0} tegn",
        [ErrorCodes.MinValue] = "{field} skal være mindst {0}",
        [ErrorCodes.FutureDate] = "{field} skal være i fremtiden",
        [ErrorCodes.Invalid] = "{field} er ugyldig",

        [ErrorCodes.ServerUnavailable] = "Serveren er midlertidigt utilgængelig. Prøv igen om lidt.",
        [ErrorCodes.ServerTimeout] = "Serveren svarede ikke i tide. Prøv igen om lidt.",
        [ErrorCodes.ServerError] = "Der opstod en fejl hos serveren. Prøv igen om lidt.",
        [ErrorCodes.UnexpectedError] = "Der opstod en uventet fejl. Prøv igen om lidt."
    };

    private static readonly Dictionary<string, string> FieldLabels = new()
    {
        ["Name"] = "Navn",
        ["Email"] = "Email",
        ["Password"] = "Password",
        ["Title"] = "Titel",
        ["ShortDescription"] = "Kort beskrivelse",
        ["LongDescription"] = "Lang beskrivelse",
        ["Location"] = "Placering",
        ["MaxParticipants"] = "Max deltagere",
        ["DateTime"] = "Dato og tidspunkt"
    };

    public static string For(Exception e) => e switch
    {
        ApiException { Code: ErrorCodes.ValidationFailed, Errors.Count: > 0 } api
            => string.Join(" ", api.Errors.SelectMany(field => field.Value.Select(code =>
                ForField(field.Key, code)))),
        ApiException { Code: { } code } when Messages.TryGetValue(code, out var text) &&
                                             !text.Contains("{field}")
            => text,
        ApiException api => ForStatus(api.StatusCode),
        HttpRequestException => "Serveren svarer ikke lige nu. Prøv igen om lidt.",
        TaskCanceledException => "Serveren svarede ikke i tide. Prøv igen om lidt.",
        _ => Messages[ErrorCodes.UnexpectedError]
    };

    public static string ForField(string field, string codeWithArgument)
    {
        var parts = codeWithArgument.Split('|', 2);
        var template = Messages.TryGetValue(parts[0], out var text)
            ? text
            : Messages[ErrorCodes.Invalid];
        var label = FieldLabels.GetValueOrDefault(field, "Feltet");
        return template
            .Replace("{field}", label)
            .Replace("{0}", parts.Length > 1 ? parts[1] : "");
    }

    public static bool IsExpected(Exception e) =>
        e is ApiException or HttpRequestException or TaskCanceledException;

    private static string ForStatus(HttpStatusCode? status) => status switch
    {
        HttpStatusCode.BadRequest => Messages[ErrorCodes.ValidationFailed],
        HttpStatusCode.Unauthorized => "Du skal logge ind for at gøre dette.",
        HttpStatusCode.Forbidden => Messages[ErrorCodes.Forbidden],
        HttpStatusCode.NotFound => "Det, du leder efter, findes ikke.",
        HttpStatusCode.Conflict => "Det kan ikke lade sig gøre lige nu.",
        HttpStatusCode.ServiceUnavailable => Messages[ErrorCodes.ServerUnavailable],
        HttpStatusCode.GatewayTimeout => Messages[ErrorCodes.ServerTimeout],
        _ => "Der opstod en fejl. Prøv igen om lidt."
    };
}
