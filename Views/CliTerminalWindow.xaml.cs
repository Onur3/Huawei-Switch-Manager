using System.Windows;
using System.Windows.Input;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class CliTerminalWindow : Window
{
    private readonly HuaweiSshService _ssh;
    private readonly Func<Task<bool>> _saveConfiguration;
    private bool _executing;
    private readonly Func<CommandPlan, Task<bool>> _confirmConfigPlan;

    public CliTerminalWindow(
        HuaweiSshService ssh,
        SwitchDevice device,
        Func<CommandPlan, Task<bool>> confirmConfigPlan,
        Func<Task<bool>> saveConfiguration)
    {
        InitializeComponent();
        _ssh = ssh;
        _saveConfiguration = saveConfiguration;
        _confirmConfigPlan = confirmConfigPlan;
        Closing += (_, e) => e.Cancel = _executing;
        DeviceText.Text = $"• {device.Name} • {device.Host}";
        Loaded += (_, _) =>
        {
            TerminalNoteText.Text = LocalizationService.T("TerminalNote");
            RunCommandButton.Content = LocalizationService.T("RunCommand");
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
        var input = CommandTextBox.Text;
        if (string.IsNullOrWhiteSpace(input) || !RunCommandButton.IsEnabled) return;
        if (!HuaweiCliResponse.IsSingleCommand(input))
        {
            Append(LocalizationService.T("SingleCliCommand"));
            return;
        }

        var command = input.Trim();
        CommandTextBox.Clear();
        _executing = true;
        RunCommandButton.IsEnabled = false;
        CommandTextBox.IsEnabled = false;
        try
        {
            if (command.Equals("save", StringComparison.OrdinalIgnoreCase))
            {
                var saved = await _saveConfiguration();
                Append(LocalizationService.T(saved ? "ConfigSaved" : "CommandNotCompleted"));
            }
            else if (HuaweiCliResponse.IsReadOnly(command))
            {
                Append($"> {command}");
                var output = await _ssh.ExecuteAsync(command, 30000);
                Append(output);
            }
            else
            {
                var plan = new CommandPlan
                {
                    Title = LocalizationService.T("ConfirmCli"),
                    Description = LocalizationService.T("ConfirmCliBody"),
                    Commands = [command],
                    LogCommands = false
                };
                var executed = await _confirmConfigPlan(plan);
                Append(LocalizationService.T(executed ? "CommandSucceeded" : "CommandNotCompleted"));
            }
        }
        catch (Exception ex)
        {
            Append(ex.Message);
        }
        finally
        {
            _executing = false;
            RunCommandButton.IsEnabled = _ssh.IsConnected;
            CommandTextBox.IsEnabled = _ssh.IsConnected;
            CommandTextBox.Focus();
        }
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
