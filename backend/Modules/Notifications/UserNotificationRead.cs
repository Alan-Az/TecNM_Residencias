namespace TecNM.Residency.Notifications;

public class UserNotificationRead
{
    public long Id { get; set; }
    public long NotificationId { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;

    public Notification? Notification { get; set; }
}
