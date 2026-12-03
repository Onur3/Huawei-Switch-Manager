using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class PortEditWindow : Window
{
    private readonly SwitchPort _port;
    private readonly HuaweiCommandBuilder _builder = new();
    public CommandPlan? Plan { get; private set; }

    public PortEditWindow(SwitchPort port)
    {
        InitializeComponent();
        _port = port;
        PortNameText.Text = port.Interface;
        CurrentStateText.Text = $"{port.PhysicalState.ToUpperInvariant()} / {port.ProtocolState.ToUpperInvariant()}";
        CurrentLinkTypeText.Text = Dash(port.LinkType);
        CurrentPvidText.Text = Dash(port.Pvid);
        CurrentVlansText.Text = Dash(port.AllowedVlans);
        CurrentDescriptionText.Text = Dash(port.Description);
        CurrentPoeText.Text = Dash(port.Poe);
        CurrentPoePowerText.Text = Dash(port.PoePower);
        Loaded += (_, _) => ActionCombo.Focus();
    }

    private static string Dash(string value) => string.IsNullOrWhiteSpace(value) ? "—" : value;
    private string? SelectedAction => (ActionCombo.SelectedItem as ComboBoxItem)?.Tag as string;

    private void ActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var action = SelectedAction;
        VlanPanel.Visibility = action is "access" or "trunk" ? Visibility.Visible : Visibility.Collapsed;
        DescriptionPanel.Visibility = action == "description" ? Visibility.Visible : Visibility.Collapsed;
        VlanLabel.Content = LocalizationService.T(action == "access" ? "AccessVlanField" : "TrunkVlanField");
        VlanHelpText.Text = LocalizationService.T(action == "access" ? "AccessVlanHelp" : "TrunkVlanHelp");
        ErrorText.Text = "";
    }

    private void Prepare_Click(object sender, RoutedEventArgs e)
    {
        var name = _port.Interface;
        Plan = SelectedAction switch
        {
            "enable" => _builder.BuildPortEnable(name, true),
            "disable" => _builder.BuildPortEnable(name, false),
            "poe-enable" => _builder.BuildPoe(name, true),
            "poe-disable" => _builder.BuildPoe(name, false),
            "description" => BuildDescription(),
            "access" => BuildAccess(),
            "trunk" => BuildTrunk(),
            _ => ShowError(ActionCombo, "ActionRequired")
        };

        if (Plan != null) DialogResult = true;
    }

    private CommandPlan? BuildDescription()
    {
        var value = DescriptionTextBox.Text.Trim();
        return HuaweiCliResponse.IsSingleCommand(value)
            ? _builder.BuildDescription(_port.Interface, value)
            : ShowError(DescriptionTextBox, "PortDescriptionError");
    }

    private CommandPlan? BuildAccess()
    {
        return int.TryParse(VlanTextBox.Text.Trim(), out var vlan) && vlan is >= 1 and <= 4094
            ? _builder.BuildAccessVlan(_port.Interface, vlan)
            : ShowError(VlanTextBox, "AccessVlanHelp");
    }

    private CommandPlan? BuildTrunk()
    {
        var value = VlanTextBox.Text.Trim();
        return HuaweiCliResponse.IsSingleCommand(value) && Regex.IsMatch(value, @"^[0-9, -]*[0-9][0-9, -]*\z")
            ? _builder.BuildTrunk(_port.Interface, value)
            : ShowError(VlanTextBox, "TrunkVlanError");
    }

    private CommandPlan? ShowError(Control control, string message)
    {
        ErrorText.Text = LocalizationService.T(message);
        control.Focus();
        return null;
    }

    private void FieldChanged(object sender, RoutedEventArgs e)
    {
        if (ErrorText != null) ErrorText.Text = "";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
