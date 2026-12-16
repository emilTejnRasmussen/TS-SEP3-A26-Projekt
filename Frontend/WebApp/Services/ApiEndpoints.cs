namespace WebApp.Services;

public static class ApiEndpoints
{
    private const string Prefix = "api/v1/";

    public const string Register = Prefix + "Auth/register";
    public const string Login = Prefix + "Auth/login";

    // Går gennem User Server, som videresender til Event Server via gRPC.
    public const string Events = Prefix + "Events";
    public const string MyEvents = Events + "/me";
    public const string JoinedEvents = Events + "/joined";
    public const string WaitingListEvents = Events + "/waitinglist";

    public static string CancelEvent(long eventId) => $"{Events}/{eventId}/cancel-event";

   public const string BrowseEvents = Events + "/browse";

    public static string EventById(long id) => $"{Events}/{id}";

    public static string JoinEvent(long eventId) => $"{Events}/{eventId}/join";

    public static string CancelParticipation(long eventId) => $"{Events}/{eventId}/cancel";

    public const string Notifications = Prefix + "Notifications";
    public const string MyNotifications = Notifications + "/me";
    public const string UnreadNotificationCount = MyNotifications + "/unread-count";

    public static string MarkNotificationAsRead(long notificationId) => $"{Notifications}/{notificationId}/read";

}
