using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace DataGateNetLens.Platform.Windows;

/// <summary>
/// The service runs elevated and the UI does not, so access is granted explicitly. The interactive
/// user may read and write messages but may not create further instances of the pipe.
/// </summary>
public static partial class PipeFactory
{
    private const uint GenericRead = 0x80000000;
    private const uint FileWriteData = 0x2;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;
    private const uint SecurityIdentificationOnly = 0x00100000 | 0x00010000;

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafePipeHandle CreateFile(string name, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);

    /// <param name="trustCurrentUser">False leaves only what the installed service grants, for tests.</param>
    public static NamedPipeServerStream CreateServer(string name, bool trustCurrentUser = true)
    {
        var security = new PipeSecurity();
        Allow(security, WellKnownSidType.LocalSystemSid, PipeAccessRights.FullControl);
        Allow(security, WellKnownSidType.BuiltinAdministratorsSid, PipeAccessRights.FullControl);
        Allow(security, WellKnownSidType.InteractiveSid,
            PipeAccessRights.Read | PipeAccessRights.WriteData | PipeAccessRights.Synchronize);

        using var current = WindowsIdentity.GetCurrent();
        if (trustCurrentUser)
            security.AddAccessRule(new PipeAccessRule(current.User!, PipeAccessRights.FullControl, AccessControlType.Allow));

        return NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 0, security);
    }

    /// <summary>
    /// NamedPipeClientStream asks for generic write, which includes the right to create pipe
    /// instances. The pipe is opened by hand with only what the access list grants.
    /// Returns null when the service is not there.
    /// </summary>
    public static NamedPipeClientStream? Connect(string name)
    {
        var handle = CreateFile($@"\\.\pipe\{name}", GenericRead | FileWriteData, 0, 0, OpenExisting,
            Overlapped | SecurityIdentificationOnly, 0);

        if (!handle.IsInvalid)
            return new NamedPipeClientStream(PipeDirection.InOut, true, true, handle);

        handle.Dispose();
        return null;
    }

    private static void Allow(PipeSecurity security, WellKnownSidType sid, PipeAccessRights rights) =>
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(sid, null), rights, AccessControlType.Allow));
}
