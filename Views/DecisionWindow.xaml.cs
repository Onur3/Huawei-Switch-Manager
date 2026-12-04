using System.Windows;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class DecisionWindow : Window
{
    private bool _declined;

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

    internal static void Notify(Window owner, string message, string title)
    {
        var dialog = new DecisionWindow(title, message, LocalizationService.T("OkLabel")) { Owner = owner };
        dialog.CancelButton.Visibility = Visibility.Collapsed;
        dialog.ApproveButton.Style = (Style)dialog.FindResource("PrimaryButton");
        dialog.ApproveButton.IsDefault = true;
        dialog.ApproveButton.IsCancel = true;
        dialog.Loaded += (_, _) => dialog.ApproveButton.Focus();
        dialog.ShowDialog();
    }

    internal static MessageBoxResult AskToSave(Window owner, string message, string title)
    {
        var dialog = new DecisionWindow(title, message, LocalizationService.T("SaveLabel")) { Owner = owner };
        dialog.DeclineButton.Visibility = Visibility.Visible;
        dialog.ApproveButton.Style = (Style)dialog.FindResource("PrimaryButton");
        return dialog.ShowDialog() == true ? MessageBoxResult.Yes
            : dialog._declined ? MessageBoxResult.No : MessageBoxResult.Cancel;
    }

    private void Decline_Click(object sender, RoutedEventArgs e)
    {
        _declined = true;
        DialogResult = false;
    }

    private void Approve_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
