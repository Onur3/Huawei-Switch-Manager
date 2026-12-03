namespace HuaweiSwitchManager.Models;

public class SwitchPort
{
    public string Interface { get; set; } = "";
    public string PhysicalState { get; set; } = "";
    public string ProtocolState { get; set; } = "";
    public string Description { get; set; } = "";
    public string LinkType { get; set; } = "";
    public string Pvid { get; set; } = "";
    public string AllowedVlans { get; set; } = "";
    public string Poe { get; set; } = "N/A";
    public string PoePower { get; set; } = "-";
    public string RxRate { get; set; } = "-";
    public string TxRate { get; set; } = "-";
    public int? MacCount { get; set; }
    public string MacCountText => MacCount?.ToString() ?? "—";
    public string Speed { get; set; } = "";
    public string Duplex { get; set; } = "";
    public bool IsUp => PhysicalState.Equals("up", StringComparison.OrdinalIgnoreCase);
}
