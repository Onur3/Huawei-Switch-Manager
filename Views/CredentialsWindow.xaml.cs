using System.Windows;
using System.Windows.Input;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Views;

public partial class CredentialsWindow : Window
{
    private readonly SwitchDevice _device;
    public SwitchCredentials? Credentials { get; private set; }
    public bool SaveCredential => SaveCredentialCheckBox.IsChecked == true;

    public CredentialsWindow(SwitchDevice device, SwitchCredentials? existing = null)
    {
        InitializeComponent();
        _device = device;
        DeviceText.Text = $"{device.Name}  •  {device.Host}:{device.Port}";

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

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(UsernameTextBox.Text) || string.IsNullOrEmpty(PasswordBox.Password))
        {
            MessageBox.Show("Kullanıcı adı ve parola gerekli.", "Eksik Bilgi",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Credentials = new SwitchCredentials
        {
            Username = UsernameTextBox.Text.Trim(),
            Password = PasswordBox.Password
        };

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
