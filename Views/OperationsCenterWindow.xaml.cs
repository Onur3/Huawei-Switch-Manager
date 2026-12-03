using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

namespace HuaweiSwitchManager.Views;

public partial class OperationsCenterWindow : Window
{
    private readonly HuaweiSshService _ssh;
    private readonly SwitchDevice _device;
    private readonly string _username;
    private readonly List<SwitchPort> _ports;
    private readonly OperationsParser _parser = new();
    private readonly HuaweiParserService _portParser = new();
    private readonly OperationsStorageService _storage = new();
    private readonly SwitchQueryCache _cache = new();

    private readonly ObservableCollection<NetworkDeviceInfo> _devices = new();
    private readonly ObservableCollection<InterfaceHealthInfo> _interfaceHealth = new();
    private readonly ObservableCollection<SecurityFinding> _security = new();
    private readonly ObservableCollection<StpPortInfo> _stp = new();
    private readonly ObservableCollection<EthTrunkInfo> _trunks = new();
    private readonly HashSet<string> _loadedPanels = new(StringComparer.OrdinalIgnoreCase);

    private string _configSnapshot = "";

    public OperationsCenterWindow(HuaweiSshService ssh, SwitchDevice device, string username, IReadOnlyCollection<SwitchPort> ports)
    {
        InitializeComponent();
        _ssh = ssh;
        _device = device;
        _username = username;
        _ports = ports.ToList();

        DeviceHeaderText.Text = $"• {device.Name} • {device.Host}";
        DevicesGrid.ItemsSource = _devices;
        InterfaceHealthGrid.ItemsSource = _interfaceHealth;
        SecurityGrid.ItemsSource = _security;
        StpGrid.ItemsSource = _stp;
        TrunkGrid.ItemsSource = _trunks;
        PhysicalPortsItems.ItemsSource = _ports;
        AuditGrid.ItemsSource = _storage.ReadAudit();

        Closing += (_, e) => e.Cancel = BusyOverlay.Visibility == Visibility.Visible;
        Loaded += async (_, _) => { ApplyLanguage(); await LoadPanelAsync("dashboard", false); };
    }

    private void ApplyLanguage()
    {
        Title = LocalizationService.T("OperationsTitle");
        RefreshOperationsButton.Content = LocalizationService.T("RefreshPanel");
    }

    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, MainTabs) || MainTabs.SelectedItem is not TabItem tab)
            return;

        var key = tab.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(key)) return;
        await LoadPanelAsync(key, false);
    }

    private async void RefreshPanel_Click(object sender, RoutedEventArgs e)
    {
        if (MainTabs.SelectedItem is not TabItem tab) return;
        var key = tab.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(key)) return;
        await LoadPanelAsync(key, true);
    }

    private async Task LoadPanelAsync(string panel, bool force)
    {
        if (!force && _loadedPanels.Contains(panel))
        {
            CacheStatusText.Text = "• cache";
            return;
        }

        try
        {
            switch (panel)
            {
                case "dashboard": await LoadDashboardAsync(force); break;
                case "discovery": await LoadDiscoveryAsync(force); break;
                case "physical": await LoadPhysicalAsync(force); break;
                case "interfaces": await LoadInterfaceHealthAsync(force); break;
                case "stp": await LoadStpAsync(force); break;
                case "security": await LoadSecurityAsync(force); break;
                case "audit": AuditGrid.ItemsSource = _storage.ReadAudit(); break;
                case "config": break; // Explicit buttons only; no automatic config query.
            }

            _loadedPanels.Add(panel);
            CacheStatusText.Text = force ? "• yenilendi" : "• yüklendi";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Panel Okuma Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task<(string Command, string Output)> QueryFirstAvailable(
        IEnumerable<string> commands,
        int ttlSeconds,
        bool force)
    {
        foreach (var command in commands)
        {
            var output = await Query(command, ttlSeconds, force);
            if (!IsUnsupportedCommand(output))
                return (command, output);
        }

        var lastCommand = commands.LastOrDefault() ?? "-";
        return (lastCommand, "Komut desteklenmedi veya çıktı alınamadı.");
    }

    private static bool IsUnsupportedCommand(string output)
    {
        return output.Contains("Unrecognized command", StringComparison.OrdinalIgnoreCase) ||
               output.Contains("Too many parameters", StringComparison.OrdinalIgnoreCase) ||
               output.Contains("Incomplete command", StringComparison.OrdinalIgnoreCase) ||
               output.Contains("Error:", StringComparison.OrdinalIgnoreCase) && output.Contains("^", StringComparison.OrdinalIgnoreCase);
    }

    private async Task LoadDashboardAsync(bool force)
    {
        SetBusy(true, "Dashboard okunuyor...");
        var version = await Query("display version", 300, force);
        var cpu = await Query("display cpu-usage", 30, force);
        var memoryResult = await QueryFirstAvailable(["display memory", "display memory-usage"], 30, force);
        var memory = memoryResult.Output;

        UptimeText.Text = Match(version, @"uptime is\s+(?<v>[^\r\n]+)");
        CpuText.Text = FirstPercent(cpu);
        MemoryText.Text = FirstPercent(memory);
        PortsUpText.Text = $"{_ports.Count(x => x.IsUp)}/{_ports.Count}";

        int score = 100;
        score -= ScorePenalty(CpuText.Text, 70, 85, 8, 18);
        score -= ScorePenalty(MemoryText.Text, 75, 90, 8, 18);
        HealthScoreText.Text = Math.Max(0, score).ToString();
        HealthLabelText.Text = score >= 90 ? "Mükemmel" : score >= 75 ? "İyi" : "Dikkat";
        DashboardSummaryText.Text = _device.Name + " - " + LocalizationService.T("Ready");
        HealthRawTextBox.Text = $"> display version\n{version}\n\n> display cpu-usage\n{cpu}\n\n> {memoryResult.Command}\n{memory}";
    }

    private async Task LoadDiscoveryAsync(bool force)
    {
        SetBusy(true, "ARP / MAC / LLDP korelasyonu yapılıyor...");
        var arp = await Query("display arp", 60, force);
        var mac = await Query("display mac-address", 30, force);
        var lldp = await Query("display lldp neighbor", 60, force);

        _devices.Clear();
        foreach (var item in _parser.CorrelateDevices(arp, mac, lldp)) _devices.Add(item);
    }

    private async Task LoadPhysicalAsync(bool force)
    {
        SetBusy(true, "Port VLAN / PoE detayları okunuyor...");
        var vlan = await Query("display port vlan", 60, force);
        var descriptions = await Query("display interface description", 60, force);
        var poeState = await Query("display poe power-state", 45, force);
        var poePower = await Query("display poe power", 45, force);

        _portParser.MergePortVlanInfo(_ports, vlan);
        _portParser.MergeInterfaceDescriptions(_ports, descriptions);
        _portParser.MergePoeState(_ports, poeState);
        _portParser.MergePoePower(_ports, poePower);

        // ItemsControl does not observe plain POCO property changes, so reset the source.
        PhysicalPortsItems.ItemsSource = null;
        PhysicalPortsItems.ItemsSource = _ports;
    }

    private async Task LoadInterfaceHealthAsync(bool force)
    {
        SetBusy(true, "Tek sorguyla interface sağlık verisi okunuyor...");
        var output = await Query("display interface", 30, force);
        var parsed = _parser.ParseAllInterfaceHealth(output, _ports);

        _interfaceHealth.Clear();
        foreach (var item in parsed) _interfaceHealth.Add(item);
    }

    private async Task LoadStpAsync(bool force)
    {
        SetBusy(true, "STP / LACP okunuyor...");
        var stp = await Query("display stp brief", 45, force);
        var trunk = await Query("display eth-trunk", 45, force);

        _stp.Clear();
        foreach (var item in _parser.ParseStp(stp)) _stp.Add(item);
        _trunks.Clear();
        foreach (var item in _parser.ParseEthTrunk(trunk)) _trunks.Add(item);
    }

    private async Task LoadSecurityAsync(bool force)
    {
        SetBusy(true, "Security audit okunuyor...");
        var aaa = await Query("display current-configuration configuration aaa", 120, force);
        var ui = await Query("display current-configuration configuration user-interface", 120, force);
        var ssh = await Query("display ssh server status", 60, force);
        var web = await Query("display web-manager configuration", 60, force);
        var snmpCfg = await Query("display current-configuration | include snmp-agent", 120, force);
        var snmpInfo = await Query("display snmp-agent sys-info", 60, force);

        _security.Clear();
        foreach (var item in _parser.BuildSecurityFindings(aaa, ui, ssh, web, snmpCfg, snmpInfo)) _security.Add(item);

        int warnings = _security.Count(x => x.Severity is "Warning" or "Critical");
        SecurityCountText.Text = $"{warnings} uyarı";

        if (int.TryParse(HealthScoreText.Text, out var current))
        {
            var adjusted = Math.Max(0, current - Math.Min(25, warnings * 5));
            HealthScoreText.Text = adjusted.ToString();
            HealthLabelText.Text = adjusted >= 90 ? "Mükemmel" : adjusted >= 75 ? "İyi" : adjusted >= 55 ? "Dikkat" : "Kritik";
        }
    }

    private async Task<string> Query(string command, int ttlSeconds, bool force) =>
        await _cache.GetOrCreateAsync(command, TimeSpan.FromSeconds(ttlSeconds), () => Safe(command), force);

    private async Task<string> Safe(string command)
    {
        try
        {
            var timeout = command.Equals("display interface", StringComparison.OrdinalIgnoreCase)
                ? 60000
                : 15000;
            return await _ssh.ExecuteAsync(command, timeout);
        }
        catch (Exception ex) { return $"[Komut okunamadı: {ex.Message}]"; }
    }

    private async void ReadConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, "Running configuration okunuyor...");
            var current = await ReadCurrentConfigurationAsync();
            if (string.IsNullOrWhiteSpace(_configSnapshot)) _configSnapshot = current;
            ConfigTextBox.Text = current;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, LocalizationService.T("ConfigReadFailed"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SetBusy(false); }
    }

    private async void BackupConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, "Config backup alınıyor...");
            var current = await ReadCurrentConfigurationAsync();
            ConfigTextBox.Text = current;
            var path = _storage.SaveConfigBackup(_device.Name, _device.Host, current);
            _storage.WriteAudit(new AuditEntry { SwitchName=_device.Name, Username=_username, Action="Config Backup", Commands="display current-configuration", Result="Başarılı" });
            MessageBox.Show($"Backup oluşturuldu:\n{path}", "Config Backup", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, LocalizationService.T("ConfigReadFailed"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SetBusy(false); }
    }

    private async void DiffConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, "Config karşılaştırılıyor...");
            var current = await ReadCurrentConfigurationAsync();
            if (string.IsNullOrWhiteSpace(_configSnapshot))
            {
                _configSnapshot = current;
                MessageBox.Show("İlk snapshot alındı. Bir değişiklikten sonra tekrar Diff çalıştırın.");
                return;
            }
            DiffTextBox.Text = OperationsStorageService.BuildSimpleDiff(_configSnapshot, current);
            ConfigTextBox.Text = current;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, LocalizationService.T("ConfigReadFailed"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SetBusy(false); }
    }

    private async Task<string> ReadCurrentConfigurationAsync()
    {
        var output = await _ssh.ExecuteAsync("display current-configuration", 30000);
        if (string.IsNullOrWhiteSpace(output) || HuaweiCliResponse.WasRejected(output))
            throw new InvalidOperationException(LocalizationService.T("ConfigReadFailed"));
        return output;
    }

    private static string Match(string text, string pattern)
    {
        var m = Regex.Match(text ?? "", pattern, RegexOptions.IgnoreCase);
        return m.Success ? m.Groups["v"].Value.Trim() : "-";
    }

    private static string FirstPercent(string text)
    {
        var m = Regex.Match(text ?? "", @"\b\d{1,3}(?:\.\d+)?%");
        return m.Success ? m.Value : "-";
    }

    private static int ScorePenalty(string value, int warning, int critical, int warningPenalty, int criticalPenalty)
    {
        var m = Regex.Match(value ?? "", @"\d+");
        if (!m.Success || !int.TryParse(m.Value, out var n)) return 0;
        if (n >= critical) return criticalPenalty;
        if (n >= warning) return warningPenalty;
        return 0;
    }

    private void SetBusy(bool busy, string text="")
    {
        BusyText.Text = text;
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        MainTabs.IsEnabled = !busy;
        RefreshOperationsButton.IsEnabled = !busy;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
