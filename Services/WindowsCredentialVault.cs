using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using HuaweiSwitchManager.Models;

namespace HuaweiSwitchManager.Services;

/// <summary>
/// Stores credentials in Windows Credential Manager.
/// No password is written to JSON, SQLite, logs or application settings.
/// Windows protects credentials in the user's logon context.
/// </summary>
public sealed class WindowsCredentialVault
{
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref NativeCredential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);

    public void Save(SwitchDevice profile, string username, string password)
    {
        var passwordBytes = Encoding.Unicode.GetBytes(password);
        var blob = Marshal.AllocCoTaskMem(passwordBytes.Length);

        try
        {
            Marshal.Copy(passwordBytes, 0, blob, passwordBytes.Length);

            var credential = new NativeCredential
            {
                Type = CRED_TYPE_GENERIC,
                TargetName = profile.CredentialTarget,
                UserName = username,
                CredentialBlob = blob,
                CredentialBlobSize = passwordBytes.Length,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
                Comment = $"Huawei Switch Manager - {profile.Name}"
            };

            if (!CredWrite(ref credential, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            if (blob != IntPtr.Zero)
            {
                // Zero temporary unmanaged buffer before releasing it.
                for (int i = 0; i < passwordBytes.Length; i++)
                    Marshal.WriteByte(blob, i, 0);

                Marshal.FreeCoTaskMem(blob);
            }

            Array.Clear(passwordBytes, 0, passwordBytes.Length);
        }
    }

    public SwitchCredentials? Read(SwitchDevice profile)
    {
        if (!CredRead(profile.CredentialTarget, CRED_TYPE_GENERIC, 0, out var ptr))
            return null;

        try
        {
            var credential = Marshal.PtrToStructure<NativeCredential>(ptr);

            string password = "";
            if (credential.CredentialBlob != IntPtr.Zero && credential.CredentialBlobSize > 0)
                password = Marshal.PtrToStringUni(
                    credential.CredentialBlob,
                    credential.CredentialBlobSize / 2) ?? "";

            return new SwitchCredentials
            {
                Username = credential.UserName ?? "",
                Password = password
            };
        }
        finally
        {
            CredFree(ptr);
        }
    }

    public void Delete(SwitchDevice profile)
    {
        if (!CredDelete(profile.CredentialTarget, CRED_TYPE_GENERIC, 0))
        {
            var error = Marshal.GetLastWin32Error();
            // 1168 = not found
            if (error != 1168)
                throw new Win32Exception(error);
        }
    }
}
