using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace MonnyNotch;

public sealed class MediaInfo
{
    public bool HasSession;
    public string Title = "", Artist = "", Source = "";
    public bool IsPlaying;
    public BitmapSource? Art;
    public TimeSpan Position, Duration;
    public DateTimeOffset Updated;

    public TimeSpan LivePosition()
    {
        var p = Position;
        if (IsPlaying && Updated != default) p += DateTimeOffset.Now - Updated;
        if (Duration > TimeSpan.Zero && p > Duration) p = Duration;
        return p < TimeSpan.Zero ? TimeSpan.Zero : p;
    }
}

/// <summary>Reads "now playing" from any app that talks to Windows media controls (Spotify, browsers, players).</summary>
public sealed class MediaService
{
    GlobalSystemMediaTransportControlsSessionManager? mgr;
    GlobalSystemMediaTransportControlsSession? session;
    readonly SemaphoreSlim gate = new(1, 1);
    string artKey = "";
    BitmapSource? art;

    public event Action<MediaInfo>? Changed;

    public async Task StartAsync()
    {
        try { mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); }
        catch { return; }
        mgr.CurrentSessionChanged += (_, _) => Attach();
        mgr.SessionsChanged += (_, _) => Attach();
        Attach();
    }

    void Attach()
    {
        if (session != null)
        {
            session.MediaPropertiesChanged -= OnProps;
            session.PlaybackInfoChanged -= OnPlayback;
            session.TimelinePropertiesChanged -= OnTimeline;
        }
        session = mgr?.GetCurrentSession();
        if (session != null)
        {
            session.MediaPropertiesChanged += OnProps;
            session.PlaybackInfoChanged += OnPlayback;
            session.TimelinePropertiesChanged += OnTimeline;
        }
        _ = RefreshAsync();
    }

    void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs a) => _ = RefreshAsync();
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs a) => _ = RefreshAsync();
    void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs a) => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        await gate.WaitAsync();
        try
        {
            var info = new MediaInfo();
            var s = session;
            if (s != null)
            {
                info.HasSession = true;
                try { info.Source = s.SourceAppUserModelId ?? ""; } catch { }
                try
                {
                    var p = await s.TryGetMediaPropertiesAsync();
                    if (p != null)
                    {
                        info.Title = p.Title ?? "";
                        info.Artist = p.Artist ?? "";
                        var key = info.Title + "|" + info.Artist + "|" + info.Source;
                        if (key != artKey || (art == null && p.Thumbnail != null))
                        {
                            artKey = key;
                            art = await LoadArtAsync(p.Thumbnail);
                        }
                        info.Art = art;
                    }
                }
                catch { }
                try { info.IsPlaying = s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } catch { }
                try
                {
                    var t = s.GetTimelineProperties();
                    info.Position = t.Position;
                    info.Duration = t.EndTime - t.StartTime;
                    info.Updated = t.LastUpdatedTime;
                }
                catch { }
            }
            Changed?.Invoke(info);
        }
        finally { gate.Release(); }
    }

    static async Task<BitmapSource?> LoadArtAsync(Windows.Storage.Streams.IRandomAccessStreamReference? r)
    {
        if (r == null) return null;
        try
        {
            using var ras = await r.OpenReadAsync();
            using var st = ras.AsStreamForRead();
            var ms = new MemoryStream();
            await st.CopyToAsync(ms);
            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 300;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    public async void PlayPause() { try { if (session != null) await session.TryTogglePlayPauseAsync(); } catch { } }
    public async void Next() { try { if (session != null) await session.TrySkipNextAsync(); } catch { } }
    public async void Previous() { try { if (session != null) await session.TrySkipPreviousAsync(); } catch { } }
    public async void Seek(TimeSpan pos) { try { if (session != null) await session.TryChangePlaybackPositionAsync(pos.Ticks); } catch { } }
}
