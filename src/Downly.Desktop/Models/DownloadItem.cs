using System.ComponentModel;
using System.Runtime.CompilerServices;
namespace Downly.Models;
public sealed class DownloadItem : INotifyPropertyChanged
{
    private double _progress;
    private string _status = "Queued";
    private string _speed = "";
    private string _eta = "";
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string FormatId { get; set; } = "best";
    public string FormatLabel { get; set; } = "Best available";
    public string OutputPath { get; set; } = "";
    public double Progress { get => _progress; set { _progress=value; OnChanged(); } }
    public string Status { get => _status; set { _status=value; OnChanged(); } }
    public string Speed { get => _speed; set { _speed=value; OnChanged(); } }
    public string Eta { get => _eta; set { _eta=value; OnChanged(); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnChanged([CallerMemberName] string? p=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(p));
}
