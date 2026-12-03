using System.Windows;
using System.Windows.Controls;

namespace HuaweiSwitchManager.Views;

public partial class DecisionWindow : Window
{
    public DecisionWindow(string title, string message, string action, string? fingerprint = null)
    {
        InitializeComponent();
        Title = title;
        HeadingText.Text = title;
        MessageText.Text = message;
        ApproveButton.Content = action;
        if (fingerprint != null)
        {
            FingerprintBox.Text = fingerprint;
            FingerprintPanel.Visibility = Visibility.Visible;
            ApproveButton.Style = (Style)FindResource("PrimaryButton");
        }
        Loaded += (_, _) => CancelButton.Focus();
    }

    private void Approve_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
