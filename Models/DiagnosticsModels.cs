namespace HuaweiSwitchManager.Models;

public class DiagnosticKeyValue
{
    public string Property { get; set; } = "";
    public string Value { get; set; } = "";
}

public class ActiveSessionInfo
{
    public string Interface { get; set; } = "";
    public string SessionType { get; set; } = "";
    public string Address { get; set; } = "";
    public string Username { get; set; } = "";
    public string Privilege { get; set; } = "";
    public string Authentication { get; set; } = "";
    public string IdleTime { get; set; } = "";
    public bool IsCurrent { get; set; }
}

public class AccountInfo
{
    public string Username { get; set; } = "";
    public string Privilege { get; set; } = "";
    public string ServiceTypes { get; set; } = "";
    public string SshAuthentication { get; set; } = "";
    public string SshServiceTypes { get; set; } = "";
    public string WebAccess { get; set; } = "";
    public string SshAccess { get; set; } = "";
    public string AccessLimit { get; set; } = "";
}

public class SnmpSummaryInfo
{
    public string AgentState { get; set; } = "";
    public string Versions { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Location { get; set; } = "";
    public string CommunityState { get; set; } = "";
    public string V3UserState { get; set; } = "";
    public string TargetHostState { get; set; } = "";
}
