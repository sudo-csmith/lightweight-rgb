using LightweightRgb;

// Diagnostic tool for the Corsair K65 PLUS (unofficial). Exit Lightweight RGB first: both use the same interface.
//   dotnet run --project src\Probe            list the keyboard's HID interfaces; read brightness, mode and layout
//   dotnet run --project src\Probe -- light   also flash every key red, green, then blue, and hand lighting back
static string Hex(byte[]? b, int n = 16) => b == null ? "(no reply)" : string.Join(" ", b.Take(n).Select(x => x.ToString("X2")));

const ushort CorsairVid = 0x1B1C;
var all = HidEnum.Find(CorsairVid);
if (all.Count == 0) { Console.WriteLine("No Corsair HID devices found."); return; }
foreach (var d in all)
    Console.WriteLine($"PID {d.Pid:X4}  usage page {d.UsagePage:X4}  usage {d.Usage:X2}  in {d.InputLen}  out {d.OutputLen}  feature {d.FeatureLen}");

var target = all.FirstOrDefault(d => d.UsagePage == 0xFF42 && d.Usage == 0x01 && d.OutputLen > 0);
if (target == null) { Console.WriteLine("No lighting interface (usage page FF42, usage 01) found."); return; }
Console.WriteLine($"\nUsing the lighting interface of PID {target.Pid:X4}");

using var dev = new HidDevice(target);
byte[] Cmd(params byte[] c)
{
    dev.Drain();
    var b = new byte[target.OutputLen];
    b[1] = 0x08;                                   // 0x08 = wired connection
    c.CopyTo(b, 2);
    dev.Write(b);
    var r = dev.Read(200);
    Console.WriteLine($"  > {Hex(b, 8)}\n  < {Hex(r)}");
    return r ?? Array.Empty<byte>();
}

Console.WriteLine("Read properties (02 = brightness 0-1000, 03 = mode 1 keyboard / 2 app, 41 = layout 1 ANSI):");
foreach (byte p in new byte[] { 0x02, 0x03, 0x41 }) { Console.Write($"property {p:X2}"); Cmd(0x02, p); }

if (args.Contains("light"))
{
    Console.WriteLine("Switch to app-controlled lighting:"); Cmd(0x01, 0x03, 0x00, 0x02);
    Console.WriteLine("Open lighting endpoint 22:");
    var r = Cmd(0x0D, 0x01, 0x22);
    Console.WriteLine($"  status {(r.Length > 3 ? r[3] : -1)}");

    const int slots = 123;
    foreach (var (name, rgb) in new[] { ("RED", (255, 0, 0)), ("GREEN", (0, 255, 0)), ("BLUE", (0, 0, 255)) })
    {
        var data = new byte[2 + slots * 3];
        data[0] = 0x12; data[1] = 0x00;
        for (int i = 0; i < slots; i++) { data[2 + i * 3] = (byte)rgb.Item1; data[3 + i * 3] = (byte)rgb.Item2; data[4 + i * 3] = (byte)rgb.Item3; }

        Console.WriteLine($"Write {name} ({data.Length} bytes):");
        var pk = new byte[target.OutputLen];
        pk[1] = 0x08; pk[2] = 0x06; pk[3] = 0x01; pk[4] = (byte)data.Length; pk[5] = (byte)(data.Length >> 8);
        int first = Math.Min(data.Length, pk.Length - 8);
        Array.Copy(data, 0, pk, 8, first);
        dev.Drain(); dev.Write(pk); Console.WriteLine($"  first < {Hex(dev.Read(50))}");
        int off = first;
        while (off < data.Length)
        {
            var c = new byte[target.OutputLen]; c[1] = 0x08; c[2] = 0x07; c[3] = 0x01;
            int n = Math.Min(data.Length - off, c.Length - 4);
            Array.Copy(data, off, c, 4, n); off += n;
            dev.Write(c); Console.WriteLine($"  next  < {Hex(dev.Read(50))}");
        }
        Thread.Sleep(2500);
    }
    Console.WriteLine("Close lighting endpoint:"); Cmd(0x05, 0x01, 0x01);
    Console.WriteLine("Hand lighting back to the keyboard:"); Cmd(0x01, 0x03, 0x00, 0x01);
}
