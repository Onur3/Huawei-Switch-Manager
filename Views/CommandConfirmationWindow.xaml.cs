using System.Windows;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Views;

public partial class CommandConfirmationWindow : Window
{
    public CommandConfirmationWindow(CommandPlan plan, SwitchDevice? device = null)
    {
        InitializeComponent();
        TitleText.Text = plan.Title;
        DescriptionText.Text = plan.Description;
        CommandsTextBox.Text = plan.Preview;
        TargetPanel.Visibility = device == null ? Visibility.Collapsed : Visibility.Visible;
        if (device != null) TargetText.Text = $"{device.Name}  ·  {device.Host}:{device.Port}";
        Loaded += (_, _) => CommandsTextBox.Focus();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
