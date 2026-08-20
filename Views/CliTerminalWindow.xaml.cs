using System.Windows;
using System.Windows.Input;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class CliTerminalWindow : Window
{
    private readonly HuaweiSshService _ssh;
    private readonly SwitchDevice _device;
    private readonly Func<CommandPlan, Task<bool>> _confirmConfigPlan;

    public CliTerminalWindow(
        HuaweiSshService ssh,
        SwitchDevice device,
        Func<CommandPlan, Task<bool>> confirmConfigPlan)
    {
        InitializeComponent();
        _ssh = ssh;
        _device = device;
        _confirmConfigPlan = confirmConfigPlan;
        DeviceText.Text = $"• {device.Name} • {device.Host}";
        Loaded += (_, _) =>
        {
            TerminalNoteText.Text = LocalizationService.T("TerminalNote");
            CommandTextBox.Focus();
        };
    }

    private async void RunCommand_Click(object sender, RoutedEventArgs e) =>
        await ExecuteCurrentCommandAsync();

    private async void CommandTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await ExecuteCurrentCommandAsync();
        }
    }

    private async Task ExecuteCurrentCommandAsync()
    {
        var command = CommandTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(command))
            return;

        CommandTextBox.Clear();
        Append($"> {command}");

        if (LooksLikeConfigurationCommand(command))
        {
            var plan = new CommandPlan
            {
                Title = "CLI Config Komutu",
                Description = "Bu komut switch konfigürasyonunu değiştirebilir.",
                Commands = [command]
            };

            var executed = await _confirmConfigPlan(plan);
            Append(executed ? "[config komutu onaylandı ve çalıştırıldı]" : "[iptal edildi]");
            return;
        }

        try
        {
            var output = await _ssh.ExecuteAsync(command, 12000);
            Append(output);
        }
        catch (Exception ex)
        {
            Append("[HATA] " + ex.Message);
        }
    }

    private static bool LooksLikeConfigurationCommand(string command)
    {
        var c = command.Trim().ToLowerInvariant();

        // Explicit read-only commands remain direct.
        if (c.StartsWith("display ") || c == "display" ||
            c.StartsWith("ping ") || c.StartsWith("tracert ") ||
            c.StartsWith("dir") || c.StartsWith("pwd"))
            return false;

        return c.StartsWith("system-view") ||
               c.StartsWith("interface ") ||
               c.StartsWith("undo ") ||
               c.StartsWith("shutdown") ||
               c.StartsWith("port ") ||
               c.StartsWith("vlan ") ||
               c.StartsWith("description ") ||
               c.StartsWith("poe ") ||
               c.StartsWith("snmp-agent ") ||
               c.StartsWith("stelnet ") ||
               c.StartsWith("ssh ") ||
               c.StartsWith("local-user ") ||
               c.StartsWith("aaa") ||
               c.StartsWith("web-manager ") ||
               c.StartsWith("save") ||
               c.StartsWith("reset ") ||
               c.StartsWith("delete ") ||
               c.StartsWith("reboot");
    }

    private void Append(string text)
    {
        TerminalTextBox.AppendText(text + Environment.NewLine);
        TerminalTextBox.ScrollToEnd();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
