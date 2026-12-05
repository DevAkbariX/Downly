using Microsoft.Data.Sqlite;
using Downly.Models;
using System.IO;
namespace Downly.Services;
public sealed class HistoryStore
{
    private readonly string _db = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Downly","history.db");
    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_db)!);
        await using var c=new SqliteConnection($"Data Source={_db}");
        await c.OpenAsync();
        var cmd=c.CreateCommand();
        cmd.CommandText="""CREATE TABLE IF NOT EXISTS Downloads(Id TEXT PRIMARY KEY, Title TEXT NOT NULL, Url TEXT NOT NULL, OutputPath TEXT NOT NULL, Status TEXT NOT NULL, CreatedAt TEXT NOT NULL);""";
        await cmd.ExecuteNonQueryAsync();
    }
    public async Task AddAsync(DownloadItem item)
    {
        await using var c=new SqliteConnection($"Data Source={_db}"); await c.OpenAsync();
        var cmd=c.CreateCommand();
        cmd.CommandText="INSERT OR REPLACE INTO Downloads(Id,Title,Url,OutputPath,Status,CreatedAt) VALUES($id,$title,$url,$path,$status,$date)";
        cmd.Parameters.AddWithValue("$id",item.Id); cmd.Parameters.AddWithValue("$title",item.Title);
        cmd.Parameters.AddWithValue("$url",item.Url); cmd.Parameters.AddWithValue("$path",item.OutputPath);
        cmd.Parameters.AddWithValue("$status",item.Status); cmd.Parameters.AddWithValue("$date",DateTimeOffset.Now.ToString("O"));
        await cmd.ExecuteNonQueryAsync();
    }
    public async Task<List<string>> GetRecentAsync()
    {
        var rows=new List<string>();
        await using var c=new SqliteConnection($"Data Source={_db}"); await c.OpenAsync();
        var cmd=c.CreateCommand(); cmd.CommandText="SELECT Title || ' — ' || Status || ' — ' || OutputPath FROM Downloads ORDER BY CreatedAt DESC LIMIT 100";
        await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) rows.Add(r.GetString(0));
        return rows;
    }
}
