using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;
using LanternDepths.Core.Simulation;
using LanternDepths.Core.World;
using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Input;
using LanternDepths.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop.Screens;

/// <summary>Turns input into <see cref="PlayerAction"/>s and hands the resulting events to the view.</summary>
public sealed class PlayScreen : IScreen
{
    private const int AutosaveInterval = 20;
    private const float EndDelay = 1.3f;
    private const float WalkRepeatDelay = 0.16f;

    private static readonly (Keys Key, GridPos Direction)[] MoveKeys =
    [
        (Keys.Up, new(0, -1)), (Keys.W, new(0, -1)), (Keys.NumPad8, new(0, -1)),
        (Keys.Down, new(0, 1)), (Keys.S, new(0, 1)), (Keys.NumPad2, new(0, 1)),
        (Keys.Left, new(-1, 0)), (Keys.A, new(-1, 0)), (Keys.NumPad4, new(-1, 0)),
        (Keys.Right, new(1, 0)), (Keys.D, new(1, 0)), (Keys.NumPad6, new(1, 0)),
        (Keys.Q, new(-1, -1)), (Keys.NumPad7, new(-1, -1)),
        (Keys.E, new(1, -1)), (Keys.NumPad9, new(1, -1)),
        (Keys.Z, new(-1, 1)), (Keys.NumPad1, new(-1, 1)),
        (Keys.C, new(1, 1)), (Keys.NumPad3, new(1, 1)),
    ];

    private readonly GameContext _context;
    private readonly GameSession _session;
    private readonly WorldView _view;
    private readonly Hud _hud;
    private readonly AutoPlayer? _autoPlayer;

    private IOverlay? _overlay;
    private PlayerAction? _queued;
    private Monster? _aimed;
    private bool _exploring;
    private GridPos? _destination;
    private int _hpWhenAutoStarted;
    private float _endTimer;

    /// <param name="demo">Lets the bot play; used by the --demo and --screenshot options.</param>
    public PlayScreen(GameContext context, GameSession session, bool demo = false)
    {
        _context = context;
        _session = session;
        _view = new WorldView(context.Device, session, context.Sprites, context.Sounds);
        _hud = new Hud(session);
        _autoPlayer = demo ? new AutoPlayer(session) : null;
        _view.Play(session.TakeEvents());
        Save();
    }

    private InputState Input => _context.Input;
    private bool IsOver => _session.Status is GameStatus.Dead or GameStatus.Won;

    public void Update(float seconds)
    {
        _view.Update(seconds);
        _hud.Update(seconds);
        UpdateAim();

        if (_overlay != null)
        {
            if (_overlay.Update()) _overlay = null;
            return;
        }

        if (IsOver)
        {
            _endTimer += seconds;
            if (_endTimer > EndDelay && !_view.IsBusy) _overlay = new EndOverlay(_context, _session);
            return;
        }

        if (_autoPlayer != null)
        {
            UpdateDemo();
            return;
        }

        if (_session.Status == GameStatus.ChoosingPerk)
        {
            StopAutoMove();
            _queued = null;
            if (!_view.IsBusy) _overlay = new PerkOverlay(_context, _session);
            return;
        }

        // A key pressed while the last turn is still animating is remembered, so fast typing feels crisp.
        _queued = ReadAction() ?? _queued;
        if (_overlay != null || _view.IsBusy) return;

        PlayerAction? next = _queued ?? ReadHeldMovement() ?? NextAutoStep();
        _queued = null;
        if (next is PlayerAction action) Perform(action);
    }

    public void Prepare(Canvas canvas)
    {
        _view.Aimed = _session.Player.Inventory.CountOf(ItemId.ThrowingKnife) > 0 ? _aimed : null;
        _view.Hovered = MouseCell();
        _view.Render(canvas);
    }

    public void Draw(Canvas canvas)
    {
        canvas.Batch.Draw(_view.Picture, Vector2.Zero, Color.White);
        Monster? inspected = MouseCell() is GridPos cell && _session.Floor.IsVisible(cell)
            ? _session.Floor.MonsterAt(cell) ?? _aimed
            : _aimed;
        _hud.Draw(canvas, Input.Mouse, inspected);
        if (_autoPlayer != null) canvas.ShadowText("DEMO", 456, 6, Palette.Muted);
        _overlay?.Draw(canvas);
    }

    public void Leave()
    {
        Save();
        _view.Dispose();
    }

    private void Perform(PlayerAction action)
    {
        int floor = _session.FloorNumber;
        bool done = _session.Perform(action);
        _view.Play(_session.TakeEvents());
        if (!done)
        {
            _context.Sounds.Play(Sound.Denied, 0.6f);
            StopAutoMove();
        }

        if (IsOver) _context.Storage.DeleteRun();
        else if (floor != _session.FloorNumber || _session.Turn % AutosaveInterval == 0) Save();
    }

    private void Save()
    {
        if (!IsOver && _autoPlayer == null) _context.Storage.SaveRun(_session);
    }

    private void UpdateDemo()
    {
        if (Input.Pressed(Keys.Escape))
        {
            _context.Show(new TitleScreen(_context));
        }
        else if (!_view.IsBusy)
        {
            _autoPlayer!.Step();
            _view.Play(_session.TakeEvents());
        }
    }

    /// <summary>Handles keys that open panels and returns the action for the ones that act.</summary>
    private PlayerAction? ReadAction()
    {
        if (Input.AnyPressed) StopAutoMove();

        if (Input.Pressed(Keys.Escape)) _overlay = new PauseOverlay(_context);
        else if (Input.Pressed(Keys.H, Keys.F1)) _overlay = new HelpOverlay(_context);
        else if (Input.Pressed(Keys.I)) _overlay = new InventoryOverlay(_context, _session, Perform);
        if (_overlay != null)
        {
            _queued = null;
            return null;
        }

        if (Input.Pressed(Keys.M)) _context.ToggleMute();
        if (Input.Pressed(Keys.Tab)) AimAtNext();
        if (Input.Pressed(Keys.X)) StartAutoMove(null);

        foreach ((Keys key, GridPos direction) in MoveKeys)
        {
            if (Input.Pressed(key)) return PlayerAction.Move(direction);
        }

        for (int i = 0; i < Inventory.Capacity; i++)
        {
            if (Input.Pressed(Keys.D0 + (i + 1) % 10)) return UseSlot(i);
        }

        if (Input.Pressed(Keys.Space, Keys.NumPad5)) return PlayerAction.Wait();
        if (Input.Pressed(Keys.L)) return PlayerAction.ToggleShutter();
        if (Input.Pressed(Keys.Enter)) return PlayerAction.Descend();
        if (Input.Pressed(Keys.F)) return PlayerAction.Throw(_aimed?.Position ?? _session.Player.Position);
        return Input.LeftClicked ? ReadClick() : null;
    }

    private PlayerAction? ReadHeldMovement()
    {
        foreach ((Keys key, GridPos direction) in MoveKeys)
        {
            // Holding a key walks but never attacks, so a fight always needs deliberate presses.
            bool free = _session.Floor.MonsterAt(_session.Player.Position + direction) == null
                && _session.Floor.Map.CanStep(_session.Player.Position, _session.Player.Position + direction);
            if (free && Input.HeldFor(key, WalkRepeatDelay)) return PlayerAction.Move(direction);
        }

        return null;
    }

    private PlayerAction? ReadClick()
    {
        if (_hud.SlotAt(Input.Mouse) is int slot) return UseSlot(slot);
        if (MouseCell() is not GridPos cell) return null;

        GridPos player = _session.Player.Position;
        if (cell == player)
        {
            return _session.Floor.Map[cell] == Tile.StairsDown ? PlayerAction.Descend() : PlayerAction.Wait();
        }

        Monster? monster = _session.Floor.IsVisible(cell) ? _session.Floor.MonsterAt(cell) : null;
        bool adjacentBrazier = _session.Floor.Map[cell] == Tile.BrazierUnlit && cell.DistanceTo(player) == 1;
        if (adjacentBrazier || (monster != null && _session.Floor.Map.CanStep(player, cell)))
        {
            return PlayerAction.Move(cell - player);
        }

        if (monster != null && _session.CanThrowAt(monster)) return PlayerAction.Throw(cell);
        StartAutoMove(cell);
        return null;
    }

    /// <summary>The number of a knife stack throws at the current target; everything else is used.</summary>
    private PlayerAction UseSlot(int slot)
    {
        IReadOnlyList<ItemStack> slots = _session.Player.Inventory.Slots;
        bool isKnife = slot < slots.Count && slots[slot].Id == ItemId.ThrowingKnife;
        return isKnife && _aimed != null ? PlayerAction.Throw(_aimed.Position) : PlayerAction.UseItem(slot);
    }

    private GridPos? MouseCell()
    {
        bool inside = new Rectangle(0, 0, WorldView.ViewWidth, WorldView.ViewHeight).Contains(Input.Mouse);
        return inside && _overlay == null ? _view.CellAt(Input.Mouse) : null;
    }

    private List<Monster> VisibleMonsters() => _session.Floor.Monsters
        .Where(m => _session.Floor.IsVisible(m.Position))
        .OrderBy(m => m.Position.DistanceTo(_session.Player.Position))
        .ThenBy(m => m.Id)
        .ToList();

    private void UpdateAim()
    {
        List<Monster> visible = VisibleMonsters();
        if (_aimed == null || !visible.Contains(_aimed)) _aimed = visible.FirstOrDefault();
    }

    private void AimAtNext()
    {
        List<Monster> visible = VisibleMonsters();
        if (visible.Count > 0) _aimed = visible[(visible.IndexOf(_aimed!) + 1) % visible.Count];
    }

    /// <summary>Starts walking to a cell, or exploring when there is no destination.</summary>
    private void StartAutoMove(GridPos? destination)
    {
        bool dangerous = VisibleMonsters().Count > 0;
        if (destination == null && dangerous)
        {
            Notify("Not with enemies in sight");
            return;
        }

        _hpWhenAutoStarted = _session.Player.Hp;
        _destination = destination;
        _exploring = destination == null;

        // Near enemies a click moves a single step at a time.
        if (dangerous && Navigator.NextTravelStep(_session, destination!.Value) is GridPos step)
        {
            StopAutoMove();
            _queued = PlayerAction.Move(step);
        }
    }

    private void StopAutoMove()
    {
        _exploring = false;
        _destination = null;
    }

    private PlayerAction? NextAutoStep()
    {
        if (!_exploring && _destination == null) return null;

        if (VisibleMonsters().Count > 0 || _session.Player.Hp < _hpWhenAutoStarted)
        {
            StopAutoMove();
            return null;
        }

        GridPos? step = _exploring
            ? Navigator.NextExploreStep(_session)
            : Navigator.NextTravelStep(_session, _destination!.Value);
        if (step == null)
        {
            bool finishedExploring = _exploring;
            StopAutoMove();
            if (finishedExploring) return HeadForStairs();
            return null;
        }

        return PlayerAction.Move(step.Value);
    }

    /// <summary>With nothing left to explore, X walks to the stairs instead.</summary>
    private PlayerAction? HeadForStairs()
    {
        List<GridPos> stairs = _session.Floor.FindTiles(Tile.StairsDown);
        if (stairs.Count == 0 || stairs[0] == _session.Player.Position)
        {
            Notify("Nothing left to explore");
            return null;
        }

        Notify("Explored. To the stairs");
        _destination = stairs[0];
        return null;
    }

    private void Notify(string text)
    {
        GridPos pos = _session.Player.Position;
        _view.Effects.Number(new Vector2(pos.X * 16 + 8, pos.Y * 16 - 10), text, Palette.Text);
    }
}
