using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Downly.Models;

namespace Downly.Services;

/// <summary>
/// Uses the official yt-dlp executable as an external engine. Only use it for content
/// you own or are explicitly authorized to download, and comply with the source site's terms.
/// </summary>
public sealed class YtDlpService
{
    private readonly string _toolsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Downly", "tools");
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(3) };
    public string ExecutablePath => Path.Combine(_toolsDir, OperatingSystem.IsWindows() ? "yt-dlp.exe" : "yt-dlp");

    public async Task EnsureEngineAsync(IProgress<string>? log = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_toolsDir);
        if (File.Exists(ExecutablePath)) return;
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This build currently supports Windows.");
        log?.Report("Downloading yt-dlp engine from its official GitHub release…");
        using var response = await _http.GetAsync("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        await using var output = File.Create(ExecutablePath);
        await input.CopyToAsync(output, ct);
        log?.Report("Download engine is ready.");
    }

    public async Task<VideoInfo> GetInfoAsync(string url, IProgress<string>? log = null, CancellationToken ct = default)
    {
        await EnsureEngineAsync(log, ct);
        var result = await RunCaptureAsync(["--dump-single-json", "--no-warnings", "--no-playlist", url], ct);
        using var doc = JsonDocument.Parse(result);
        var root = doc.RootElement;
        var info = new VideoInfo
        {
            Id = GetString(root, "id"),
            Title = GetString(root, "title", "Untitled"),
            Uploader = GetString(root, "uploader", GetString(root, "channel")),
            DurationText = FormatDuration(root),
            Thumbnail = GetString(root, "thumbnail"),
            IsPlaylist = GetString(root, "_type") == "playlist"
        };
        if (root.TryGetProperty("formats", out var formats) && formats.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in formats.EnumerateArray())
            {
                var id = GetString(f, "format_id");
                var ext = GetString(f, "ext");
                var height = f.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : 0;
                var note = GetString(f, "format_note");
                var acodec = GetString(f, "acodec");
                var vcodec = GetString(f, "vcodec");
                if (string.IsNullOrWhiteSpace(id) || (vcodec == "none" && acodec == "none")) continue;
                var label = height > 0 ? $"{height}p · {ext} · {id}" : $"{(vcodec == "none" ? "Audio" : "Other")} · {ext} · {id}";
                info.Formats.Add(new VideoFormat { FormatId=id, Label=label, Extension=ext, Resolution=height > 0 ? $"{height}p" : "", Note=note });
            }
        }
        info.Formats = info.Formats
            .GroupBy(x => x.FormatId).Select(g => g.First())
            .OrderByDescending(x => int.TryParse(x.Resolution.TrimEnd('p'), out var n) ? n : 0).ToList();
        info.Formats.Insert(0, new VideoFormat { FormatId="bestvideo*+bestaudio/best", Label="Best available quality (recommended)" });
        info.Formats.Add(new VideoFormat { FormatId="bestaudio", Label="Audio only (best available)", Extension="audio" });
        return info;
    }

    public async Task DownloadAsync(DownloadItem item, Action<string> onLine, CancellationToken ct)
    {
        await EnsureEngineAsync();
        Directory.CreateDirectory(item.OutputPath);
        var args = new List<string> {
            "--newline", "--no-warnings", "--continue", "--no-overwrites",
            "-P", item.OutputPath, "-o", "%(title).180B [%(id)s].%(ext)s",
            "-f", item.FormatId
        };
        if (item.FormatId == "bestaudio")
        {
            args.Add("-x");
            args.Add("--audio-format"); args.Add("mp3");
            args.Add("--audio-quality"); args.Add("0");
        }
        else
        {
            args.Add("--merge-output-format"); args.Add("mp4");
        }
        args.Add(item.Url);
        var psi = new ProcessStartInfo { FileName=ExecutablePath, UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true, CreateNoWindow=true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var process = new Process { StartInfo=psi, EnableRaisingEvents=true };
        process.OutputDataReceived += (_,e)=> { if(e.Data is not null) onLine(e.Data); };
        process.ErrorDataReceived += (_,e)=> { if(e.Data is not null) onLine(e.Data); };
        process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
        try { await process.WaitForExitAsync(ct); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch {} throw; }
        if (process.ExitCode != 0) throw new InvalidOperationException($"yt-dlp exited with code {process.ExitCode}. See log for details.");
    }

    private async Task<string> RunCaptureAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo { FileName=ExecutablePath, UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true, CreateNoWindow=true };
        foreach(var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start yt-dlp.");
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        var output = await stdout;
        var error = await stderr;
        if(p.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Metadata retrieval failed." : error);
        return output;
    }
    private static string GetString(JsonElement e,string name,string fallback="") => e.TryGetProperty(name,out var v) && v.ValueKind==JsonValueKind.String ? v.GetString() ?? fallback : fallback;
    private static string FormatDuration(JsonElement e) => e.TryGetProperty("duration",out var d) && d.ValueKind==JsonValueKind.Number ? TimeSpan.FromSeconds(d.GetDouble()).ToString(@"hh\:mm\:ss") : "";
    public static void ParseProgress(string line, DownloadItem item)
    {
        var m=Regex.Match(line,@"\[download\]\s+(?<p>\d+(?:\.\d+)?)%");
        if(m.Success && double.TryParse(m.Groups["p"].Value,System.Globalization.NumberStyles.Any,System.Globalization.CultureInfo.InvariantCulture,out var p)) item.Progress=p;
        var s=Regex.Match(line,@" at (?<speed>.+?) ETA (?<eta>.+)$");
        if(s.Success){item.Speed=s.Groups["speed"].Value; item.Eta=s.Groups["eta"].Value;}
        if(line.Contains("100%")) item.Progress=100;
    }
}
