using System.Net.Http.Json;
using DTO.Notification;

namespace WebApp.Services;

public class HttpNotificationService(HttpClient client) : INotificationService
{
    public async Task<NotificationListResponse> GetMyNotificationsAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.MyNotifications);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<NotificationListResponse>()
               ?? throw new ApiException("Serveren returnerede ikke dine opdateringer.");
    }

    public async Task<UnreadCountResponse> GetUnreadCountAsync()
    {
        using var response = await client.GetAsync(ApiEndpoints.UnreadNotificationCount);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<UnreadCountResponse>()
               ?? throw new ApiException("Serveren returnerede ikke antallet af ulæste opdateringer.");
    }

    public async Task<NotificationResponse> MarkAsReadAsync(long notificationId)
    {
        using var response = await client.PutAsync(ApiEndpoints.MarkNotificationAsRead(notificationId), content: null);
        await ApiException.ThrowIfFailedAsync(response);
        return await response.Content.ReadFromJsonAsync<NotificationResponse>()
               ?? throw new ApiException("Serveren returnerede ikke den opdaterede opdatering.");
    }
}
