using System.ComponentModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;

namespace MonnyNotch;

/// <summary>Clipboard filters and pinned snippets, and ticking several shelf files at once.</summary>
public partial class MainWindow
{
    string clipFilter = "all";

    static string SnippetFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Settings.FilePath)!, "snippets.json");

    void SetUpClips()
    {
        try
        {
            if (!selfTest && File.Exists(SnippetFile))
                foreach (var t in JsonSerializer.Deserialize<List<string>>(File.ReadAllText(SnippetFile)) ?? new())
                    clips.Add(new ClipItem { Text = t, Pinned = true });
        }
        catch { }
        CollectionViewSource.GetDefaultView(clips).Filter = o => o is ClipItem c && clipFilter switch
        {
            "all" => true, "pinned" => c.Pinned, var f => c.Category.Equals(f, StringComparison.OrdinalIgnoreCase),
        };
        UpdateShelfHead();
    }

    /// <summary>Only what the person pinned is ever written to disk, and only text.</summary>
    void SaveSnippets()
    {
        if (selfTest || ReadOnly) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SnippetFile)!);
            File.WriteAllText(SnippetFile, JsonSerializer.Serialize(clips.Where(c => c.Pinned && c.Kind == "text").Select(c => c.Text).ToList()));
        }
        catch { }
    }

    void ClipFilter_Checked(object s, RoutedEventArgs e)
    {
        if (ClipList == null || (s as FrameworkElement)?.Tag is not string tag) return;
        clipFilter = tag;
        CollectionViewSource.GetDefaultView(clips).Refresh();
    }

    void ClipPin_Click(object s, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((s as FrameworkElement)?.Tag is not ClipItem c) return;
        c.Pinned = !c.Pinned;
        SaveSnippets();
        CollectionViewSource.GetDefaultView(clips).Refresh();
    }

    /// <summary>Keeps the newest copies; pinned ones never count against the limit.</summary>
    void TrimClips()
    {
        var loose = clips.Where(c => !c.Pinned).ToList();
        foreach (var old in loose.Skip(Math.Max(1, settings.ClipboardHistorySize))) clips.Remove(old);
    }

    // ------------------------------------------------------------------ shelf selection

    void ShelfTick_Click(object s, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((s as FrameworkElement)?.Tag is ShelfItem it) { it.Selected = !it.Selected; UpdateShelfHead(); }
    }

    void ShelfAll_Click(object s, RoutedEventArgs e)
    {
        bool all = shelf.Any(x => !x.Selected);
        foreach (var x in shelf) x.Selected = all;
        UpdateShelfHead();
    }

    void UpdateShelfHead()
    {
        int n = shelf.Count(x => x.Selected);
        ShelfCount.Text = n > 0 ? $"  ·  {n} selected" : shelf.Count > 0 ? $"  ·  {shelf.Count} files" : "";
        ShelfRemoveBtn.Content = n > 0 ? "Remove selected" : "Clear";
    }

    /// <summary>The files a drag carries: every ticked one when the dragged file is ticked.</summary>
    string[] DragSet(ShelfItem it) => it.Selected ? shelf.Where(x => x.Selected).Select(x => x.Path).ToArray() : new[] { it.Path };
}
