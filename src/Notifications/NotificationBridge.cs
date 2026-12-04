using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace MonnyNotch.Notifications;

public sealed class WinNotification
{
    public string AppName  { get; init; } = "";
    public string Title    { get; init; } = "";
    public string Body     { get; init; } = "";
    public uint   Id       { get; init; }
    public DateTimeOffset ArrivedAt { get; init; }
}

/// <summary>
/// Mirrors other apps' toast notifications into MonnyNotch.
/// Only works after the sparse package is registered (enable-notifications.ps1).
/// </summary>
public static class NotificationBridge
{
    public static bool IsSupported  => HasPackageIdentity();
    public static bool IsListening  { get; private set; }

    public static event Action<WinNotification>? NotificationAdded;
    public static event Action<uint>?            NotificationRemoved;

    static UserNotificationListener? _listener;

    static bool HasPackageIdentity()
    {
        try { _ = Windows.ApplicationModel.Package.Current.Id; return true; }
        catch { return false; }
    }

    /// <summary>Call from UI thread. Returns true if access was granted.</summary>
    public static async Task<bool> TryStartAsync()
    {
        if (!IsSupported || IsListening) return IsListening;
        try
        {
            _listener = UserNotificationListener.Current;
            var status = await _listener.RequestAccessAsync();
            if (status != UserNotificationListenerAccessStatus.Allowed) return false;
            IsListening = true;
            _listener.NotificationChanged += OnChanged;
            foreach (var n in await _listener.GetNotificationsAsync(NotificationKinds.Toast))
                NotificationAdded?.Invoke(Map(n));
            return true;
        }
        catch { return false; }
    }

    static void OnChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
    {
        if (args.ChangeKind == UserNotificationChangedKind.Added)
        {
            var n = sender.GetNotification(args.UserNotificationId);
            if (n != null) NotificationAdded?.Invoke(Map(n));
        }
        else NotificationRemoved?.Invoke(args.UserNotificationId);
    }

    static WinNotification Map(UserNotification n)
    {
        var binding = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
        string title = "", body = "";
        if (binding != null)
        {
            var texts = binding.GetTextElements();
            title = texts.Count > 0 ? texts[0].Text : "";
            body  = texts.Count > 1 ? texts[1].Text : "";
        }
        return new WinNotification
        {
            AppName   = n.AppInfo?.DisplayInfo.DisplayName ?? "App",
            Title     = title,
            Body      = body,
            Id        = n.Id,
            ArrivedAt = n.CreationTime,
        };
    }

    public static void Stop()
    {
        if (_listener != null) { _listener.NotificationChanged -= OnChanged; _listener = null; }
        IsListening = false;
    }
}
