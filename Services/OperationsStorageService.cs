using System.IO;
using System.Text.Json;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class OperationsStorageService
{
    private readonly string _root =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HuaweiSwitchManager");

    public string BackupFolder
    {
        get
        {
            var path = Path.Combine(_root, "Backups");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private string AuditPath => Path.Combine(_root, "audit.jsonl");

    public void WriteAudit(AuditEntry entry)
    {
        Directory.CreateDirectory(_root);
        File.AppendAllText(AuditPath, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    public List<AuditEntry> ReadAudit(int max = 500)
    {
        if (!File.Exists(AuditPath))
            return [];

        return File.ReadLines(AuditPath)
            .Reverse()
            .Take(max)
            .Select(line =>
            {
                try { return JsonSerializer.Deserialize<AuditEntry>(line); }
                catch { return null; }
            })
            .Where(x => x != null)
            .Cast<AuditEntry>()
            .ToList();
    }

    public string SaveConfigBackup(string switchName, string host, string config)
    {
        var safe = string.Concat(switchName.Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        var name = $"{safe}_{host.Replace('.', '-')}_{DateTime.Now:yyyyMMdd_HHmmss}.cfg.txt";
        var path = Path.Combine(BackupFolder, name);
        File.WriteAllText(path, config);
        return path;
    }

    public static string BuildSimpleDiff(string before, string after)
    {
        var a = before.Replace("\r", "").Split('\n');
        var b = after.Replace("\r", "").Split('\n');

        var removed = a.Except(b).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        var added = b.Except(a).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();

        var result = new List<string>();
        result.Add($"=== {LocalizationService.T("DiffRemoved")} ===");
        result.AddRange(removed.Select(x => "- " + x));
        result.Add("");
        result.Add($"=== {LocalizationService.T("DiffAdded")} ===");
        result.AddRange(added.Select(x => "+ " + x));

        return string.Join(Environment.NewLine, result);
    }
}
