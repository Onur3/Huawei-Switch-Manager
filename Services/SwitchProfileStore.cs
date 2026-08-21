using System.IO;
using System.Text.Json;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class SwitchProfileStore
{
    private readonly string _folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HuaweiSwitchManager");

    private string FilePath => Path.Combine(_folder, "switches.json");

    public List<SwitchDevice> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return [];

            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<List<SwitchDevice>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<SwitchDevice> profiles)
    {
        Directory.CreateDirectory(_folder);
        var json = JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
    }
}
