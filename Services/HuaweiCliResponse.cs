using System.Text.RegularExpressions;

namespace HuaweiSwitchManager.Services;

internal static class HuaweiCliResponse
{
    private static readonly Regex Prompt = new(
        @"(?m)^\s*(?<prompt><[^<>\[\]\s\r\n]+>|\[[^<>\[\]\s\r\n]+\])[ \t]*\z",
        RegexOptions.CultureInvariant);

    private static readonly Regex Confirmation = new(
        @"(?i)\[\s*y\s*/\s*n\s*\]\s*[:?]?\s*\z",
        RegexOptions.CultureInvariant);

    private static readonly Regex Rejection = new(
        @"^\s*(?:%?\s*Error\s*:|%\s*(?:Unrecognized|Incomplete|Ambiguous|Wrong)|" +
        @"(?:Unrecognized|Incomplete|Ambiguous) command\b|Wrong parameter\b|Permission denied\b|Failure\s*:)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex SaveSuccess = new(
        @"^\s*(?:Info:\s*)?(?:Save the configuration successfully\b|Save configuration successfully\b|" +
        @"The (?:current )?configuration (?:has been|is) saved successfully\b)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static string? GetPrompt(string text, string? deviceName = null)
    {
        var match = Prompt.Match(text.TrimEnd());
        if (!match.Success) return null;

        var prompt = match.Groups["prompt"].Value;
        if (prompt[0] == '<')
            return deviceName == null || prompt[1..^1] == deviceName ? prompt : null;

        var context = prompt[1..^1].TrimStart('~', '*');
        return deviceName != null && (context == deviceName
            || context.StartsWith(deviceName + "-", StringComparison.Ordinal)) ? prompt : null;
    }

    internal static bool NeedsConfirmation(string text) => Confirmation.IsMatch(text);
    internal static bool WasRejected(string text) => Rejection.IsMatch(text);
    internal static bool WasSaved(string text) => !WasRejected(text) && SaveSuccess.IsMatch(text);

    internal static bool IsSingleCommand(string command) =>
        !string.IsNullOrWhiteSpace(command) && !command.Any(char.IsControl);

    internal static bool IsReadOnly(string command)
    {
        if (!IsSingleCommand(command)) return false;
        var verb = command.Split(' ', 2)[0];
        return verb.Equals("display", StringComparison.OrdinalIgnoreCase)
            || verb.Equals("ping", StringComparison.OrdinalIgnoreCase)
            || verb.Equals("tracert", StringComparison.OrdinalIgnoreCase)
            || verb.Equals("pwd", StringComparison.OrdinalIgnoreCase)
            || verb.Equals("dir", StringComparison.OrdinalIgnoreCase);
    }

    internal static string Clean(string text, string command, string? previousPrompt, string? prompt)
    {
        var lines = text.Trim().Split('\n').ToList();
        if (prompt is not null && lines[^1].Trim() == prompt) lines.RemoveAt(lines.Count - 1);
        if (lines.Count > 0)
        {
            var first = lines[0].Trim();
            if (first.Equals(command, StringComparison.OrdinalIgnoreCase) ||
                first.Equals(previousPrompt + command, StringComparison.OrdinalIgnoreCase))
                lines.RemoveAt(0);
        }
        return string.Join(Environment.NewLine, lines).Trim();
    }
}
