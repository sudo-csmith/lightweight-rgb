using System.Drawing;

namespace LightweightRgb;

/// <summary>Parsed, per-frame-ready view of the settings.</summary>
public sealed class RenderParams
{
    public EffectKind Effect;
    public Color C1, C2;
    public double Speed;               // 1..10
    public Color[] Custom = Array.Empty<Color>();   // per key index

    public static RenderParams From(AppSettings s)
    {
        var p = new RenderParams
        {
            Effect = s.Effect,
            C1 = Colors.Parse(s.Color1, Color.White),
            C2 = Colors.Parse(s.Color2, Color.Black),
            Speed = Math.Clamp(s.Speed, 1, 10),
            Custom = new Color[KeyLayout.Keys.Count],
        };
        for (int i = 0; i < KeyLayout.Keys.Count; i++)
            p.Custom[i] = s.CustomKeys.TryGetValue(KeyLayout.Keys[i].Slot, out var hex) ? Colors.Parse(hex, Color.Black) : Color.Black;
        return p;
    }
}

public readonly record struct KeyPress(int KeyIndex, double Time);

public static class Effects
{
    public static bool IsAnimated(EffectKind e) => e is EffectKind.Breathing or EffectKind.ColorCycle or EffectKind.RainbowWave;
    public static bool UsesKeypresses(EffectKind e) => e is EffectKind.Reactive or EffectKind.Ripple;
    public static double PressLifetime(RenderParams p) => p.Effect == EffectKind.Ripple ? 1.2 + (10 - p.Speed) * 0.15 : 3.0 - p.Speed * 0.25;

    /// <summary>Render one frame into output (one colour per key in KeyLayout.Keys).</summary>
    public static void Render(RenderParams p, double t, IReadOnlyList<KeyPress> presses, Color[] output)
    {
        var keys = KeyLayout.Keys;
        double hz = 0.04 + p.Speed * 0.05;   // base animation rate
        switch (p.Effect)
        {
            case EffectKind.Static:
                Array.Fill(output, p.C1); break;

            case EffectKind.Custom:
                Array.Copy(p.Custom, output, keys.Count); break;

            case EffectKind.Gradient:
                for (int i = 0; i < keys.Count; i++)
                    output[i] = Colors.Lerp(p.C1, p.C2, keys[i].CenterX / KeyLayout.Width);
                break;

            case EffectKind.Breathing:
            {
                // Alternate colour 1 / colour 2 on each breath.
                double phase = t * hz * 0.6;
                double k = (1 - Math.Cos(phase * 2 * Math.PI)) / 2;
                var c = ((long)Math.Floor(phase) % 2 == 0) ? p.C1 : p.C2;
                Array.Fill(output, Colors.Scale(c, k * k));
                break;
            }

            case EffectKind.ColorCycle:
                Array.Fill(output, Colors.FromHue(t * hz * 120));
                break;

            case EffectKind.RainbowWave:
                for (int i = 0; i < keys.Count; i++)
                    output[i] = Colors.FromHue(keys[i].CenterX * 22 - t * hz * 300 + keys[i].CenterY * 6);
                break;

            case EffectKind.Reactive:
            {
                Array.Fill(output, p.C2);
                double life = PressLifetime(p);
                foreach (var pr in presses)
                {
                    double age = t - pr.Time;
                    if (age < 0 || age > life || pr.KeyIndex < 0) continue;
                    var c = Colors.Lerp(p.C1, p.C2, age / life);
                    output[pr.KeyIndex] = c;
                }
                break;
            }

            case EffectKind.Ripple:
            {
                double life = PressLifetime(p), velocity = 6 + p.Speed * 1.5;   // keys/second
                for (int i = 0; i < keys.Count; i++)
                {
                    double best = 0;
                    foreach (var pr in presses)
                    {
                        double age = t - pr.Time;
                        if (age < 0 || age > life || pr.KeyIndex < 0) continue;
                        var o = keys[pr.KeyIndex];
                        double dx = keys[i].CenterX - o.CenterX, dy = (keys[i].CenterY - o.CenterY) * 1.1;
                        double d = Math.Sqrt(dx * dx + dy * dy);
                        double ring = 1 - Math.Abs(d - age * velocity) / 1.4;
                        if (ring <= 0) continue;
                        best = Math.Max(best, ring * (1 - age / life));
                    }
                    output[i] = Colors.Lerp(p.C2, p.C1, Math.Min(1, best));
                }
                break;
            }

            default:
                Array.Fill(output, Color.Black); break;
        }
    }
}

public static class Colors
{
    public static Color Parse(string? hex, Color fallback)
    {
        try { return string.IsNullOrWhiteSpace(hex) ? fallback : Color.FromArgb(255, ColorTranslator.FromHtml(hex)); }
        catch { return fallback; }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static Color Scale(Color c, double k)
    {
        k = Math.Clamp(k, 0, 1);
        return Color.FromArgb((int)(c.R * k), (int)(c.G * k), (int)(c.B * k));
    }

    public static Color FromHue(double h)
    {
        h = ((h % 360) + 360) % 360 / 60.0;
        int i = (int)h; double f = h - i;
        int q = (int)(255 * (1 - f)), u = (int)(255 * f);
        return i switch
        {
            0 => Color.FromArgb(255, u, 0),
            1 => Color.FromArgb(q, 255, 0),
            2 => Color.FromArgb(0, 255, u),
            3 => Color.FromArgb(0, q, 255),
            4 => Color.FromArgb(u, 0, 255),
            _ => Color.FromArgb(255, 0, q),
        };
    }
}
