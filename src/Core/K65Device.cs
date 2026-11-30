using System.Drawing;

namespace LightweightRgb;

/// <summary>
/// Lighting control for the Corsair K65 PLUS over USB HID, using Corsair's undocumented "Bragi" protocol.
/// Packet: [0x00 report id][0x08 wired / 0x09 via receiver][operation][args...], 65 bytes.
/// Reply:  [0x00][0x00][operation echo][status][value, little-endian...].
/// </summary>
public sealed class K65Device : IDisposable
{
    public const ushort CorsairVid = 0x1B1C;
    public const int SlotCount = 123;          // LED slot == Corsair key index (mostly HID usage ids)

    // Operations (byte 2 of every packet)
    private const byte OpSetProperty = 0x01, OpGetProperty = 0x02;
    private const byte OpOpenEndpoint = 0x0D, OpCloseEndpoint = 0x05;
    private const byte OpWriteFirst = 0x06, OpWriteNext = 0x07;
    private const byte PropBrightness = 0x02, PropMode = 0x03, ModeHardware = 0x01, ModeSoftware = 0x02;
    private const byte LightingEndpoint = 0x22;

    // Known PIDs: wired variants (cmd 0x08) and the Slipstream receiver (cmd 0x09, untested).
    private static readonly Dictionary<ushort, (string Name, byte Cmd)> Known = new()
    {
        [0x2B10] = ("K65 PLUS (USB)", 0x08),
        [0x2B11] = ("K65 PLUS Wireless (USB)", 0x08),
        [0x2B07] = ("K65 PLUS Wireless (Slipstream)", 0x09),
    };

    private readonly HidDevice _hid;
    private readonly byte _cmd;
    public string Name { get; }

    private K65Device(HidDevice hid, string name, byte cmd) { _hid = hid; Name = name; _cmd = cmd; }

    public static string? LastError { get; private set; }

    public static K65Device? TryOpen()
    {
        LastError = "no matching interface";
        foreach (var info in HidEnum.Find(CorsairVid))
        {
            if (info.UsagePage != 0xFF42 || info.Usage != 0x01 || info.OutputLen < 65) continue;
            if (!Known.TryGetValue(info.Pid, out var k)) continue;
            HidDevice? hid = null;
            try
            {
                hid = new HidDevice(info);
                var dev = new K65Device(hid, k.Name, k.Cmd);
                dev.Init();
                return dev;
            }
            catch (Exception ex) { LastError = ex.Message; hid?.Dispose(); }
        }
        return null;
    }

    private void Init()
    {
        Expect(Command(OpSetProperty, PropMode, 0x00, ModeSoftware), "set software mode");
        Expect(Command(OpOpenEndpoint, 0x01, LightingEndpoint), "open lighting endpoint");
    }

    /// <summary>Send a full frame. colors[slot] for slot 0..122.</summary>
    public void SendFrame(ReadOnlySpan<Color> colors)
    {
        int n = Math.Min(colors.Length, SlotCount);
        var data = new byte[2 + SlotCount * 3];
        data[0] = 0x12; data[1] = 0x00;                       // colour-buffer header, then R,G,B per LED slot
        for (int i = 0; i < n; i++)
        {
            data[2 + i * 3] = colors[i].R;
            data[3 + i * 3] = colors[i].G;
            data[4 + i * 3] = colors[i].B;
        }

        int len = _hid.Info.OutputLen;
        var pkt = new byte[len];
        pkt[1] = _cmd; pkt[2] = OpWriteFirst; pkt[3] = 0x01;
        pkt[4] = (byte)data.Length; pkt[5] = (byte)(data.Length >> 8);
        int off = Math.Min(data.Length, len - 8);
        Array.Copy(data, 0, pkt, 8, off);
        _hid.Drain();
        _hid.Write(pkt);
        Expect(_hid.Read(100), "write colours");

        while (off < data.Length)
        {
            Array.Clear(pkt);
            pkt[1] = _cmd; pkt[2] = OpWriteNext; pkt[3] = 0x01;
            int c = Math.Min(data.Length - off, len - 4);
            Array.Copy(data, off, pkt, 4, c);
            off += c;
            _hid.Write(pkt);
            if (_hid.Read(50) == null) Thread.Sleep(2);
        }
        if (_hid.Faulted) throw new IOException("Keyboard disconnected");
    }

    /// <summary>Hardware brightness, 0..1000 (property 0x02). This is the keyboard's master dimmer,
    /// also changed by its own Fn brightness keys. Colours can never exceed it.</summary>
    public int GetHardwareBrightness()
    {
        var r = Command(OpGetProperty, PropBrightness);
        Expect(r, "read brightness");
        return r![4] | (r[5] << 8);
    }

    public void SetHardwareBrightness(int value)
    {
        value = Math.Clamp(value, 0, 1000);
        Expect(Command(OpSetProperty, PropBrightness, 0x00, (byte)value, (byte)(value >> 8)), "set brightness");
    }

    /// <summary>Hand lighting back to the keyboard's own (onboard) effects.</summary>
    public void Release()
    {
        try { Command(OpCloseEndpoint, 0x01, LightingEndpoint); } catch { }
        try { Command(OpSetProperty, PropMode, 0x00, ModeHardware); } catch { }
    }

    private byte[]? Command(params byte[] args)
    {
        var pkt = new byte[_hid.Info.OutputLen];
        pkt[1] = _cmd;
        args.CopyTo(pkt, 2);
        _hid.Drain();
        _hid.Write(pkt);
        var deadline = Environment.TickCount64 + 250;
        while (Environment.TickCount64 < deadline)
        {
            var r = _hid.Read(50);
            if (r != null && r.Length > 3 && r[2] == args[0]) return r;
        }
        return null;
    }

    private static void Expect(byte[]? reply, string what)
    {
        if (reply == null) throw new IOException($"No reply from keyboard ({what})");
        if (reply.Length > 3 && reply[3] != 0) throw new IOException($"Keyboard refused {what} (status {reply[3]})");
    }

    public void Dispose()
    {
        Release();
        _hid.Dispose();
    }
}
