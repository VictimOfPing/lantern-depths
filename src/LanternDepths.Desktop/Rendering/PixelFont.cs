using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LanternDepths.Desktop.Rendering;

/// <summary>
/// Proportional bitmap font drawn as text right here in the source, so no font file or content
/// pipeline is needed. Each band is a line with its characters followed by nine pixel rows.
/// </summary>
public sealed class PixelFont
{
    public const int LineHeight = 10;
    private const int RowsPerGlyph = 9;
    private const int SpaceWidth = 3;

    private readonly Texture2D _texture;
    private readonly Dictionary<char, Rectangle> _glyphs = [];

    public PixelFont(GraphicsDevice device)
    {
        int bandCount = Bands.Length / (RowsPerGlyph + 1);
        int width = Bands.Where((_, i) => i % (RowsPerGlyph + 1) != 0).Max(row => row.Length);
        var pixels = new Color[width * bandCount * RowsPerGlyph];
        for (int band = 0; band < bandCount; band++)
        {
            int header = band * (RowsPerGlyph + 1);
            int top = band * RowsPerGlyph;
            for (int y = 0; y < RowsPerGlyph; y++)
            {
                string row = Bands[header + 1 + y];
                for (int x = 0; x < row.Length; x++)
                {
                    if (row[x] == '#') pixels[(top + y) * width + x] = Color.White;
                }
            }

            // Glyphs are separated by single spaces, which gives their widths.
            int left = 0;
            string[] cells = Bands[header + 1].Split(' ');
            for (int i = 0; i < cells.Length; i++)
            {
                _glyphs[Bands[header][i]] = new Rectangle(left, top, cells[i].Length, RowsPerGlyph);
                left += cells[i].Length + 1;
            }
        }

        _texture = new Texture2D(device, width, bandCount * RowsPerGlyph);
        _texture.SetData(pixels);
    }

    public int Measure(string text, int scale = 1)
    {
        int width = 0;
        foreach (char c in text)
        {
            width += Advance(c);
        }

        return Math.Max(0, width - 1) * scale;
    }

    public void Draw(SpriteBatch batch, string text, Vector2 position, Color color, int scale = 1)
    {
        float x = MathF.Round(position.X);
        float y = MathF.Round(position.Y);
        foreach (char c in text)
        {
            if (_glyphs.TryGetValue(c, out Rectangle source))
            {
                batch.Draw(_texture, new Vector2(x, y), source, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            }

            x += Advance(c) * scale;
        }
    }

    /// <summary>Splits a text into lines that fit the width, breaking at spaces.</summary>
    public List<string> Wrap(string text, int maxWidth)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' '))
        {
            string candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Measure(candidate) > maxWidth)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        lines.Add(line);
        return lines;
    }

    private int Advance(char c) => (_glyphs.TryGetValue(c, out Rectangle glyph) ? glyph.Width : SpaceWidth) + 1;

    private static readonly string[] Bands =
    [
        "!\"#%&'()*+,-./01",
        "# #.# .#.#. ##..# .##.. # .# #. ..... ..... .. ... . ....# .###. .#.",
        "# #.# .#.#. ##..# #..#. # #. .# #.#.# ..#.. .. ... . ....# #...# ##.",
        "# ... ##### ...#. #.#.. . #. .# .###. ..#.. .. ... . ...#. #..## .#.",
        "# ... .#.#. ..#.. .#... . #. .# ##### ##### .. ### . ..#.. #.#.# .#.",
        "# ... ##### .#... #.#.# . #. .# .###. ..#.. .. ... . .#... ##..# .#.",
        ". ... .#.#. #..## #..#. . #. .# #.#.# ..#.. .# ... # #.... #...# .#.",
        "# ... .#.#. #..## .##.# . .# #. ..... ..... .# ... # #.... .###. ###",
        ". ... ..... ..... ..... . .. .. ..... ..... #. ... . ..... ..... ...",
        ". ... ..... ..... ..... . .. .. ..... ..... .. ... . ..... ..... ...",
        "23456789:;<=>?AB",
        ".###. .###. ...#. ##### .###. ##### .###. .###. . .. ...# .... #... .###. .###. ####.",
        "#...# #...# ..##. #.... #.... ....# #...# #...# . .. ..#. .... .#.. #...# #...# #...#",
        "....# ....# .#.#. ####. #.... ...#. #...# #...# # .# .#.. #### ..#. ....# #...# #...#",
        "...#. ..##. #..#. ....# ####. ..#.. .###. .#### # .# #... .... ...# ...#. ##### ####.",
        "..#.. ....# ##### ....# #...# ..#.. #...# ....# . .. .#.. #### ..#. ..#.. #...# #...#",
        ".#... #...# ...#. #...# #...# .#... #...# ....# # .# ..#. .... .#.. ..... #...# #...#",
        "##### .###. ...#. .###. .###. .#... .###. .###. # .# ...# .... #... ..#.. #...# ####.",
        "..... ..... ..... ..... ..... ..... ..... ..... . #. .... .... .... ..... ..... .....",
        "..... ..... ..... ..... ..... ..... ..... ..... . .. .... .... .... ..... ..... .....",
        "CDEFGHIJKLMNOPQR",
        ".###. ####. ##### ##### .###. #...# ### ..### #...# #.... #...# #...# .###. ####. .###. ####.",
        "#...# #...# #.... #.... #...# #...# .#. ...#. #..#. #.... ##.## ##..# #...# #...# #...# #...#",
        "#.... #...# #.... #.... #.... #...# .#. ...#. #.#.. #.... #.#.# #.#.# #...# #...# #...# #...#",
        "#.... #...# ####. ####. #.### ##### .#. ...#. ##... #.... #.#.# #..## #...# ####. #...# ####.",
        "#.... #...# #.... #.... #...# #...# .#. ...#. #.#.. #.... #...# #...# #...# #.... #.#.# #.#..",
        "#...# #...# #.... #.... #...# #...# .#. #..#. #..#. #.... #...# #...# #...# #.... #..#. #..#.",
        ".###. ####. ##### #.... .###. #...# ### .##.. #...# ##### #...# #...# .###. #.... .##.# #...#",
        "..... ..... ..... ..... ..... ..... ... ..... ..... ..... ..... ..... ..... ..... ..... .....",
        "..... ..... ..... ..... ..... ..... ... ..... ..... ..... ..... ..... ..... ..... ..... .....",
        "STUVWXYZ[]_abcde",
        ".#### ##### #...# #...# #...# #...# #...# ##### ## ## .... ..... #.... .... ....# .....",
        "#.... ..#.. #...# #...# #...# #...# #...# ....# #. .# .... ..... #.... .... ....# .....",
        "#.... ..#.. #...# #...# #...# .#.#. .#.#. ...#. #. .# .... .###. ####. .### .#### .###.",
        ".###. ..#.. #...# #...# #.#.# ..#.. ..#.. ..#.. #. .# .... ....# #...# #... #...# #...#",
        "....# ..#.. #...# #...# #.#.# .#.#. ..#.. .#... #. .# .... .#### #...# #... #...# #####",
        "....# ..#.. #...# .#.#. ##.## #...# ..#.. #.... #. .# .... #...# #...# #... #...# #....",
        "####. ..#.. .###. ..#.. #...# #...# ..#.. ##### ## ## #### .#### ####. .### .#### .###.",
        "..... ..... ..... ..... ..... ..... ..... ..... .. .. .... ..... ..... .... ..... .....",
        "..... ..... ..... ..... ..... ..... ..... ..... .. .. .... ..... ..... .... ..... .....",
        "fghijklmnopqrstu",
        ".## ..... #.... # ..# #... #. ..... ..... ..... ..... ..... .... .... #.. .....",
        "#.. ..... #.... . ... #... #. ..... ..... ..... ..... ..... .... .... #.. .....",
        "### .#### ####. # ..# #..# #. ##.#. ####. .###. ####. .#### #.## .### ### #...#",
        "#.. #...# #...# # ..# #.#. #. #.#.# #...# #...# #...# #...# ##.. #... #.. #...#",
        "#.. #...# #...# # ..# ##.. #. #.#.# #...# #...# #...# #...# #... .##. #.. #...#",
        "#.. #...# #...# # ..# #.#. #. #.#.# #...# #...# #...# #...# #... ...# #.. #...#",
        "#.. .#### #...# # ..# #..# .# #.#.# #...# .###. ####. .#### #... ###. .## .####",
        "... ....# ..... . #.# .... .. ..... ..... ..... #.... ....# .... .... ... .....",
        "... .###. ..... . .#. .... .. ..... ..... ..... #.... ....# .... .... ... .....",
        "vwxyz|",
        "..... ..... ..... ..... .... #",
        "..... ..... ..... ..... .... #",
        "#...# #...# #...# #...# #### #",
        "#...# #...# .#.#. #...# ...# #",
        "#...# #.#.# ..#.. #...# .##. #",
        ".#.#. #.#.# .#.#. #...# #... #",
        "..#.. .#.#. #...# .#### #### #",
        "..... ..... ..... ....# .... .",
        "..... ..... ..... .###. .... .",
    ];
}
