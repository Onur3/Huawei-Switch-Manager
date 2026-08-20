using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;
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
        ActionCombo.SelectedIndex = 0;
    }

    private static string Dash(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void ActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var action = SelectedAction();
        VlanPanel.Visibility = action is "Access VLAN Ayarla" or "Trunk VLAN Ayarla" ? Visibility.Visible : Visibility.Collapsed;
        DescriptionPanel.Visibility = action == "Açıklama Değiştir" ? Visibility.Visible : Visibility.Collapsed;
        VlanLabel.Text = action == "Access VLAN Ayarla" ? "VLAN ID" : "Allow-pass VLAN listesi (örn. 23 30 40)";
    }

    private string SelectedAction() => (ActionCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";

    private void Prepare_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Plan = SelectedAction() switch
            {
                "Portu Aç" => _builder.BuildPortEnable(_port.Interface, true),
                "Portu Kapat" => _builder.BuildPortEnable(_port.Interface, false),
                "PoE Aç" => _builder.BuildPoe(_port.Interface, true),
                "PoE Kapat" => _builder.BuildPoe(_port.Interface, false),
                "Açıklama Değiştir" => BuildDescription(),
                "Access VLAN Ayarla" => BuildAccess(),
                "Trunk VLAN Ayarla" => BuildTrunk(),
                _ => throw new InvalidOperationException("Geçersiz işlem.")
            };
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Geçersiz Ayar", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private CommandPlan BuildDescription()
    {
        var value = DescriptionTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("Açıklama boş olamaz.");
        return _builder.BuildDescription(_port.Interface, value);
    }

    private CommandPlan BuildAccess()
    {
        if (!int.TryParse(VlanTextBox.Text.Trim(), out var vlan) || vlan < 1 || vlan > 4094)
            throw new InvalidOperationException("VLAN ID 1-4094 arasında olmalıdır.");
        return _builder.BuildAccessVlan(_port.Interface, vlan);
    }

    private CommandPlan BuildTrunk()
    {
        var value = VlanTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("VLAN listesi boş olamaz.");
        if (!Regex.IsMatch(value, @"^[0-9,\-\s]+$"))
            throw new InvalidOperationException("VLAN listesinde yalnızca sayı, boşluk, virgül ve '-' kullanılabilir.");
        return _builder.BuildTrunk(_port.Interface, value);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}
