using System.Text.RegularExpressions;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

internal static class MacLookupResponse
{
    private static readonly Regex Address = new(
        @"\A(?:[0-9a-f]{12}|[0-9a-f]{2}(?<octet>[:-])(?:[0-9a-f]{2}\k<octet>){4}[0-9a-f]{2}|[0-9a-f]{4}(?<group>[-.:])[0-9a-f]{4}\k<group>[0-9a-f]{4})\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Total = new(
        @"^[ \t]*Total[ \t]+(?:items[ \t]+displayed|MAC[ \t]+addresses)[ \t]*[:=][ \t]*(?<count>\d+)[ \t]*\r?$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex Empty = new(
        @"^[ \t]*(?:Info:[ \t]*)?No[ \t]+MAC[ \t]+address[ \t]+(?:entry|entries)(?:[ \t]+(?:found|exists?|to[ \t]+display))?\.?[ \t]*\r?$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static string? NormalizeInput(string value)
    {
        var input = value.Trim();
        return Address.IsMatch(input) ? NetworkInventoryParser.NormalizeMac(input) : null;
    }

    internal static IReadOnlyList<MacAddressInfo>? FindMatches(string output, string address)
    {
        if (HuaweiCliResponse.WasRejected(output)) return null;

        var entries = new NetworkInventoryParser().ParseMacAddresses(output);
        var total = Total.Match(output);
        if (total.Success)
        {
            if (!int.TryParse(total.Groups["count"].Value, out var count) || count != entries.Count)
                return null;
        }
        else if (entries.Count == 0 && !Empty.IsMatch(output))
        {
            return null;
        }

        return entries.Where(entry => entry.MacAddress == address)
            .DistinctBy(entry => (entry.Vlan, entry.Port, entry.Type)).ToArray();
    }
}
