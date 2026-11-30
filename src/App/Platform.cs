using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LightweightRgb;

/// <summary>Global low-level keyboard hook, used only for the keypress effects and "paint by pressing keys".
/// Only virtual-key codes are passed on to light keys; nothing is stored or logged.</summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_KEYUP = 0x101, WM_SYSKEYUP = 0x105;
    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    private readonly HookProc _proc;
    private IntPtr _hook;
    private readonly HashSet<int> _down = new();
    public event Action<int>? KeyDown;

    public KeyboardHook()
    {
        _proc = Callback;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
    }

    private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            int vk = Marshal.ReadInt32(lParam);
            int msg = (int)wParam;
            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                if (_down.Add(vk)) KeyDown?.Invoke(vk);   // ignore auto-repeat
            }
            else if (msg is WM_KEYUP or WM_SYSKEYUP) _down.Remove(vk);
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}

/// <summary>"Start with Windows" via the per-user Run key (no admin needed).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "LightweightRGB";
    private static string Command => $"\"{Environment.ProcessPath}\" --tray";

    /// <summary>A Run entry exists but points at a different path (e.g. the exe was moved).</summary>
    public static bool IsRegisteredElsewhere
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string s && !s.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string s && s.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(Name, Command); else k.DeleteValue(Name, false);
        }
    }
}

public static class AppIcon
{
    /// <summary>Draws the tray icon: a little keycap with a rainbow glow.</summary>
    public static Icon Create(int size = 32)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(size * 0.06f, size * 0.2f, size * 0.88f, size * 0.6f);
            using var path = Rounded(r, size * 0.14f);
            using var brush = new LinearGradientBrush(r, Color.Red, Color.Blue, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(255, 60, 60), Color.FromArgb(255, 200, 0), Color.FromArgb(0, 220, 120), Color.FromArgb(0, 160, 255), Color.FromArgb(200, 60, 255) },
                    Positions = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }
                }
            };
            g.FillPath(brush, path);
            using var dark = new SolidBrush(Color.FromArgb(230, 25, 25, 30));
            float s = r.Height * 0.32f, gap = (r.Width - 3 * s) / 4f;
            for (int i = 0; i < 3; i++)
                g.FillRectangle(dark, r.X + gap + i * (s + gap), r.Y + r.Height / 2 - s / 2, s, s);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
