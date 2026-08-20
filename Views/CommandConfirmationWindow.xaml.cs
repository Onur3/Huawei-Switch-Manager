using System.Windows;
using System.Windows.Input;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Views;

public partial class CommandConfirmationWindow : Window
{
    public CommandConfirmationWindow(CommandPlan plan)
    {
        InitializeComponent();
        TitleText.Text = plan.Title;
        DescriptionText.Text = plan.Description;
        CommandsTextBox.Text = plan.Preview;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
