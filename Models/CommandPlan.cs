namespace HuaweiSwitchManager.Models;

public class CommandPlan
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Commands { get; set; } = new();

    public bool LogCommands { get; init; } = true;

    public string Preview => string.Join(Environment.NewLine, Commands);
}
