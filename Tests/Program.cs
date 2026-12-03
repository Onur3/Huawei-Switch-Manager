using HuaweiSwitchManager.Models;
using HuaweiSwitchManager.Services;

var tests = new (string Name, Action Run)[]
{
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
