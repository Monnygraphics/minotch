using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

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
}
