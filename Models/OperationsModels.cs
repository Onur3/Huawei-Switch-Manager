using System.Text.Json.Serialization;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Models;

public class SwitchHealthSnapshot
{
    public string DeviceName { get; set; } = "";
    public DateTime Time { get; set; } = DateTime.Now;

    public string Uptime { get; set; } = "-";
    public string Cpu { get; set; } = "-";
    public string Memory { get; set; } = "-";
    public string Temperature { get; set; } = "-";

    public int TotalPorts { get; set; }
    public int UpPorts { get; set; }
    public int DownPorts { get; set; }
    public int ErrorPorts { get; set; }
    public int PoeFaults { get; set; }

    public bool SshEnabled { get; set; }
    public bool WebManagerEnabled { get; set; }
    public bool SnmpEnabled { get; set; }
    public bool TelnetDetected { get; set; }

    public int SecurityWarnings { get; set; }
    public int HealthScore { get; set; } = 100;
    public string HealthLabel => LocalizationService.HealthRating(HealthScore);
}

public class NetworkDeviceInfo
{
    public string IpAddress { get; set; } = "";
    public string MacAddress { get; set; } = "";
    public string Vlan { get; set; } = "";
    public string Interface { get; set; } = "";
    public string MacPort { get; set; } = "";
    public string NeighborName { get; set; } = "";
    public string NeighborPort { get; set; } = "";
    public string Source { get; set; } = "";
}

public class InterfaceHealthInfo
{
    public string Interface { get; set; } = "";
    public string State { get; set; } = "";
    public string Speed { get; set; } = "";
    public string Duplex { get; set; } = "";
    public string InputRate { get; set; } = "";
    public string OutputRate { get; set; } = "";
    public long InputErrors { get; set; }
    public long OutputErrors { get; set; }
    public long CrcErrors { get; set; }
    public long Discards { get; set; }
    public string Health { get; set; } = "OK";
    public string HealthText => LocalizationService.T(Health switch
    {
        "Warning" => "SeverityWarning",
        "No detail" => "PortHealthNoDetail",
        _ => "PortHealthOk"
    });
}

public class SecurityFinding
{
    public string Severity { get; set; } = "Info";
    public string SeverityText => LocalizationService.T($"Severity{Severity}");
    public string Category { get; set; } = "";
    public string Finding { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public class StpPortInfo
{
    public string Interface { get; set; } = "";
    public string Role { get; set; } = "";
    public string State { get; set; } = "";
    public string Protection { get; set; } = "";
}

public class EthTrunkInfo
{
    public string Trunk { get; set; } = "";
    public string Mode { get; set; } = "";
    public string Member { get; set; } = "";
    public string Status { get; set; } = "";
}

public class AuditEntry
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string SwitchName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Action { get; set; } = "";
    public string Commands { get; set; } = "";
    public string Result { get; set; } = "";
    public bool ConfigChanged { get; set; }
    public bool Saved { get; set; }

    private static readonly string[] ActionKeys =
    [
        "EnablePortPlan", "DisablePortPlan", "AccessVlanPlan", "TrunkVlanPlan",
        "DescriptionPlan", "EnablePoePlan", "DisablePoePlan", "SavePlanTitle",
        "ConfirmCli", "BackupTitle"
    ];

    private static readonly string[] ResultKeys =
        ["CommandSucceeded", "CommandUnverified", "ConfigSaved", "SaveUnverified", "Success"];

    [JsonIgnore]
    public string ActionText => Action switch
    {
        "Config Save" => LocalizationService.T("SavePlanTitle"),
        "Config Backup" => LocalizationService.T("BackupTitle"),
        "CLI Config Komutu" => LocalizationService.T("ConfirmCli"),
        _ => LocalizationService.TranslateStoredText(Action, ActionKeys)
    };

    [JsonIgnore]
    public string ResultText => LocalizationService.TranslateStoredText(Result, ResultKeys);

    public string TimeText => Time.ToString("dd.MM.yyyy HH:mm:ss");
}
