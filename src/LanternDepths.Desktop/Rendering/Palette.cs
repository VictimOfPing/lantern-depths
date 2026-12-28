using Microsoft.Xna.Framework;

namespace LanternDepths.Desktop.Rendering;

/// <summary>The one set of colours used by sprites and interface.</summary>
public static class Palette
{
    public static readonly Color Ink = new(16, 13, 24);
    public static readonly Color Panel = new(26, 22, 38);
    public static readonly Color PanelEdge = new(68, 58, 92);
    public static readonly Color Text = new(226, 218, 204);
    public static readonly Color Muted = new(142, 132, 160);
    public static readonly Color Flame = new(255, 184, 84);
    public static readonly Color Good = new(136, 214, 120);
    public static readonly Color Bad = new(240, 104, 92);
    public static readonly Color Loot = new(122, 200, 232);
    public static readonly Color Blood = new(200, 60, 58);

    /// <summary>Colour of each letter used in the sprite drawings.</summary>
    public static readonly Dictionary<char, Color> Sprite = new()
    {
        ['k'] = Ink,
        ['w'] = new(232, 228, 216),
        ['W'] = Color.White,
        ['g'] = new(146, 142, 160),
        ['G'] = new(96, 92, 114),
        ['d'] = new(58, 54, 76),
        ['r'] = new(214, 70, 62),
        ['R'] = new(128, 36, 52),
        ['o'] = new(240, 138, 48),
        ['y'] = new(255, 220, 100),
        ['b'] = new(146, 96, 56),
        ['B'] = new(88, 56, 36),
        ['s'] = new(236, 184, 142),
        ['n'] = new(100, 178, 86),
        ['N'] = new(48, 108, 66),
        ['c'] = new(112, 200, 226),
        ['C'] = new(62, 106, 176),
        ['D'] = new(38, 62, 116),
        ['p'] = new(164, 100, 214),
        ['P'] = new(82, 48, 124),
        ['t'] = new(204, 172, 116),
        ['T'] = new(222, 214, 186),
    };
}
