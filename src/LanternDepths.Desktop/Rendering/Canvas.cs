using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LanternDepths.Desktop.Rendering;

/// <summary>Drawing helpers over a fixed 640x360 virtual screen.</summary>
public sealed class Canvas(SpriteBatch batch, PixelFont font, SpriteAtlas sprites)
{
    public const int Width = 640;
    public const int Height = 360;

    public SpriteBatch Batch { get; } = batch;
    public PixelFont Font { get; } = font;
    public SpriteAtlas Sprites { get; } = sprites;

    public void Fill(Rectangle area, Color color) => Batch.Draw(Sprites.Pixel, area, color);

    public void Frame(Rectangle area, Color color)
    {
        Fill(new Rectangle(area.X, area.Y, area.Width, 1), color);
        Fill(new Rectangle(area.X, area.Bottom - 1, area.Width, 1), color);
        Fill(new Rectangle(area.X, area.Y, 1, area.Height), color);
        Fill(new Rectangle(area.Right - 1, area.Y, 1, area.Height), color);
    }

    public void Panel(Rectangle area)
    {
        Fill(area, Palette.Panel);
        Frame(area, Palette.PanelEdge);
    }

    /// <summary>Darkens everything drawn so far, behind an overlay.</summary>
    public void Dim(float amount = 0.65f) => Fill(new Rectangle(0, 0, Width, Height), Palette.Ink * amount);

    public void Text(string text, float x, float y, Color color, int scale = 1) =>
        Font.Draw(Batch, text, new Vector2(x, y), color, scale);

    /// <summary>Text with a one pixel shadow, readable on top of the map.</summary>
    public void ShadowText(string text, float x, float y, Color color, int scale = 1)
    {
        Text(text, x + scale, y + scale, Palette.Ink * (color.A / 255f), scale);
        Text(text, x, y, color, scale);
    }

    public void CenteredText(string text, float centerX, float y, Color color, int scale = 1) =>
        ShadowText(text, centerX - Font.Measure(text, scale) / 2f, y, color, scale);

    public void Bar(Rectangle area, double fraction, Color color)
    {
        Fill(area, Palette.Ink);
        int width = (int)Math.Ceiling((area.Width - 2) * Math.Clamp(fraction, 0, 1));
        Fill(new Rectangle(area.X + 1, area.Y + 1, width, area.Height - 2), color);
        Fill(new Rectangle(area.X + 1, area.Y + 1, width, 1), Color.Lerp(color, Color.White, 0.35f));
        Frame(area, Palette.PanelEdge);
    }

    public void Sprite(Texture2D texture, float x, float y, Color? tint = null, bool flip = false, float scale = 1) =>
        Batch.Draw(
            texture, new Vector2(x, y), null, tint ?? Color.White, 0, Vector2.Zero, scale,
            flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);

    public void Glow(Vector2 center, float radius, Color color) =>
        Batch.Draw(
            Sprites.Glow, center, null, color, 0, new Vector2(32), radius / 32f, SpriteEffects.None, 0);
}
