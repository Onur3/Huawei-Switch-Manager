using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Renci.SshNet.Common;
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
    private bool _busy;
    private readonly ICollectionView _portView;
    private string _portFilter = "";
    private bool _allowClose;
    private bool _closingFlow;
    private string _connectionStateKey = "NoConnection";
    private DateTime? _snapshotTime;
    private bool _snapshotPartial;
    private bool _snapshotFailed;

    public MainWindow()
    {
        InitializeComponent();

        SwitchList.ItemsSource = _switches;
        _portView = CollectionViewSource.GetDefaultView(_ports);
        _portView.Filter = FilterPort;
        PortsGrid.ItemsSource = _portView;
        PhysicalPortsItems.ItemsSource = _portView;
        LocalizationService.LanguageChanged += ApplyLanguage;
        Closed += (_, _) => LocalizationService.LanguageChanged -= ApplyLanguage;
        SelectLanguageInUi();
        ApplyLanguage();

        foreach (var profile in _profileStore.Load())
            _switches.Add(profile);

        UpdateDeviceActions();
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
            : _activeDevice.Name;

        ConnectionStatusText.Text = LocalizationService.T(_connectionStateKey);
        UpdateSnapshotStatus();
        System.Windows.Automation.AutomationProperties.SetName(LanguageComboBox, LocalizationService.T("LanguageLabel"));
        System.Windows.Automation.AutomationProperties.SetName(MinimizeButton, LocalizationService.T("Minimize"));
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, LocalizationService.T("MaximizeRestore"));
        System.Windows.Automation.AutomationProperties.SetName(WindowCloseButton, LocalizationService.T("Close"));

        RefreshButton.Content = LocalizationService.T("RefreshPorts");
        DiagnosticsButton.Content = LocalizationService.T("System");
        OperationsButton.Content = LocalizationService.T("Operations");
        SaveConfigButton.Content = LocalizationService.T("SaveConfig");
        CliButton.Content = LocalizationService.T("Cli");
        MacLookupButton.Content = LocalizationService.T("MacLookupTitle");

        SwitchesTitleText.Text = LocalizationService.T("Switches");
        AddSwitchButton.Content = LocalizationService.T("AddSwitch");
        AddSwitchButton.ToolTip = LocalizationService.T("AddDeviceTitle");
        System.Windows.Automation.AutomationProperties.SetName(AddSwitchButton, LocalizationService.T("AddDeviceTitle"));
        NoDevicesText.Text = LocalizationService.T("NoDevices");
        ToolsLabel.Text = LocalizationService.T("DeviceTools");
        InspectorHelpText.Text = LocalizationService.T("PortInspectorHelp");
        PortListTab.Header = LocalizationService.T("PortTable");
        PortMapTab.Header = LocalizationService.T("PortMap");
        CommandOutputTab.Header = LocalizationService.T("CliActivity");
        AllPortsFilterItem.Content = LocalizationService.T("AllPortsFilter");
        UpPortsFilterItem.Content = LocalizationService.T("UpPortsFilter");
        DownPortsFilterItem.Content = LocalizationService.T("DownPortsFilter");
        System.Windows.Automation.AutomationProperties.SetName(PortStatusFilter, LocalizationService.T("PortStatusLabel"));
        ForgetCredentialButton.Content = LocalizationService.T("ForgetLogin");
        DeleteSwitchButton.Content = LocalizationService.T("Delete");

        TotalPortLabelText.Text = LocalizationService.T("TotalPort");
        PortUpLabelText.Text = LocalizationService.T("PortUp");
        PortDownLabelText.Text = LocalizationService.T("PortDown");
        SessionLabelText.Text = LocalizationService.T("Session");

        PortsTitleText.Text = LocalizationService.T("Ports");
        PortSearchLabel.Text = LocalizationService.T("FindPort");
        PortSearchBox.ToolTip = $"{PortSearchLabel.Text} (Ctrl+F)";
        UpLegendText.Text = LocalizationService.T("UpLegend");
        DownLegendText.Text = LocalizationService.T("DownLegend");
        if (PortsGrid.SelectedItem is not SwitchPort) ClearSelectedPort();
        UpdateConfigState();
        UpdateEmptyState();
        FrontPanelTitleText.Text = LocalizationService.T("FrontPanel");
        FrontPanelSubText.Text = LocalizationService.T("FrontPanelSub");
        SelectedPortLabelText.Text = LocalizationService.T("SelectedPort");
        EditSelectedPortButton.Content = LocalizationService.T("Edit");
        SelectedStateLabelText.Text = LocalizationService.T("State");
        SelectedDescriptionLabelText.Text = LocalizationService.T("Description");
        ClearCliButton.Content = LocalizationService.T("Clear");

        UpdateGridHeaders();
        UpdateDeviceActions();
    }

    private void UpdateGridHeaders()
    {
        string[] headers = ["Port", "Link", LocalizationService.T("ProtocolLabel"), LocalizationService.T("TypeLabel"),
            "PVID", "VLAN", "PoE", LocalizationService.T("PowerLabel"), LocalizationService.T("Description")];
        for (var index = 0; index < headers.Length; index++)
            PortsGrid.Columns[index].Header = headers[index];
    }

    private void SwitchList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_ignoreSelectionEvent) UpdateDeviceActions();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || SwitchList.SelectedItem is not SwitchDevice selected)
            return;

        await SwitchToDeviceAsync(selected);
    }

    private void UpdateDeviceActions()
    {
        var selected = SwitchList.SelectedItem as SwitchDevice;
        var selectionIsConnected = selected != null && _ssh.IsConnected && ReferenceEquals(selected, _activeDevice);
        ConnectButton.Content = LocalizationService.T(selectionIsConnected ? "ConnectedShort" : "Connect");
        ConnectButton.IsEnabled = !_busy && selected != null && !selectionIsConnected;
        ForgetCredentialButton.IsEnabled = !_busy && selected?.SaveCredentials == true;
        DeleteSwitchButton.IsEnabled = !_busy && selected != null;
        AddSwitchButton.IsEnabled = !_busy;
        MacLookupButton.IsEnabled = !_busy && _switches.Count > 0;
        NoDevicesText.Visibility = _switches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SwitchList.IsEnabled = !_busy;
    }

    private async Task SwitchToDeviceAsync(SwitchDevice selected)
    {
        if (_activeDevice != null && _configDirty)
        {
            if (!_ssh.IsConnected)
            {
                if (!ReferenceEquals(_activeDevice, selected) && !ConfirmLeavingPending())
                    return;
            }
            else
            {
                var result = DecisionWindow.AskToSave(this,
                    LocalizationService.Format("SaveBeforeSwitch", _activeDevice.Name), LocalizationService.T("SaveConfig"));
                if (result == MessageBoxResult.Cancel ||
                    (result == MessageBoxResult.Yes && !await SaveConfigWithConfirmationAsync()))
                    return;
            }
        }

        SetBusy(true, LocalizationService.T("Connecting"));
        try
        {
            var credentials = selected.SaveCredentials ? _credentialVault.Read(selected) : null;
            var saveCredential = selected.SaveCredentials;
            var enteredCredentials = credentials == null;
            if (credentials == null)
            {
                var dialog = new CredentialsWindow(selected) { Owner = this };
                if (dialog.ShowDialog() != true || dialog.Credentials == null)
                    return;

                credentials = dialog.Credentials;
                saveCredential = dialog.SaveCredential;
            }

            var reconnectingWithPendingChanges = ReferenceEquals(_activeDevice, selected) && _configDirty;
            _ssh.Disconnect();
            _readCache.Clear();
            if (!reconnectingWithPendingChanges) ResetSessionUi();
            SetConnection(false, "Connecting");

            var fingerprint = await _ssh.ConnectAsync(selected, credentials, presented =>
                Dispatcher.Invoke(() => new DecisionWindow(
                    LocalizationService.T("VerifyHostKeyTitle"),
                    string.Format(LocalizationService.T("VerifyHostKeyHelp"), selected.Host, selected.Port),
                    LocalizationService.T("TrustHostKey"), presented) { Owner = this }.ShowDialog() == true));

            _activeDevice = selected;
            _activeUsername = credentials.Username;
            HeaderTitle.Text = selected.Name;
            DeviceAddressText.Text = $"{selected.Host}:{selected.Port}";
            SessionUserText.Text = _activeUsername;
            SetConnection(true, "Connected");
            var newHostKey = string.IsNullOrEmpty(selected.SshHostKeyFingerprint);
            selected.SshHostKeyFingerprint = fingerprint;
            try
            {
                if (newHostKey) _profileStore.Save(_switches);
                if (enteredCredentials)
                {
                    if (saveCredential) _credentialVault.Save(selected, credentials.Username, credentials.Password);
                    else _credentialVault.Delete(selected);
                    selected.SaveCredentials = saveCredential;
                    _profileStore.Save(_switches);
                }
            }
            catch (Exception ex)
            {
                DecisionWindow.Notify(this, ex.Message, LocalizationService.T("ProfileSaveFailed"));
            }

            await RefreshAllAsync();
        }
        catch (Exception ex)
        {
            _ssh.Disconnect();
            SetConnection(false, "ConnectionFailed");
            var message = ex is SshAuthenticationException && selected.SaveCredentials
                ? ex.Message + "\n\n" + LocalizationService.T("RetryCredentials")
                : ex.Message;
            DecisionWindow.Notify(this, message, LocalizationService.T("ConnectionFailed"));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private bool FilterPort(object item)
    {
        if (item is not SwitchPort port) return false;

        var matchesState = PortStatusFilter.SelectedIndex switch
        {
            1 => port.IsUp,
            2 => !port.IsUp,
            _ => true
        };
        return matchesState && (_portFilter.Length == 0
            || port.Interface.Contains(_portFilter, StringComparison.OrdinalIgnoreCase)
            || port.Pvid.Contains(_portFilter, StringComparison.OrdinalIgnoreCase)
            || port.Description.Contains(_portFilter, StringComparison.CurrentCultureIgnoreCase));
    }

    private void PortSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _portFilter = PortSearchBox.Text.Trim();
        RefreshPortFilter();
    }

    private void PortStatusFilter_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        => RefreshPortFilter();

    private void RefreshPortFilter()
    {
        if (_portView == null) return;
        _portView.Refresh();
        UpdateEmptyState();
    }

    private void WorkspaceTabs_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, WorkspaceTabs) || PortSearchBox == null || PortStatusFilter == null) return;
        var showFilters = WorkspaceTabs.SelectedItem != CommandOutputTab;
        PortSearchBox.IsEnabled = showFilters;
        PortStatusFilter.IsEnabled = showFilters;
    }

    private void FindPort_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (_busy) return;
        if (WorkspaceTabs.SelectedItem == CommandOutputTab) WorkspaceTabs.SelectedItem = PortListTab;
        PortSearchBox.Focus();
        PortSearchBox.SelectAll();
    }

    private void UpdateEmptyState()
    {
        var empty = _portView.IsEmpty;
        var message = LocalizationService.T(!_ssh.IsConnected ? "SelectDeviceHelp"
            : _ports.Count == 0 ? "NoPortData" : "NoMatchingPorts");
        PortEmptyText.Visibility = MapEmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        PortEmptyText.Text = MapEmptyText.Text = message;
    }

    private async Task RefreshAllAsync()
    {
        if (!_ssh.IsConnected) return;

        try
        {
            // The port table is the primary screen, so it is intentionally loaded as a
            // complete snapshot. Secondary screens remain lazy-loaded/cached.
            SetBusy(true, LocalizationService.T("ReadingPortState"));

            var brief = await _readCache.GetOrCreateAsync(
                "display interface brief",
                TimeSpan.FromSeconds(10),
                () => _ssh.ExecuteAsync("display interface brief", 8000),
                forceRefresh: true);

            if (HuaweiCliResponse.WasRejected(brief))
                throw new InvalidOperationException(brief);
            var ports = _parser.ParseInterfaceBrief(brief);
            if (ports.Count == 0)
                throw new InvalidOperationException(LocalizationService.T("NoPortData"));

            SetBusy(true, LocalizationService.T("ReadingVlan"));
            var vlan = await _readCache.GetOrCreateAsync(
                "display port vlan",
                TimeSpan.FromSeconds(30),
                () => _ssh.ExecuteAsync("display port vlan", 9000),
                forceRefresh: true);
            _parser.MergePortVlanInfo(ports, vlan);

            SetBusy(true, LocalizationService.T("ReadingPortDescriptions"));
            var descriptions = await _readCache.GetOrCreateAsync(
                "display interface description",
                TimeSpan.FromSeconds(60),
                () => _ssh.ExecuteAsync("display interface description", 9000),
                forceRefresh: true);
            _parser.MergeInterfaceDescriptions(ports, descriptions);

            SetBusy(true, LocalizationService.T("ReadingPoeState"));
            var poeState = await _readCache.GetOrCreateAsync(
                "display poe power-state",
                TimeSpan.FromSeconds(30),
                () => _ssh.ExecuteAsync("display poe power-state", 10000),
                forceRefresh: true);
            _parser.MergePoeState(ports, poeState);

            SetBusy(true, LocalizationService.T("ReadingPoePower"));
            var poePower = await _readCache.GetOrCreateAsync(
                "display poe power",
                TimeSpan.FromSeconds(20),
                () => _ssh.ExecuteAsync("display poe power", 10000),
                forceRefresh: true);
            _parser.MergePoePower(ports, poePower);

            SetBusy(true, LocalizationService.T("ReadingTelemetry"));
            var macOutput = await ReadPortDetailAsync("display mac-address", 20000);
            if (macOutput != null) _portTelemetry.MergeMacCounts(ports, macOutput);
            var interfaceOutput = await ReadPortDetailAsync("display interface", 60000);
            if (interfaceOutput != null) _portTelemetry.MergeRates(ports, interfaceOutput);

            var selectedInterface = (PortsGrid.SelectedItem as SwitchPort)?.Interface;

            // Populate the ObservableCollection only after the entire snapshot has
            // been enriched. No DataGrid.Items.Refresh() is required and therefore
            // no refresh-while-editing InvalidOperationException can occur.
            _ports.Clear();
            foreach (var port in ports)
                _ports.Add(port);

            if (selectedInterface != null)
                PortsGrid.SelectedItem = _ports.FirstOrDefault(port => port.Interface == selectedInterface);
            UpdateEmptyState();
            _snapshotTime = DateTime.Now;
            _snapshotPartial = macOutput == null || interfaceOutput == null;
            _snapshotFailed = false;
            UpdateSnapshotStatus();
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
            _snapshotFailed = true;
            UpdateSnapshotStatus();
            DecisionWindow.Notify(this, ex.Message, LocalizationService.T("RefreshFailed"));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task<string?> ReadPortDetailAsync(string command, int timeout)
    {
        try
        {
            var output = await _ssh.ExecuteAsync(command, timeout);
            if (!HuaweiCliResponse.WasRejected(output) && !string.IsNullOrWhiteSpace(output))
                return output;
            AppendOutput(command, output);
        }
        catch (Exception ex)
        {
            AppendOutput(command, ex.Message);
        }
        return null;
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
        if (PortsGrid.IsVisible) PortsGrid.ScrollIntoView(port);
        ShowSelectedPort(port);
    }

    private async void EditSelectedPort_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || PortsGrid.SelectedItem is not SwitchPort port || !_ssh.IsConnected)
            return;

        await OpenPortEditorAsync(port);
    }

    private void ShowSelectedPort(SwitchPort port)
    {
        SelectedPortNameText.Text = port.Interface;
        InspectorHelpText.Visibility = Visibility.Collapsed;
        SelectedPortDetails.Visibility = Visibility.Visible;
        SelectedPortStateText.Text = $"{port.PhysicalState.ToUpperInvariant()} / {port.ProtocolState.ToUpperInvariant()}";
        SelectedPortPvidText.Text = string.IsNullOrWhiteSpace(port.Pvid) ? "-" : port.Pvid;
        SelectedPortPoeText.Text = port.PoePower is "" or "-" ? port.Poe : port.PoePower;
        SelectedPortTrafficText.Text = $"↓ {port.RxRate}  ↑ {port.TxRate}  ·  MAC {port.MacCountText}";
        SelectedPortDescriptionText.Text = string.IsNullOrWhiteSpace(port.Description) ? "-" : port.Description;
        EditSelectedPortButton.IsEnabled = !_busy && _ssh.IsConnected;
    }

    private void ClearSelectedPort()
    {
        SelectedPortNameText.Text = LocalizationService.T("NoPortSelected");
        InspectorHelpText.Visibility = Visibility.Visible;
        SelectedPortDetails.Visibility = Visibility.Collapsed;
        SelectedPortTrafficText.Text = "";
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
        if (_busy || PortsGrid.SelectedItem is not SwitchPort port || !_ssh.IsConnected)
            return;

        await OpenPortEditorAsync(port);
    }

    private async Task<bool> ExecuteConfigurationPlanAsync(CommandPlan plan)
    {
        if (!_ssh.IsConnected) return false;
        var confirm = new CommandConfirmationWindow(plan, _activeDevice) { Owner = this };
        if (confirm.ShowDialog() != true) return false;

        SetBusy(true, plan.Title);
        MarkConfigurationDirty();
        try
        {
            var output = await _ssh.ExecuteSequenceAsync(plan.Commands);
            if (plan.LogCommands) AppendOutput(plan.Title, output);
            AuditResult(plan, LocalizationService.T("CommandSucceeded"), saved: false);
            await RefreshAllAsync();
            return true;
        }
        catch (Exception ex)
        {
            AuditResult(plan, LocalizationService.T("CommandUnverified"), saved: false);
            if (plan.LogCommands) AppendOutput(plan.Title, ex.Message);
            DecisionWindow.Notify(this, plan.LogCommands ? ex.Message : LocalizationService.T("CliReviewDevice"),
                LocalizationService.T("CommandUnverified"));
            return false;
        }
        finally { SetBusy(false); }
    }

    private void MarkConfigurationDirty()
    {
        _configDirty = true;
        _readCache.Clear();
        UpdateConfigState();
    }

    private void AuditResult(CommandPlan plan, string result, bool saved)
    {
        try
        {
            _operationsStorage.WriteAudit(new AuditEntry
            {
                SwitchName = _activeDevice?.Name ?? "-",
                Username = _activeUsername,
                Action = plan.Title,
                Commands = plan.LogCommands ? plan.Preview : "",
                Result = result,
                ConfigChanged = _configDirty || saved,
                Saved = saved
            });
        }
        catch (Exception ex)
        {
            AppendOutput(LocalizationService.T("AuditWriteFailed"), ex.Message);
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAllAsync();

    private async void SaveConfigButton_Click(object sender, RoutedEventArgs e) =>
        await SaveConfigWithConfirmationAsync();

    private async Task<bool> SaveConfigWithConfirmationAsync()
    {
        if (!_ssh.IsConnected) return false;
        var plan = _commands.BuildSave();
        var confirm = new CommandConfirmationWindow(plan, _activeDevice) { Owner = this };
        if (confirm.ShowDialog() != true) return false;

        SetBusy(true, LocalizationService.T("SavingConfig"));
        try
        {
            var output = await _ssh.SaveAsync();
            AppendOutput("save", output);
            _configDirty = false;
            _readCache.Clear();
            UpdateConfigState();
            AuditResult(plan, LocalizationService.T("ConfigSaved"), saved: true);
            return true;
        }
        catch (Exception ex)
        {
            MarkConfigurationDirty();
            AuditResult(plan, LocalizationService.T("SaveUnverified"), saved: false);
            DecisionWindow.Notify(this, ex.Message, LocalizationService.T("SaveUnverified"));
            return false;
        }
        finally { SetBusy(false); }
    }

    private void AddSwitch_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SwitchProfileWindow(candidate => _profileStore.Save(_switches.Append(candidate))) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Device is not SwitchDevice device) return;

        _switches.Add(device);
        SwitchList.SelectedItem = device;
        ConnectButton.Focus();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void ForgetCredential_Click(object sender, RoutedEventArgs e)
    {
        if (SwitchList.SelectedItem is not SwitchDevice device)
            return;

        try
        {
            _credentialVault.Delete(device);
            device.SaveCredentials = false;
            _profileStore.Save(_switches);
            UpdateDeviceActions();

            DecisionWindow.Notify(this,
                LocalizationService.Format("CredentialRemovedDetail", device.Name),
                LocalizationService.T("CredentialRemoved"));
        }
        catch (Exception ex)
        {
            DecisionWindow.Notify(this, ex.Message, LocalizationService.T("CredentialError"));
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

        var confirm = new DecisionWindow(LocalizationService.T("DeleteSwitchTitle"), confirmText,
            LocalizationService.T("Delete")) { Owner = this };
        if (confirm.ShowDialog() != true) return;

        try
        {
            // If the switch being deleted is the active connection, handle pending
            // configuration first and then close the SSH session automatically.
            if (isActive)
            {
                if (_configDirty && !_ssh.IsConnected && !ConfirmLeavingPending()) return;
                if (_configDirty && _ssh.IsConnected)
                {
                    var saveResult = DecisionWindow.AskToSave(this,
                        LocalizationService.Format("UnsavedBeforeDelete", device.Name), LocalizationService.T("DeleteSwitchTitle"));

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

            UpdateDeviceActions();
        }
        catch (Exception ex)
        {
            DecisionWindow.Notify(this,
                $"{LocalizationService.T("DeleteFailed")}\n\n{ex.Message}",
                LocalizationService.T("DeleteSwitchTitle"));
        }
    }

    private bool ConfirmLeavingPending() =>
        new DecisionWindow(LocalizationService.T("PendingConfig"),
            LocalizationService.Format("LeavePending", _activeDevice?.Name ?? ""),
            LocalizationService.T("ContinueLabel")) { Owner = this }.ShowDialog() == true;

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        // A second Close() while WPF is already processing Closing throws
        // InvalidOperationException. Allow the queued second close to pass through.
        if (_allowClose) return;

        // Prevent repeated close clicks while the async save/prompt flow is running.
        if (_closingFlow || _busy)
        {
            e.Cancel = true;
            return;
        }

        if (!_ssh.IsConnected || _activeDevice == null || !_configDirty)
        {
            if (_configDirty && !ConfirmLeavingPending())
            {
                e.Cancel = true;
                return;
            }
            _ssh.Dispose();
            return;
        }

        // Cancel the original close first. Any async work happens after WPF has
        // completely left the original Closing event.
        e.Cancel = true;
        _closingFlow = true;

        try
        {
            var result = DecisionWindow.AskToSave(this,
                LocalizationService.Format("SaveBeforeExit", _activeDevice.Name), LocalizationService.T("ExitTitle"));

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
            _ = Dispatcher.BeginInvoke(new Action(Close));
        }
        finally
        {
            if (!_allowClose)
                _closingFlow = false;
        }
    }

    private void MacLookup_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _switches.Count == 0) return;
        new MacLookupWindow(_switches, _credentialVault) { Owner = this }.ShowDialog();
    }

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
        SetBusy(false);
    }

    private void CliButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_ssh.IsConnected || _activeDevice == null)
            return;

        var window = new CliTerminalWindow(
            _ssh,
            _activeDevice,
            ExecuteConfigurationPlanAsync,
            SaveConfigWithConfirmationAsync)
        {
            Owner = this
        };

        window.ShowDialog();
        SetBusy(false);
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
        SetBusy(false);
    }

    private void ClearOutput_Click(object sender, RoutedEventArgs e) =>
        OutputTextBox.Clear();

    private void AppendOutput(string title, string text)
    {
        const int outputLimit = 100_000;
        if (OutputTextBox.Text.Length + text.Length > outputLimit) OutputTextBox.Clear();
        if (text.Length > outputLimit) text = text[^outputLimit..];
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        OutputTextBox.AppendText($"[{stamp}] {title}{Environment.NewLine}");
        OutputTextBox.AppendText(text.Trim());
        OutputTextBox.AppendText(Environment.NewLine + new string('-', 90) + Environment.NewLine);
        OutputTextBox.ScrollToEnd();
    }

    private void ResetSessionUi()
    {
        _activeDevice = null;
        _activeUsername = "";
        _configDirty = false;
        PortSearchBox.Clear();
        PortStatusFilter.SelectedIndex = 0;
        WorkspaceTabs.SelectedItem = PortListTab;
        _ports.Clear();
        HeaderTitle.Text = LocalizationService.T("SelectSwitch");
        DeviceAddressText.Text = "";
        SessionUserText.Text = "—";
        TotalPortsText.Text = "—";
        UpPortsText.Text = "—";
        DownPortsText.Text = "—";
        _snapshotTime = null;
        _snapshotFailed = false;
        UpdateSnapshotStatus();
        SetConnection(false, "NoConnection");
        ClearSelectedPort();
        UpdateConfigState();
        UpdateEmptyState();
    }

    private void UpdateConfigState()
    {
        ConfigStateText.Text = LocalizationService.T(_configDirty ? "PendingConfig" : "NoPendingConfig");
        ConfigStateText.Visibility = _configDirty || _ssh.IsConnected ? Visibility.Visible : Visibility.Collapsed;
        ConfigStateText.Foreground = (Brush)FindResource(_configDirty ? "WarningBrush" : "TextSecondaryBrush");
    }

    private void SetBusy(bool busy, string? message = null)
    {
        _busy = busy;
        SidebarContent.IsEnabled = !busy;
        WorkspaceContent.IsEnabled = !busy;
        Mouse.OverrideCursor = busy ? Cursors.Wait : null;
        BusyMessageText.Text = message ?? LocalizationService.T("Working");
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        var connected = _ssh.IsConnected;
        RefreshButton.IsEnabled = !busy && connected;
        SaveConfigButton.IsEnabled = !busy && connected;
        DiagnosticsButton.IsEnabled = !busy && connected;
        CliButton.IsEnabled = !busy && connected;
        OperationsButton.IsEnabled = !busy && connected;
        EditSelectedPortButton.IsEnabled = !busy && connected && PortsGrid.SelectedItem is SwitchPort;
        if (!busy && !connected && _connectionStateKey != "ConnectionFailed")
            SetConnection(false, "NoConnection");
        UpdateDeviceActions();
        UpdateConfigState();
        UpdateEmptyState();
    }

    private void UpdateSnapshotStatus()
    {
        SnapshotStatusText.Text = _snapshotFailed ? LocalizationService.T("RefreshFailed")
            : _snapshotTime is { } time ? LocalizationService.Format("UpdatedAt", time) : "";
        if (!_snapshotFailed && _snapshotTime.HasValue && _snapshotPartial)
            SnapshotStatusText.Text += " · " + LocalizationService.T("TelemetryIncomplete");
    }

    private void SetConnection(bool connected, string stateKey)
    {
        _connectionStateKey = stateKey;
        ConnectionLed.Fill = connected ? (Brush)FindResource("SuccessBrush") : Brushes.Gray;
        ConnectionStatusText.Text = LocalizationService.T(stateKey);
    }
}
