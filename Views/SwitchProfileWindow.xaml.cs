using System.Net;
using System.Windows;
using System.Windows.Controls;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class SwitchProfileWindow : Window
{
    private readonly Action<SwitchDevice> _save;
    public SwitchDevice? Device { get; private set; }

    public SwitchProfileWindow(Action<SwitchDevice> save)
    {
        _save = save;
        InitializeComponent();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var host = HostBox.Text.Trim();
        if (name.Length == 0)
        {
            ShowFieldError(NameBox, "DeviceNameError");
            return;
        }

        if (!IPAddress.TryParse(host, out _) && Uri.CheckHostName(host) != UriHostNameType.Dns)
        {
            ShowFieldError(HostBox, "DeviceHostError");
            return;
        }

        if (!int.TryParse(PortBox.Text, out var port) || port is < 1 or > 65535)
        {
            ShowFieldError(PortBox, "DevicePortError");
            return;
        }

        var device = new SwitchDevice { Name = name, Host = host, Port = port };
        try
        {
            _save(device);
        }
        catch (Exception ex)
        {
            ErrorText.Text = $"{LocalizationService.T("ProfileSaveFailed")}\n{ex.Message}";
            return;
        }

        Device = device;
        DialogResult = true;
    }

    private void ShowFieldError(TextBox box, string message)
    {
        ErrorText.Text = LocalizationService.T(message);
        box.Focus();
        box.SelectAll();
    }

    private void FieldChanged(object sender, RoutedEventArgs e)
    {
        if (ErrorText != null) ErrorText.Text = "";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
