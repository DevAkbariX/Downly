using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Downly.Models;
using Downly.Services;

namespace Downly;
public partial class MainWindow : Window
{
    private readonly YtDlpService _engine = new();
    private readonly HistoryStore _history = new();
    private readonly ObservableCollection<DownloadItem> _queue = [];
    private readonly Dictionary<string,CancellationTokenSource> _running = [];
    private VideoInfo? _current;
    private string _downloadFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads","Downly");
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        QueueGrid.ItemsSource=_queue;
        Loaded += async (_,_) => { try { await _history.InitializeAsync(); Log("Downly ready. Analyze a URL to begin."); } catch(Exception ex){Log(ex.Message);} };
    }
    private void Log(string message)
    {
        Dispatcher.Invoke(()=> { LogList.Items.Insert(0,$"[{DateTime.Now:HH:mm:ss}] {message}"); if(LogList.Items.Count>300) LogList.Items.RemoveAt(LogList.Items.Count-1); });
    }
    private async void Analyze_Click(object sender,RoutedEventArgs e)
    {
        if(_busy) return;
        var url=UrlBox.Text.Trim();
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || (uri.Scheme!="http" && uri.Scheme!="https")) { MessageBox.Show("Enter a valid http/https URL."); return; }
        try
        {
            _busy=true; AddButton.IsEnabled=false; VideoTitle.Text="Analyzing…"; VideoDetails.Text="Fetching metadata and available formats…";
            var progress=new Progress<string>(Log);
            _current=await _engine.GetInfoAsync(url,progress);
            VideoTitle.Text=_current.Title;
            VideoDetails.Text=$"{_current.Uploader}   •   {_current.DurationText}   •   {_current.Formats.Count} format options";
            FormatBox.ItemsSource=_current.Formats; FormatBox.SelectedIndex=0; AddButton.IsEnabled=true;
            Log($"Metadata loaded: {_current.Title}");
        }
        catch(Exception ex){ VideoTitle.Text="Could not analyze this URL"; VideoDetails.Text=ex.Message; Log(ex.ToString()); MessageBox.Show(ex.Message,"Analyze failed",MessageBoxButton.OK,MessageBoxImage.Warning); }
        finally{_busy=false;}
    }
    private void Paste_Click(object sender,RoutedEventArgs e){ if(Clipboard.ContainsText()) UrlBox.Text=Clipboard.GetText(); }
    private void Add_Click(object sender,RoutedEventArgs e)
    {
        if(_current is null || FormatBox.SelectedItem is not VideoFormat format) return;
        var item=new DownloadItem{Url=UrlBox.Text.Trim(),Title=_current.Title,FormatId=format.FormatId,FormatLabel=format.Label,OutputPath=_downloadFolder};
        _queue.Add(item); Log($"Queued: {item.Title}");
    }
    private async void StartQueue_Click(object sender,RoutedEventArgs e)
    {
        foreach(var item in _queue.Where(x=>x.Status is "Queued" or "Failed").ToList())
        {
            var cts=new CancellationTokenSource(); _running[item.Id]=cts; item.Status="Downloading";
            try
            {
                Log($"Starting: {item.Title}");
                await _engine.DownloadAsync(item,line=>Dispatcher.Invoke(()=>{YtDlpService.ParseProgress(line,item); if(line.Contains("[download]") || line.Contains("ERROR")) Log(line);}),cts.Token);
                item.Status="Completed"; item.Progress=100; item.Speed=""; item.Eta="";
                await _history.AddAsync(item); Log($"Completed: {item.Title}");
            }
            catch(OperationCanceledException){item.Status="Cancelled"; await _history.AddAsync(item); Log($"Cancelled: {item.Title}");}
            catch(Exception ex){item.Status="Failed"; item.Speed=""; item.Eta=""; Log($"Failed: {item.Title}: {ex.Message}"); await _history.AddAsync(item);}
            finally{_running.Remove(item.Id); cts.Dispose();}
        }
    }
    private async void CancelSelected_Click(object sender,RoutedEventArgs e)
    {
        if(QueueGrid.SelectedItem is not DownloadItem item) return;
        if(_running.TryGetValue(item.Id,out var cts)){cts.Cancel(); return;}
        if(item.Status=="Queued"){item.Status="Cancelled"; await _history.AddAsync(item);}
    }
    private void OpenFolder_Click(object sender,RoutedEventArgs e){Directory.CreateDirectory(_downloadFolder); Process.Start(new ProcessStartInfo("explorer.exe",_downloadFolder){UseShellExecute=true});}
    private void Downloader_Click(object sender,RoutedEventArgs e){Log("Downloader view selected.");}
    private void Downloads_Click(object sender,RoutedEventArgs e){Log($"Queue contains {_queue.Count} item(s).");}
    private async void History_Click(object sender,RoutedEventArgs e){var rows=await _history.GetRecentAsync(); MessageBox.Show(rows.Count==0?"No download history yet.":string.Join(Environment.NewLine,rows),"Download history");}
    private void Settings_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new Microsoft.Win32.OpenFolderDialog{Title="Choose download folder",InitialDirectory=_downloadFolder};
        if(dialog.ShowDialog()==true){_downloadFolder=dialog.FolderName; Log($"Download folder: {_downloadFolder}");}
    }

    private void FormatBox_SelectionChanged(
    object sender,
    System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (FormatBox.SelectedItem is not VideoFormat format)
            return;

        Log($"Selected format: {format.Label} ({format.FormatId})");
    }
}
