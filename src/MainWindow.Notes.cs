using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using MonnyNotch.Notifications;

namespace MonnyNotch;

/// <summary>One thing the island said. Kept in memory only.</summary>
public sealed class NoteItem
{
    public string Glyph { get; init; } = "";
    public ImageSource? Image { get; init; }
    public string Title { get; init; } = "";
    public string Sub { get; init; } = "";
    public DateTime When { get; init; } = DateTime.Now;
    public string Time => When.ToString("HH:mm");
}

/// <summary>The Notifications tab: a history of the last 24 notices and track changes, newest first.</summary>
public partial class MainWindow
{
    const int NoteLimit = 24;
    readonly ObservableCollection<NoteItem> notes = new();

    void SetUpNotes()
    {
        NoteList.ItemsSource = notes;
        notes.CollectionChanged += (_, _) => UpdateNoteHead();
        UpdateNoteHead();
    }

    void UpdateNoteHead()
    {
        NoteCount.Text = notes.Count == 0 ? "" : $"  ·  {notes.Count}";
        NoteHint.Visibility = notes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Adds to the history. Quiet mode silences the pop-up but the history still keeps it.</summary>
    void Remember(string glyph, string title, string sub, ImageSource? image = null)
    {
        notes.Insert(0, new NoteItem { Glyph = glyph, Title = title, Sub = sub, Image = image });
        while (notes.Count > NoteLimit) notes.RemoveAt(notes.Count - 1);
        if (!(mode == Mode.Expanded && currentTab == "notes")) TabNotes.Tag = "new";
    }

    void Notify(string glyph, string title, string sub, ImageSource? image = null)
    {
        Remember(glyph, title, sub, image);
        ShowNotice(glyph, title, sub, image);
    }

    void NotesClear_Click(object s, RoutedEventArgs e)
    {
        notes.Clear();
        TabNotes.Tag = null;
    }

    NotificationDb? appNotes;
    bool appNotesStarting;
    DateTime appNotesTried;

    /// <summary>Every few seconds: start reading notifications if they are wanted and not running yet, stop if not wanted.</summary>
    void KeepNotificationsRunning()
    {
        if (selfTest || ReadOnly) return;
        if (!settings.MirrorNotifications) { appNotes?.Dispose(); appNotes = null; return; }
        if (StorePackage.Packaged) { if (!storeNotes && (DateTime.Now - appNotesTried).TotalMinutes >= 5) _ = StartStoreNotificationsAsync(); return; }
        if (appNotes != null || appNotesStarting || (DateTime.Now - appNotesTried).TotalSeconds < 30) return;
        _ = TryStartNotificationBridgeAsync();
    }

    /// <summary>Other apps' notifications, read from the list Windows keeps. Starts off the UI thread.</summary>
    internal async Task TryStartNotificationBridgeAsync()
    {
        if (StorePackage.Packaged) { await StartStoreNotificationsAsync(); return; }
        if (!settings.MirrorNotifications || !NotificationDb.Available || appNotes != null || appNotesStarting) return;
        appNotesStarting = true;
        appNotesTried = DateTime.Now;
        try
        {
            var db = new NotificationDb();
            var backlog = await Task.Run(() => db.Start());
            appNotes = db;
            NoteHint.Text = "Nothing yet. Notifications from your apps and what the island says show up here.";
            foreach (var n in backlog.OrderBy(n => n.Id)) AddAppNote(n, popUp: false);
            db.Added += n => Dispatcher.BeginInvoke(() => AddAppNote(n, popUp: true));
        }
        catch (Exception ex)
        {
            NoteHint.Text = "Nothing yet. What the island says shows up here.\n\nWindows notifications could not be read yet (" + ex.Message + "). Trying again shortly.";
        }
        finally { appNotesStarting = false; }
    }

    bool storeNotes;

    /// <summary>The Store package reads notifications through Windows' own permission, asked once.</summary>
    async Task StartStoreNotificationsAsync()
    {
        if (storeNotes || appNotesStarting || !settings.MirrorNotifications) return;
        appNotesStarting = true;
        appNotesTried = DateTime.Now;
        try
        {
            var now = await StorePackage.StartListeningAsync(n => Dispatcher.BeginInvoke(() => AddAppNote(n, popUp: true)));
            if (now == null)
            {
                NoteHint.Text = "Nothing yet. What the island says shows up here.\n\nTo see your apps' notifications here, allow MiNotch in Windows Settings > Privacy & security > Notifications.";
                return;
            }
            storeNotes = true;
            NoteHint.Text = "Nothing yet. Notifications from your apps and what the island says show up here.";
            foreach (var n in now.OrderBy(n => n.Id)) AddAppNote(n, popUp: false);
        }
        finally { appNotesStarting = false; }
    }

    void AddAppNote(WinNotification n, bool popUp)
    {
        var icon = ShellIcons.Get(NotificationDb.IconPath(n.AppId), 32);
        string title = n.Title.Length > 0 ? n.Title : n.AppName;
        string sub = n.Title.Length > 0 && n.AppName.Length > 0 ? $"{n.AppName}  ·  {n.Body}".TrimEnd(' ', '·') : n.Body;
        if (popUp && settings.ShowAppNotices) Notify("", title, sub, icon);
        else Remember("", title, sub, icon);
        if (!popUp) TabNotes.Tag = null; // the backlog at start is not news
    }

    /// <summary>--notif-probe file: list what would be read, for checking on a PC.</summary>
    internal static void ProbeNotifications(string file)
    {
        try
        {
            var db = new NotificationDb();
            var list = db.Read(-1, 15);
            File.WriteAllLines(file, list.Select(n => $"{n.Id}\t{n.ArrivedAt:yyyy-MM-dd HH:mm}\t{n.AppName}\t{n.AppId}\t{n.Title.Length} chars title\t{n.Body.Length} chars body"));
        }
        catch (Exception ex) { File.WriteAllText(file, "error: " + ex); }
    }
}
