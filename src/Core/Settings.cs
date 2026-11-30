using System.Text.Json;
using System.Text.Json.Serialization;

namespace LightweightRgb;

public enum EffectKind { Static, Custom, Gradient, Breathing, ColorCycle, RainbowWave, Reactive, Ripple, Off }

public sealed class AppSettings
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public EffectKind Effect { get; set; } = EffectKind.RainbowWave;
    public string Color1 { get; set; } = "#00A2FF";
    public string Color2 { get; set; } = "#FF00C8";
    public int Speed { get; set; } = 5;          // 1..10
    public int Brightness { get; set; } = 100;   // 0..100
    /// <summary>Per-key colours for the Custom effect, keyed by LED slot.</summary>
    public Dictionary<int, string> CustomKeys { get; set; } = new();
    public bool FirstRunDone { get; set; }

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LightweightRGB");
    public static string FilePath => Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Opts) ?? new();
        }
        catch { /* corrupt file: fall back to defaults */ }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Opts));
        File.Move(tmp, FilePath, overwrite: true);
    }

    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Opts), Opts)!;

    public static string DisplayName(EffectKind e) => e switch
    {
        EffectKind.Static => "Static colour",
        EffectKind.Custom => "Custom (per-key)",
        EffectKind.Gradient => "Gradient",
        EffectKind.Breathing => "Breathing",
        EffectKind.ColorCycle => "Colour cycle",
        EffectKind.RainbowWave => "Rainbow wave",
        EffectKind.Reactive => "Reactive (keypress)",
        EffectKind.Ripple => "Ripple (keypress)",
        EffectKind.Off => "Off",
        _ => e.ToString()
    };
}
