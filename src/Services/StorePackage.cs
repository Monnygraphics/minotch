using Windows.ApplicationModel;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using MonnyNotch.Notifications;

namespace MonnyNotch;

/// <summary>
/// What changes when MiNotch runs as the Microsoft Store package: start with Windows goes through the
/// package's startup task (a registry Run entry would not survive packaging), and notifications are read
/// through Windows' own permission (UserNotificationListener) instead of Windows' notification list.
/// The zip install is unaffected: every call here checks <see cref="Packaged"/> first.
/// </summary>
internal static class StorePackage
{
    const string StartupTaskId = "MiNotchStartup";
    static bool? packaged;

    public static bool Packaged
    {
        get
        {
            if (packaged is bool p) return p;
            try { packaged = Package.Current?.Id != null; }
            catch { packaged = false; } // no package identity: the ordinary zip install
            return packaged.Value;
        }
    }

    public static bool StartupEnabled()
    {
        try
        {
            var task = StartupTask.GetAsync(StartupTaskId).AsTask().GetAwaiter().GetResult();
            return task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }
        catch { return false; }
    }

    /// <summary>Windows may ask the person the first time; if they turned it off in Task Manager, only they can turn it back on.</summary>
    public static void SetStartup(bool on)
    {
        try
        {
            var task = StartupTask.GetAsync(StartupTaskId).AsTask().GetAwaiter().GetResult();
            if (on) _ = task.RequestEnableAsync();
            else task.Disable();
        }
        catch { }
    }

    // ------------------------------------------------------------------ notifications, the official way

    static UserNotificationListener? listener;

    /// <summary>Asks Windows for access (it shows its own prompt once). Returns the notifications already there, or null when refused.</summary>
    public static async Task<List<WinNotification>?> StartListeningAsync(Action<WinNotification> added)
    {
        if (!Packaged) return null;
        try
        {
            listener = UserNotificationListener.Current;
            if (await listener.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed) return null;
            listener.NotificationChanged += (sender, e) =>
            {
                if (e.ChangeKind != UserNotificationChangedKind.Added) return;
                try { if (sender.GetNotification(e.UserNotificationId) is UserNotification n && Map(n) is WinNotification w) added(w); } catch { }
            };
            var now = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            return now.Select(Map).OfType<WinNotification>().OrderByDescending(n => n.Id).Take(24).ToList();
        }
        catch { return null; }
    }

    static WinNotification? Map(UserNotification n)
    {
        var binding = n.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
        var texts = binding?.GetTextElements().Select(t => t.Text?.Trim() ?? "").Where(t => t.Length > 0).ToList() ?? new();
        if (texts.Count == 0) return null;
        return new WinNotification
        {
            Id = n.Id,
            AppId = n.AppInfo?.AppUserModelId ?? "",
            AppName = n.AppInfo?.DisplayInfo?.DisplayName ?? "",
            Title = texts[0],
            Body = string.Join("  ", texts.Skip(1)),
            ArrivedAt = n.CreationTime,
        };
    }
}
