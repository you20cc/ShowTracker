using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShowTracker;

/// <summary>把剧集列表读写到 %LocalAppData%\ShowTracker\shows.json。</summary>
public class ShowStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ShowTracker");

    private string FilePath => Path.Combine(_folder, "shows.json");

    public List<ShowItem> Shows { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                Shows = new List<ShowItem>();
                return;
            }

            var json = File.ReadAllText(FilePath);
            Shows = JsonSerializer.Deserialize<List<ShowItem>>(json, JsonOptions) ?? new List<ShowItem>();
        }
        catch
        {
            // 文件损坏时不影响启动，从空列表开始
            Shows = new List<ShowItem>();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(Shows, JsonOptions));
    }
}
