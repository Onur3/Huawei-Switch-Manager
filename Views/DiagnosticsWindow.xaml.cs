using System.Collections.ObjectModel;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Media;
using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;
using System.ComponentModel;

namespace HuaweiSwitchManager.Views;

public partial class DiagnosticsWindow : Window
{
    private readonly HuaweiSshService _ssh;

    private readonly ObservableCollection<ActiveSessionInfo> _activeSessions = new();
    private readonly ObservableCollection<AccountInfo> _accounts = new();
    private readonly ObservableCollection<DiagnosticKeyValue> _webProperties = new();
    private readonly ObservableCollection<DiagnosticKeyValue> _sshProperties = new();
    private readonly ObservableCollection<SnmpUserInfo> _snmpUsers = new();
    private readonly ObservableCollection<SnmpGroupInfo> _snmpGroups = new();
    private readonly ObservableCollection<LldpNeighborInfo> _neighbors = new();
    private readonly ObservableCollection<MacAddressInfo> _macAddresses = new();
    private readonly ObservableCollection<MacMoveEvent> _macMoves = new();

    private readonly Dictionary<string, MacAddressInfo> _macHistory =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly NetworkInventoryParser _inventoryParser = new();
    private readonly SwitchQueryCache _cache = new();
    private readonly HashSet<string> _loadedPanels = new(StringComparer.OrdinalIgnoreCase);
    private ICollectionView? _macView;

    public DiagnosticsWindow(HuaweiSshService ssh)
    {
        InitializeComponent();
        _ssh = ssh;

        ActiveSessionsGrid.ItemsSource = _activeSessions;
        AccountsGrid.ItemsSource = _accounts;
        WebPropertiesGrid.ItemsSource = _webProperties;
        SshPropertiesGrid.ItemsSource = _sshProperties;
        SnmpUsersGrid.ItemsSource = _snmpUsers;
        SnmpGroupsGrid.ItemsSource = _snmpGroups;
        NeighborsGrid.ItemsSource = _neighbors;
        MacGrid.ItemsSource = _macAddresses;
        MacMovesGrid.ItemsSource = _macMoves;

        _macView = CollectionViewSource.GetDefaultView(_macAddresses);
        _macView.Filter = FilterMac;

        Closing += (_, e) => e.Cancel = BusyOverlay.Visibility == Visibility.Visible;
        Loaded += async (_, _) => await LoadPanelAsync("overview", false);
    }

    private async void DiagnosticsTabs_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, DiagnosticsTabs) || DiagnosticsTabs.SelectedItem is not System.Windows.Controls.TabItem tab)
            return;

        var panel = tab.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(panel)) return;
        await LoadPanelAsync(panel, false);
    }

    private async void RunAll_Click(object sender, RoutedEventArgs e)
    {
        if (DiagnosticsTabs.SelectedItem is not System.Windows.Controls.TabItem tab) return;
        var panel = tab.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(panel)) return;
        await LoadPanelAsync(panel, true);
    }

    private async Task LoadPanelAsync(string panel, bool force)
    {
        if (!force && _loadedPanels.Contains(panel))
            return;

        if (!_ssh.IsConnected)
        {
            DecisionWindow.Notify(this, LocalizationService.T("NoConnection"), LocalizationService.T("DiagnosticsTitle"));
            return;
        }

        try
        {
            switch (panel)
            {
                case "overview": await LoadOverviewAsync(force); break;
                case "web": await LoadWebAsync(force); break;
                case "sessions": await LoadSessionsAsync(force); break;
                case "accounts": await LoadAccountsAsync(force); break;
                case "ssh": await LoadSshAsync(force); break;
                case "snmp": await LoadSnmpAsync(force); break;
                case "neighbors": await LoadNeighborsAsync(force); break;
                case "mac": await LoadMacAsync(force); break;
            }
            _loadedPanels.Add(panel);
        }
        catch (Exception ex)
        {
            DecisionWindow.Notify(this, ex.Message, LocalizationService.T("DiagnosticsFailed"));
        }
        finally { SetBusy(false); }
    }

    private async Task LoadOverviewAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingSystemOverview"));

        var webTask = Query("display web-manager configuration", 60, force);
        var usersTask = Query("display users", 20, force);
        var aaaTask = Query("display current-configuration configuration aaa", 120, force);
        var sshTask = Query("display ssh server status", 60, force);
        var snmpTask = Query("display snmp-agent sys-info", 60, force);

        await Task.WhenAll(webTask, usersTask, aaaTask, sshTask, snmpTask);

        var web = await webTask;
        var users = await usersTask;
        var aaa = await aaaTask;
        var ssh = await sshTask;
        var snmp = await snmpTask;

        var webEnabled = Regex.IsMatch(web,
            @"Webm server enable\s*:\s*true", RegexOptions.IgnoreCase);
        OverviewWebText.Text = webEnabled ? LocalizationService.T("EnabledLabel") : LocalizationService.T("DisabledLabel");
        OverviewWebText.Foreground = webEnabled ? Brushes.Orange : Brushes.LightGreen;

        var sessionCount = Lines(users)
            .Select(x => x.TrimStart('*', ' '))
            .Count(x => Regex.IsMatch(
                x,
                @"^\d+\s+\S+\s+\d+\s+\S+\s+\S+\s+\S+\s+\S+\s+\S+\s+\S+"));
        OverviewSessionText.Text = sessionCount.ToString();

        var accountCount = Regex.Matches(
                aaa,
                @"(?mi)^\s*local-user\s+(?<u>\S+)")
            .Select(x => x.Groups["u"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        OverviewAccountText.Text = accountCount.ToString();

        var sshEnabled =
            Regex.IsMatch(ssh, @"(?i)(STELNET|SSH).*server\s*:\s*enable") ||
            ssh.Contains("Enable", StringComparison.OrdinalIgnoreCase);
        OverviewSshText.Text = sshEnabled ? LocalizationService.T("EnabledLabel") : LocalizationService.T("NeedsReview");
        OverviewSshText.Foreground = sshEnabled ? Brushes.LightGreen : Brushes.Orange;

        var version = Regex.Match(
            snmp,
            @"SNMP version running in the system:\s*(?:\r?\n)?\s*(?<v>[^\r\n]+)",
            RegexOptions.IgnoreCase);

        OverviewSnmpText.Text = version.Success
            ? version.Groups["v"].Value.Trim()
            : snmp.Contains("SNMP", StringComparison.OrdinalIgnoreCase)
                ? LocalizationService.T("EnabledLabel")
                : LocalizationService.T("UnknownLabel");

        AuditOutputTextBox.Text = JoinOutputs(
            ("display web-manager configuration", web),
            ("display users", users),
            ("display ssh server status", ssh),
            ("display snmp-agent sys-info", snmp));
    }

    private async Task LoadWebAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingWebManager"));
        var webConfig = await Query("display web-manager configuration", 60, force);
        var webUsers = await Query("display web-manager users", 30, force);
        _webProperties.Clear();
        ParseKeyValueLines(webConfig, _webProperties);
        WebRawTextBox.Text = JoinOutputs(("display web-manager configuration", webConfig), ("display web-manager users", webUsers));
        WebUsersRawTextBox.Text = webUsers;
        var enabled = Regex.IsMatch(webConfig, @"Webm server enable\s*:\s*true", RegexOptions.IgnoreCase);
        OverviewWebText.Text = enabled ? LocalizationService.T("EnabledLabel") : LocalizationService.T("DisabledLabel");
        OverviewWebText.Foreground = enabled ? Brushes.Orange : Brushes.LightGreen;
    }

    private async Task LoadSessionsAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingSessions"));
        var users = await Query("display users", 20, force);
        var interfaces = await Query("display user-interface", 60, force);
        _activeSessions.Clear();
        ParseActiveSessions(users, interfaces);
        OverviewSessionText.Text = _activeSessions.Count.ToString();
        AuditOutputTextBox.Text = JoinOutputs(("display users", users), ("display user-interface", interfaces));
    }

    private async Task LoadAccountsAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingAaa"));
        var aaa = await Query("display current-configuration configuration aaa", 120, force);
        var sshUsers = await Query("display ssh user-information", 60, force);
        _accounts.Clear();
        ParseAccounts(aaa, sshUsers);
        OverviewAccountText.Text = _accounts.Count.ToString();
    }

    private async Task LoadSshAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingSsh"));
        var status = await Query("display ssh server status", 60, force);
        var users = await Query("display ssh user-information", 60, force);
        _sshProperties.Clear();
        ParseKeyValueLines(status, _sshProperties);
        SshRawTextBox.Text = JoinOutputs(("display ssh server status", status), ("display ssh user-information", users));
        OverviewSshText.Text = status.Contains("Enable", StringComparison.OrdinalIgnoreCase) ? LocalizationService.T("EnabledLabel") : LocalizationService.T("NeedsReview");
    }

    private async Task LoadSnmpAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingSnmp"));
        var info = await Query("display snmp-agent sys-info", 60, force);
        var config = await Query("display current-configuration | include snmp-agent", 120, force);
        var community = await Query("display snmp-agent community", 60, force);
        var usm = await Query("display snmp-agent usm-user", 60, force);
        var groups = await Query("display snmp-agent group", 60, force);
        var targets = await Query("display snmp-agent target-host", 60, force);

        ParseSnmp(info, config, community, usm, targets);
        _snmpUsers.Clear();
        foreach (var item in _inventoryParser.ParseSnmpUsers(usm)) _snmpUsers.Add(item);
        _snmpGroups.Clear();
        foreach (var item in _inventoryParser.ParseSnmpGroups(groups)) _snmpGroups.Add(item);
        SnmpGroupsText.Text = _snmpGroups.Count.ToString();
        SnmpInfoTextBox.Text = info;
        SnmpRawTextBox.Text = MaskSensitiveSnmp(JoinOutputs(
            ("display current-configuration | include snmp-agent", config),
            ("display snmp-agent community", community),
            ("display snmp-agent usm-user", usm),
            ("display snmp-agent group", groups),
            ("display snmp-agent target-host", targets)));
    }

    private async Task LoadNeighborsAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingNeighbors"));
        var lldp = await Query("display lldp neighbor", 60, force);
        if (lldp.StartsWith(UnsupportedOutputPrefix, StringComparison.Ordinal))
            lldp = await Query("display lldp neighbor brief", 60, force);
        _neighbors.Clear();
        foreach (var item in _inventoryParser.ParseLldpNeighbors(lldp)) _neighbors.Add(item);
        NeighborCountText.Text = LocalizationService.Format("NeighborCount", _neighbors.Count);
    }

    private async Task LoadMacAsync(bool force)
    {
        SetBusy(true, LocalizationService.T("ReadingMacTable"));
        await RefreshMacTableAsync(force);
    }

    private async Task<string> Query(string command, int ttlSeconds, bool force) =>
        await _cache.GetOrCreateAsync(command, TimeSpan.FromSeconds(ttlSeconds), () => SafeExecute(command), force);

    private static string UnsupportedOutputPrefix => $"[{LocalizationService.T("UnsupportedCommand")}]";
    private static string ReadErrorPrefix => $"[{LocalizationService.T("ReadError")}:";

    private async Task<string> SafeExecute(string command)
    {
        try
        {
            var result = await _ssh.ExecuteAsync(command, 9000);
            if (result.Contains("Error:", StringComparison.OrdinalIgnoreCase) ||
                result.Contains("Unrecognized command", StringComparison.OrdinalIgnoreCase))
                return $"{UnsupportedOutputPrefix}\n{result}";
            return result;
        }
        catch (Exception ex)
        {
            return $"{ReadErrorPrefix} {ex.Message}]";
        }
    }

    private void ParseActiveSessions(string usersOutput, string userInterfaceOutput)
    {
        var privileges = ParseInterfacePrivileges(userInterfaceOutput);

        foreach (var raw in Lines(usersOutput))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) ||
                line.StartsWith("NOTE:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("User-Intf", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Authen", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Author", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("---"))
                continue;

            var isCurrent = line.StartsWith("*");
            line = line.TrimStart('*').Trim();

            var m = Regex.Match(line,
                @"^(?<abs>\d+)\s+(?<iftype>\S+)\s+(?<rel>\d+)\s+(?<delay>\S+)\s+(?<type>\S+)\s+(?<addr>\S+)\s+(?<auth>\S+)\s+(?<author>\S+)\s+(?<user>\S+)",
                RegexOptions.IgnoreCase);

            if (!m.Success)
                continue;

            var key = $"{m.Groups["iftype"].Value.ToUpperInvariant()} {m.Groups["rel"].Value}";
            privileges.TryGetValue(key, out var privilege);

            _activeSessions.Add(new ActiveSessionInfo
            {
                Interface = key + (isCurrent ? "  *" : ""),
                SessionType = m.Groups["type"].Value,
                Address = m.Groups["addr"].Value,
                Username = m.Groups["user"].Value,
                Privilege = string.IsNullOrWhiteSpace(privilege) ? "-" : privilege,
                Authentication = m.Groups["auth"].Value,
                IdleTime = m.Groups["delay"].Value,
                IsCurrent = isCurrent
            });
        }
    }

    private Dictionary<string, string> ParseInterfacePrivileges(string output)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lines = Lines(output).ToList();

        var headerIndex = lines.FindIndex(x =>
            x.Contains("Type", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("Privi", StringComparison.OrdinalIgnoreCase));

        if (headerIndex < 0)
            return result;

        var header = lines[headerIndex];
        int typeStart = header.IndexOf("Type", StringComparison.OrdinalIgnoreCase);
        int txStart = header.IndexOf("Tx/Rx", StringComparison.OrdinalIgnoreCase);
        int privStart = header.IndexOf("Privi", StringComparison.OrdinalIgnoreCase);
        int actualStart = header.IndexOf("ActualPrivi", StringComparison.OrdinalIgnoreCase);

        foreach (var raw in lines.Skip(headerIndex + 1))
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.TrimStart().StartsWith("-"))
                continue;

            var clean = raw.TrimStart('+', '*', ' ');
            var first = Regex.Match(clean, @"^(?<idx>\d+)\s+(?<type>\S+)\s+(?<rel>\d+)");
            if (!first.Success)
                continue;

            var type = first.Groups["type"].Value.ToUpperInvariant();
            var rel = first.Groups["rel"].Value;

            string privilege = "-";
            if (privStart >= 0)
            {
                var end = actualStart > privStart ? actualStart : Math.Min(raw.Length, privStart + 10);
                if (privStart < raw.Length)
                    privilege = raw[privStart..Math.Min(end, raw.Length)].Trim();
            }

            result[$"{type} {rel}"] = string.IsNullOrWhiteSpace(privilege) ? "-" : privilege;
        }

        return result;
    }

    private void ParseAccounts(string aaaOutput, string sshUserOutput)
    {
        var map = new Dictionary<string, AccountInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in Lines(aaaOutput))
        {
            var line = raw.Trim();

            var baseMatch = Regex.Match(line, @"^local-user\s+(?<user>\S+)\s+", RegexOptions.IgnoreCase);
            if (!baseMatch.Success)
                continue;

            var user = baseMatch.Groups["user"].Value;
            if (!map.TryGetValue(user, out var account))
            {
                account = new AccountInfo { Username = user };
                map[user] = account;
            }

            var privilege = Regex.Match(line, @"\bprivilege level\s+(?<value>\d+)", RegexOptions.IgnoreCase);
            if (privilege.Success)
                account.Privilege = privilege.Groups["value"].Value;

            var service = Regex.Match(line, @"\bservice-type\s+(?<value>.+)$", RegexOptions.IgnoreCase);
            if (service.Success)
            {
                account.ServiceTypes = service.Groups["value"].Value.Trim();
                var services = account.ServiceTypes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                account.WebAccess = services.Any(x => x.Equals("http", StringComparison.OrdinalIgnoreCase)) ? LocalizationService.T("YesLabel") : LocalizationService.T("NoLabel");
                account.SshAccess = services.Any(x => x.Equals("ssh", StringComparison.OrdinalIgnoreCase)) ? LocalizationService.T("YesLabel") : LocalizationService.T("NoLabel");
            }

            var limit = Regex.Match(line, @"\baccess-limit\s+(?<value>\d+)", RegexOptions.IgnoreCase);
            if (limit.Success)
                account.AccessLimit = limit.Groups["value"].Value;
        }

        foreach (var block in SplitSshUserBlocks(sshUserOutput))
        {
            var name = GetColonValue(block, "User Name");
            if (string.IsNullOrWhiteSpace(name))
                continue;

            if (!map.TryGetValue(name, out var account))
            {
                account = new AccountInfo { Username = name };
                map[name] = account;
            }

            account.SshAuthentication = GetColonValue(block, "Authentication type");
            account.SshServiceTypes = GetColonValue(block, "Service type");
        }

        foreach (var account in map.Values.OrderBy(x => x.Username))
        {
            account.Privilege = Dash(account.Privilege);
            account.ServiceTypes = Dash(account.ServiceTypes);
            account.SshAuthentication = Dash(account.SshAuthentication);
            account.SshServiceTypes = Dash(account.SshServiceTypes);
            account.WebAccess = Dash(account.WebAccess);
            account.SshAccess = Dash(account.SshAccess);
            account.AccessLimit = Dash(account.AccessLimit);
            _accounts.Add(account);
        }
    }

    private void ParseSnmp(
        string sysInfo,
        string config,
        string community,
        string usm,
        string targets)
    {
        var disabledExplicitly = config.Contains("snmp-agent protocol server disable",
            StringComparison.OrdinalIgnoreCase);

        var version = Regex.Match(sysInfo,
            @"SNMP version running in the system:\s*(?:\r?\n)?\s*(?<value>[^\r\n]+)",
            RegexOptions.IgnoreCase);

        var versions = version.Success ? version.Groups["value"].Value.Trim() : "-";

        bool sysInfoWorks = !sysInfo.StartsWith("[") &&
                            sysInfo.Contains("SNMP version", StringComparison.OrdinalIgnoreCase);

        var agentState = disabledExplicitly
            ? LocalizationService.T("ExplicitlyDisabled")
            : sysInfoWorks ? LocalizationService.T("EnabledLabel") : LocalizationService.T("UnknownLabel");

        SnmpAgentText.Text = agentState;
        SnmpVersionText.Text = versions;

        var v3Count = CountMeaningfulRows(usm,
            "User name", "Engine ID", "Total", "----", UnsupportedOutputPrefix, ReadErrorPrefix);
        var targetCount = CountMeaningfulRows(targets,
            "Target-host", "Total", "----", UnsupportedOutputPrefix, ReadErrorPrefix);

        SnmpV3UsersText.Text = _inventoryParser.ParseSnmpUsers(usm).Count.ToString();
        SnmpTargetsText.Text = targetCount > 0 ? targetCount.ToString() : "0";

        var contact = ExtractSectionValue(sysInfo, "The contact person for this managed node:");
        var location = ExtractSectionValue(sysInfo, "The physical location of this node:");

        OverviewSnmpText.Text = versions != "-" ? versions : agentState;
        OverviewSnmpText.Foreground = disabledExplicitly ? Brushes.OrangeRed : Brushes.LightGreen;
    }

    private void UpdateOverview(
        string webConfig,
        string webUsers,
        string sshStatus,
        string snmpInfo,
        string snmpConfig)
    {
        var webEnabled = Regex.Match(webConfig,
            @"Webm server enable\s*:\s*(?<v>\w+)", RegexOptions.IgnoreCase);
        var isWebEnabled = webEnabled.Success &&
                           webEnabled.Groups["v"].Value.Equals("true", StringComparison.OrdinalIgnoreCase);

        OverviewWebText.Text = isWebEnabled ? LocalizationService.T("EnabledLabel") : LocalizationService.T("DisabledLabel");
        OverviewWebText.Foreground = isWebEnabled ? Brushes.Orange : Brushes.LightGreen;

        OverviewSessionText.Text = _activeSessions.Count.ToString();
        OverviewAccountText.Text = _accounts.Count.ToString();

        var stelnet = Regex.Match(sshStatus,
            @"STELNET IPv4 server\s*:\s*(?<v>\w+)|STelnet server\s*:\s*(?<v2>\w+)",
            RegexOptions.IgnoreCase);

        var sshValue = stelnet.Success
            ? (stelnet.Groups["v"].Success ? stelnet.Groups["v"].Value : stelnet.Groups["v2"].Value)
            : "-";

        OverviewSshText.Text = sshValue;

        if (OverviewSnmpText.Text == "-")
        {
            var v = Regex.Match(snmpInfo,
                @"SNMP version running in the system:\s*(?:\r?\n)?\s*(?<value>[^\r\n]+)",
                RegexOptions.IgnoreCase);
            OverviewSnmpText.Text = v.Success ? v.Groups["value"].Value.Trim() : LocalizationService.T("UnknownLabel");
        }
    }

    private static void ParseKeyValueLines(
        string output,
        ObservableCollection<DiagnosticKeyValue> target)
    {
        target.Clear();

        foreach (var raw in Lines(output))
        {
            var m = Regex.Match(raw, @"^\s*(?<key>[^:]+?)\s*:\s*(?<value>.*)$");
            if (!m.Success)
                continue;

            target.Add(new DiagnosticKeyValue
            {
                Property = m.Groups["key"].Value.Trim(),
                Value = m.Groups["value"].Value.Trim()
            });
        }
    }

    private static IEnumerable<string> SplitSshUserBlocks(string output)
    {
        var normalized = (output ?? "").Replace("\r", "");
        var starts = Regex.Matches(normalized, @"(?m)^\s*User Name\s*:");
        if (starts.Count == 0)
            yield break;

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            yield return normalized[start..end];
        }
    }

    private static string GetColonValue(string block, string key)
    {
        var m = Regex.Match(block,
            $@"(?mi)^\s*{Regex.Escape(key)}\s*:\s*(?<value>.*)$");
        return m.Success ? m.Groups["value"].Value.Trim() : "";
    }

    private static int CountMeaningfulRows(string output, params string[] excluded)
    {
        if (string.IsNullOrWhiteSpace(output) || output.StartsWith("["))
            return 0;

        return Lines(output)
            .Select(x => x.Trim())
            .Count(x => !string.IsNullOrWhiteSpace(x) &&
                        !excluded.Any(e => x.Contains(e, StringComparison.OrdinalIgnoreCase)) &&
                        !x.All(c => c is '-' or '='));
    }

    private static string ExtractSectionValue(string output, string heading)
    {
        var index = output.IndexOf(heading, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return "-";

        var after = output[(index + heading.Length)..]
            .Replace("\r", "")
            .Split('\n')
            .Select(x => x.Trim())
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

        return string.IsNullOrWhiteSpace(after) ? "-" : after;
    }

    private static string MaskSensitiveSnmp(string text)
    {
        // Never make the GUI a convenient place to copy SNMP secrets.
        return Regex.Replace(text,
            @"(?im)(community(?:-name)?\s+)(\S+)",
            "$1********");
    }

    private static string JoinOutputs(params (string Command, string Output)[] items)
    {
        var sb = new StringBuilder();
        foreach (var item in items)
        {
            sb.AppendLine($"> {item.Command}");
            sb.AppendLine(string.IsNullOrWhiteSpace(item.Output) ? LocalizationService.T("NoOutput") : item.Output.Trim());
            sb.AppendLine(new string('-', 88));
        }
        return sb.ToString();
    }

    private static IEnumerable<string> Lines(string output) =>
        (output ?? "").Replace("\r", "").Split('\n');

    private static string Dash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value;

    private void ClearAll()
    {
        _activeSessions.Clear();
        _accounts.Clear();
        _webProperties.Clear();
        _sshProperties.Clear();
        _snmpUsers.Clear();
        _snmpGroups.Clear();
        _neighbors.Clear();

        AuditOutputTextBox.Clear();
        WebUsersRawTextBox.Clear();
        WebRawTextBox.Clear();
        SshRawTextBox.Clear();
        SnmpInfoTextBox.Clear();
        SnmpRawTextBox.Clear();

        OverviewWebText.Text = "-";
        OverviewSessionText.Text = "-";
        OverviewAccountText.Text = "-";
        OverviewSshText.Text = "-";
        OverviewSnmpText.Text = "-";
        SnmpAgentText.Text = "-";
        SnmpVersionText.Text = "-";
        SnmpV3UsersText.Text = "-";
        SnmpGroupsText.Text = "-";
        SnmpTargetsText.Text = "-";
        NeighborCountText.Text = LocalizationService.Format("NeighborCount", 0);
    }

    private async Task RefreshMacTableAsync(bool force = false)
    {
        var output = await Query("display mac-address", 20, force);
        var snapshot = _inventoryParser.ParseMacAddresses(output);
        var now = DateTime.Now;

        foreach (var current in snapshot)
        {
            var key = $"{current.MacAddress}|{current.Vlan}";

            if (_macHistory.TryGetValue(key, out var previous))
            {
                current.FirstSeen = previous.FirstSeen == default ? now : previous.FirstSeen;
                current.LastSeen = now;

                if (!string.Equals(previous.Port, current.Port, StringComparison.OrdinalIgnoreCase))
                {
                    current.PreviousPort = previous.Port;
                    current.TrackingState = "Moved";

                    _macMoves.Insert(0, new MacMoveEvent
                    {
                        Time = now,
                        MacAddress = current.MacAddress,
                        Vlan = current.Vlan,
                        FromPort = previous.Port,
                        ToPort = current.Port
                    });
                }
                else
                {
                    current.PreviousPort = previous.PreviousPort;
                    current.TrackingState = "Stable";
                }
            }
            else
            {
                current.FirstSeen = now;
                current.LastSeen = now;
                current.TrackingState = "New";
            }

            _macHistory[key] = new MacAddressInfo
            {
                MacAddress = current.MacAddress,
                Vlan = current.Vlan,
                Port = current.Port,
                Type = current.Type,
                PreviousPort = current.PreviousPort,
                TrackingState = current.TrackingState,
                FirstSeen = current.FirstSeen,
                LastSeen = current.LastSeen
            };
        }

        _macAddresses.Clear();
        foreach (var item in snapshot.OrderBy(x => x.Port).ThenBy(x => x.MacAddress))
            _macAddresses.Add(item);

        _macView?.Refresh();
        MacCountText.Text = $"{_macAddresses.Count} MAC";

        // Keep only a practical in-session event history.
        while (_macMoves.Count > 500)
            _macMoves.RemoveAt(_macMoves.Count - 1);
    }

    private bool FilterMac(object item)
    {
        if (item is not MacAddressInfo mac)
            return false;

        var q = MacSearchTextBox?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(q))
            return true;

        return mac.MacAddress.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               mac.Port.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               mac.Vlan.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               mac.Type.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void MacSearchTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
        _macView?.Refresh();

    private async void RefreshMacButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, LocalizationService.T("RefreshingMacTable"));
            await RefreshMacTableAsync(true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, string text = "")
    {
        BusyText.Text = text;
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsTabs.IsEnabled = !busy;
        RefreshDiagnosticsButton.IsEnabled = !busy;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
