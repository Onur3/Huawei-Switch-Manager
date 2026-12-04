using System.Windows;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class CredentialsWindow : Window
{
    public SwitchCredentials? Credentials { get; private set; }
    public bool SaveCredential => SaveCredentialCheckBox.IsChecked == true;

    public CredentialsWindow(SwitchDevice device, SwitchCredentials? existing = null, bool allowRemember = true)
    {
        InitializeComponent();
        SaveCredentialCheckBox.IsChecked = allowRemember && device.SaveCredentials;
        RememberPanel.Visibility = allowRemember ? Visibility.Visible : Visibility.Collapsed;
        DeviceText.Text = $"{device.Name}  ·  {device.Host}:{device.Port}";
        if (existing != null)
        {
            UsernameTextBox.Text = existing.Username;
            PasswordBox.Password = existing.Password;
        }

        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(UsernameTextBox.Text)) UsernameTextBox.Focus();
            else PasswordBox.Focus();
        };
    }

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(UsernameTextBox.Text))
        {
            ErrorText.Text = LocalizationService.T("UsernameRequired");
            UsernameTextBox.Focus();
            return;
        }

        if (string.IsNullOrEmpty(PasswordBox.Password))
        {
            ErrorText.Text = LocalizationService.T("PasswordRequired");
            PasswordBox.Focus();
            return;
        }

        Credentials = new SwitchCredentials
        {
            Username = UsernameTextBox.Text.Trim(),
            Password = PasswordBox.Password
        };
        DialogResult = true;
    }

    private void FieldChanged(object sender, RoutedEventArgs e)
    {
        if (ErrorText != null) ErrorText.Text = "";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
