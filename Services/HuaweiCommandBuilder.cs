using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class HuaweiCommandBuilder
{
    public CommandPlan BuildPortEnable(string portName, bool enable) => new()
    {
        Title = enable ? "Portu Etkinleştir" : "Portu Devre Dışı Bırak",
        Description = $"{portName} için administratively {(enable ? "UP" : "DOWN")} işlemi uygulanacak.",
        Commands =
        [
            "system-view",
            $"interface {portName}",
            enable ? "undo shutdown" : "shutdown",
            "quit",
            "return"
        ]
    };

    public CommandPlan BuildAccessVlan(string portName, int vlanId) => new()
    {
        Title = "Access VLAN Değiştir",
        Description = $"{portName} portu Access olarak ayarlanacak ve PVID VLAN {vlanId} olacak.",
        Commands =
        [
            "system-view",
            $"interface {portName}",
            "port link-type access",
            $"port default vlan {vlanId}",
            "quit",
            "return"
        ]
    };

    public CommandPlan BuildTrunk(string portName, string vlanList) => new()
    {
        Title = "Trunk VLAN Ayarla",
        Description = $"{portName} portu Trunk olarak ayarlanacak. Allow-pass VLAN: {vlanList}",
        Commands =
        [
            "system-view",
            $"interface {portName}",
            "port link-type trunk",
            $"port trunk allow-pass vlan {vlanList}",
            "quit",
            "return"
        ]
    };

    public CommandPlan BuildDescription(string portName, string description) => new()
    {
        Title = "Port Açıklamasını Değiştir",
        Description = $"{portName} açıklaması değiştirilecek.",
        Commands =
        [
            "system-view",
            $"interface {portName}",
            $"description {description}",
            "quit",
            "return"
        ]
    };

    public CommandPlan BuildPoe(string portName, bool enable) => new()
    {
        Title = enable ? "PoE Aç" : "PoE Kapat",
        Description = $"{portName} için PoE {(enable ? "etkinleştirilecek" : "devre dışı bırakılacak")}.",
        Commands =
        [
            "system-view",
            $"interface {portName}",
            enable ? "poe enable" : "undo poe enable",
            "quit",
            "return"
        ]
    };

    public CommandPlan BuildSave() => new()
    {
        Title = "Switch Konfigürasyonunu Kaydet",
        Description = "Running configuration startup configuration olarak kaydedilecek.",
        Commands = ["save"]
    };
}
