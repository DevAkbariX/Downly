namespace Downly.Models;
public sealed class VideoInfo
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Uploader { get; set; } = "";
    public string DurationText { get; set; } = "";
    public string Thumbnail { get; set; } = "";
    public bool IsPlaylist { get; set; }
    public List<VideoFormat> Formats { get; set; } = [];
}
public sealed class VideoFormat
{
    public string FormatId { get; set; } = "best";
    public string Label { get; set; } = "Best available";
    public string Extension { get; set; } = "";
    public string Resolution { get; set; } = "";
    public string Note { get; set; } = "";
    public override string ToString() => Label;
}
