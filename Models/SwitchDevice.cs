namespace HuaweiSwitchManager.Models;

public class SwitchDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 22;
    public string? SshHostKeyFingerprint { get; set; }
    public bool SaveCredentials { get; set; } = true;

    public string CredentialTarget => $"HuaweiSwitchManager:{Id:N}";
    public override string ToString() => $"{Name} ({Host})";
}
