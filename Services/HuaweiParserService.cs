using System.Globalization;
using System.Text.RegularExpressions;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class HuaweiParserService
{
    public List<SwitchPort> ParseInterfaceBrief(string output)
    {
        var result = new List<SwitchPort>();

        foreach (var raw in Lines(output))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || ShouldSkipInterfaceBrief(line))
                continue;

            var m = Regex.Match(line,
                @"^(?<if>(?:GE|GigabitEthernet|XGE|10GE|25GE|40GE|100GE|MultiGE|Eth-Trunk)\s*\S*)\s+(?<phy>\*?down|!?down|\^?down|up)\s+(?<proto>\*?down|!?down|\^?down|up)\b",
                RegexOptions.IgnoreCase);

            if (!m.Success) continue;

            result.Add(new SwitchPort
            {
                Interface = Regex.Replace(m.Groups["if"].Value.Trim(), @"\s+", " "),
                PhysicalState = NormalizeState(m.Groups["phy"].Value),
                ProtocolState = NormalizeState(m.Groups["proto"].Value)
            });
        }

        return result;
    }

    public void MergePortVlanInfo(List<SwitchPort> ports, string output)
    {
        var lines = Lines(output);
        var headerIndex = lines.FindIndex(x =>
            x.Contains("Link Type", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("PVID", StringComparison.OrdinalIgnoreCase));

        if (headerIndex < 0) return;

        var header = lines[headerIndex];
        int portStart = IndexOf(header, "Port");
        int linkStart = IndexOf(header, "Link Type");
        int pvidStart = IndexOf(header, "PVID");
        int vlanStart = FirstIndex(header, "Trunk VLAN List", "VLAN List");
        int descStart = IndexOf(header, "Port Description");

        if (portStart < 0 || linkStart < 0 || pvidStart < 0) return;

        foreach (var raw in lines.Skip(headerIndex + 1))
        {
            if (IsSeparator(raw) || string.IsNullOrWhiteSpace(raw)) continue;

            var portText = Slice(raw, portStart, linkStart).Trim();
            if (!LooksLikeInterface(portText)) continue;

            var linkText = Slice(raw, linkStart, pvidStart).Trim();

            int pvidEnd = vlanStart >= 0 ? vlanStart :
                          descStart >= 0 ? descStart : raw.Length;
            var pvidText = Slice(raw, pvidStart, pvidEnd).Trim();

            string vlanText = "";
            if (vlanStart >= 0)
            {
                int vlanEnd = descStart > vlanStart ? descStart : raw.Length;
                vlanText = Slice(raw, vlanStart, vlanEnd).Trim();
            }

            string description = "";
            if (descStart >= 0 && raw.Length > descStart)
                description = raw[descStart..].Trim();

            var port = FindPort(ports, portText);
            if (port == null) continue;

            port.LinkType = linkText;
            port.Pvid = FirstToken(pvidText);
            port.AllowedVlans = CleanVlanText(vlanText);

            if (!string.IsNullOrWhiteSpace(description))
                port.Description = description;
        }
    }

    public void MergeInterfaceDescriptions(List<SwitchPort> ports, string output)
    {
        var lines = Lines(output);
        var headerIndex = lines.FindIndex(x =>
            x.Contains("Interface", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("Description", StringComparison.OrdinalIgnoreCase));

        if (headerIndex < 0) return;

        var header = lines[headerIndex];
        int ifStart = IndexOf(header, "Interface");
        int phyStart = FirstIndex(header, "PHY", "Physical");
        int protoStart = IndexOf(header, "Protocol");
        int descStart = IndexOf(header, "Description");

        if (ifStart < 0 || descStart < 0) return;

        foreach (var raw in lines.Skip(headerIndex + 1))
        {
            if (IsSeparator(raw) || string.IsNullOrWhiteSpace(raw)) continue;

            int interfaceEnd = phyStart > ifStart ? phyStart :
                               protoStart > ifStart ? protoStart : descStart;

            var portText = Slice(raw, ifStart, interfaceEnd).Trim();
            if (!LooksLikeInterface(portText)) continue;

            var port = FindPort(ports, portText);
            if (port != null)
                port.Description = raw.Length > descStart ? raw[descStart..].Trim() : "";
        }
    }

    public void MergePoeState(List<SwitchPort> ports, string output)
    {
        var lines = Lines(output);
        var headerIndex = lines.FindIndex(x =>
            x.Contains("PortName", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("PowerOn/Off", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("Enabled", StringComparison.OrdinalIgnoreCase));

        if (headerIndex < 0) return;

        var header = lines[headerIndex];
        int portStart = IndexOf(header, "PortName");
        int powerStart = IndexOf(header, "PowerOn/Off");
        int enabledStart = IndexOf(header, "Enabled");
        int fastStart = IndexOf(header, "FAST-ON");
        int priorityStart = IndexOf(header, "Priority");
        int statusStart = IndexOf(header, "Status");

        foreach (var raw in lines.Skip(headerIndex + 1))
        {
            if (IsSeparator(raw) || string.IsNullOrWhiteSpace(raw)) continue;

            var portText = Slice(raw, portStart, powerStart).Trim();
            if (!LooksLikeInterface(portText)) continue;

            var powerOnOff = Slice(raw, powerStart, enabledStart).Trim();
            int enabledEnd = NextColumn(enabledStart, raw.Length, fastStart, priorityStart, statusStart);
            var enabled = Slice(raw, enabledStart, enabledEnd).Trim();
            var status = statusStart >= 0 && raw.Length > statusStart ? raw[statusStart..].Trim() : "";

            var port = FindPort(ports, portText);
            if (port == null) continue;

            if (enabled.Equals("disable", StringComparison.OrdinalIgnoreCase))
                port.Poe = "Disabled";
            else if (powerOnOff.Equals("on", StringComparison.OrdinalIgnoreCase))
                port.Poe = string.IsNullOrWhiteSpace(status) ? "ON" : $"ON · {status}";
            else
                port.Poe = string.IsNullOrWhiteSpace(status) ? "Enabled · Idle" : $"Enabled · {status}";
        }
    }

    public void MergePoePower(List<SwitchPort> ports, string output)
    {
        var lines = Lines(output);
        var headerIndex = lines.FindIndex(x =>
            x.Contains("PortName", StringComparison.OrdinalIgnoreCase) &&
            x.Contains("CURPW", StringComparison.OrdinalIgnoreCase));

        if (headerIndex < 0) return;

        var header = lines[headerIndex];
        int portStart = IndexOf(header, "PortName");
        int classStart = IndexOf(header, "Class");
        int currentStart = IndexOf(header, "CURPW");
        int peakStart = IndexOf(header, "PKPW");

        foreach (var raw in lines.Skip(headerIndex + 1))
        {
            if (IsSeparator(raw) || string.IsNullOrWhiteSpace(raw)) continue;

            int portEnd = classStart > portStart ? classStart : currentStart;
            var portText = Slice(raw, portStart, portEnd).Trim();
            if (!LooksLikeInterface(portText)) continue;

            int currentEnd = peakStart > currentStart ? peakStart : raw.Length;
            var currentToken = FirstToken(Slice(raw, currentStart, currentEnd));

            var port = FindPort(ports, portText);
            if (port != null &&
                double.TryParse(currentToken, NumberStyles.Any, CultureInfo.InvariantCulture, out var mw))
                port.PoePower = $"{mw / 1000d:0.0} W";
        }
    }

    private static SwitchPort? FindPort(List<SwitchPort> ports, string name)
    {
        var key = NormalizeInterfaceKey(name);
        return ports.FirstOrDefault(p => NormalizeInterfaceKey(p.Interface) == key);
    }

    private static string NormalizeInterfaceKey(string value)
    {
        var v = Regex.Replace(value ?? "", @"\s+", "");
        v = v.Replace("GigabitEthernet", "GE", StringComparison.OrdinalIgnoreCase);
        return v.ToUpperInvariant();
    }

    private static bool LooksLikeInterface(string value) =>
        Regex.IsMatch(value.Trim(),
            @"^(GE|GigabitEthernet|XGE|10GE|25GE|40GE|100GE|MultiGE|Eth-Trunk)",
            RegexOptions.IgnoreCase);

    private static List<string> Lines(string output) =>
        (output ?? "").Replace("\r", "").Split('\n').ToList();

    private static bool ShouldSkipInterfaceBrief(string line) =>
        line.StartsWith("Interface", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("*down:", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("!down:", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("^down:", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("(l):", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("(s):", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("(d):", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("(ed):", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("The number of", StringComparison.OrdinalIgnoreCase) ||
        IsSeparator(line);

    private static string NormalizeState(string value) =>
        value.Contains("down", StringComparison.OrdinalIgnoreCase) ? "down" : "up";

    private static bool IsSeparator(string line)
    {
        var t = line.Trim();
        return t.Length >= 3 && t.All(c => c is '-' or '=');
    }

    private static int IndexOf(string source, string value) =>
        source.IndexOf(value, StringComparison.OrdinalIgnoreCase);

    private static int FirstIndex(string source, params string[] values)
    {
        foreach (var value in values)
        {
            var i = IndexOf(source, value);
            if (i >= 0) return i;
        }
        return -1;
    }

    private static string Slice(string value, int start, int end)
    {
        if (start < 0 || start >= value.Length || end <= start) return "";
        return value[start..Math.Min(end, value.Length)];
    }

    private static string FirstToken(string value) =>
        Regex.Split(value.Trim(), @"\s+").FirstOrDefault() ?? "";

    private static string CleanVlanText(string value)
    {
        value = value.Trim();
        return value is "" or "--" or "-" ? "-" : Regex.Replace(value, @"\s+", " ");
    }

    private static int NextColumn(int start, int fallback, params int[] columns)
    {
        var valid = columns.Where(x => x > start).ToArray();
        return valid.Length == 0 ? fallback : valid.Min();
    }
}
