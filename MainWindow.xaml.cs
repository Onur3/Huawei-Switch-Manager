using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;
using HuaweiSwitchManager.Views;

namespace HuaweiSwitchManager;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<SwitchDevice> _switches = new();
    private readonly ObservableCollection<SwitchPort> _ports = new();

    private readonly HuaweiSshService _ssh = new();
    private readonly HuaweiParserService _parser = new();
    private readonly HuaweiCommandBuilder _commands = new();
    private readonly PortTelemetryService _portTelemetry = new();
    private readonly WindowsCredentialVault _credentialVault = new();
    private readonly SwitchProfileStore _profileStore = new();
    private readonly OperationsStorageService _operationsStorage = new();
    private readonly SwitchQueryCache _readCache = new();

    private SwitchDevice? _activeDevice;
    private string _activeUsername = "";
    private bool _configDirty;
    private bool _ignoreSelectionEvent;
    private bool _allowClose;
    private bool _closingFlow;

    public MainWindow()
    {
        InitializeComponent();

        SwitchList.ItemsSource = _switches;
        PortsGrid.ItemsSource = _ports;
        PhysicalPortsItems.ItemsSource = _ports;
        LocalizationService.LanguageChanged += ApplyLanguage;
        SelectLanguageInUi();
        ApplyLanguage();

        foreach (var profile in _profileStore.Load())
            _switches.Add(profile);

        if (_switches.Count == 0)
        {
            _switches.Add(new SwitchDevice
            {
                Name = "SW04 - Örme",
                Host = "10.100.23.14",
                Port = 22,
                SaveCredentials = true
            });
            _profileStore.Save(_switches);
        }
    }

    private void SelectLanguageInUi()
    {
        var target = LocalizationService.Language.Equals("en", StringComparison.OrdinalIgnoreCase)
            ? "EN"
            : "TR";

        foreach (var item in LanguageComboBox.Items.OfType<System.Windows.Controls.ComboBoxItem>())
            item.IsSelected = string.Equals(item.Content?.ToString(), target, StringComparison.OrdinalIgnoreCase);
    }

    private void LanguageComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded || LanguageComboBox.SelectedItem is not System.Windows.Controls.ComboBoxItem item)
            return;

        LocalizationService.SetLanguage(item.Content?.ToString()?.Equals("EN", StringComparison.OrdinalIgnoreCase) == true
            ? "en"
            : "tr");
    }

    private void ApplyLanguage()
    {
        HeaderTitle.Text = _activeDevice == null
            ? LocalizationService.T("SelectSwitch")
            : $"{_activeDevice.Name}  •  {_activeDevice.Host}";

        if (!_ssh.IsConnected)
            ConnectionStatusText.Text = LocalizationService.T("NoConnection");

        RefreshButton.Content = LocalizationService.T("RefreshPorts");
        DiagnosticsButton.Content = LocalizationService.T("System");
        OperationsButton.Content = LocalizationService.T("Operations");
        SaveConfigButton.Content = LocalizationService.T("SaveConfig");
        CliButton.Content = LocalizationService.T("Cli");

        SwitchesTitleText.Text = LocalizationService.T("Switches");
        DevicesLabelText.Text = LocalizationService.T("Devices");
        AddSwitchButton.Content = LocalizationService.T("AddSwitch");
        ForgetCredentialButton.Content = LocalizationService.T("ForgetLogin");
        DeleteSwitchButton.Content = LocalizationService.T("Delete");

        TotalPortLabelText.Text = LocalizationService.T("TotalPort");
        PortUpLabelText.Text = LocalizationService.T("PortUp");
        PortDownLabelText.Text = LocalizationService.T("PortDown");
        SessionLabelText.Text = LocalizationService.T("Session");

        PortsTitleText.Text = LocalizationService.T("Ports");
        PortsSubText.Text = LocalizationService.T("PortSub");
        DoubleClickText.Text = LocalizationService.T("DoubleClickEdit");
        FrontPanelTitleText.Text = LocalizationService.T("FrontPanel");
        FrontPanelSubText.Text = LocalizationService.T("FrontPanelSub");
        SelectedPortLabelText.Text = LocalizationService.T("SelectedPort");
        EditSelectedPortButton.Content = LocalizationService.T("Edit");
        SelectedStateLabelText.Text = LocalizationService.T("State");
        SelectedDescriptionLabelText.Text = LocalizationService.T("Description");
        CliActivityLabelText.Text = LocalizationService.T("CliActivity");
        ClearCliButton.Content = LocalizationService.T("Clear");

        UpdateGridHeaders();
    }

    private void UpdateGridHeaders()
    {
        if (PortsGrid.Columns.Count < 9) return;
        if (LocalizationService.Language == "en")
        {
            PortsGrid.Columns[0].Header = "Port";
            PortsGrid.Columns[1].Header = "PHY";
            PortsGrid.Columns[2].Header = "Protocol";
            PortsGrid.Columns[3].Header = "Type";
            PortsGrid.Columns[4].Header = "PVID";
            PortsGrid.Columns[5].Header = "Allowed VLANs";
            PortsGrid.Columns[6].Header = "PoE";
            PortsGrid.Columns[7].Header = "Power";
            PortsGrid.Columns[8].Header = "Description";
        }
        else
        {
            PortsGrid.Columns[0].Header = "Port";
            PortsGrid.Columns[1].Header = "PHY";
            PortsGrid.Columns[2].Header = "Protocol";
            PortsGrid.Columns[3].Header = "Tip";
            PortsGrid.Columns[4].Header = "PVID";
            PortsGrid.Columns[5].Header = "Allowed VLANs";
            PortsGrid.Columns[6].Header = "PoE";
            PortsGrid.Columns[7].Header = "Güç";
            PortsGrid.Columns[8].Header = "Açıklama";
        }
    }

    private async void SwitchList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_ignoreSelectionEvent) return;
        if (SwitchList.SelectedItem is not SwitchDevice selected) return;

        await SwitchToDeviceAsync(selected);
    }

    private async Task SwitchToDeviceAsync(SwitchDevice selected)
    {
        if (_activeDevice != null && _configDirty)
        {
            var result = MessageBox.Show(
                $"{_activeDevice.Name} üzerinde kaydedilmemiş konfigürasyon değişiklikleri var.\n\nSwitch değiştirmeden önce kaydetmek ister misiniz?",
                "Konfigürasyon Kaydı",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Cancel)
            {
                RestoreSelection();
                return;
            }

            if (result == MessageBoxResult.Yes)
            {
                var saved = await SaveConfigWithConfirmationAsync();
                if (!saved)
                {
                    RestoreSelection();
                    return;
                }
            }
        }

        _ssh.Disconnect();
        _readCache.Clear();
        ResetSessionUi();

        SwitchCredentials? credentials = null;
        bool saveCredential = selected.SaveCredentials;

        if (selected.SaveCredentials)
            credentials = _credentialVault.Read(selected);

        if (credentials == null)
        {
            var credentialsWindow = new CredentialsWindow(selected) { Owner = this };
            if (credentialsWindow.ShowDialog() != true || credentialsWindow.Credentials == null)
            {
                RestoreSelection();
                return;
            }

            credentials = credentialsWindow.Credentials;
            saveCredential = credentialsWindow.SaveCredential;
            selected.SaveCredentials = saveCredential;

            if (saveCredential)
                _credentialVault.Save(selected, credentials.Username, credentials.Password);
            else
                _credentialVault.Delete(selected);

            _profileStore.Save(_switches);
        }

        try
        {
            SetBusy(true, selected.Name + " switchine bağlanılıyor...");
            SetConnection(false, "Bağlanıyor...");

            await _ssh.ConnectAsync(selected, credentials);

            _activeDevice = selected;
            _activeUsername = credentials.Username;

            HeaderTitle.Text = $"{selected.Name}  •  {selected.Host}";
            SessionUserText.Text = _activeUsername;
            SetConnection(true, "SSH bağlantısı aktif");

            RefreshButton.IsEnabled = true;
            SaveConfigButton.IsEnabled = true;
            DiagnosticsButton.IsEnabled = true;
            CliButton.IsEnabled = true;
            OperationsButton.IsEnabled = true;

            await RefreshAllAsync();
        }
        catch (Exception ex)
        {
            _ssh.Disconnect();
            _activeDevice = null;
            _activeUsername = "";
            SetConnection(false, "Bağlantı başarısız");

            if (selected.SaveCredentials)
            {
                try { _credentialVault.Delete(selected); } catch { }
            }

            MessageBox.Show(
                ex.Message + "\n\nKayıtlı credential varsa güvenlik için kaldırıldı. Bir sonraki bağlantıda yeniden sorulacak.",
                "SSH Bağlantı Hatası",
                MessageBoxButton.OK, MessageBoxImage.Error);

            RestoreSelection();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RestoreSelection()
    {
        _ignoreSelectionEvent = true;
        SwitchList.SelectedItem = _activeDevice;
        _ignoreSelectionEvent = false;
    }

    private async Task RefreshAllAsync()
    {
        if (!_ssh.IsConnected) return;

        try
        {
            // The port table is the primary screen, so it is intentionally loaded as a
            // complete snapshot. Secondary screens remain lazy-loaded/cached.
            SetBusy(true, "Port durumları okunuyor...");

            var brief = await _readCache.GetOrCreateAsync(
                "display interface brief",
                TimeSpan.FromSeconds(10),
                () => _ssh.ExecuteAsync("display interface brief", 8000),
                forceRefresh: true);

            var ports = _parser.ParseInterfaceBrief(brief);

            SetBusy(true, "VLAN bilgileri okunuyor...");
            var vlan = await _readCache.GetOrCreateAsync(
                "display port vlan",
                TimeSpan.FromSeconds(30),
                () => _ssh.ExecuteAsync("display port vlan", 9000),
                forceRefresh: true);
            _parser.MergePortVlanInfo(ports, vlan);

            SetBusy(true, "Port açıklamaları okunuyor...");
            var descriptions = await _readCache.GetOrCreateAsync(
                "display interface description",
                TimeSpan.FromSeconds(60),
                () => _ssh.ExecuteAsync("display interface description", 9000),
                forceRefresh: true);
            _parser.MergeInterfaceDescriptions(ports, descriptions);

            SetBusy(true, "PoE durumları okunuyor...");
            var poeState = await _readCache.GetOrCreateAsync(
                "display poe power-state",
                TimeSpan.FromSeconds(30),
                () => _ssh.ExecuteAsync("display poe power-state", 10000),
                forceRefresh: true);
            _parser.MergePoeState(ports, poeState);

            SetBusy(true, "PoE güç değerleri okunuyor...");
            var poePower = await _readCache.GetOrCreateAsync(
                "display poe power",
                TimeSpan.FromSeconds(20),
                () => _ssh.ExecuteAsync("display poe power", 10000),
                forceRefresh: true);
            _parser.MergePoePower(ports, poePower);

            // Populate the ObservableCollection only after the entire snapshot has
            // been enriched. No DataGrid.Items.Refresh() is required and therefore
            // no refresh-while-editing InvalidOperationException can occur.
            _ports.Clear();
            foreach (var port in ports)
                _ports.Add(port);

            TotalPortsText.Text = _ports.Count.ToString();
            UpPortsText.Text = _ports.Count(x => x.IsUp).ToString();
            DownPortsText.Text = _ports.Count(x => !x.IsUp).ToString();

            AppendOutput("display interface brief", brief);
            AppendOutput("display port vlan", vlan);
            AppendOutput("display interface description", descriptions);
            AppendOutput("display poe power-state", poeState);
            AppendOutput("display poe power", poePower);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Port Bilgileri Okuma Hatası",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void PortsGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (PortsGrid.SelectedItem is SwitchPort port)
            ShowSelectedPort(port);
        else
            ClearSelectedPort();
    }

    private void PhysicalPort_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button ||
            button.Tag is not SwitchPort port)
            return;

        PortsGrid.SelectedItem = port;
        PortsGrid.ScrollIntoView(port);
        ShowSelectedPort(port);
    }

    private async void EditSelectedPort_Click(object sender, RoutedEventArgs e)
    {
        if (PortsGrid.SelectedItem is not SwitchPort port || !_ssh.IsConnected)
            return;

        await OpenPortEditorAsync(port);
    }

    private void ShowSelectedPort(SwitchPort port)
    {
        SelectedPortNameText.Text = port.Interface;
        SelectedPortStateText.Text = $"{port.PhysicalState.ToUpperInvariant()} / {port.ProtocolState.ToUpperInvariant()}";
        SelectedPortPvidText.Text = string.IsNullOrWhiteSpace(port.Pvid) ? "-" : port.Pvid;
        SelectedPortPoeText.Text = string.IsNullOrWhiteSpace(port.Poe) ? "-" : port.Poe;
        SelectedPortDescriptionText.Text = string.IsNullOrWhiteSpace(port.Description) ? "-" : port.Description;
        EditSelectedPortButton.IsEnabled = _ssh.IsConnected;
    }

    private void ClearSelectedPort()
    {
        SelectedPortNameText.Text = "Port seçilmedi";
        SelectedPortStateText.Text = "-";
        SelectedPortPvidText.Text = "-";
        SelectedPortPoeText.Text = "-";
        SelectedPortDescriptionText.Text = "-";
        EditSelectedPortButton.IsEnabled = false;
    }

    private async Task OpenPortEditorAsync(SwitchPort port)
    {
        var editor = new PortEditWindow(port) { Owner = this };
        if (editor.ShowDialog() != true || editor.Plan == null)
            return;

        await ExecuteConfigurationPlanAsync(editor.Plan);
    }

    private async void PortsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PortsGrid.SelectedItem is not SwitchPort port || !_ssh.IsConnected)
            return;

        await OpenPortEditorAsync(port);
    }

    private async Task<bool> ExecuteConfigurationPlanAsync(CommandPlan plan)
    {
        var confirm = new CommandConfirmationWindow(plan) { Owner = this };
        if (confirm.ShowDialog() != true)
            return false;

        try
        {
            SetBusy(true, plan.Title + " uygulanıyor...");
            var output = await _ssh.ExecuteSequenceAsync(plan.Commands);
            AppendOutput(plan.Title, output);
            _configDirty = true;

            _operationsStorage.WriteAudit(new AuditEntry
            {
                SwitchName = _activeDevice?.Name ?? "-",
                Username = _activeUsername,
                Action = plan.Title,
                Commands = plan.Preview,
                Result = "Başarılı",
                ConfigChanged = true,
                Saved = false
            });

            _readCache.Clear();

            MessageBox.Show(
                "Komutlar switch üzerinde çalıştırıldı.\n\nDeğişiklikler henüz startup config'e kaydedilmemiş olabilir.",
                "İşlem Tamamlandı",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await RefreshAllAsync();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Komut Çalıştırma Hatası",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) =>
        await RefreshAllAsync();

    private async void SaveConfigButton_Click(object sender, RoutedEventArgs e) =>
        await SaveConfigWithConfirmationAsync();

    private async Task<bool> SaveConfigWithConfirmationAsync()
    {
        if (!_ssh.IsConnected)
            return false;

        var plan = _commands.BuildSave();
        var confirm = new CommandConfirmationWindow(plan) { Owner = this };
        if (confirm.ShowDialog() != true)
            return false;

        try
        {
            SetBusy(true, "Switch konfigürasyonu kaydediliyor...");

            // Huawei "save" may ask for interactive confirmation.
            // We first issue save; if the device expects confirmation, send 'y'.
            var first = await _ssh.ExecuteAsync("save", 10000);
            AppendOutput("save", first);

            if (first.Contains("[Y/N]", StringComparison.OrdinalIgnoreCase) ||
                first.Contains("continue", StringComparison.OrdinalIgnoreCase) ||
                first.Contains("Are you sure", StringComparison.OrdinalIgnoreCase))
            {
                var second = await _ssh.ExecuteAsync("y", 12000);
                AppendOutput("save confirmation", second);
            }

            _configDirty = false;
            _readCache.Clear();

            _operationsStorage.WriteAudit(new AuditEntry
            {
                SwitchName = _activeDevice?.Name ?? "-",
                Username = _activeUsername,
                Action = "Config Save",
                Commands = "save",
                Result = "Başarılı",
                ConfigChanged = true,
                Saved = true
            });

            MessageBox.Show("Switch konfigürasyonu kaydedildi.",
                "Config Kaydı", MessageBoxButton.OK, MessageBoxImage.Information);

            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Config Kaydetme Hatası",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void AddSwitch_Click(object sender, RoutedEventArgs e)
    {
        // Lightweight input form without storing any credentials.
        var dialog = new Window
        {
            Title = "Switch Ekle",
            Width = 420,
            Height = 320,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            Background = (Brush)FindResource("BgBrush"),
            Foreground = (Brush)FindResource("TextPrimaryBrush")
        };

        var grid = new System.Windows.Controls.Grid { Margin = new Thickness(22) };
        for (int i = 0; i < 8; i++)
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });

        var nameLabel = new System.Windows.Controls.TextBlock { Text = "Switch adı", Margin = new Thickness(0,0,0,6) };
        var nameBox = new System.Windows.Controls.TextBox { Height = 36, Margin = new Thickness(0,0,0,12) };
        var ipLabel = new System.Windows.Controls.TextBlock { Text = "IP adresi", Margin = new Thickness(0,0,0,6) };
        var ipBox = new System.Windows.Controls.TextBox { Height = 36, Margin = new Thickness(0,0,0,12) };
        var portLabel = new System.Windows.Controls.TextBlock { Text = "SSH port", Margin = new Thickness(0,0,0,6) };
        var portBox = new System.Windows.Controls.TextBox { Height = 36, Text = "22", Margin = new Thickness(0,0,0,18) };
        var button = new System.Windows.Controls.Button
        {
            Content = "Ekle",
            Width = 100,
            Height = 36,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)FindResource("PrimaryButton")
        };

        System.Windows.Controls.Grid.SetRow(nameLabel,0);
        System.Windows.Controls.Grid.SetRow(nameBox,1);
        System.Windows.Controls.Grid.SetRow(ipLabel,2);
        System.Windows.Controls.Grid.SetRow(ipBox,3);
        System.Windows.Controls.Grid.SetRow(portLabel,4);
        System.Windows.Controls.Grid.SetRow(portBox,5);
        System.Windows.Controls.Grid.SetRow(button,6);

        grid.Children.Add(nameLabel); grid.Children.Add(nameBox);
        grid.Children.Add(ipLabel); grid.Children.Add(ipBox);
        grid.Children.Add(portLabel); grid.Children.Add(portBox);
        grid.Children.Add(button);

        button.Click += (_, _) =>
        {
            if (!int.TryParse(portBox.Text, out var port) || string.IsNullOrWhiteSpace(nameBox.Text) || string.IsNullOrWhiteSpace(ipBox.Text))
            {
                MessageBox.Show("Switch adı, IP ve geçerli SSH portu girin.");
                return;
            }

            _switches.Add(new SwitchDevice
            {
                Name = nameBox.Text.Trim(),
                Host = ipBox.Text.Trim(),
                Port = port,
                SaveCredentials = true
            });
            _profileStore.Save(_switches);

            dialog.DialogResult = true;
            dialog.Close();
        };

        dialog.Content = grid;
        dialog.ShowDialog();
    }

    private void ForgetCredential_Click(object sender, RoutedEventArgs e)
    {
        if (SwitchList.SelectedItem is not SwitchDevice device)
            return;

        try
        {
            _credentialVault.Delete(device);
            device.SaveCredentials = false;
            _profileStore.Save(_switches);

            MessageBox.Show(
                $"{device.Name} için Windows Credential Manager kaydı kaldırıldı. Bir sonraki bağlantıda kullanıcı adı/parola yeniden sorulacak.",
                "Credential Kaldırıldı",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Credential Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void DeleteSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (SwitchList.SelectedItem is not SwitchDevice device)
            return;

        bool isActive = ReferenceEquals(device, _activeDevice);

        var confirmText = isActive
            ? string.Format(LocalizationService.T("DeleteActiveSwitchConfirm"), device.Name)
            : string.Format(LocalizationService.T("DeleteSwitchConfirm"), device.Name);

        if (MessageBox.Show(
                confirmText,
                LocalizationService.T("DeleteSwitchTitle"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            // If the switch being deleted is the active connection, handle pending
            // configuration first and then close the SSH session automatically.
            if (isActive)
            {
                if (_configDirty)
                {
                    var saveResult = MessageBox.Show(
                        string.Format(LocalizationService.T("UnsavedBeforeDelete"), device.Name),
                        LocalizationService.T("DeleteSwitchTitle"),
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Warning);

                    if (saveResult == MessageBoxResult.Cancel)
                        return;

                    if (saveResult == MessageBoxResult.Yes)
                    {
                        var saved = await SaveConfigWithConfirmationAsync();
                        if (!saved)
                            return;
                    }
                }

                _ssh.Disconnect();
                _readCache.Clear();
                _activeDevice = null;
                _activeUsername = "";
                _configDirty = false;
                ResetSessionUi();
            }

            try { _credentialVault.Delete(device); } catch { }

            // Suppress SelectionChanged while the collection changes so deletion
            // never starts a connection to another switch automatically.
            _ignoreSelectionEvent = true;
            try
            {
                if (ReferenceEquals(SwitchList.SelectedItem, device))
                    SwitchList.SelectedItem = null;

                _switches.Remove(device);
                _profileStore.Save(_switches);
            }
            finally
            {
                _ignoreSelectionEvent = false;
            }

            HeaderTitle.Text = LocalizationService.T("SelectSwitch");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"{LocalizationService.T("DeleteFailed")}\n\n{ex.Message}",
                LocalizationService.T("DeleteSwitchTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        // A second Close() while WPF is already processing Closing throws
        // InvalidOperationException. Allow the queued second close to pass through.
        if (_allowClose)
        {
            _ssh.Dispose();
            return;
        }

        // Prevent repeated close clicks while the async save/prompt flow is running.
        if (_closingFlow)
        {
            e.Cancel = true;
            return;
        }

        // No active SSH session: let the original Closing event complete naturally.
        if (!_ssh.IsConnected || _activeDevice == null)
        {
            _ssh.Dispose();
            return;
        }

        // Cancel the original close first. Any async work happens after WPF has
        // completely left the original Closing event.
        e.Cancel = true;
        _closingFlow = true;

        try
        {
            var result = MessageBox.Show(
                $"{_activeDevice.Name} için switch konfigürasyonunu çıkmadan önce kaydetmek istiyor musunuz?",
                "Programdan Çıkış",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Cancel)
                return;

            if (result == MessageBoxResult.Yes)
            {
                var saved = await SaveConfigWithConfirmationAsync();
                if (!saved)
                    return;
            }

            _ssh.Dispose();
            _allowClose = true;

            // Queue Close after this async Closing continuation has returned.
            // This avoids "Window is closing" re-entrancy.
            Dispatcher.BeginInvoke(new Action(Close));
        }
        finally
        {
            if (!_allowClose)
                _closingFlow = false;
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OperationsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_ssh.IsConnected || _activeDevice == null)
            return;

        var window = new OperationsCenterWindow(
            _ssh,
            _activeDevice,
            _activeUsername,
            _ports.ToList())
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void CliButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_ssh.IsConnected || _activeDevice == null)
            return;

        var window = new CliTerminalWindow(
            _ssh,
            _activeDevice,
            ExecuteConfigurationPlanAsync)
        {
            Owner = this
        };

        window.ShowDialog();
    }

    private void DiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_ssh.IsConnected)
            return;

        var window = new DiagnosticsWindow(_ssh)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void ClearOutput_Click(object sender, RoutedEventArgs e) =>
        OutputTextBox.Clear();

    private void AppendOutput(string title, string text)
    {
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        OutputTextBox.AppendText($"[{stamp}] {title}{Environment.NewLine}");
        OutputTextBox.AppendText(text.Trim());
        OutputTextBox.AppendText(Environment.NewLine + new string('-', 90) + Environment.NewLine);
        OutputTextBox.ScrollToEnd();
    }

    private void ResetSessionUi()
    {
        _ports.Clear();
        HeaderTitle.Text = "Switch seçin";
        SessionUserText.Text = "-";
        TotalPortsText.Text = "0";
        UpPortsText.Text = "0";
        DownPortsText.Text = "0";
        RefreshButton.IsEnabled = false;
        SaveConfigButton.IsEnabled = false;
        DiagnosticsButton.IsEnabled = false;
        CliButton.IsEnabled = false;
        OperationsButton.IsEnabled = false;
        SetConnection(false, "Bağlantı yok");
        ClearSelectedPort();
    }

    private void SetBusy(bool busy, string message = "İşlem yapılıyor...")
    {
        Mouse.OverrideCursor = busy ? Cursors.Wait : null;
        BusyMessageText.Text = message;
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.IsEnabled = !busy && _ssh.IsConnected;
        SaveConfigButton.IsEnabled = !busy && _ssh.IsConnected;
        DiagnosticsButton.IsEnabled = !busy && _ssh.IsConnected;
        CliButton.IsEnabled = !busy && _ssh.IsConnected;
        OperationsButton.IsEnabled = !busy && _ssh.IsConnected;
    }

    private void SetConnection(bool connected, string text)
    {
        ConnectionLed.Fill = connected ? Brushes.LimeGreen : Brushes.Gray;
        ConnectionStatusText.Text = text;
    }
}
