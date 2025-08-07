## NowPlaying

A tiny Windows console app that prints a single JSON line describing what is currently playing on your PC via the System Media Transport Controls (SMTC). Useful for stream overlays, OBS/text sources, chat bots, or any tool that wants a lightweight "now playing" signal.

### Features

- **Single-shot JSON output**: Runs, queries SMTC, prints JSON to stdout, and exits
- **Sensible fallbacks**: If metadata is missing, derives a reasonable `title` from the active or player window title
- **No config, no args**: Just run the executable

### Requirements

- **OS**: Windows 11 (build 22000+) or Windows 10 with Windows App SDK support matching `windows10.0.22000.0`
- **Runtime**: .NET 8+ Desktop Runtime (build uses .NET SDK 9.x but targets net8)

### Build from source

```powershell
# From repo root
dotnet restore NowPlaying/NowPlaying.csproj

# Release build (recommended)
dotnet build NowPlaying/NowPlaying.csproj -c Release --no-restore
```

### Run

```powershell
# From the Release output directory
.\NowPlaying.exe

# Capture output to a file
.\NowPlaying.exe > nowplaying.json

# Parse in PowerShell
$np = .\NowPlaying.exe | ConvertFrom-Json
$np.title
```

The app prints exactly one JSON object to stdout and exits with code 0.

### Example output

```json
{"album_artist":null,"album_title":"Album Title","artist":"Artist Name","duration":369.0,"is_fast_forward_enabled":false,"is_next_enabled":true,"is_pause_enabled":true,"is_play_enabled":false,"is_previous_enabled":true,"is_rewind_enabled":false,"is_stop_enabled":false,"playback_rate":null,"position":84.2,"repeat":null,"shuffle":null,"status":"Playing","subtitle":null,"thumbnail":null,"title":"Song Title","track_number":8,"type":"Music","updated_at":1730920104.123,"volume":null}
```

### Output fields

- **album_artist**: string | null
- **album_title**: string | null
- **artist**: string | null
- **duration**: number (seconds) | null
- **is_fast_forward_enabled**: boolean | null
- **is_next_enabled**: boolean | null
- **is_pause_enabled**: boolean | null
- **is_play_enabled**: boolean | null
- **is_previous_enabled**: boolean | null
- **is_rewind_enabled**: boolean | null
- **is_stop_enabled**: boolean | null
- **playback_rate**: number | null (not exposed by SMTC; currently null)
- **position**: number (seconds) | null
- **repeat**: string | null (not exposed by SMTC; currently null)
- **shuffle**: boolean | null (not exposed by SMTC; currently null)
- **status**: string | null (e.g., "Playing", "Paused")
- **subtitle**: string | null (used for fallback app info)
- **thumbnail**: string | null (omitted to minimize deps)
- **title**: string | null (always populated with fallbacks when possible)
- **track_number**: number | null
- **type**: string | null (e.g., "Music", "Video")
- **updated_at**: number (seconds since epoch, fractional) | null
- **volume**: number | null (not exposed by SMTC; currently null)

### Notes

- When SMTC metadata is incomplete, `title` may be inferred from the player window title (e.g., YouTube tabs) and cleaned of common browser suffixes.
- Browser-based players typically expose only limited SMTC data.
