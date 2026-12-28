using LanternDepths.Core.Common;
using LanternDepths.Core.Session;
using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop.Screens;

public sealed class TitleScreen : IScreen
{
    private const int CenterX = Canvas.Width / 2;
    private static readonly Vector2 LanternPosition = new(CenterX, 74);

    private readonly GameContext _context;
    private readonly Menu _menu;
    private readonly int _seedRow;
    private readonly Effects _effects = new();
    private HelpOverlay? _help;
    private string _seed = "";
    private string? _notice;
    private float _time;
    private float _emberTimer;

    public TitleScreen(GameContext context, string? notice = null)
    {
        _context = context;
        _notice = notice;
        var items = new List<Menu.Item>();
        if (context.Storage.HasSave) items.Add(new Menu.Item(() => "Continue", Continue));
        items.Add(new Menu.Item(() => context.Storage.HasSave ? "New run (replaces the saved one)" : "New run", StartRun));
        _seedRow = items.Count;
        items.Add(new Menu.Item(SeedLabel, StartRun));
        items.Add(new Menu.Item(() => "How to play", () => _help = new HelpOverlay(context)));
        items.Add(new Menu.Item(() => "Sound: " + (context.Sounds.Muted ? "off" : "on"), context.ToggleMute));
        items.Add(new Menu.Item(() => "Quit", context.Quit));
        _menu = new Menu(context, CenterX, 196, [.. items]);
    }

    private bool EditingSeed => _menu.Selected == _seedRow;

    public void Update(float seconds)
    {
        _time += seconds;
        _effects.Update(seconds);
        _emberTimer -= seconds;
        if (_emberTimer <= 0)
        {
            _effects.Ember(LanternPosition + new Vector2(0, -6));
            _emberTimer = 0.1f;
        }

        if (_help != null)
        {
            if (_help.Update()) _help = null;
            return;
        }

        if (EditingSeed)
        {
            foreach (char c in _context.Input.TypedCharacters())
            {
                _seed = RunSeed.Normalize(_seed + c);
                _context.Sounds.Play(Sound.MenuMove);
            }

            if (_context.Input.Repeated(Keys.Back) && _seed.Length > 0) _seed = _seed[..^1];
        }
        else if (_context.Input.Pressed(Keys.M))
        {
            _context.ToggleMute();
        }

        _menu.Update();
    }

    public void Prepare(Canvas canvas)
    {
    }

    public void Draw(Canvas canvas)
    {
        canvas.Fill(new Rectangle(0, 0, Canvas.Width, Canvas.Height), Palette.Ink);
        DrawBackdrop(canvas);
        canvas.CenteredText("LANTERN DEPTHS", CenterX, 124, Palette.Flame, 4);
        canvas.CenteredText("Eight floors down. One flame. It is already burning out.", CenterX, 168, Palette.Muted);
        _menu.Draw(canvas);
        if (EditingSeed)
        {
            canvas.CenteredText("Type letters or digits for a specific dungeon, Enter to start", CenterX, 318, Palette.Muted);
        }

        if (_notice != null) canvas.CenteredText(_notice, CenterX, 304, Palette.Bad);
        canvas.CenteredText("Arrows and Enter, or the mouse", CenterX, 342, Palette.PanelEdge);
        _help?.Draw(canvas);
    }

    public void Leave()
    {
    }

    /// <summary>A brick wall that the lantern reveals: each brick is shaded by its distance from the flame.</summary>
    private void DrawBackdrop(Canvas canvas)
    {
        float flicker = 1 + 0.05f * MathF.Sin(_time * 9) + 0.04f * MathF.Sin(_time * 21);
        for (int y = 0; y < Canvas.Height; y += 32)
        {
            for (int x = 0; x < Canvas.Width; x += 32)
            {
                float distance = Vector2.Distance(new Vector2(x + 16, y + 16), LanternPosition);
                float light = Math.Clamp(1 - distance / (300 * flicker), 0, 1);
                Color tint = new Color(new Vector3(1f, 0.72f, 0.5f) * (light * light * 0.6f));
                canvas.Sprite(canvas.Sprites.WallFaces[(x / 32 * 5 + y / 32 * 3) % 3], x, y, tint, scale: 2);
            }
        }

        // The backdrop halo needs additive blending, so the current batch is split around it.
        canvas.Batch.End();
        canvas.Batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp);
        canvas.Glow(LanternPosition, 170 * flicker, Palette.Flame * 0.3f);
        canvas.Glow(LanternPosition, 44 * flicker, Palette.Flame * 0.7f);
        canvas.Batch.End();
        canvas.Batch.Begin(samplerState: SamplerState.PointClamp);
        DrawLantern(canvas);
        _effects.DrawParticles(canvas, Vector2.Zero);
    }

    private void DrawLantern(Canvas canvas)
    {
        int x = (int)LanternPosition.X;
        int y = (int)LanternPosition.Y;
        Color metal = new(74, 58, 58);
        canvas.Fill(new Rectangle(x - 1, 0, 2, y - 28), metal);
        canvas.Fill(new Rectangle(x - 7, y - 28, 14, 3), metal);
        canvas.Fill(new Rectangle(x - 12, y - 25, 24, 5), metal);
        canvas.Fill(new Rectangle(x - 10, y - 20, 20, 32), new Color(255, 196, 96) * 0.35f);
        int height = 14 + (int)(3 * MathF.Sin(_time * 12));
        canvas.Fill(new Rectangle(x - 4, y + 8 - height + 4, 8, height - 4), new Color(255, 140, 50));
        canvas.Fill(new Rectangle(x - 2, y + 8 - height, 4, height), Palette.Flame);
        canvas.Fill(new Rectangle(x - 1, y + 2, 2, 6), Color.White);
        canvas.Fill(new Rectangle(x - 11, y - 20, 2, 32), metal);
        canvas.Fill(new Rectangle(x + 9, y - 20, 2, 32), metal);
        canvas.Fill(new Rectangle(x - 13, y + 12, 26, 6), metal);
    }

    private string SeedLabel()
    {
        string cursor = EditingSeed && _time % 1 < 0.5f ? "_" : "";
        return _seed.Length > 0 || EditingSeed ? "Seed: " + _seed + cursor : "Seed: random";
    }

    private void StartRun()
    {
        string seed = _seed.Length > 0 ? _seed : RunSeed.FromNumber((ulong)Random.Shared.NextInt64());
        _context.Show(new PlayScreen(_context, GameSession.NewGame(seed)));
    }

    private void Continue()
    {
        GameSession? session = _context.Storage.LoadRun();
        _context.Show(session != null
            ? new PlayScreen(_context, session)
            : new TitleScreen(_context, "The save could not be read and was removed."));
    }
}
