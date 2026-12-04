namespace HuaweiSwitchManager.Models;

public class SnmpUserInfo
{
    public string Username { get; set; } = "";
    public string Group { get; set; } = "";
    public string EngineId { get; set; } = "";
    public string Authentication { get; set; } = "";
    public string Privacy { get; set; } = "";
    public string State { get; set; } = "";
    public string Storage { get; set; } = "";
    public string Acl { get; set; } = "";
}

public class SnmpGroupInfo
{
    public string Group { get; set; } = "";
    public string SecurityModel { get; set; } = "";
    public string ReadView { get; set; } = "";
    public string WriteView { get; set; } = "";
    public string NotifyView { get; set; } = "";
    public string Storage { get; set; } = "";
    public string Acl { get; set; } = "";
}

public class LldpNeighborInfo
{
    public string LocalInterface { get; set; } = "";
    public string NeighborDevice { get; set; } = "";
    public string NeighborInterface { get; set; } = "";
    public string ChassisId { get; set; } = "";
    public string ManagementAddress { get; set; } = "";
    public string Capabilities { get; set; } = "";
    public string ExpireTime { get; set; } = "";
}

public class MacAddressInfo
{
    public string MacAddress { get; set; } = "";
    public string Vlan { get; set; } = "";
    public string Port { get; set; } = "";
    public string Type { get; set; } = "";

    public string PreviousPort { get; set; } = "-";
    public string TrackingState { get; set; } = "Stable";
    public string TrackingStateText => Services.LocalizationService.T($"MacState{TrackingState}");
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }

    public string FirstSeenText => FirstSeen == default ? "-" : FirstSeen.ToString("dd.MM.yyyy HH:mm:ss");
    public string LastSeenText => LastSeen == default ? "-" : LastSeen.ToString("dd.MM.yyyy HH:mm:ss");
}

public class MacMoveEvent
{
    public DateTime Time { get; set; }
    public string MacAddress { get; set; } = "";
    public string Vlan { get; set; } = "";
    public string FromPort { get; set; } = "";
    public string ToPort { get; set; } = "";
    public string TimeText => Time.ToString("dd.MM.yyyy HH:mm:ss");
}
