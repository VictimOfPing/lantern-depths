using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LanternDepths.Desktop.Rendering;

/// <summary>Creates every texture of the game in memory at start-up.</summary>
public sealed class SpriteAtlas
{
    public const int TileSize = 16;
    public const int FloorVariants = 6;

    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, Texture2D> _sprites = [];

    public SpriteAtlas(GraphicsDevice device)
    {
        _device = device;
        foreach ((string name, string[] rows) in SpriteDrawings.All)
        {
            _sprites[name] = FromRows(rows);
        }

        Pixel = Build(1, 1, (_, _) => Color.White);
        Glow = Build(64, 64, (x, y) =>
        {
            float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32)) / 32f;
            float strength = MathF.Max(0, 1 - distance);
            return Color.White * (strength * strength);
        });

        FloorTiles = Enumerable.Range(0, FloorVariants).Select(BuildFloor).ToArray();
        WallFaces = Enumerable.Range(0, 3).Select(BuildWallFace).ToArray();
        WallTop = BuildWallTop();
        DoorClosed = BuildDoor(open: false);
        DoorOpen = BuildDoor(open: true);
        Stairs = BuildStairs();
    }

    public Texture2D Pixel { get; }

    /// <summary>Soft round gradient, drawn additively for light halos.</summary>
    public Texture2D Glow { get; }
    public Texture2D[] FloorTiles { get; }
    public Texture2D[] WallFaces { get; }
    public Texture2D WallTop { get; }
    public Texture2D DoorClosed { get; }
    public Texture2D DoorOpen { get; }
    public Texture2D Stairs { get; }
    public Texture2D Player => _sprites["Player"];
    public Texture2D Brazier => _sprites["Brazier"];

    // Sprite names match the enum names of the core.
    public Texture2D For(MonsterKind kind) => _sprites[kind.ToString()];
    public Texture2D For(ItemId item) => _sprites[item.ToString()];

    private Texture2D Build(int width, int height, Func<int, int, Color> colorAt)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = colorAt(x, y);
            }
        }

        var texture = new Texture2D(_device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    private Texture2D FromRows(string[] rows)
    {
        char At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= TileSize || y >= rows.Length) return '.';
            string row = rows[y];
            return x < row.Length ? row[x] : row[TileSize - 1 - x];
        }

        return Build(TileSize, TileSize, (x, y) =>
        {
            if (Palette.Sprite.TryGetValue(At(x, y), out Color color)) return color;
            bool besideArt = At(x - 1, y) != '.' || At(x + 1, y) != '.' || At(x, y - 1) != '.' || At(x, y + 1) != '.';
            return besideArt ? Palette.Ink : Color.Transparent;
        });
    }

    private Texture2D BuildFloor(int variant)
    {
        Rng rng = Rng.FromSeed((ulong)(100 + variant));
        var noise = new int[TileSize * TileSize];
        for (int i = 0; i < noise.Length; i++) noise[i] = rng.Range(-4, 4);

        // Most variants are flagstones with a different joint; the last ones are cracked or mossy.
        int joint = rng.Range(5, 10);
        var crack = new HashSet<Point>();
        if (variant >= 4)
        {
            var point = new Point(rng.Range(3, 6), 2);
            while (point.Y < 14)
            {
                crack.Add(point);
                point = new Point(Math.Clamp(point.X + rng.Range(-1, 2), 1, 14), point.Y + rng.Range(0, 1));
            }
        }

        return Build(TileSize, TileSize, (x, y) =>
        {
            bool gap = y == 0 || y == 8 || (y < 8 ? x == joint : x == (joint + 7) % TileSize);
            bool lit = !gap && (y == 1 || y == 9);
            int shade = (gap ? 58 : crack.Contains(new Point(x, y)) ? 62 : lit ? 104 : 90) + noise[y * TileSize + x];
            return new Color(shade, shade - 4, shade + 8);
        });
    }

    private Texture2D BuildWallFace(int variant)
    {
        Rng rng = Rng.FromSeed((ulong)(200 + variant));
        var brick = new int[16];
        for (int i = 0; i < brick.Length; i++) brick[i] = rng.Range(-10, 10);
        return Build(TileSize, TileSize, (x, y) =>
        {
            if (y < 3) return y == 2 ? new Color(64, 54, 76) : new Color(150, 134, 152);
            int row = (y - 3) / 4;
            int shifted = x + (row % 2 == 0 ? 0 : 4);
            bool mortar = (y - 3) % 4 == 3 || shifted % 8 == 7;
            if (mortar) return new Color(52, 42, 60);
            int shade = brick[(row * 3 + shifted / 8 % 2) % brick.Length] + ((y - 3) % 4 == 0 ? 14 : 0);
            return new Color(122 + shade, 100 + shade, 112 + shade);
        });
    }

    private Texture2D BuildWallTop()
    {
        Rng rng = Rng.FromSeed(300);
        return Build(TileSize, TileSize, (_, _) =>
        {
            int noise = rng.Range(-3, 3);
            return new Color(44 + noise, 38 + noise, 58 + noise);
        });
    }

    private Texture2D BuildDoor(bool open) => Build(TileSize, TileSize, (x, y) =>
    {
        bool frame = x < 2 || x > 13 || y < 2;
        if (frame) return new Color(116, 104, 124);
        if (open)
        {
            // The leaf is folded against the left post.
            return x < 5 ? new Color(110, 70, 42) : FloorShade(x, y);
        }

        if (x is 10 or 11 && y is 8 or 9) return new Color(240, 200, 96);
        bool plank = x % 4 == 1;
        bool band = y is 4 or 12;
        return band ? new Color(92, 88, 104) : plank ? new Color(84, 52, 32) : new Color(148, 96, 56);
    });

    private static Color FloorShade(int x, int y) => (x + y) % 7 == 0 ? new Color(76, 72, 84) : new Color(86, 82, 94);

    private Texture2D BuildStairs() => Build(TileSize, TileSize, (x, y) =>
    {
        if (x is 0 or 15 || y is 0 or 15) return new Color(120, 112, 130);
        int step = (y - 1) / 3;
        int inset = step;
        if (x < 1 + inset || x > 14 - inset) return new Color(34, 28, 44);
        int shade = 150 - step * 28 - ((y - 1) % 3 == 2 ? 30 : 0);
        return new Color(shade, shade - 6, shade + 6);
    });
}
