using System.Net.Http.Json;
using DTO.Participation;

namespace WebApp.Services;

public class HttpParticipationService(HttpClient client) : IParticipationService
{
    public async Task<ParticipationResponse> JoinAsync(long eventId)
    {
        using var response = await client.PostAsync(
            ApiEndpoints.JoinEvent(eventId),
            content: null
        );

        await ApiException.ThrowIfFailedAsync(response);

        return await response.Content.ReadFromJsonAsync<ParticipationResponse>()
               ?? throw new ApiException("Serveren returnerede ikke en tilmeldingsbekræftelse.");
    }

    public async Task<ParticipationResponse> CancelAsync(long eventId)
    {
        using var response = await client.PostAsync(
            ApiEndpoints.CancelParticipation(eventId),
            content: null
        );

        await ApiException.ThrowIfFailedAsync(response);

        return await response.Content.ReadFromJsonAsync<ParticipationResponse>()
               ?? throw new ApiException("Serveren returnerede ikke en afmeldingsbekræftelse.");
    }
}