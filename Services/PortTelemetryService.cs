using System.Text.RegularExpressions;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class PortTelemetryService
{
    public void MergeMacCounts(List<SwitchPort> ports, string macOutput)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in (macOutput ?? "").Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            var m = Regex.Match(line,
                @"^(?<mac>[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4})\s+\S+\s+(?<port>\S+)",
                RegexOptions.IgnoreCase);
            if (!m.Success) continue;

            var key = NormalizePort(m.Groups["port"].Value);
            counts[key] = counts.TryGetValue(key, out var c) ? c + 1 : 1;
        }

        foreach (var port in ports)
        {
            var key = NormalizePort(port.Interface);
            port.MacCount = counts.TryGetValue(key, out var c) ? c : 0;
        }
    }

    public void MergeRates(List<SwitchPort> ports, string interfaceOutput)
    {
        var normalized = (interfaceOutput ?? "").Replace("\r", "");
        var starts = Regex.Matches(normalized,
            @"(?mi)^(?<if>(?:GE|GigabitEthernet|XGE|10GE|25GE|40GE|100GE|Eth-Trunk)\S*)\s+current state\s*:");

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            var block = normalized[start..end];
            var ifName = starts[i].Groups["if"].Value;
            var port = ports.FirstOrDefault(p => NormalizePort(p.Interface) == NormalizePort(ifName));
            if (port == null) continue;

            var input = Regex.Match(block,
                @"(?mi)^\s*Input(?:\s+bandwidth\s+utilization)?\s*:\s*(?<v>.+)$");
            var output = Regex.Match(block,
                @"(?mi)^\s*Output(?:\s+bandwidth\s+utilization)?\s*:\s*(?<v>.+)$");

            var inRate = Regex.Match(block,
                @"(?mi)^\s*Last\s+\d+\s+seconds\s+input\s+rate\s+(?<bps>\d+)\s+bits/sec");
            var outRate = Regex.Match(block,
                @"(?mi)^\s*Last\s+\d+\s+seconds\s+output\s+rate\s+(?<bps>\d+)\s+bits/sec");

            if (inRate.Success) port.RxRate = FormatRate(inRate.Groups["bps"].Value);
            if (outRate.Success) port.TxRate = FormatRate(outRate.Groups["bps"].Value);
        }
    }

    private static string FormatRate(string bpsText)
    {
        if (!double.TryParse(bpsText, out var bps)) return "-";
        if (bps >= 1_000_000_000) return $"{bps / 1_000_000_000d:0.0} Gbps";
        if (bps >= 1_000_000) return $"{bps / 1_000_000d:0.0} Mbps";
        if (bps >= 1_000) return $"{bps / 1_000d:0.0} Kbps";
        return $"{bps:0} bps";
    }

    private static string NormalizePort(string v) =>
        Regex.Replace(v ?? "", @"\s+", "")
            .Replace("GigabitEthernet", "GE", StringComparison.OrdinalIgnoreCase)
            .ToUpperInvariant();
}
