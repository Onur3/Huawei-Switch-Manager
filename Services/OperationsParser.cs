using System.Text.RegularExpressions;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class OperationsParser
{
    private readonly NetworkInventoryParser _inventory = new();

    public List<NetworkDeviceInfo> CorrelateDevices(string arpOutput, string macOutput, string lldpOutput)
    {
        var macs = _inventory.ParseMacAddresses(macOutput);
        var neighbors = _inventory.ParseLldpNeighbors(lldpOutput);
        var result = new List<NetworkDeviceInfo>();

        foreach (var raw in Lines(arpOutput))
        {
            var line = raw.Trim();
            var m = Regex.Match(line,
                @"(?<ip>\d{1,3}(?:\.\d{1,3}){3})\s+(?<mac>[0-9a-fA-F:-]{12,17}|[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4})\s+(?<expire>\S+)\s+(?<type>\S+)\s+(?<if>\S+)",
                RegexOptions.IgnoreCase);
            if (!m.Success) continue;

            var normalized = NetworkInventoryParser.NormalizeMac(m.Groups["mac"].Value);
            var mac = macs.FirstOrDefault(x => x.MacAddress.Equals(normalized, StringComparison.OrdinalIgnoreCase));
            var neighbor = neighbors.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(mac?.Port) &&
                x.LocalInterface.Replace(" ", "").Equals(mac.Port.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));

            result.Add(new NetworkDeviceInfo
            {
                IpAddress = m.Groups["ip"].Value,
                MacAddress = normalized,
                Interface = m.Groups["if"].Value,
                MacPort = mac?.Port ?? "-",
                Vlan = mac?.Vlan ?? "-",
                NeighborName = neighbor?.NeighborDevice ?? "-",
                NeighborPort = neighbor?.NeighborInterface ?? "-",
                Source = "ARP + MAC" + (neighbor != null ? " + LLDP" : "")
            });
        }

        return result;
    }

    public SwitchHealthSnapshot ParseHealth(
        string name, string version, string cpu, string memory,
        string deviceInfo, string ssh, string web, string snmp,
        IEnumerable<SwitchPort> ports, IEnumerable<SecurityFinding> security)
    {
        var snapshot = new SwitchHealthSnapshot { DeviceName = name };
        snapshot.Uptime = Extract(version, @"uptime is\s+(?<v>[^\r\n]+)") ?? "-";
        snapshot.Cpu = Extract(cpu, @"(?i)(?:cpu.*?usage|system cpu usage).*?[:=]\s*(?<v>\d+%?)") ?? FirstPercent(cpu);
        snapshot.Memory = Extract(memory, @"(?i)(?:memory.*?usage).*?[:=]\s*(?<v>\d+%?)") ?? FirstPercent(memory);
        snapshot.Temperature = Extract(deviceInfo, @"(?i)temperature.*?[:=]\s*(?<v>[-\d.]+\s*°?C?)") ?? "-";

        var list = ports.ToList();
        snapshot.TotalPorts = list.Count;
        snapshot.UpPorts = list.Count(x => x.IsUp);
        snapshot.DownPorts = list.Count - snapshot.UpPorts;
        snapshot.PoeFaults = list.Count(x => x.Poe.Contains("fault", StringComparison.OrdinalIgnoreCase));

        snapshot.SshEnabled = ssh.Contains("Enable", StringComparison.OrdinalIgnoreCase);
        snapshot.WebManagerEnabled = Regex.IsMatch(web, @"Webm server enable\s*:\s*true", RegexOptions.IgnoreCase);
        snapshot.SnmpEnabled = snmp.Contains("SNMP version", StringComparison.OrdinalIgnoreCase) &&
                               !snmp.Contains("disable", StringComparison.OrdinalIgnoreCase);
        snapshot.TelnetDetected = ssh.Contains("Telnet", StringComparison.OrdinalIgnoreCase) &&
                                  ssh.Contains("Enable", StringComparison.OrdinalIgnoreCase);

        snapshot.SecurityWarnings = security.Count(x => x.Severity is "Warning" or "Critical");

        int score = 100;
        score -= Math.Min(25, snapshot.SecurityWarnings * 5);
        score -= Math.Min(15, snapshot.PoeFaults * 5);
        if (!snapshot.SshEnabled) score -= 20;
        if (snapshot.TelnetDetected) score -= 15;
        snapshot.HealthScore = Math.Max(0, score);
        return snapshot;
    }

    public List<SecurityFinding> BuildSecurityFindings(
        string aaa, string userInterface, string ssh, string web, string snmpConfig, string snmpInfo)
    {
        var result = new List<SecurityFinding>();

        if (Regex.IsMatch(web, @"Webm server enable\s*:\s*true", RegexOptions.IgnoreCase))
            result.Add(F("Warning", "Web Manager", "Web Manager açık.", "Gerekmiyorsa kapat; gerekiyorsa yönetim VLAN/ACL ile sınırla."));

        if (Regex.IsMatch(userInterface, @"protocol inbound\s+all", RegexOptions.IgnoreCase) ||
            userInterface.Contains("telnet", StringComparison.OrdinalIgnoreCase))
            result.Add(F("Critical", "VTY", "Telnet/all protokol erişimi tespit edildi.", "VTY inbound protokolünü yalnızca SSH ile sınırla."));

        if (Regex.IsMatch(snmpConfig, @"community\s+(read|write)", RegexOptions.IgnoreCase))
            result.Add(F("Warning", "SNMP", "SNMP community (v1/v2c) yapılandırması mevcut.", "Mümkünse SNMPv3 authPriv kullan."));

        if (snmpInfo.Contains("SNMPv3", StringComparison.OrdinalIgnoreCase))
            result.Add(F("Info", "SNMP", "SNMPv3 aktif.", "SNMPv3 user/group/ACL ayarlarını düzenli denetle."));

        var level15 = Regex.Matches(aaa, @"local-user\s+(?<u>\S+).*?(?:privilege level|level)\s+15",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (level15.Count > 0)
            result.Add(F("Info", "AAA", $"{level15.Count} adet level 15 yönetici hesabı tespit edildi.", "Yetkileri least-privilege prensibiyle gözden geçir."));

        if (!ssh.Contains("Enable", StringComparison.OrdinalIgnoreCase))
            result.Add(F("Critical", "SSH", "SSH/STelnet server aktif görünmüyor.", "Güvenli uzaktan yönetim için SSH v2 kullan."));

        if (result.Count == 0)
            result.Add(F("Info", "Security", "Belirgin risk tespit edilmedi.", "Periyodik audit devam etmeli."));

        return result;
    }

    public List<StpPortInfo> ParseStp(string output)
    {
        var result = new List<StpPortInfo>();
        foreach (var raw in Lines(output))
        {
            var m = Regex.Match(raw,
                @"(?<if>(?:GE|XGE|10GE|25GE|40GE|100GE|Eth-Trunk)\S*)\s+(?<role>ROOT|DESI|ALTE|BACK|MASTER|DISA\w*)\s+(?<state>FORWARDING|DISCARDING|LEARNING|BLOCKING|\S+)",
                RegexOptions.IgnoreCase);
            if (m.Success)
                result.Add(new StpPortInfo { Interface=m.Groups["if"].Value, Role=m.Groups["role"].Value, State=m.Groups["state"].Value });
        }
        return result;
    }

    public List<EthTrunkInfo> ParseEthTrunk(string output)
    {
        var result = new List<EthTrunkInfo>();
        string trunk = "", mode = "";
        foreach (var raw in Lines(output))
        {
            var t = Regex.Match(raw, @"(?i)Eth-Trunk\d+");
            if (t.Success) trunk = t.Value;
            var mm = Regex.Match(raw, @"(?i)working mode\s*:\s*(?<v>\S+)");
            if (mm.Success) mode = mm.Groups["v"].Value;

            var member = Regex.Match(raw,
                @"(?<if>(?:GE|XGE|10GE|25GE|40GE|100GE)\S+).*?(?<status>Selected|Unselect|Up|Down)",
                RegexOptions.IgnoreCase);
            if (member.Success)
                result.Add(new EthTrunkInfo { Trunk=trunk, Mode=mode, Member=member.Groups["if"].Value, Status=member.Groups["status"].Value });
        }
        return result;
    }


    public List<InterfaceHealthInfo> ParseAllInterfaceHealth(string output, IEnumerable<SwitchPort>? knownPorts = null)
    {
        var result = new List<InterfaceHealthInfo>();
        var normalized = (output ?? "").Replace("\r", "");

        var pattern = @"(?mi)^\s*(?<if>(?:GigabitEthernet|GE|XGigabitEthernet|XGE|10GE|25GE|40GE|100GE|Eth-Trunk)\s*\S*)\s+current state\s*:\s*(?<state>[^\n]+)";
        var starts = Regex.Matches(normalized, pattern);

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            var block = normalized[start..end];

            var name = NormalizeInterfaceName(starts[i].Groups["if"].Value.Trim());
            var state = starts[i].Groups["state"].Value.Trim();
            var speed = Extract(block, @"(?i)(?:Speed|Port Mode)\s*:\s*(?<v>[^,\n]+)") ?? "-";
            var duplex = Extract(block, @"(?i)Duplex\s*:\s*(?<v>[^,\n]+)") ?? "-";
            var inputRate = Extract(block, @"(?i)Last\s+\d+\s+seconds\s+input\s+rate\s+(?<v>[^\n]+)") ?? "-";
            var outputRate = Extract(block, @"(?i)Last\s+\d+\s+seconds\s+output\s+rate\s+(?<v>[^\n]+)") ?? "-";

            long inputErrors = FirstLong(block,
                @"(?i)input errors?\s*[:=]?\s*(?<v>\d+)",
                @"(?i)Input.*?Errors?\s*[:=]?\s*(?<v>\d+)");
            long outputErrors = FirstLong(block,
                @"(?i)output errors?\s*[:=]?\s*(?<v>\d+)",
                @"(?i)Output.*?Errors?\s*[:=]?\s*(?<v>\d+)");
            long crc = FirstLong(block, @"(?i)CRC\s*[:=]?\s*(?<v>\d+)");
            long discards = FirstLong(block,
                @"(?i)discard\w*\s*[:=]?\s*(?<v>\d+)",
                @"(?i)Discards?\s*[:=]?\s*(?<v>\d+)");

            result.Add(new InterfaceHealthInfo
            {
                Interface = name,
                State = state,
                Speed = speed,
                Duplex = duplex,
                InputRate = inputRate,
                OutputRate = outputRate,
                InputErrors = inputErrors,
                OutputErrors = outputErrors,
                CrcErrors = crc,
                Discards = discards,
                Health = crc > 0 || inputErrors > 10 || outputErrors > 10 || discards > 100 ? "Warning" : "OK"
            });
        }

        if (knownPorts != null)
        {
            var existing = result
                .Select(x => NormalizeInterfaceKey(x.Interface))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var port in knownPorts)
            {
                if (existing.Contains(NormalizeInterfaceKey(port.Interface)))
                    continue;

                result.Add(new InterfaceHealthInfo
                {
                    Interface = port.Interface,
                    State = port.PhysicalState,
                    Speed = "-",
                    Duplex = "-",
                    InputRate = "-",
                    OutputRate = "-",
                    Health = "No detail"
                });
            }
        }

        return result
            .OrderBy(x => InterfaceSortKey(x.Interface))
            .ThenBy(x => x.Interface)
            .ToList();
    }

    private static string NormalizeInterfaceName(string name) =>
        Regex.Replace(name ?? "", @"\s+", "");

    private static string NormalizeInterfaceKey(string name) =>
        NormalizeInterfaceName(name)
            .Replace("GigabitEthernet", "GE", StringComparison.OrdinalIgnoreCase)
            .ToUpperInvariant();

    private static int InterfaceSortKey(string name)
    {
        var m = Regex.Match(name ?? "", @"(\d+)$");
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : int.MaxValue;
    }

    private static long FirstLong(string text, params string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            var m = Regex.Match(text ?? "", pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (m.Success && long.TryParse(m.Groups["v"].Value, out var value))
                return value;
        }
        return 0;
    }
    private static SecurityFinding F(string sev, string cat, string finding, string recommendation) =>
        new() { Severity=sev, Category=cat, Finding=finding, Recommendation=recommendation };

    private static string? Extract(string text, string pattern)
    {
        var m = Regex.Match(text ?? "", pattern, RegexOptions.IgnoreCase);
        return m.Success ? m.Groups["v"].Value.Trim() : null;
    }

    private static string FirstPercent(string text)
    {
        var m = Regex.Match(text ?? "", @"\b\d{1,3}(?:\.\d+)?%");
        return m.Success ? m.Value : "-";
    }

    private static IEnumerable<string> Lines(string text) =>
        (text ?? "").Replace("\r","").Split('\n');
}
