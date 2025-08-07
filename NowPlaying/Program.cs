using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Generic;

internal sealed class Program
{
    private sealed class MediaData
    {
        [JsonPropertyName("album_artist")] public string? AlbumArtist { get; set; }
        [JsonPropertyName("album_title")] public string? AlbumTitle { get; set; }
        [JsonPropertyName("artist")] public string? Artist { get; set; }
        [JsonPropertyName("duration")] public double? Duration { get; set; }
        [JsonPropertyName("is_fast_forward_enabled")] public bool? IsFastForwardEnabled { get; set; }
        [JsonPropertyName("is_next_enabled")] public bool? IsNextEnabled { get; set; }
        [JsonPropertyName("is_pause_enabled")] public bool? IsPauseEnabled { get; set; }
        [JsonPropertyName("is_play_enabled")] public bool? IsPlayEnabled { get; set; }
        [JsonPropertyName("is_previous_enabled")] public bool? IsPreviousEnabled { get; set; }
        [JsonPropertyName("is_rewind_enabled")] public bool? IsRewindEnabled { get; set; }
        [JsonPropertyName("is_stop_enabled")] public bool? IsStopEnabled { get; set; }
        [JsonPropertyName("playback_rate")] public double? PlaybackRate { get; set; }
        [JsonPropertyName("position")] public double? Position { get; set; }
        [JsonPropertyName("repeat")] public string? Repeat { get; set; }
        [JsonPropertyName("shuffle")] public bool? Shuffle { get; set; }
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("subtitle")] public string? Subtitle { get; set; }
        [JsonPropertyName("thumbnail")] public string? Thumbnail { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("track_number")] public int? TrackNumber { get; set; }
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("updated_at")] public double? UpdatedAt { get; set; }
        [JsonPropertyName("volume")] public double? Volume { get; set; }
    }

    private static object? GetProperty(object? instance, string propertyName)
    {
        if (instance == null) return null;
        var prop = instance.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        return prop?.GetValue(instance);
    }

    private static object? InvokeMethod(object? instance, string methodName)
    {
        if (instance == null) return null;
        var method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method?.Invoke(instance, null);
    }

    private static async Task<object?> InvokeTaskMethodAsync(object? instance, string methodName)
    {
        if (instance == null) return null;
        var method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        if (method == null) return null;
        var result = method.Invoke(instance, null);
        if (result is Task task)
        {
            await task.ConfigureAwait(false);
            var resultProperty = task.GetType().GetProperty("Result");
            return resultProperty != null ? resultProperty.GetValue(task) : null;
        }
        return result;
    }

    private static double? GetTotalSeconds(object? timeSpan)
    {
        if (timeSpan == null) return null;
        var prop = timeSpan.GetType().GetProperty("TotalSeconds", BindingFlags.Instance | BindingFlags.Public);
        var value = prop?.GetValue(timeSpan);
        return value as double? ?? (value != null ? Convert.ToDouble(value) : (double?)null);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLengthW(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    // COM interop to read AppUserModelID from a window
    [DllImport("shell32.dll", SetLastError = true)]
    private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, out IPropertyStore propertyStore);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PROPVARIANT pvar);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public IntPtr p;
        public int p2;
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")] // IPropertyStore
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint cProps);
        [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        [PreserveSig] int Commit();
    }

    private static readonly PROPERTYKEY PKEY_AppUserModel_ID = new PROPERTYKEY
    {
        fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
        pid = 5
    };

    private static string? GetWindowAppUserModelId(IntPtr hWnd)
    {
        try
        {
            Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); // IPropertyStore
            int hr = SHGetPropertyStoreForWindow(hWnd, ref iid, out var store);
            if (hr != 0 || store == null) return null;
            var key = PKEY_AppUserModel_ID;
            int hr2 = store.GetValue(ref key, out var pv);
            if (hr2 != 0) return null;
            try
            {
                // VT_LPWSTR = 31
                if (pv.vt == 31 && pv.p != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(pv.p);
                }
                return null;
            }
            finally
            {
                PropVariantClear(ref pv);
            }
        }
        catch
        {
            return null;
        }
    }

    private static string? GetActiveWindowTitle()
    {
        try
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return null;
            int len = GetWindowTextLengthW(hWnd);
            if (len <= 0) return null;
            var sb = new StringBuilder(len + 1);
            int written = GetWindowTextW(hWnd, sb, sb.Capacity);
            if (written <= 0) return null;
            return sb.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static string? GetWindowTitle(IntPtr hWnd)
    {
        int len = GetWindowTextLengthW(hWnd);
        if (len <= 0) return null;
        var sb = new StringBuilder(len + 1);
        int written = GetWindowTextW(hWnd, sb, sb.Capacity);
        if (written <= 0) return null;
        return sb.ToString();
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty).ToLowerInvariant();
    }

    private static string? GetPlayerWindowTitle(string? appUserModelId)
    {
        try
        {
            // First try exact AppUserModelID match
            string? bestAumidTitle = null;
            if (!string.IsNullOrWhiteSpace(appUserModelId))
            {
                string target = appUserModelId!;
                EnumWindows((hWnd, lParam) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    var windowAppId = GetWindowAppUserModelId(hWnd);
                    if (!string.IsNullOrWhiteSpace(windowAppId) && string.Equals(windowAppId, target, StringComparison.OrdinalIgnoreCase))
                    {
                        var t = GetWindowTitle(hWnd);
                        if (!string.IsNullOrWhiteSpace(t))
                        {
                            bestAumidTitle = t;
                            return false; // exact match found
                        }
                    }
                    return true;
                }, IntPtr.Zero);
                if (!string.IsNullOrWhiteSpace(bestAumidTitle)) return bestAumidTitle;
            }

            // Map AUMID substrings to likely process names
            string aumid = appUserModelId ?? string.Empty;
            var candidates = new List<string>();
            var a = Normalize(aumid);
            if (a.Contains("microsoft.microsoftedge")) candidates.Add("msedge");
            if (a.Contains("chrome")) candidates.Add("chrome");
            if (a.Contains("firefox")) candidates.Add("firefox");
            if (a.Contains("brave")) candidates.Add("brave");
            if (a.Contains("opera")) { candidates.Add("opera"); candidates.Add("opera_gx"); }
            if (a.Contains("spotify")) candidates.Add("spotify");
            if (a.Contains("vlc")) candidates.Add("vlc");
            if (a.Contains("groove") || a.Contains("zune")) candidates.Add("music");

            // Add common media processes as fallback search order
            var common = new[] { "msedge", "chrome", "firefox", "brave", "opera", "opera_gx", "spotify", "vlc" };
            foreach (var p in common)
            {
                if (!candidates.Contains(p)) candidates.Add(p);
            }

            string? bestTitle = null;
            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                try
                {
                    var proc = Process.GetProcessById((int)pid);
                    var name = Normalize(proc.ProcessName);
                    var title = GetWindowTitle(hWnd);
                    if (string.IsNullOrWhiteSpace(title)) return true;

                    // Prefer titles that look like media (contain YouTube, Music, Spotify, etc.)
                    var t = Normalize(title);
                    bool looksMedia = t.Contains("youtube") || t.Contains("music") || t.Contains("spotify") || t.Contains("player") || t.Contains("now playing");

                    int rank = -1;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        if (name.Equals(candidates[i], StringComparison.OrdinalIgnoreCase))
                        {
                            rank = i; break;
                        }
                    }

                    if (rank >= 0)
                    {
                        // Choose the first matching candidate; prefer media-looking titles
                        if (bestTitle == null || looksMedia)
                        {
                            bestTitle = title;
                            if (looksMedia) return false; // stop early if good match
                        }
                    }
                }
                catch
                {
                    // ignore
                }
                return true;
            }, IntPtr.Zero);

            return bestTitle;
        }
        catch
        {
            return null;
        }
    }

    private static string? CleanWindowTitle(string? windowTitle)
    {
        if (string.IsNullOrWhiteSpace(windowTitle)) return null;
        string cleaned = windowTitle.Trim();

        string[] suffixes = new[]
        {
            " - Google Chrome",
            " - Microsoft Edge",
            " - Mozilla Firefox",
            " - Brave",
            " - Opera",
            " - Opera GX",
        };

        bool trimmed;
        do
        {
            trimmed = false;
            foreach (var s in suffixes)
            {
                if (cleaned.EndsWith(s, StringComparison.Ordinal))
                {
                    cleaned = cleaned.Substring(0, cleaned.Length - s.Length).TrimEnd();
                    trimmed = true;
                }
            }
        } while (trimmed);

        string[] platformSuffixes = new[] { " - YouTube", " - YouTube Music", " - Twitch" };
        foreach (var s in platformSuffixes)
        {
            if (cleaned.EndsWith(s, StringComparison.Ordinal))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - s.Length).TrimEnd(' ', '-', '—');
            }
        }

        return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
    }

    private static async Task OutputNowPlayingJsonAsync()
    {
        var mediaManagerType = Type.GetType("WindowsMediaController.MediaManager, WindowsMediaController");
        object? mediaManager = mediaManagerType != null ? Activator.CreateInstance(mediaManagerType) : null;
        if (mediaManager == null)
        {
            // Fallback: output minimal payload with timestamp
            var fallback = new MediaData { UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 };
            Console.WriteLine(JsonSerializer.Serialize(fallback, new JsonSerializerOptions { PropertyNamingPolicy = null }));
            return;
        }

        // await mediaManager.StartAsync();
        var startAsync = mediaManagerType!.GetMethod("StartAsync", BindingFlags.Instance | BindingFlags.Public);
        if (startAsync != null)
        {
            var startTask = startAsync.Invoke(mediaManager, null) as Task;
            if (startTask != null) await startTask.ConfigureAwait(false);
        }

        var getFocused = mediaManagerType.GetMethod("GetFocusedSession", BindingFlags.Instance | BindingFlags.Public);
        var focused = getFocused?.Invoke(mediaManager, null);
        var control = GetProperty(focused, "ControlSession");

        var mediaData = new MediaData
        {
            UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0
        };

        if (control != null)
        {
            var props = await InvokeTaskMethodAsync(control, "TryGetMediaPropertiesAsync");
            var playback = InvokeMethod(control, "GetPlaybackInfo");
            var timeline = InvokeMethod(control, "GetTimelineProperties");

            mediaData.Title = GetProperty(props, "Title") as string;
            mediaData.Subtitle = null; // Not available via SMTC
            mediaData.Artist = GetProperty(props, "Artist") as string;
            mediaData.AlbumTitle = GetProperty(props, "AlbumTitle") as string;
            mediaData.AlbumArtist = GetProperty(props, "AlbumArtist") as string;
            var track = GetProperty(props, "TrackNumber");
            mediaData.TrackNumber = track != null ? Convert.ToInt32(track) : (int?)null;
            var playbackType = GetProperty(playback, "PlaybackType");
            mediaData.Type = playbackType?.ToString();
            var playbackStatus = GetProperty(playback, "PlaybackStatus");
            mediaData.Status = playbackStatus?.ToString();

            // Ensure Title is always populated with sensible fallback
            var appId = GetProperty(control, "SourceAppUserModelId") as string;
            if (string.IsNullOrWhiteSpace(mediaData.Title))
            {
                // Try the media player's window title (based on SourceAppUserModelId) before other fallbacks
                var winTitle = CleanWindowTitle(GetPlayerWindowTitle(appId) ?? GetActiveWindowTitle());
                if (!string.IsNullOrWhiteSpace(winTitle))
                {
                    mediaData.Title = winTitle;
                }
                else if (!string.IsNullOrWhiteSpace(mediaData.Artist) && !string.IsNullOrWhiteSpace(mediaData.AlbumTitle))
                {
                    mediaData.Title = $"{mediaData.Artist} - {mediaData.AlbumTitle}";
                }
                else if (!string.IsNullOrWhiteSpace(mediaData.Artist))
                {
                    mediaData.Title = mediaData.Artist;
                }
                else if (!string.IsNullOrWhiteSpace(mediaData.AlbumTitle))
                {
                    mediaData.Title = mediaData.AlbumTitle;
                }
                else
                {
                    mediaData.Title = "Now Playing";
                    mediaData.Subtitle = appId;
                }
            }

            var controls = GetProperty(playback, "Controls");
            mediaData.IsPlayEnabled = GetProperty(controls, "IsPlayEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsPlayEnabled")) : (bool?)null);
            mediaData.IsPauseEnabled = GetProperty(controls, "IsPauseEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsPauseEnabled")) : (bool?)null);
            mediaData.IsStopEnabled = GetProperty(controls, "IsStopEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsStopEnabled")) : (bool?)null);
            mediaData.IsNextEnabled = GetProperty(controls, "IsNextEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsNextEnabled")) : (bool?)null);
            mediaData.IsPreviousEnabled = GetProperty(controls, "IsPreviousEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsPreviousEnabled")) : (bool?)null);
            mediaData.IsFastForwardEnabled = GetProperty(controls, "IsFastForwardEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsFastForwardEnabled")) : (bool?)null);
            mediaData.IsRewindEnabled = GetProperty(controls, "IsRewindEnabled") as bool? ?? (controls != null ? Convert.ToBoolean(GetProperty(controls, "IsRewindEnabled")) : (bool?)null);

            mediaData.Shuffle = null;      // Not exposed by SMTC
            mediaData.Repeat = null;       // Not exposed by SMTC
            mediaData.PlaybackRate = null; // Not exposed by SMTC
            mediaData.Volume = null;       // Not exposed by SMTC

            if (timeline != null)
            {
                mediaData.Position = GetTotalSeconds(GetProperty(timeline, "Position"));
                mediaData.Duration = GetTotalSeconds(GetProperty(timeline, "EndTime"));
            }

            mediaData.Thumbnail = null; // Thumbnail omitted to minimize dependencies
        }

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = null,
            WriteIndented = false
        };

        string json = JsonSerializer.Serialize(mediaData, options);
        Console.WriteLine(json);
    }

    private static async Task Main()
    {
        await OutputNowPlayingJsonAsync();
    }
}
