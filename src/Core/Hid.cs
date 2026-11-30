using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LightweightRgb;

/// <summary>Minimal Windows HID access (SetupAPI + hid.dll), no third-party dependencies.</summary>
public sealed record HidInfo(string Path, ushort Vid, ushort Pid, ushort UsagePage, ushort Usage,
                             int InputLen, int OutputLen, int FeatureLen);

public static class HidEnum
{
    public static List<HidInfo> Find(ushort vid, ushort? pid = null)
    {
        var list = new List<HidInfo>();
        Native.HidD_GetHidGuid(out Guid guid);
        IntPtr set = Native.SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12 /*PRESENT|DEVICEINTERFACE*/);
        if (set == new IntPtr(-1)) return list;
        try
        {
            for (uint i = 0; ; i++)
            {
                var ifd = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVICE_INTERFACE_DATA>() };
                if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref ifd)) break;

                Native.SetupDiGetDeviceInterfaceDetail(set, ref ifd, IntPtr.Zero, 0, out int needed, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal(needed);
                string path;
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref ifd, buf, needed, out _, IntPtr.Zero)) continue;
                    path = Marshal.PtrToStringUni(buf + 4)!;
                }
                finally { Marshal.FreeHGlobal(buf); }

                if (!path.Contains($"vid_{vid:x4}", StringComparison.OrdinalIgnoreCase)) continue;
                if (pid is ushort p && !path.Contains($"pid_{p:x4}", StringComparison.OrdinalIgnoreCase)) continue;

                using var h = Native.CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h.IsInvalid) continue;
                var attr = new Native.HIDD_ATTRIBUTES { Size = Marshal.SizeOf<Native.HIDD_ATTRIBUTES>() };
                if (!Native.HidD_GetAttributes(h, ref attr)) continue;
                if (!Native.HidD_GetPreparsedData(h, out IntPtr pp)) continue;
                try
                {
                    Native.HidP_GetCaps(pp, out var caps);
                    list.Add(new HidInfo(path, attr.VendorID, attr.ProductID, caps.UsagePage, caps.Usage,
                        caps.InputReportByteLength, caps.OutputReportByteLength, caps.FeatureReportByteLength));
                }
                finally { Native.HidD_FreePreparsedData(pp); }
            }
        }
        finally { Native.SetupDiDestroyDeviceInfoList(set); }
        return list;
    }
}

/// <summary>An open HID interface with a background reader that queues input reports.</summary>
public sealed class HidDevice : IDisposable
{
    public HidInfo Info { get; }
    private readonly FileStream _fs;
    private readonly BlockingCollection<byte[]> _inbox = new(256);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _reader;

    public HidDevice(HidInfo info)
    {
        Info = info;
        var h = Native.CreateFile(info.Path, 0xC0000000 /*GENERIC_READ|WRITE*/, 3, IntPtr.Zero, 3,
                                  0x40000000 /*FILE_FLAG_OVERLAPPED*/, IntPtr.Zero);
        if (h.IsInvalid) throw new IOException($"Cannot open HID device (error {Marshal.GetLastWin32Error()})");
        _fs = new FileStream(h, FileAccess.ReadWrite, 0, isAsync: true);
        _reader = Task.Run(ReadLoop);
    }

    private async Task ReadLoop()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var buf = new byte[Info.InputLen];
                int n = await _fs.ReadAsync(buf, _cts.Token).ConfigureAwait(false);
                if (n <= 0) break;
                if (!_inbox.TryAdd(buf)) { _inbox.TryTake(out _); _inbox.TryAdd(buf); }
            }
        }
        catch { /* device removed or disposed */ }
        Faulted = !_cts.IsCancellationRequested;
    }

    public bool Faulted { get; private set; }

    public void Write(ReadOnlySpan<byte> report)
    {
        var buf = new byte[Info.OutputLen];
        report[..Math.Min(report.Length, buf.Length)].CopyTo(buf);
        _fs.Write(buf, 0, buf.Length);
    }

    public byte[]? Read(int timeoutMs) => _inbox.TryTake(out var b, timeoutMs) ? b : null;

    public void Drain() { while (_inbox.TryTake(out _)) { } }

    public void Dispose()
    {
        _cts.Cancel();
        try { _fs.Dispose(); } catch { }
        try { _reader.Wait(500); } catch { }
    }
}

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                      NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                      NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }

    [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
    [DllImport("hid.dll")] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
    [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pp, out HIDP_CAPS caps);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, uint idx, ref SP_DEVICE_INTERFACE_DATA d);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int required, IntPtr devInfo);
    [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);
}
