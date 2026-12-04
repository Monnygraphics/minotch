namespace MonnyNotch;

/// <summary>
/// File search for people without Everything: a list of names in the person's own folders, read in the
/// background and kept in memory only.
/// </summary>
internal static class FileIndex
{
    const int Limit = 60000;
    static volatile List<FileHit> files = new();
    static DateTime built;
    static int busy;

    public static void Refresh()
    {
        if ((DateTime.Now - built).TotalMinutes < 10 || Interlocked.Exchange(ref busy, 1) == 1) return;
        Task.Run(() =>
        {
            try
            {
                var found = new List<FileHit>();
                var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, MaxRecursionDepth = 6, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var roots = new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    System.IO.Path.Combine(home, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                };
                foreach (var root in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", options))
                    {
                        found.Add(new FileHit(entry.Name, System.IO.Path.GetDirectoryName(entry.FullName) ?? root, entry is DirectoryInfo));
                        if (found.Count >= Limit) break;
                    }
                    if (found.Count >= Limit) break;
                }
                files = found;
                built = DateTime.Now;
            }
            catch { }
            finally { Interlocked.Exchange(ref busy, 0); }
        });
    }

    public static List<FileHit> Find(string text) =>
        files.Where(f => f.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(60).ToList();
}
