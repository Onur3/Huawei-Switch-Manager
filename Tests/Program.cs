using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

var tests = new (string Name, Action Run)[]
{
    ("Changes the command preview language without changing device commands", () =>
    {
        var builder = new HuaweiCommandBuilder();
        LocalizationService.SetLanguage("tr");
        var turkish = builder.BuildAccessVlan("GE0/0/17", 23);
        LocalizationService.SetLanguage("en");
        var english = builder.BuildAccessVlan("GE0/0/17", 23);
        Equal("Access VLAN Değiştir", turkish.Title);
        Equal("Change access VLAN", english.Title);
        Equal("Set port GE0/0/17 to access mode and set its PVID to 23.", english.Description);
        Equal(true, turkish.Commands.SequenceEqual(english.Commands));
    }),
    ("Localizes dashboard and stored audit text in the active language", () =>
    {
        var audit = new AuditEntry { Action = "Config Backup", Result = "Başarılı" };
        LocalizationService.SetLanguage("en");
        Equal("Configuration backup", audit.ActionText);
        Equal("Success", audit.ResultText);
        Equal("Excellent", new SwitchHealthSnapshot().HealthLabel);
        Equal(true, OperationsStorageService.BuildSimpleDiff("old", "new").Contains("ADDED / CHANGED LINES"));
        Equal("Moved", new MacAddressInfo { TrackingState = "Moved" }.TrackingStateText);

        LocalizationService.SetLanguage("tr");
        Equal("Yapılandırma yedeği", audit.ActionText);
        Equal("Başarılı", audit.ResultText);
        Equal("Mükemmel", new SwitchHealthSnapshot().HealthLabel);
        Equal(true, OperationsStorageService.BuildSimpleDiff("old", "new").Contains("EKLENEN / DEĞİŞEN SATIRLAR"));
        Equal("Taşındı", new MacAddressInfo { TrackingState = "Moved" }.TrackingStateText);
        Equal("Custom audit value", new AuditEntry { Result = "Custom audit value" }.ResultText);
    }),
    ("Recognizes Huawei user and configuration prompts", () =>
    {
        Equal("<Switch>", HuaweiCliResponse.GetPrompt("Login banner\n<Switch>\n"));
        Equal("[~Switch-GE0/0/1]", HuaweiCliResponse.GetPrompt("[~Switch-GE0/0/1]", "Switch"));
        Equal("[*Switch]", HuaweiCliResponse.GetPrompt("[*Switch]", "Switch"));
        Equal("<Switch>", HuaweiCliResponse.GetPrompt("Info: Complete\n<Switch> ", "Switch"));
    }),
    ("Rejects partial output and unrelated prompt-like lines", () =>
    {
        Equal<string?>(null, HuaweiCliResponse.GetPrompt("Interface  PHY  Protocol\nGE0/0/1 up", "Switch"));
        Equal<string?>(null, HuaweiCliResponse.GetPrompt("[Summary]", "Switch"));
        Equal<string?>(null, HuaweiCliResponse.GetPrompt("<OtherSwitch>", "Switch"));
        Equal<string?>(null, HuaweiCliResponse.GetPrompt("<Switch>display interface brief", "Switch"));
    }),
    ("Preserves the response and removes only the echo and final prompt", () =>
    {
        Equal("Command output", HuaweiCliResponse.Clean(
            "<Switch>display version\nCommand output\n<Switch>\n", "display version", "<Switch>", "<Switch>"));
    }),
    ("Requires explicit save success and handles the confirmation prompt", () =>
    {
        Equal(true, HuaweiCliResponse.NeedsConfirmation("Warning: Continue? [Y/N]: "));
        Equal(false, HuaweiCliResponse.NeedsConfirmation("Warning: Continue? [Y/N]: y"));
        Equal(true, HuaweiCliResponse.WasSaved("Info: Save the configuration successfully."));
        Equal(false, HuaweiCliResponse.WasSaved("Info: Saving the configuration."));
        Equal(false, HuaweiCliResponse.WasSaved("Info: Save the configuration successfully.\nError: Startup file failed."));
        Equal(true, HuaweiCliResponse.WasRejected("    ^\nError: Unrecognized command found at '^' position."));
        Equal(true, HuaweiCliResponse.WasRejected("Permission denied"));
    }),
    ("Runs only known diagnostic verbs without confirmation", () =>
    {
        Equal(true, HuaweiCliResponse.IsReadOnly("display interface brief"));
        Equal(true, HuaweiCliResponse.IsReadOnly("PING 192.0.2.10"));
        Equal(false, HuaweiCliResponse.IsReadOnly("save"));
        Equal(false, HuaweiCliResponse.IsReadOnly("displayed interface brief"));
        Equal(false, HuaweiCliResponse.IsSingleCommand("display version\nsave"));
        Equal(false, HuaweiCliResponse.IsSingleCommand("display version\t"));
    }),
    ("Normalizes standard MAC address formats and rejects malformed input", () =>
    {
        foreach (var input in new[] { "001122334455", "00:11:22:33:44:55", "00-11-22-33-44-55", "0011-2233-4455", "0011.2233.4455" })
            Equal("0011-2233-4455", MacLookupResponse.NormalizeInput(input));

        foreach (var input in new[] { "", "00:11-22:33:44:55", "0011-2233-445g", "0011-2233-4455\n display version" })
            Equal<string?>(null, MacLookupResponse.NormalizeInput(input));
    }),
    ("Returns all exact MAC matches with their distinct VLANs, ports and entry types", () =>
    {
        const string output = """
            MAC Address    VLAN/VSI/BD   Learned-From          Type     Age
            0011-2233-4455 10            GE0/0/1               dynamic  22
            00:11:22:33:44:55 20         GigabitEthernet 0/0/2 static   -
            0011-2233-4456 10            GE0/0/3               dynamic  22
            Total items displayed = 3
            """;
        var results = MacLookupResponse.FindMatches(output, "0011-2233-4455")!;
        Equal(2, results.Count);
        Equal(("10", "GE0/0/1", "dynamic"), (results[0].Vlan, results[0].Port, results[0].Type));
        Equal(("20", "GigabitEthernet 0/0/2", "static"), (results[1].Vlan, results[1].Port, results[1].Type));
        Equal(0, MacLookupResponse.FindMatches(output, "0011-2233-0000")!.Count);
    }),
    ("Distinguishes a confirmed empty MAC table from a failed or partial read", () =>
    {
        const string address = "0011-2233-4455";
        Equal(0, MacLookupResponse.FindMatches("Total items displayed = 0\r\n", address)!.Count);
        Equal(0, MacLookupResponse.FindMatches("Info: No MAC address entries found.", address)!.Count);
        Equal(true, MacLookupResponse.FindMatches("MAC Address VLAN Learned-From Type", address) == null);
        Equal(true, MacLookupResponse.FindMatches("Error: Permission denied.", address) == null);
        Equal(true, MacLookupResponse.FindMatches("0011-2233-4455 20 GE0/0/7 dynamic\nTotal items displayed = 2", address) == null);
    }),
    ("Maps traffic and MAC counts to normalized physical ports", () =>
    {
        var ports = new List<SwitchPort>
        {
            new() { Interface = "GE0/0/1" },
            new() { Interface = "GE0/0/2" }
        };
        Equal("—", ports[0].MacCountText);

        var service = new PortTelemetryService();
        service.MergeMacCounts(ports, """
            0011-2233-4455  10  GigabitEthernet0/0/1  dynamic
            0011-2233-4456  10  GE0/0/1  dynamic
            """);
        service.MergeRates(ports, """
            GigabitEthernet0/0/1 current state : UP
            Last 300 seconds input rate 1000000 bits/sec, 1 packets/sec
            Last 300 seconds output rate 2000000 bits/sec, 2 packets/sec
            GE0/0/2 current state : DOWN
            """);

        Equal<int?>(2, ports[0].MacCount);
        Equal<int?>(0, ports[1].MacCount);
        Equal($"{1d:0.0} Mbps", ports[0].RxRate);
        Equal($"{2d:0.0} Mbps", ports[0].TxRate);
        Equal("-", ports[1].RxRate);
    })
};

var failures = 0;
foreach (var (name, run) in tests)
{
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
    }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} checks passed.");
return failures == 0 ? 0 : 1;

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
}
