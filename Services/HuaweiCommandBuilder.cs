using HuaweiSwitchManager.Models;
using static HuaweiSwitchManager.Services.LocalizationService;

namespace HuaweiSwitchManager.Services;

public class HuaweiCommandBuilder
{
    public CommandPlan BuildPortEnable(string portName, bool enable) => new()
    {
        Title = T(enable ? "EnablePortPlan" : "DisablePortPlan"),
        Description = Format(enable ? "EnablePortPlanHelp" : "DisablePortPlanHelp", portName),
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
        Title = T("AccessVlanPlan"),
        Description = Format("AccessVlanPlanHelp", portName, vlanId),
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
        Title = T("TrunkVlanPlan"),
        Description = Format("TrunkVlanPlanHelp", portName, vlanList),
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
        Title = T("DescriptionPlan"),
        Description = Format("DescriptionPlanHelp", portName),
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
        Title = T(enable ? "EnablePoePlan" : "DisablePoePlan"),
        Description = Format(enable ? "EnablePoePlanHelp" : "DisablePoePlanHelp", portName),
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
        Title = T("SavePlanTitle"),
        Description = T("SavePlanHelp"),
        Commands = ["save"]
    };
}
