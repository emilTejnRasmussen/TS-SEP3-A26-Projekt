using System.Net;

namespace WebApp.Services;

public static class EventErrorMessages
{
    public static string For(Exception e) => e switch
    {
        ApiException { StatusCode: HttpStatusCode.ServiceUnavailable }
            => "Events er ikke tilgængelige lige nu. Prøv igen om lidt.",
        ApiException { StatusCode: HttpStatusCode.GatewayTimeout }
            => "Serveren svarede ikke i tide. Prøv igen om lidt.",
        ApiException => "Events kunne ikke hentes. Prøv igen om lidt.",
        HttpRequestException => "Der kunne ikke oprettes forbindelse til serveren. Prøv igen om lidt.",
        TaskCanceledException => "Serveren svarede ikke i tide. Prøv igen om lidt.",
        _ => "Der opstod en uventet fejl. Prøv igen om lidt."
    };

    public static bool IsExpected(Exception e) =>
        e is ApiException or HttpRequestException or TaskCanceledException;
}
