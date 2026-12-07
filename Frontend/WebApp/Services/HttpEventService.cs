using System.Net.Http.Json;
using DTO.Event;

namespace WebApp.Services;

public class HttpEventService(HttpClient client) : IEventService
{
    public async Task<EventResponse> CreateAsync(CreateEventRequest request)
    {
        var response = await client.PostAsJsonAsync(ApiEndpoints.Events, request);
        await ApiException.ThrowIfFailedAsync(response);
        return (await response.Content.ReadFromJsonAsync<EventResponse>())!;
    }

    public async Task<List<EventOverviewResponse>> GetAllAsync()
    {
        var response = await client.GetAsync(ApiEndpoints.Events);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<List<EventOverviewResponse>>() ?? [];
    }

    public async Task<MyEventsResponse> GetMyEventsAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.MyEvents);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<MyEventsResponse>()
               ?? throw new ApiException("Serveren returnerede ikke en eventoversigt.");
    }

    public async Task<EventDetailsResponse> GetByIdAsync(long id)
    {
        var response = await client.GetAsync($"{ApiEndpoints.Events}/{id}");
        await ApiException.ThrowIfFailedAsync(response);

        return await response.Content.ReadFromJsonAsync<EventDetailsResponse>()
            ?? throw new ApiException("Serveren returnerede ikke eventdetaljer.");
    }
}
