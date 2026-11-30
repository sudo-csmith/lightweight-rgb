namespace LightweightRgb;

/// <summary>A physical key: label, Corsair LED slot, position/width in key units, and Windows virtual-key codes.</summary>
public sealed record KeyDef(string Label, int Slot, float X, float Y, float W, int[] Vks)
{
    public float CenterX => X + W / 2f;
    public float CenterY => Y + 0.5f;
}

/// <summary>Corsair K65 PLUS 75% ANSI (81 keys). Slots follow Corsair's key indexing (HID usage ids, 105-111 for modifiers).</summary>
public static class KeyLayout
{
    public const float Width = 16f, Height = 6.25f;
    public static readonly float KnobX = 15f, KnobY = 0f;

    public static readonly IReadOnlyList<KeyDef> Keys = Build();
    private static readonly Dictionary<int, int> VkToIndex = BuildVkMap();

    public static int IndexOfVk(int vk) => VkToIndex.TryGetValue(vk, out var i) ? i : -1;

    private static KeyDef K(string label, int slot, float x, float y, float w = 1f, params int[] vks) => new(label, slot, x, y, w, vks);
    private static int Hid(char letter) => 4 + (letter - 'A');

    private static List<KeyDef> Build()
    {
        var k = new List<KeyDef>();
        // Row 0: Esc, F1-F12, Delete, (dial)
        k.Add(K("Esc", 41, 0, 0, 1, 0x1B));
        float[] fx = { 1.25f, 2.25f, 3.25f, 4.25f, 5.5f, 6.5f, 7.5f, 8.5f, 9.75f, 10.75f, 11.75f, 12.75f };
        for (int i = 0; i < 12; i++) k.Add(K($"F{i + 1}", 58 + i, fx[i], 0, 1, 0x70 + i));
        k.Add(K("Del", 76, 14, 0, 1, 0x2E));

        // Row 1
        float y = 1.25f;
        k.Add(K("`", 53, 0, y, 1, 0xC0));
        for (int i = 1; i <= 9; i++) k.Add(K(i.ToString(), 29 + i, i, y, 1, 0x30 + i));
        k.Add(K("0", 39, 10, y, 1, 0x30));
        k.Add(K("-", 45, 11, y, 1, 0xBD));
        k.Add(K("=", 46, 12, y, 1, 0xBB));
        k.Add(K("Backspace", 42, 13, y, 2, 0x08));
        k.Add(K("Home", 74, 15, y, 1, 0x24));

        // Row 2
        y = 2.25f;
        k.Add(K("Tab", 43, 0, y, 1.5f, 0x09));
        string r2 = "QWERTYUIOP";
        for (int i = 0; i < r2.Length; i++) k.Add(K(r2[i].ToString(), Hid(r2[i]), 1.5f + i, y, 1, r2[i]));
        k.Add(K("[", 47, 11.5f, y, 1, 0xDB));
        k.Add(K("]", 48, 12.5f, y, 1, 0xDD));
        k.Add(K("\\", 49, 13.5f, y, 1.5f, 0xDC));
        k.Add(K("PgUp", 75, 15, y, 1, 0x21));

        // Row 3
        y = 3.25f;
        k.Add(K("Caps", 57, 0, y, 1.75f, 0x14));
        string r3 = "ASDFGHJKL";
        for (int i = 0; i < r3.Length; i++) k.Add(K(r3[i].ToString(), Hid(r3[i]), 1.75f + i, y, 1, r3[i]));
        k.Add(K(";", 51, 10.75f, y, 1, 0xBA));
        k.Add(K("'", 52, 11.75f, y, 1, 0xDE));
        k.Add(K("Enter", 40, 12.75f, y, 2.25f, 0x0D));
        k.Add(K("PgDn", 78, 15, y, 1, 0x22));

        // Row 4
        y = 4.25f;
        k.Add(K("Shift", 106, 0, y, 2.25f, 0xA0, 0x10));
        string r4 = "ZXCVBNM";
        for (int i = 0; i < r4.Length; i++) k.Add(K(r4[i].ToString(), Hid(r4[i]), 2.25f + i, y, 1, r4[i]));
        k.Add(K(",", 54, 9.25f, y, 1, 0xBC));
        k.Add(K(".", 55, 10.25f, y, 1, 0xBE));
        k.Add(K("/", 56, 11.25f, y, 1, 0xBF));
        k.Add(K("Shift", 110, 12.25f, y, 1.75f, 0xA1));
        k.Add(K("↑", 82, 14, y, 1, 0x26));

        // Row 5
        y = 5.25f;
        k.Add(K("Ctrl", 105, 0, y, 1.25f, 0xA2, 0x11));
        k.Add(K("Win", 108, 1.25f, y, 1.25f, 0x5B));
        k.Add(K("Alt", 107, 2.5f, y, 1.25f, 0xA4, 0x12));
        k.Add(K("", 44, 3.75f, y, 6.25f, 0x20));
        k.Add(K("Alt", 111, 10, y, 1, 0xA5));
        k.Add(K("Fn", 122, 11, y, 1));
        k.Add(K("Ctrl", 109, 12, y, 1, 0xA3));
        k.Add(K("←", 80, 13, y, 1, 0x25));
        k.Add(K("↓", 81, 14, y, 1, 0x28));
        k.Add(K("→", 79, 15, y, 1, 0x27));
        return k;
    }

    private static Dictionary<int, int> BuildVkMap()
    {
        var map = new Dictionary<int, int>();
        for (int i = 0; i < Keys.Count; i++)
            foreach (var vk in Keys[i].Vks) map.TryAdd(vk, i);
        return map;
    }
}
