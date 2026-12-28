using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;
using Microsoft.Xna.Framework;

namespace LanternDepths.Desktop.Rendering;

/// <summary>Side panel (vitals, gear, pack, minimap), message log, boss bar and tooltip.</summary>
public sealed class Hud(GameSession session)
{
    private const int Left = WorldView.ViewWidth;
    private const int Inner = Left + 6;
    private const int InnerWidth = Canvas.Width - Inner - 6;
    private const int PackTop = 146;
    private const int SlotSize = 27;
    private const int SlotPitch = 29;
    private const int LogLines = 5;
    private const int FadeTurns = 12;

    private float _time;
    private double _shownHp = 1;

    public void Update(float seconds)
    {
        _time += seconds;

        // The pale strip behind the health bar trails the real value, which makes damage readable.
        double actual = session.Player.HealthFraction;
        _shownHp = actual > _shownHp ? actual : Math.Max(actual, _shownHp - seconds * 0.5);
    }

    /// <summary>Backpack slot under the point, or null.</summary>
    public int? SlotAt(Point point)
    {
        for (int i = 0; i < session.Player.Inventory.Slots.Count; i++)
        {
            if (SlotArea(i).Contains(point)) return i;
        }

        return null;
    }

    public void Draw(Canvas canvas, Point mouse, Monster? aimed)
    {
        canvas.Fill(new Rectangle(Left, 0, Canvas.Width - Left, Canvas.Height), Palette.Panel);
        canvas.Fill(new Rectangle(Left, 0, 1, Canvas.Height), Palette.PanelEdge);
        DrawVitals(canvas);
        DrawGear(canvas);
        DrawPack(canvas, mouse);
        DrawMinimap(canvas);
        DrawLog(canvas);
        DrawBossBar(canvas);
        DrawInspection(canvas, mouse, aimed);
    }

    private void DrawVitals(Canvas canvas)
    {
        Player player = session.Player;
        canvas.Text($"Floor {session.FloorNumber}/{GameSession.FinalFloor}", Inner, 6, Palette.Flame);
        RightText(canvas, "Level " + player.Level, 6, Palette.Text);

        var hpBar = new Rectangle(Inner, 18, InnerWidth, 13);
        canvas.Bar(hpBar, _shownHp, new Color(230, 170, 150));
        int width = (int)Math.Ceiling((hpBar.Width - 2) * player.HealthFraction);
        canvas.Fill(new Rectangle(hpBar.X + 1, hpBar.Y + 1, width, hpBar.Height - 2), Palette.Blood);
        canvas.ShadowText($"HP {player.Hp}/{player.MaxHp}", Inner + 4, 21, Palette.Text);

        Lantern lantern = player.Lantern;
        bool warning = lantern.Fraction < 0.2 && _time % 0.8f < 0.4f;
        canvas.Bar(new Rectangle(Inner, 34, InnerWidth, 13), lantern.Fraction, warning ? Palette.Bad : new Color(206, 132, 44));
        string oil = $"Oil {lantern.Oil / Lantern.UnitsPerTurn}";
        canvas.ShadowText(oil, Inner + 4, 37, Palette.Text);
        string light = (lantern.Shuttered ? "shut " : "light ") + player.LightRadius;
        canvas.ShadowText(light, Inner + InnerWidth - canvas.Font.Measure(light) - 4, 37, Palette.Text);

        canvas.Bar(new Rectangle(Inner, 50, InnerWidth, 5), (double)player.Xp / player.XpToNextLevel, Palette.Loot);

        canvas.Text($"Attack {player.Attack}", Inner, 60, player.MightTurns > 0 ? Palette.Good : Palette.Text);
        RightText(canvas, $"Defense {player.Defense}", 60, Palette.Text);
        canvas.Text($"Knives {player.Inventory.CountOf(ItemId.ThrowingKnife)}", Inner, 71, Palette.Text);
        string status = player.MightTurns > 0 ? $"Might {player.MightTurns}" : $"Evasion {player.Evasion}%";
        RightText(canvas, status, 71, player.MightTurns > 0 ? Palette.Good : Palette.Text);
    }

    private void DrawGear(Canvas canvas)
    {
        ItemCategory[] categories = [ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.Charm];
        for (int i = 0; i < categories.Length; i++)
        {
            int y = 85 + i * 19;
            ItemDef? def = session.Player.Inventory.EquippedIn(categories[i]);
            canvas.Fill(new Rectangle(Inner, y, 18, 18), Palette.Ink);
            if (def != null) canvas.Sprite(canvas.Sprites.For(def.Id), Inner + 1, y + 1);
            canvas.Text(def?.Name ?? $"No {categories[i].ToString().ToLowerInvariant()}", Inner + 24, y + 5,
                def != null ? Palette.Text : Palette.Muted);
        }
    }

    private static Rectangle SlotArea(int slot) =>
        new(Inner + slot % 5 * SlotPitch, PackTop + slot / 5 * SlotPitch, SlotSize, SlotSize);

    private void DrawPack(Canvas canvas, Point mouse)
    {
        for (int i = 0; i < Inventory.Capacity; i++)
        {
            Rectangle area = SlotArea(i);
            bool filled = i < session.Player.Inventory.Slots.Count;
            canvas.Fill(area, Palette.Ink);
            canvas.Frame(area, filled && area.Contains(mouse) ? Palette.Flame : Palette.PanelEdge);
            canvas.Text(((i + 1) % 10).ToString(), area.X + 3, area.Y + 3, filled ? Palette.Muted : Palette.PanelEdge);
            if (!filled) continue;

            ItemStack stack = session.Player.Inventory.Slots[i];
            canvas.Sprite(canvas.Sprites.For(stack.Id), area.X + 7, area.Y + 6);
            if (stack.Count > 1)
            {
                string count = stack.Count.ToString();
                canvas.ShadowText(count, area.Right - canvas.Font.Measure(count) - 3, area.Bottom - 10, Palette.Text);
            }
        }
    }

    private void DrawMinimap(Canvas canvas)
    {
        const int Scale = 3;
        const int Top = 212;
        DungeonMap map = session.Floor.Map;
        canvas.Fill(new Rectangle(Inner, Top, map.Width * Scale, map.Height * Scale), Palette.Ink);
        for (int i = 0; i < map.CellCount; i++)
        {
            GridPos pos = map.PositionOf(i);
            if (!map.IsExplored(pos) || map[pos] == Tile.Wall) continue;
            Color color = map[pos] switch
            {
                Tile.StairsDown => Palette.Good,
                Tile.BrazierLit => Palette.Flame,
                Tile.BrazierUnlit => new Color(150, 90, 50),
                Tile.DoorClosed or Tile.DoorOpen => new Color(150, 104, 66),
                _ => session.Floor.IsVisible(pos) ? new Color(120, 108, 128) : new Color(66, 60, 88),
            };
            Dot(pos, color);
        }

        foreach (FloorItem item in session.Floor.Items.Where(i => i.Seen)) Dot(item.Position, Palette.Loot);
        foreach (Monster monster in session.Floor.Monsters.Where(m => session.Floor.IsVisible(m.Position)))
        {
            Dot(monster.Position, Palette.Bad);
        }

        Dot(session.Player.Position, Color.White);
        canvas.Text("Seed " + session.SeedText, Inner, 315, Palette.Muted);
        RightText(canvas, "Turn " + session.Turn, 315, Palette.Muted);
        canvas.Text("X explore   F throw", Inner, 332, Palette.Muted);
        canvas.Text("L shutter   H help", Inner, 343, Palette.Muted);

        void Dot(GridPos pos, Color color) =>
            canvas.Fill(new Rectangle(Inner + pos.X * Scale, Top + pos.Y * Scale, Scale, Scale), color);
    }

    private void DrawLog(Canvas canvas)
    {
        List<LogMessage> recent = session.Log.Messages.TakeLast(LogLines).ToList();
        int top = Canvas.Height - 6 - recent.Count * PixelFont.LineHeight;
        for (int i = 0; i < recent.Count; i++)
        {
            LogMessage message = recent[i];
            Color color = message.Tone switch
            {
                MessageTone.Good => Palette.Good,
                MessageTone.Bad => Palette.Bad,
                MessageTone.Loot => Palette.Loot,
                MessageTone.Important => Palette.Flame,
                _ => Palette.Text,
            };
            float age = (session.Turn - message.Turn) / (float)FadeTurns;
            string text = message.Count > 1 ? $"{message.Text} x{message.Count}" : message.Text;
            int y = top + i * PixelFont.LineHeight;
            canvas.Fill(new Rectangle(4, y - 1, canvas.Font.Measure(text) + 5, PixelFont.LineHeight), Palette.Ink * 0.6f);
            canvas.ShadowText(text, 6, y, color * Math.Clamp(1.1f - age, 0.45f, 1));
        }
    }

    private void DrawBossBar(Canvas canvas)
    {
        if (session.Boss is not Monster boss || !session.Floor.HasLineOfSight(boss.Position)) return;
        var area = new Rectangle(102, 18, 280, 10);
        canvas.CenteredText("THE WICK EATER", WorldView.ViewWidth / 2f, 7, Palette.Flame);
        canvas.Bar(area, boss.HealthFraction, new Color(150, 70, 190));
        canvas.CenteredText($"hide {boss.Defense}", WorldView.ViewWidth / 2f, 31, Palette.Muted);
    }

    /// <summary>Describes what is under the mouse, or the aimed monster when the mouse points at nothing.</summary>
    private void DrawInspection(Canvas canvas, Point mouse, Monster? aimed)
    {
        if (SlotAt(mouse) is int slot)
        {
            ItemDef def = session.Player.Inventory.Slots[slot].Def;
            List<string> lines = canvas.Font.Wrap(def.Description, 170);
            var area = new Rectangle(Left - 192, SlotArea(slot).Y, 186, 18 + lines.Count * PixelFont.LineHeight);
            canvas.Panel(area);
            canvas.Text(def.Name, area.X + 7, area.Y + 5, Palette.Flame);
            for (int i = 0; i < lines.Count; i++)
            {
                canvas.Text(lines[i], area.X + 7, area.Y + 15 + i * PixelFont.LineHeight, Palette.Text);
            }
        }
        else if (aimed != null && aimed.Kind != MonsterKind.Boss)
        {
            string title = $"{aimed.Name}  {aimed.Hp}/{aimed.MaxHp}";
            int width = Math.Max(canvas.Font.Measure(title), canvas.Font.Measure(aimed.Def.Hint)) + 14;
            canvas.Panel(new Rectangle(6, 6, width, 28));
            canvas.Text(title, 13, 11, Palette.Bad);
            canvas.Text(aimed.Def.Hint, 13, 21, Palette.Text);
        }
    }

    private static void RightText(Canvas canvas, string text, float y, Color color) =>
        canvas.Text(text, Inner + InnerWidth - canvas.Font.Measure(text), y, color);
}
