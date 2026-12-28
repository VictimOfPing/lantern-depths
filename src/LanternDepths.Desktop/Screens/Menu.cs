using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop.Screens;

/// <summary>Vertical list of choices driven by keyboard or mouse.</summary>
public sealed class Menu(GameContext context, int centerX, int top, params Menu.Item[] items)
{
    /// <summary>The label is a function because some of them change (sound on/off, seed).</summary>
    public sealed record Item(Func<string> Label, Action Choose);

    private const int RowHeight = 17;
    private const int Width = 220;

    public int Selected { get; private set; }

    public void Update()
    {
        int before = Selected;
        if (context.Input.Repeated(Keys.Up)) Selected = (Selected + items.Length - 1) % items.Length;
        if (context.Input.Repeated(Keys.Down)) Selected = (Selected + 1) % items.Length;

        int hovered = Enumerable.Range(0, items.Length)
            .FirstOrDefault(i => RowArea(i).Contains(context.Input.Mouse), -1);
        if (hovered >= 0 && (context.Input.MouseMoved || context.Input.LeftClicked)) Selected = hovered;
        if (Selected != before) context.Sounds.Play(Sound.MenuMove);

        if (context.Input.Pressed(Keys.Enter) || (hovered >= 0 && context.Input.LeftClicked))
        {
            context.Sounds.Play(Sound.MenuSelect);
            items[Selected].Choose();
        }
    }

    public void Draw(Canvas canvas)
    {
        for (int i = 0; i < items.Length; i++)
        {
            Rectangle area = RowArea(i);
            bool selected = i == Selected;
            if (selected)
            {
                canvas.Fill(area, Palette.Flame * 0.16f);
                canvas.Fill(new Rectangle(area.X, area.Y, 2, area.Height), Palette.Flame);
            }

            canvas.CenteredText(items[i].Label(), centerX, area.Y + 5, selected ? Palette.Flame : Palette.Text);
        }
    }

    private Rectangle RowArea(int index) => new(centerX - Width / 2, top + index * RowHeight, Width, RowHeight - 1);
}
