using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MonnyNotch;

/// <summary>The Tools tab for making things, messages from scripts and AI tools, and what the dock shows of the music.</summary>
public partial class MainWindow
{
    static readonly string ToolGlyph = ((char)0xE790).ToString(), NoteGlyph = ((char)0xE70F).ToString(), BotGlyph = ((char)0xE99A).ToString();

    LocalApi? api;
    int? jobPercent;
    string jobLabel = "";
    DateTime jobSeen;

    internal MediaInfo NowPlaying => mediaInfo;
    internal string? TimerText => focusRunning ? Fmt(focusLeft) : null;
    internal void PlayPauseMedia() => media.PlayPause();

    /// <summary>Starts or stops the local endpoint to match the settings.</summary>
    void ApplyApi()
    {
        if (!settings.LocalApiEnabled) { api?.Dispose(); api = null; return; }
        if (api != null || selfTest || ReadOnly) return;
        if (string.IsNullOrEmpty(settings.LocalApiKey))
        {
            settings.LocalApiKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
            settings.Save();
        }
        api = new LocalApi(settings.LocalApiKey,
            (title, text) => Dispatcher.BeginInvoke(() => Notify(BotGlyph, title, text)),
            (label, percent) => Dispatcher.BeginInvoke(() => ShowJob(label, percent)),
            update => Dispatcher.BeginInvoke(() => UpdateAgent(update)));
    }

    void ShowJob(string label, int percent)
    {
        jobLabel = label;
        jobSeen = DateTime.Now;
        if (percent >= 100)
        {
            jobPercent = null;
            Notify(BotGlyph, label.Length > 0 ? label : "Job", "Finished");
        }
        else jobPercent = percent;
        if (mode == Mode.Compact) UpdateCompact();
        if (resting) DrawLine();
    }

    /// <summary>A job that stops reporting is forgotten after ten minutes.</summary>
    void ForgetStaleJob()
    {
        if (jobPercent != null && (DateTime.Now - jobSeen).TotalMinutes > 10) { jobPercent = null; if (mode == Mode.Compact) UpdateCompact(); }
    }

    // ------------------------------------------------------------------ tools tab

    async void Colour_Click(object s, RoutedEventArgs e)
    {
        Collapse();
        await Task.Delay(250);
        try
        {
            ColorPicker.Pick(hex =>
            {
                try { Clipboard.SetText(hex); } catch { }
                Notify(ToolGlyph, hex, "Colour copied");
            });
        }
        catch { ShowHud(ToolGlyph, "Could not read the screen", null, ""); }
    }

    void Awake_Click(object s, RoutedEventArgs e)
    {
        bool on = AwakeTile.IsChecked == true;
        SetThreadExecutionState(on ? 0x80000003u : 0x80000000u); // keep screen and PC on, until switched off or quit
        AwakeSub.Text = on ? "On" : "Off";
    }

    void Captures_Click(object s, RoutedEventArgs e)
    {
        var folder = CaptureFolder();
        try { Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); } catch { }
        Collapse();
    }

    static string NotesFile => File.Exists(OldNotes) ? OldNotes : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MiNotch", "notes.md");
    static string OldNotes => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MonnyNotch", "notes.md");

    void Note_KeyDown(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        var text = NoteBox.Text.Trim();
        if (text.Length == 0) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(NotesFile)!);
            File.AppendAllText(NotesFile, $"- {DateTime.Now:yyyy-MM-dd HH:mm}  {text}{Environment.NewLine}");
            NoteBox.Text = "";
            NoteSaved.Text = "Saved to " + NotesFile;
        }
        catch { NoteSaved.Text = "Could not save the note"; }
    }

    /// <summary>The island never takes focus, so typing a note has to ask for it.</summary>
    void Note_Focus(object s, MouseButtonEventArgs e)
    {
        Native.SetForegroundWindow(hwnd);
        Activate();
        NoteBox.Focus();
        Keyboard.Focus(NoteBox);
    }

    void OpenNotes_Click(object s, RoutedEventArgs e)
    {
        try { if (File.Exists(NotesFile)) Process.Start(new ProcessStartInfo(NotesFile) { UseShellExecute = true }); } catch { }
    }

    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
}
