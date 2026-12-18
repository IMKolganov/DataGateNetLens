using System.Runtime.InteropServices;

namespace DataGateNetLens.Platform.Windows;

/// <summary>
/// Which Windows services run inside which process. Many services share svchost.exe, so without this
/// all of their traffic is shown as one program.
/// </summary>
public sealed partial class ServiceMap
{
    private const int ScEnumProcessInfo = 0;
    private const int ScManagerEnumerateService = 0x0004;
    private const int ServiceWin32 = 0x30;
    private const int ServiceActive = 1;
    private const int ErrorMoreData = 234;
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);

    public sealed record Service(string Name, string Display);

    private readonly Lock _gate = new();
    private Dictionary<int, List<Service>> _byProcess = [];
    private DateTime _readAt = DateTime.MinValue;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct EnumEntry
    {
        public IntPtr ServiceName;
        public IntPtr DisplayName;
        public int ServiceType, CurrentState, ControlsAccepted, Win32ExitCode, ServiceExitCode, CheckPoint, WaitHint;
        public int ProcessId, ServiceFlags;
    }

    [LibraryImport("advapi32.dll", EntryPoint = "OpenSCManagerW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial IntPtr OpenScManager(string? machine, string? database, int access);

    [LibraryImport("advapi32.dll", EntryPoint = "EnumServicesStatusExW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumServicesStatusEx(IntPtr manager, int infoLevel, int type, int state,
        IntPtr buffer, int size, out int needed, out int returned, ref int resume, IntPtr group);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseServiceHandle(IntPtr handle);

    /// <summary>The services running in the process, empty when it hosts none or they are unknown.</summary>
    public IReadOnlyList<Service> Of(int processId)
    {
        lock (_gate)
        {
            if (DateTime.UtcNow - _readAt > MinInterval)
            {
                _byProcess = Read();
                _readAt = DateTime.UtcNow;
            }

            return _byProcess.TryGetValue(processId, out var found) ? found : [];
        }
    }

    private static Dictionary<int, List<Service>> Read()
    {
        var result = new Dictionary<int, List<Service>>();
        var manager = OpenScManager(null, null, ScManagerEnumerateService);
        if (manager == IntPtr.Zero)
            return result;

        var buffer = IntPtr.Zero;
        try
        {
            var size = 1 << 16;
            var resume = 0;
            buffer = Marshal.AllocHGlobal(size);

            while (true)
            {
                var done = EnumServicesStatusEx(manager, ScEnumProcessInfo, ServiceWin32, ServiceActive,
                    buffer, size, out var needed, out var returned, ref resume, IntPtr.Zero);
                if (!done && Marshal.GetLastWin32Error() != ErrorMoreData)
                    break;

                var step = Marshal.SizeOf<EnumEntry>();
                for (var i = 0; i < returned; i++)
                {
                    var entry = Marshal.PtrToStructure<EnumEntry>(buffer + i * step);
                    if (entry.ProcessId == 0 || Marshal.PtrToStringUni(entry.ServiceName) is not { } name)
                        continue;

                    if (!result.TryGetValue(entry.ProcessId, out var list))
                        result[entry.ProcessId] = list = [];
                    list.Add(new Service(name, Marshal.PtrToStringUni(entry.DisplayName) ?? name));
                }

                if (done)
                    break;

                if (returned != 0)
                    continue;

                if (needed <= size)
                    break;

                Marshal.FreeHGlobal(buffer);
                buffer = IntPtr.Zero;
                size = needed;
                buffer = Marshal.AllocHGlobal(size);
            }
        }
        finally
        {
            if (buffer != IntPtr.Zero)
                Marshal.FreeHGlobal(buffer);
            CloseServiceHandle(manager);
        }

        return result;
    }
}
