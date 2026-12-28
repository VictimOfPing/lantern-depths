using LanternDepths.Core.Actors;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;
using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop.Screens;

/// <summary>A panel on top of a screen that takes over the input until it closes.</summary>
public interface IOverlay
{
    /// <summary>Returns true when the overlay should close.</summary>
    bool Update();

    void Draw(Canvas canvas);
}

public sealed class HelpOverlay(GameContext context) : IOverlay
{
    private static readonly (string Key, string Text)[] Controls =
    [
        ("Arrows / WASD / numpad", "move, attack, light braziers"),
        ("Q E Z C", "move diagonally"),
        ("Space", "wait a turn"),
        ("F, Tab", "throw a knife, switch target"),
        ("1 - 0", "use or equip a pack item"),
        ("I", "open the pack"),
        ("L", "open or close the shutter (free)"),
        ("X", "auto-explore"),
        ("Enter", "take the stairs"),
        ("Mouse", "click to travel, attack or throw"),
        ("Esc, M, F11", "pause, mute, full screen"),
    ];

    private static readonly string[] Advice =
    [
        "The lantern burns oil every turn and its light shrinks with it.",
        "Braziers give a little oil and stay lit. Some enemies hate them.",
        "Monsters notice bright lights from further away. Shut the lantern to sneak: a first blow on an unaware enemy always crits.",
        "Red cells are about to be hit. Step out of them.",
        "Death is final. Quitting saves the run.",
    ];

    public bool Update() => context.Input.AnyPressed;

    public void Draw(Canvas canvas)
    {
        canvas.Dim();
        canvas.Panel(new Rectangle(110, 20, 420, 320));
        canvas.CenteredText("HOW TO PLAY", 320, 32, Palette.Flame, 2);
        int y = 62;
        foreach ((string key, string text) in Controls)
        {
            canvas.Text(key, 130, y, Palette.Flame);
            canvas.Text(text, 280, y, Palette.Text);
            y += 12;
        }

        y += 8;
        foreach (string line in Advice.SelectMany(a => canvas.Font.Wrap("- " + a, 380)))
        {
            canvas.Text(line, 130, y, Palette.Text);
            y += 11;
        }

        canvas.CenteredText("Press any key", 320, 325, Palette.Muted);
    }
}

public sealed class PauseOverlay : IOverlay
{
    private readonly GameContext _context;
    private readonly Menu _menu;
    private HelpOverlay? _help;
    private bool _close;

    public PauseOverlay(GameContext context)
    {
        _context = context;
        _menu = new Menu(context, Canvas.Width / 2, 140,
            new Menu.Item(() => "Resume", () => _close = true),
            new Menu.Item(() => "How to play", () => _help = new HelpOverlay(context)),
            new Menu.Item(() => "Sound: " + (context.Sounds.Muted ? "off" : "on"), context.ToggleMute),
            new Menu.Item(() => "Save and return to title", () =>
            {
                _close = true;
                context.Show(new TitleScreen(context));
            }));
    }

    public bool Update()
    {
        if (_help != null)
        {
            if (_help.Update()) _help = null;
            return false;
        }

        if (_context.Input.Pressed(Keys.Escape)) return true;
        if (_context.Input.Pressed(Keys.M)) _context.ToggleMute();
        _menu.Update();
        return _close;
    }

    public void Draw(Canvas canvas)
    {
        canvas.Dim();
        canvas.Panel(new Rectangle(190, 90, 260, 135));
        canvas.CenteredText("PAUSED", 320, 106, Palette.Flame, 2);
        _menu.Draw(canvas);
        _help?.Draw(canvas);
    }
}

/// <summary>Lists the pack with descriptions. Reports the chosen action through a callback.</summary>
public sealed class InventoryOverlay(GameContext context, GameSession session, Action<PlayerAction> perform) : IOverlay
{
    private const int RowHeight = 22;
    private int _selected;

    public bool Update()
    {
        InputUpdate();
        if (context.Input.Pressed(Keys.Escape, Keys.I)) return true;
        IReadOnlyList<ItemStack> slots = session.Player.Inventory.Slots;
        if (slots.Count == 0) return false;

        bool clicked = context.Input.LeftClicked && RowArea(_selected).Contains(context.Input.Mouse);
        if (context.Input.Pressed(Keys.Enter) || clicked)
        {
            if (slots[_selected].Def.Category == ItemCategory.Thrown)
            {
                context.Sounds.Play(Sound.Denied);
                return false;
            }

            perform(PlayerAction.UseItem(_selected));
            return true;
        }

        if (context.Input.Pressed(Keys.D, Keys.Delete))
        {
            perform(PlayerAction.DropItem(_selected));
            return true;
        }

        return false;
    }

    public void Draw(Canvas canvas)
    {
        canvas.Dim();
        canvas.Panel(new Rectangle(110, 20, 420, 320));
        canvas.CenteredText("PACK", 320, 32, Palette.Flame, 2);
        IReadOnlyList<ItemStack> slots = session.Player.Inventory.Slots;
        if (slots.Count == 0) canvas.CenteredText("Your pack is empty.", 320, 150, Palette.Muted);
        for (int i = 0; i < slots.Count; i++)
        {
            Rectangle area = RowArea(i);
            if (i == _selected) canvas.Fill(area, Palette.Flame * 0.16f);
            canvas.Sprite(canvas.Sprites.For(slots[i].Id), area.X + 4, area.Y + 3);
            string name = slots[i].Count > 1 ? $"{slots[i].Def.Name} x{slots[i].Count}" : slots[i].Def.Name;
            canvas.Text(name, area.X + 28, area.Y + 7, i == _selected ? Palette.Flame : Palette.Text);
        }

        if (_selected < slots.Count)
        {
            canvas.CenteredText(slots[_selected].Def.Description, 320, 298, Palette.Text);
        }

        string perks = string.Join(", ", session.Player.Perks.Distinct().Select(PerkLabel));
        if (perks.Length > 0) canvas.CenteredText("Perks: " + perks, 320, 311, Palette.Muted);
        canvas.CenteredText("Enter use or equip    D drop    Esc close", 320, 326, Palette.Muted);
    }

    private string PerkLabel(PerkId id)
    {
        int rank = session.Player.PerkRank(id);
        return PerkCatalog.Get(id).Name + (rank > 1 ? " " + rank : "");
    }

    private void InputUpdate()
    {
        int count = session.Player.Inventory.Slots.Count;
        if (count == 0) return;
        int before = _selected;
        if (context.Input.Repeated(Keys.Up)) _selected = (_selected + count - 1) % count;
        if (context.Input.Repeated(Keys.Down)) _selected = (_selected + 1) % count;
        for (int i = 0; i < count; i++)
        {
            bool points = context.Input.MouseMoved || context.Input.LeftClicked;
            if (points && RowArea(i).Contains(context.Input.Mouse)) _selected = i;
        }

        if (_selected != before) context.Sounds.Play(Sound.MenuMove);
    }

    private static Rectangle RowArea(int index) => new(180, 62 + index * RowHeight, 280, RowHeight);
}

/// <summary>Three cards after a level-up. It cannot be dismissed without choosing.</summary>
public sealed class PerkOverlay(GameContext context, GameSession session) : IOverlay
{
    private const int CardWidth = 150;
    private int _selected;

    public bool Update()
    {
        int count = session.PerkOffer.Count;
        int before = _selected;
        if (context.Input.Repeated(Keys.Left, Keys.A)) _selected = (_selected + count - 1) % count;
        if (context.Input.Repeated(Keys.Right, Keys.D)) _selected = (_selected + 1) % count;
        int hovered = Enumerable.Range(0, count).FirstOrDefault(i => CardArea(i).Contains(context.Input.Mouse), -1);
        if (hovered >= 0 && (context.Input.MouseMoved || context.Input.LeftClicked)) _selected = hovered;
        if (_selected != before) context.Sounds.Play(Sound.MenuMove);

        bool confirmed = context.Input.Pressed(Keys.Enter) || (hovered >= 0 && context.Input.LeftClicked);
        for (int i = 0; i < count; i++)
        {
            if (!context.Input.Pressed(Keys.D1 + i, Keys.NumPad1 + i)) continue;
            _selected = i;
            confirmed = true;
        }

        if (!confirmed) return false;
        session.ChoosePerk(_selected);
        context.Sounds.Play(Sound.MenuSelect);
        return true;
    }

    public void Draw(Canvas canvas)
    {
        canvas.Dim();
        canvas.CenteredText("LEVEL " + session.Player.Level, 320, 80, Palette.Flame, 3);
        canvas.CenteredText("Choose a perk", 320, 110, Palette.Text);
        for (int i = 0; i < session.PerkOffer.Count; i++)
        {
            PerkDef perk = PerkCatalog.Get(session.PerkOffer[i]);
            Rectangle area = CardArea(i);
            canvas.Panel(area);
            if (i == _selected)
            {
                canvas.Fill(area, Palette.Flame * 0.12f);
                canvas.Frame(area, Palette.Flame);
            }

            canvas.CenteredText(perk.Name, area.Center.X, area.Y + 14, i == _selected ? Palette.Flame : Palette.Text);
            int y = area.Y + 36;
            foreach (string line in canvas.Font.Wrap(perk.Description, CardWidth - 20))
            {
                canvas.CenteredText(line, area.Center.X, y, Palette.Text);
                y += PixelFont.LineHeight + 1;
            }

            string rank = perk.MaxRank > 1 ? $"rank {session.Player.PerkRank(perk.Id) + 1} of {perk.MaxRank}" : "unique";
            canvas.CenteredText(rank, area.Center.X, area.Bottom - 26, Palette.Muted);
            canvas.CenteredText((i + 1).ToString(), area.Center.X, area.Bottom - 13, Palette.PanelEdge);
        }

        canvas.CenteredText("Arrows and Enter, 1-3 or the mouse", 320, 258, Palette.Muted);
    }

    private static Rectangle CardArea(int index) => new(83 + index * (CardWidth + 12), 134, CardWidth, 112);
}

/// <summary>Summary of a finished run, won or lost.</summary>
public sealed class EndOverlay : IOverlay
{
    private readonly GameSession _session;
    private readonly Menu _menu;

    public EndOverlay(GameContext context, GameSession session)
    {
        _session = session;
        _menu = new Menu(context, Canvas.Width / 2, 226,
            new Menu.Item(() => "New run", () => context.Show(new PlayScreen(context, GameSession.NewGame(
                Core.Common.RunSeed.FromNumber((ulong)Random.Shared.NextInt64()))))),
            new Menu.Item(() => "Same seed again", () => context.Show(
                new PlayScreen(context, GameSession.NewGame(session.SeedText)))),
            new Menu.Item(() => "Title screen", () => context.Show(new TitleScreen(context))));
    }

    public bool Update()
    {
        _menu.Update();
        return false;
    }

    public void Draw(Canvas canvas)
    {
        bool won = _session.Status == GameStatus.Won;
        canvas.Dim(0.75f);
        canvas.Panel(new Rectangle(170, 60, 300, 230));
        canvas.CenteredText(won ? "THE LIGHT RETURNS" : "THE DARK WINS", 320, 78, won ? Palette.Flame : Palette.Bad, 2);
        string cause = won
            ? "The Wick Eater is gone. You climb back up."
            : $"Killed by {_session.KilledBy} on floor {_session.FloorNumber}.";
        canvas.CenteredText(cause, 320, 106, Palette.Text);

        (string Name, string Value)[] stats =
        [
            ("Level reached", _session.Player.Level.ToString()),
            ("Enemies defeated", _session.Kills.ToString()),
            ("Turns survived", _session.Turn.ToString()),
            ("Oil left", (_session.Player.Lantern.Oil / Lantern.UnitsPerTurn).ToString()),
            ("Seed", _session.SeedText),
        ];
        int y = 130;
        foreach ((string name, string value) in stats)
        {
            canvas.Text(name, 220, y, Palette.Muted);
            canvas.Text(value, 420 - canvas.Font.Measure(value), y, Palette.Text);
            y += 14;
        }

        _menu.Draw(canvas);
    }
}
