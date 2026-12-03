using System.Text.RegularExpressions;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

public class NetworkInventoryParser
{
    public List<SnmpUserInfo> ParseSnmpUsers(string output)
    {
        var result = new List<SnmpUserInfo>();
        var normalized = Normalize(output);

        var starts = Regex.Matches(normalized, @"(?mi)^\s*User name\s*:");
        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            var block = normalized[start..end];

            var item = new SnmpUserInfo
            {
                Username = Value(block, "User name"),
                EngineId = CleanEngine(Value(block, "Engine ID")),
                Group = Value(block, "Group name"),
                Authentication = FirstNonEmpty(Value(block, "Authentication Protocol"), Value(block, "Authentication mode")),
                Privacy = FirstNonEmpty(Value(block, "Privacy Protocol"), ExtractPrivacyMode(block)),
                State = FirstNonEmpty(Value(block, "State"), Value(block, "User status")),
                Storage = FirstNonEmpty(Value(block, "Storage type"), Value(block, "Storage-type")),
                Acl = Value(block, "Acl")
            };

            if (!string.IsNullOrWhiteSpace(item.Username))
                result.Add(item);
        }

        return result;
    }

    public List<SnmpGroupInfo> ParseSnmpGroups(string output)
    {
        var result = new List<SnmpGroupInfo>();
        var normalized = Normalize(output);
        var starts = Regex.Matches(normalized, @"(?mi)^\s*Group name\s*:");

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            var block = normalized[start..end];

            var item = new SnmpGroupInfo
            {
                Group = Value(block, "Group name"),
                SecurityModel = Value(block, "Security model"),
                ReadView = Value(block, "Readview"),
                WriteView = Value(block, "Writeview"),
                NotifyView = Value(block, "Notifyview"),
                Storage = FirstNonEmpty(Value(block, "Storage-type"), Value(block, "Storage type")),
                Acl = Value(block, "Acl")
            };

            if (!string.IsNullOrWhiteSpace(item.Group))
                result.Add(item);
        }

        return result;
    }

    public List<LldpNeighborInfo> ParseLldpNeighbors(string output)
    {
        var result = new List<LldpNeighborInfo>();
        var normalized = Normalize(output);

        // Detailed V600 output: "<interface> has N neighbor(s):"
        var starts = Regex.Matches(normalized,
            @"(?mi)^(?<local>\S+(?:\s+\S+)?)\s+has\s+\d+\s+neighbor");

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i].Index;
            int end = i + 1 < starts.Count ? starts[i + 1].Index : normalized.Length;
            var block = normalized[start..end];

            result.Add(new LldpNeighborInfo
            {
                LocalInterface = starts[i].Groups["local"].Value.Trim(),
                NeighborDevice = Value(block, "System name"),
                NeighborInterface = Value(block, "Port ID"),
                ChassisId = Value(block, "Chassis ID"),
                ManagementAddress = Value(block, "Management address"),
                Capabilities = FirstNonEmpty(Value(block, "System capabilities enabled"), Value(block, "System capabilities supported")),
                ExpireTime = Value(block, "Expired time")
            });
        }

        if (result.Count > 0)
            return result;

        // Brief fixed/space-delimited fallback.
        foreach (var raw in normalized.Split('\n'))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) ||
                line.StartsWith("Local Interface", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("---"))
                continue;

            var m = Regex.Match(line,
                @"^(?<local>(?:GE|GigabitEthernet|XGE|10GE|25GE|40GE|100GE|Eth-Trunk)\s*\S+)\s+(?<expire>\d+)\s+(?<remoteif>\S+)\s+(?<device>.+)$",
                RegexOptions.IgnoreCase);

            if (!m.Success) continue;

            result.Add(new LldpNeighborInfo
            {
                LocalInterface = m.Groups["local"].Value.Trim(),
                ExpireTime = m.Groups["expire"].Value.Trim() + "s",
                NeighborInterface = m.Groups["remoteif"].Value.Trim(),
                NeighborDevice = m.Groups["device"].Value.Trim()
            });
        }

        return result;
    }

    public List<MacAddressInfo> ParseMacAddresses(string output)
    {
        var result = new List<MacAddressInfo>();

        foreach (var raw in Normalize(output).Split('\n'))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) ||
                line.StartsWith("MAC Address", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("---") ||
                line.StartsWith("Total", StringComparison.OrdinalIgnoreCase))
                continue;

            // V600/common Huawei:
            // xxxx-xxxx-xxxx  VLAN/VSI/BD  Learned-From  Type [Age]
            var m = Regex.Match(line,
                @"^(?<mac>[0-9a-fA-F]{4}[-:][0-9a-fA-F]{4}[-:][0-9a-fA-F]{4}|[0-9a-fA-F]{2}(?:[:-][0-9a-fA-F]{2}){5})\s+" +
                @"(?<vlan>\S+)\s+(?<port>\S+(?:\s*\S+)?)\s+(?<type>dynamic|static|blackhole|sticky|security|authen|guest|snooping|\S+)",
                RegexOptions.IgnoreCase);

            if (!m.Success)
                continue;

            result.Add(new MacAddressInfo
            {
                MacAddress = NormalizeMac(m.Groups["mac"].Value),
                Vlan = m.Groups["vlan"].Value,
                Port = m.Groups["port"].Value.Trim(),
                Type = m.Groups["type"].Value
            });
        }

        return result;
    }

    private static string Value(string block, string key)
    {
        var m = Regex.Match(block,
            $@"(?mi)^\s*{Regex.Escape(key)}\s*:\s*(?<v>.*)$");
        return m.Success ? Clean(m.Groups["v"].Value) : "";
    }

    private static string ExtractPrivacyMode(string block)
    {
        var m = Regex.Match(block,
            @"(?mi)Privacy mode\s*:\s*(?<v>\S+)");
        return m.Success ? m.Groups["v"].Value.Trim() : "";
    }

    private static string CleanEngine(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return Regex.Replace(value, @"\s+(active|inactive)$", "", RegexOptions.IgnoreCase).Trim();
    }

    private static string Clean(string value) =>
        value.Replace("\r", "").Trim();

    private static string Normalize(string value) =>
        (value ?? "").Replace("\r", "");

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";

    public static string NormalizeMac(string? mac)
    {
        var hex = Regex.Replace(mac ?? "", "[^0-9A-Fa-f]", "").ToUpperInvariant();
        if (hex.Length != 12) return mac?.ToUpperInvariant() ?? "";
        return $"{hex[..4]}-{hex.Substring(4,4)}-{hex.Substring(8,4)}";
    }
}
