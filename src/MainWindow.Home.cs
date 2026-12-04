using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MonnyNotch;

public sealed class Todo
{
    public string Text { get; set; } = "";
}

/// <summary>To-do list, a second city's time, and widgets pinned to the desktop.</summary>
public partial class MainWindow
{
    List<Todo> todos = new();
    readonly List<DesktopWidget> pinned = new();

    static string TodoFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Settings.FilePath)!, "todos.json");

    void SetUpHome()
    {
        try { if (!selfTest && File.Exists(TodoFile)) todos = JsonSerializer.Deserialize<List<Todo>>(File.ReadAllText(TodoFile)) ?? new(); }
        catch { }
        DrawTodos();
    }

    void SaveTodos()
    {
        if (selfTest || ReadOnly) return;
        try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(TodoFile)!); File.WriteAllText(TodoFile, JsonSerializer.Serialize(todos)); }
        catch { }
    }

    void Todo_KeyDown(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || TodoBox.Text.Trim().Length == 0) return;
        todos.Add(new Todo { Text = TodoBox.Text.Trim() });
        TodoBox.Text = "";
        SaveTodos();
        DrawTodos();
    }

    internal IReadOnlyList<Todo> Todos => todos;

    internal void FinishTodo(Todo t)
    {
        todos.Remove(t);
        SaveTodos();
        DrawTodos();
        foreach (var w in pinned) w.Refresh();
    }

    void DrawTodos()
    {
        TodoList.Children.Clear();
        TodoCount.Text = todos.Count == 0 ? "TO DO" : $"TO DO  ·  {todos.Count}";
        foreach (var t in todos.Take(3)) TodoList.Children.Add(TodoRow(t, FinishTodo, 11.5));
        if (todos.Count > 3) TodoList.Children.Add(new TextBlock { Text = $"and {todos.Count - 3} more", FontSize = 10, Opacity = 0.6 });
    }

    internal static FrameworkElement TodoRow(Todo t, Action<Todo> done, double size)
    {
        var tick = new System.Windows.Controls.CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0), Focusable = false };
        System.Windows.Automation.AutomationProperties.SetName(tick, "Done: " + t.Text);
        tick.Click += (_, _) => done(t);
        var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
        DockPanel.SetDock(tick, Dock.Left);
        line.Children.Add(tick);
        line.Children.Add(new TextBlock { Text = t.Text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        return line;
    }

    internal string SecondClock()
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.SecondZone);
            var city = settings.SecondZoneName;
            return $"{city}  {TimeZoneInfo.ConvertTime(DateTime.Now, zone):HH:mm}";
        }
        catch { return ""; }
    }

    void PinClock_Click(object s, RoutedEventArgs e) => Pin("clock");
    void PinTodo_Click(object s, RoutedEventArgs e) => Pin("todo");

    internal void Pin(string kind)
    {
        if (pinned.Any(w => w.Kind == kind)) return;
        var w = new DesktopWidget(kind, this, settings);
        w.Closed += (_, _) => { pinned.Remove(w); if (!closing) { settings.PinnedWidgets.Remove(kind); SaveState(); } };
        pinned.Add(w);
        if (!settings.PinnedWidgets.Contains(kind)) { settings.PinnedWidgets.Add(kind); SaveState(); }
        w.Show();
        Collapse();
    }

    bool closing;

    void RestorePinned()
    {
        foreach (var kind in settings.PinnedWidgets.ToList()) Pin(kind);
    }

    void ClosePinned()
    {
        closing = true;
        foreach (var w in pinned.ToList()) w.Close();
    }
}
