namespace DownloadManager.Models;

public sealed class SegmentDto
{
    public double Start { get; set; }
    /// <summary>Null when the size is unknown (the host sends Infinity as null).</summary>
    public double? End { get; set; }
    public double Written { get; set; }

    public double Percent => End is > 0 ? Math.Min(100, Written * 100 / (End.Value - Start)) : 0;
    public string RangeText => $"{DownloadManager.Services.Fmt.Bytes((long)Start)} – {(End is null ? "…" : DownloadManager.Services.Fmt.Bytes((long)End.Value))}";
    public string WrittenText => DownloadManager.Services.Fmt.Bytes((long)Written);
}

public sealed class DownloadDto
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    public string? FinalUrl { get; set; }
    public string Dir { get; set; } = "";
    public string Filename { get; set; } = "";
    public long? Size { get; set; }
    public long Downloaded { get; set; }
    public string Status { get; set; } = "paused";
    public int? CategoryId { get; set; }
    public int? QueueId { get; set; }
    public string? Error { get; set; }
    public int Attempts { get; set; }
    public string? Etag { get; set; }
    public string? LastModified { get; set; }
}

public sealed class QueueDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "download";
    public int MaxParallel { get; set; }
    public bool Running { get; set; }
    public string? StartTime { get; set; }
    public string? StopTime { get; set; }
    /// <summary>Bit 0 = Sunday ... bit 6 = Saturday.</summary>
    public int Days { get; set; } = 127;
    public string AfterAction { get; set; } = "none";
    public int? RepeatMinutes { get; set; }

    public override string ToString() => Running ? $"{Name}  (running)" : Name;
}

public sealed class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<string> Extensions { get; set; } = [];
    public string? SaveDir { get; set; }

    public override string ToString() => Name;
}

public sealed class SettingsDto
{
    public string DefaultDir { get; set; } = "";
    public double SpeedLimit { get; set; }
    public int MaxConnections { get; set; } = 8;
    public double QuotaMb { get; set; }
    public double QuotaHours { get; set; } = 1;
    public bool AutoUpdateYtDlp { get; set; } = true;
    /// <summary>Show the "Download File Info" window for a download grabbed from the browser.</summary>
    public bool AskOnCapture { get; set; } = true;
    /// <summary>The window's close button hides the app in the notification area instead of quitting.</summary>
    public bool CloseToTray { get; set; } = true;
}

/// <summary>A download the browser extension handed over; the user decides where it goes before it is added.</summary>
public sealed class CaptureRequestDto
{
    public string Url { get; set; } = "";
    public string? Filename { get; set; }
    public Dictionary<string, string>? Headers { get; set; }
}

/// <summary>What the core found out about a link: name, size, and where it would be saved.</summary>
public sealed class SuggestDto
{
    public string Filename { get; set; } = "";
    public long? Size { get; set; }
    public bool Resumable { get; set; }
    public int? CategoryId { get; set; }
    public string Dir { get; set; } = "";
}

public sealed class QuotaDto
{
    public double LimitBytes { get; set; }
    public double WindowMs { get; set; }
    public double Used { get; set; }
    public bool Blocked { get; set; }
    /// <summary>Epoch milliseconds when downloads resume, while blocked.</summary>
    public double? ResumeAt { get; set; }
}

public sealed class SnapshotDto
{
    public List<DownloadDto> Downloads { get; set; } = [];
    public List<QueueDto> Queues { get; set; } = [];
    public List<CategoryDto> Categories { get; set; } = [];
    public SettingsDto Settings { get; set; } = new();
    public QuotaDto Quota { get; set; } = new();
}

public sealed class ProgressDto
{
    public int Id { get; set; }
    public long Downloaded { get; set; }
    public long? Size { get; set; }
    public double Speed { get; set; }
    public List<SegmentDto> Segments { get; set; } = [];
}

public sealed class ToolDto
{
    public string Path { get; set; } = "";
    public string? Version { get; set; }
}

public sealed class MediaStatusDto
{
    public ToolDto? YtDlp { get; set; }
    public string? Ffmpeg { get; set; }
}

public sealed class MediaFormatDto
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Ext { get; set; } = "mp4";
    public long? Size { get; set; }
    public string Kind { get; set; } = "";

    public override string ToString() =>
        Size is > 0 ? $"{Label}  ·  {DownloadManager.Services.Fmt.Bytes(Size.Value)}" : Label;
}

public sealed class PlaylistEntryDto
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public double? Duration { get; set; }

    /// <summary>Shown in the playlist list: title and length.</summary>
    public string Display => Duration is { } s && s > 0
        ? $"{Title}   ({TimeSpan.FromSeconds(s):h\\:mm\\:ss})"
        : Title;

    public override string ToString() => Display;
}

public sealed class PlaylistDto
{
    public List<PlaylistEntryDto> Entries { get; set; } = [];
    public bool Truncated { get; set; }
}

public sealed class MediaInfoDto
{
    public string Title { get; set; } = "";
    public string? Uploader { get; set; }
    public double? Duration { get; set; }
    public bool CanMerge { get; set; }
    public List<MediaFormatDto> Formats { get; set; } = [];
    public PlaylistDto? Playlist { get; set; }
}

public sealed class UpdateResultDto
{
    public bool Updated { get; set; }
    public string? From { get; set; }
    public string To { get; set; } = "";
}
