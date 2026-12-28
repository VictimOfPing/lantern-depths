using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;
using LanternDepths.Desktop.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace LanternDepths.Desktop.Rendering;

/// <summary>
/// Draws the dungeon and animates it. The core resolves a turn instantly; this class spreads the resulting
/// events over a short timeline and moves its own <see cref="ActorView"/> copies accordingly.
/// </summary>
public sealed class WorldView : IDisposable
{
    public const int ViewWidth = 484;
    public const int ViewHeight = Canvas.Height;

    private const int Tile = SpriteAtlas.TileSize;
    private const float MoveTime = 0.1f;
    private const float BumpTime = 0.16f;

    /// <summary>Multiplies by twice the light: 50% grey is neutral, brighter values overexpose slightly.</summary>
    private static readonly BlendState LightBlend = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.SourceColor,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private sealed class ActorView
    {
        public required Texture2D Sprite;
        public required MonsterKind? Kind;
        public Vector2 From;
        public Vector2 To;
        public float MoveAge = MoveTime;
        public Vector2 BumpDirection;
        public float BumpAge = BumpTime;
        public float Flash;
        public float Alpha;
        public float Eyes;
        public bool FacesLeft;
        public bool Dying;
        public bool Raising;

        /// <summary>Current position in cells, including the lunge of an attack.</summary>
        public Vector2 Position
        {
            get
            {
                float t = MathHelper.SmoothStep(0, 1, Math.Min(1, MoveAge / MoveTime));
                float lunge = BumpAge < BumpTime ? MathF.Sin(BumpAge / BumpTime * MathF.PI) * 0.45f : 0;
                return Vector2.Lerp(From, To, t) + BumpDirection * lunge;
            }
        }

        public void MoveTo(GridPos cell)
        {
            Vector2 target = new(cell.X, cell.Y);
            From = Position;
            To = target;
            MoveAge = 0;
            FacesLeft = target.X < From.X || (target.X == From.X && FacesLeft);
        }
    }

    private sealed record Projectile(Vector2 From, Vector2 To, float Duration, bool Fiery)
    {
        public float Age { get; set; }
    }

    private readonly GameSession _session;
    private readonly SpriteAtlas _sprites;
    private readonly SoundBank _sounds;
    private readonly RenderTarget2D _target;
    private readonly Dictionary<int, ActorView> _actors = [];
    private readonly List<Projectile> _projectiles = [];
    private readonly List<(float Time, GameEvent Event)> _timeline = [];

    private DungeonMap _map = null!;
    private Texture2D _lightTexture = null!;
    private Vector3[] _light = [];
    private Color[] _lightPixels = [];
    private Vector2 _camera;
    private float _time;
    private float _clock;
    private float _emberTimer;

    public WorldView(GraphicsDevice device, GameSession session, SpriteAtlas sprites, SoundBank sounds)
    {
        _session = session;
        _sprites = sprites;
        _sounds = sounds;
        _target = new RenderTarget2D(device, ViewWidth, ViewHeight);
        LoadFloor();
    }

    public Effects Effects { get; } = new();

    /// <summary>The finished picture of the map, ready to be drawn on the canvas.</summary>
    public Texture2D Picture => _target;

    /// <summary>True while a turn is still being shown; the next action waits for it.</summary>
    public bool IsBusy => _timeline.Count > 0 || _actors.Values.Any(a => a.MoveAge < MoveTime * 0.9f);

    /// <summary>Set by the screen: which monster the next knife would hit.</summary>
    public Monster? Aimed { get; set; }
    public GridPos? Hovered { get; set; }

    public GridPos CellAt(Point canvasPoint)
    {
        Vector2 world = canvasPoint.ToVector2() + _camera;
        return new GridPos((int)MathF.Floor(world.X / Tile), (int)MathF.Floor(world.Y / Tile));
    }

    /// <summary>Schedules the events of a turn. Moves overlap; blows and shots play one after the other.</summary>
    public void Play(IEnumerable<GameEvent> events)
    {
        float time = _clock;
        foreach (GameEvent gameEvent in events)
        {
            _timeline.Add((time, gameEvent));
            time += gameEvent.Type switch
            {
                GameEventType.Attacked or GameEventType.Slam when IsWatched(gameEvent) => 0.07f,
                GameEventType.Shot => FlightTime(gameEvent),
                GameEventType.Firestorm or GameEventType.Flare => 0.25f,
                _ => 0,
            };
        }
    }

    public void Update(float seconds)
    {
        _time += seconds;
        _clock += seconds;
        while (_timeline.Count > 0 && _timeline[0].Time <= _clock)
        {
            GameEvent next = _timeline[0].Event;
            _timeline.RemoveAt(0);
            Show(next);
        }

        if (_timeline.Count == 0)
        {
            _clock = 0;
            Reconcile();
        }

        foreach ((int id, ActorView view) in _actors.ToList())
        {
            view.MoveAge += seconds;
            view.BumpAge += seconds;
            view.Flash = Math.Max(0, view.Flash - seconds * 5);
            GridPos cell = new((int)view.To.X, (int)view.To.Y);
            bool visible = id == _session.Player.Id || _session.Floor.IsVisible(cell);
            Monster? monster = _session.Floor.Monsters.Find(m => m.Id == id);
            bool glimpsed = monster != null && _session.IsGlimpsed(monster);
            view.Alpha = Approach(view.Alpha, visible && !view.Dying ? 1 : 0, seconds * 6);
            view.Eyes = Approach(view.Eyes, glimpsed ? 1 : 0, seconds * 4);

            // The player's view stays even after death: the camera and the lantern light still follow it.
            if (view.Dying && view.Alpha <= 0 && id != _session.Player.Id) _actors.Remove(id);
        }

        foreach (Projectile projectile in _projectiles) projectile.Age += seconds;
        _projectiles.RemoveAll(p => p.Age >= p.Duration);

        Effects.Update(seconds);
        UpdateLight(seconds);
        SpawnEmbers(seconds);
        MoveCamera(1 - MathF.Exp(-seconds * 9));
    }

    private static float Approach(float value, float target, float step) =>
        value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    private static Vector2 Center(GridPos cell) => new(cell.X * Tile + Tile / 2, cell.Y * Tile + Tile / 2);

    private bool IsWatched(GameEvent gameEvent) =>
        _session.Floor.IsVisible(gameEvent.From) || _session.Floor.IsVisible(gameEvent.To);

    private static float FlightTime(GameEvent shot) => 0.05f + shot.From.DistanceTo(shot.To) * 0.022f;

    private void LoadFloor()
    {
        _map = _session.Floor.Map;
        _light = new Vector3[_map.CellCount];
        _lightPixels = new Color[_map.CellCount];
        _lightTexture?.Dispose();
        _lightTexture = new Texture2D(_target.GraphicsDevice, _map.Width, _map.Height);
        _actors.Clear();
        _projectiles.Clear();
        AddView(_session.Player, _sprites.Player, null);
        _actors[_session.Player.Id].Alpha = 1;
        Reconcile();
        MoveCamera(1);
    }

    private void AddView(Actor actor, Texture2D sprite, MonsterKind? kind)
    {
        var position = new Vector2(actor.Position.X, actor.Position.Y);
        _actors[actor.Id] = new ActorView { Sprite = sprite, Kind = kind, From = position, To = position };
    }

    /// <summary>
    /// Once the timeline is empty the views must agree with the session. This also covers monsters that
    /// appear without an event, and it means a missed event can never leave a ghost on screen.
    /// </summary>
    private void Reconcile()
    {
        if (_map != _session.Floor.Map)
        {
            LoadFloor();
            return;
        }

        foreach (Monster monster in _session.Floor.Monsters)
        {
            if (!_actors.ContainsKey(monster.Id)) AddView(monster, _sprites.For(monster.Kind), monster.Kind);
            ActorView view = _actors[monster.Id];
            view.Raising = monster.WindUp != null;
            if (view.To != new Vector2(monster.Position.X, monster.Position.Y)) view.MoveTo(monster.Position);
        }

        HashSet<int> alive = _session.Floor.Monsters.Select(m => m.Id).Append(_session.Player.Id).ToHashSet();
        foreach ((int id, ActorView view) in _actors)
        {
            if (!alive.Contains(id)) view.Dying = true;
        }
    }

    private void Show(GameEvent e)
    {
        bool isPlayer = e.ActorId == _session.Player.Id;
        bool visible = _session.Floor.IsVisible(e.To) || isPlayer;
        _actors.TryGetValue(e.ActorId, out ActorView? view);
        Vector2 center = Center(e.To);
        switch (e.Type)
        {
            case GameEventType.FloorEntered:
                LoadFloor();
                _sounds.Play(Sound.Descend);
                break;
            case GameEventType.Moved:
                view?.MoveTo(e.To);
                if (isPlayer) _sounds.Play(Sound.Step);
                break;
            case GameEventType.Attacked:
                if (view != null)
                {
                    GridPos direction = e.To - e.From;
                    view.BumpDirection = new Vector2(direction.X, direction.Y);
                    view.BumpAge = 0;
                    if (direction.X != 0) view.FacesLeft = direction.X < 0;
                }

                _sounds.Play(Sound.Swing, 0.6f);
                break;
            case GameEventType.Shot:
                _projectiles.Add(new Projectile(Center(e.From), center, FlightTime(e), view?.Kind == MonsterKind.Acolyte));
                _sounds.Play(Sound.Shoot);
                break;
            case GameEventType.Missed:
                if (visible) Effects.Number(center - new Vector2(0, 12), "miss", Palette.Muted);
                _sounds.Play(Sound.Miss);
                break;
            case GameEventType.Damaged:
                ShowDamage(e, view, center, isPlayer, visible);
                break;
            case GameEventType.Died:
                if (view != null) view.Dying = true;
                if (visible) Effects.Burst(center, Palette.Muted, 14, 50, gravity: 40, life: 0.7f);
                _sounds.Play(Sound.Death);
                break;
            case GameEventType.Healed when e.Amount > 0 && visible:
                Effects.Number(center - new Vector2(0, 12), "+" + e.Amount, Palette.Good);
                Effects.Burst(center, Palette.Good, 8, 24, gravity: -40);
                break;
            case GameEventType.WindUp:
                if (view != null) view.Raising = true;
                _sounds.Play(Sound.WindUp);
                break;
            case GameEventType.Slam:
                if (view != null) view.Raising = false;
                if (visible) Effects.Burst(center, new Color(170, 150, 150), 7, 60);
                Effects.Shake(4);
                _sounds.Play(Sound.Slam, 0.6f);
                break;
            case GameEventType.Summoned:
                Effects.Burst(center, new Color(170, 90, 220), 16, 45, gravity: -20);
                _sounds.Play(Sound.Summon);
                break;
            case GameEventType.OilDrained:
                Effects.Number(center - new Vector2(0, 20), "-oil", Palette.Flame);
                break;
            case GameEventType.OilRefilled:
                Effects.Burst(center, Palette.Flame, 20, 40, gravity: -50, life: 0.8f);
                _sounds.Play(Sound.Ignite);
                break;
            case GameEventType.ItemPicked:
                Effects.Burst(center, Palette.Loot, 6, 28);
                _sounds.Play(Sound.Pickup);
                break;
            case GameEventType.ItemUsed:
                _sounds.Play(Sound.Drink);
                break;
            case GameEventType.Equipped:
                _sounds.Play(Sound.Equip);
                break;
            case GameEventType.DoorOpened when visible:
                _sounds.Play(Sound.Door);
                break;
            case GameEventType.BrazierLit:
                Effects.Burst(center, Palette.Flame, 26, 55, gravity: -40, life: 0.9f);
                _sounds.Play(Sound.Ignite);
                break;
            case GameEventType.BrazierSnuffed:
                Effects.Burst(center, Palette.Muted, 18, 30, gravity: -30, life: 0.9f);
                _sounds.Play(Sound.Snuff);
                break;
            case GameEventType.Flare:
                Effects.Flash(Color.White, 0.85f);
                _sounds.Play(Sound.Flare);
                break;
            case GameEventType.Firestorm:
                Effects.Flash(new Color(255, 120, 40), 0.5f);
                Effects.Shake(5);
                Effects.Burst(center, Palette.Flame, 90, 190, gravity: 0, life: 0.6f);
                _sounds.Play(Sound.Fire);
                break;
            case GameEventType.Teleported:
                Effects.Burst(Center(e.From), new Color(170, 110, 230), 24, 50, gravity: -20);
                Effects.Burst(center, new Color(170, 110, 230), 24, 50, gravity: -20);
                if (view != null) view.From = view.To = new Vector2(e.To.X, e.To.Y);
                _sounds.Play(Sound.Teleport);
                break;
            case GameEventType.Mapped:
                Effects.Flash(Palette.Good, 0.25f);
                break;
            case GameEventType.ShutterToggled:
                _sounds.Play(Sound.Shutter);
                break;
            case GameEventType.LevelUp:
                Effects.Number(center - new Vector2(0, 26), "LEVEL UP", Palette.Flame);
                Effects.Burst(center, Palette.Flame, 40, 80, gravity: -10, life: 1);
                _sounds.Play(Sound.LevelUp);
                break;
            case GameEventType.Alerted when visible:
                Effects.Number(center - new Vector2(0, 14), "!", Palette.Bad, big: true);
                _sounds.Play(Sound.Alert, 0.7f);
                break;
            case GameEventType.Victory:
                Effects.Flash(new Color(255, 230, 160), 0.9f);
                _sounds.Play(Sound.Victory);
                break;
            case GameEventType.Defeat:
                _actors[_session.Player.Id].Dying = true;
                _sounds.Play(Sound.Defeat);
                break;
        }
    }

    private void ShowDamage(GameEvent e, ActorView? view, Vector2 center, bool isPlayer, bool visible)
    {
        if (view != null) view.Flash = 1;
        if (visible)
        {
            Color color = isPlayer ? Palette.Bad : e.Critical ? Palette.Flame : Palette.Text;
            Effects.Number(center - new Vector2(0, 12), e.Amount.ToString(), color, big: e.Critical);
            Effects.Burst(center, isPlayer ? Palette.Blood : new Color(170, 60, 80), e.Critical ? 16 : 8, 70);
        }

        if (isPlayer) Effects.Flash(Palette.Blood, Math.Min(0.4f, 0.1f + e.Amount * 0.015f));
        if (isPlayer || e.Critical) Effects.Shake(e.Critical ? 4 : 2);
        _sounds.Play(isPlayer ? Sound.Hurt : e.Critical ? Sound.Critical : Sound.Hit);
    }

    /// <summary>
    /// Every cell eases towards its target light: warm and bright near flames, dim blue where the map is only
    /// remembered, black where it was never seen.
    /// </summary>
    private void UpdateLight(float seconds)
    {
        float ease = 1 - MathF.Exp(-seconds * 11);
        float flicker = 1 + 0.035f * MathF.Sin(_time * 9) + 0.025f * MathF.Sin(_time * 23.7f);
        int radius = _session.Player.LightRadius;
        Vector2 player = _actors[_session.Player.Id].Position;
        List<GridPos> braziers = _session.Floor.FindTiles(Core.World.Tile.BrazierLit);
        var lanternColor = new Vector3(0.98f, 0.70f, 0.43f);
        var brazierColor = new Vector3(0.95f, 0.50f, 0.22f);
        var memory = new Vector3(0.12f, 0.13f, 0.22f);

        for (int i = 0; i < _light.Length; i++)
        {
            GridPos pos = _map.PositionOf(i);
            Vector3 target = Vector3.Zero;
            if (_session.Floor.IsVisible(pos))
            {
                var cell = new Vector2(pos.X, pos.Y);
                target = memory + lanternColor * (Falloff(Vector2.Distance(cell, player), radius + 1.2f) * flicker);
                if (_session.Floor.IsLitByBrazier(pos))
                {
                    foreach (GridPos brazier in braziers)
                    {
                        float distance = Vector2.Distance(cell, new Vector2(brazier.X, brazier.Y));
                        target += brazierColor * (Falloff(distance, FloorState.BrazierRadius + 1.5f) * flicker);
                    }
                }
            }
            else if (_map.IsExplored(pos))
            {
                target = memory;
            }

            _light[i] = Vector3.Lerp(_light[i], target, ease);
            _lightPixels[i] = new Color(_light[i]);
        }

        _lightTexture.SetData(_lightPixels);
    }

    private static float Falloff(float distance, float radius)
    {
        float t = Math.Clamp(1 - distance / radius, 0, 1);
        return t * (2 - t) * 0.92f;
    }

    private void SpawnEmbers(float seconds)
    {
        _emberTimer -= seconds;
        if (_emberTimer > 0) return;
        _emberTimer = 0.12f;
        foreach (GridPos brazier in _session.Floor.FindTiles(Core.World.Tile.BrazierLit))
        {
            if (_session.Floor.IsVisible(brazier)) Effects.Ember(Center(brazier) - new Vector2(0, 6));
        }
    }

    private void MoveCamera(float amount)
    {
        Vector2 focus = (_actors[_session.Player.Id].Position + new Vector2(0.5f)) * Tile;
        var target = focus - new Vector2(ViewWidth / 2f, ViewHeight / 2f - 14);
        _camera = Vector2.Lerp(_camera, target, amount);
    }

    /// <summary>Renders the map into its own target. Must run before the canvas is started.</summary>
    public void Render(Canvas canvas)
    {
        GraphicsDevice device = _target.GraphicsDevice;
        SpriteBatch batch = canvas.Batch;
        Vector2 camera = Vector2.Round(_camera + Effects.ShakeOffset);
        device.SetRenderTarget(_target);
        device.Clear(Color.Black);

        batch.Begin(samplerState: SamplerState.PointClamp);
        DrawTerrain(canvas, camera);
        DrawItems(canvas, camera);
        DrawActors(canvas, camera);
        batch.End();

        // One texel per cell, stretched with linear filtering: that is what makes the light smooth.
        batch.Begin(blendState: LightBlend, samplerState: SamplerState.LinearClamp);
        batch.Draw(_lightTexture, -camera, null, Color.White, 0, Vector2.Zero, Tile, SpriteEffects.None, 0);
        batch.End();

        batch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp);
        DrawGlows(canvas, camera);
        batch.End();

        batch.Begin(samplerState: SamplerState.PointClamp);
        DrawEyes(canvas, camera);
        DrawMarkers(canvas, camera);
        DrawProjectiles(canvas, camera);
        Effects.DrawParticles(canvas, camera);
        Effects.DrawTexts(canvas, camera);
        Effects.DrawFlash(canvas, new Rectangle(0, 0, ViewWidth, ViewHeight));
        batch.End();
    }

    private void DrawTerrain(Canvas canvas, Vector2 camera)
    {
        for (int i = 0; i < _map.CellCount; i++)
        {
            GridPos pos = _map.PositionOf(i);
            if (!_map.IsExplored(pos)) continue;

            float x = pos.X * Tile - camera.X;
            float y = pos.Y * Tile - camera.Y;
            if (x < -Tile || y < -Tile || x > ViewWidth || y > ViewHeight) continue;

            // Cheap position hash, so each cell always gets the same variant.
            int hash = (pos.X * 7349 + pos.Y * 9151) >> 2;
            Texture2D floor = _sprites.FloorTiles[hash % 9 < 5 ? hash % 4 : hash % SpriteAtlas.FloorVariants];
            switch (_map[pos])
            {
                case Core.World.Tile.Wall:
                    GridPos below = pos + new GridPos(0, 1);
                    bool faceVisible = _map.Contains(below) && _map[below] != Core.World.Tile.Wall && _map.IsExplored(below);
                    canvas.Sprite(faceVisible ? _sprites.WallFaces[hash % 3] : _sprites.WallTop, x, y);
                    break;
                case Core.World.Tile.DoorClosed:
                    canvas.Sprite(_sprites.DoorClosed, x, y);
                    break;
                case Core.World.Tile.DoorOpen:
                    canvas.Sprite(_sprites.DoorOpen, x, y);
                    break;
                case Core.World.Tile.StairsDown:
                    canvas.Sprite(_sprites.Stairs, x, y);
                    break;
                case Core.World.Tile.BrazierUnlit:
                case Core.World.Tile.BrazierLit:
                    canvas.Sprite(floor, x, y);
                    canvas.Sprite(_sprites.Brazier, x, y);
                    break;
                default:
                    canvas.Sprite(floor, x, y);
                    break;
            }
        }
    }

    private void DrawItems(Canvas canvas, Vector2 camera)
    {
        foreach (FloorItem item in _session.Floor.Items.Where(i => i.Seen))
        {
            float bob = MathF.Sin(_time * 3 + item.Position.X) * 1.2f;
            canvas.Sprite(
                _sprites.For(item.Id), item.Position.X * Tile - camera.X, MathF.Round(item.Position.Y * Tile - camera.Y + bob));
        }
    }

    private void DrawActors(Canvas canvas, Vector2 camera)
    {
        foreach (ActorView view in _actors.Values.Where(v => v.Alpha > 0).OrderBy(v => v.Position.Y))
        {
            Vector2 position = Vector2.Round(view.Position * Tile - camera);
            float hop = view.MoveAge < MoveTime ? MathF.Sin(view.MoveAge / MoveTime * MathF.PI) * 2 : 0;
            float breathe = MathF.Sin(_time * 4 + view.To.X * 2) > 0.3f ? 1 : 0;
            float hover = view.Kind == MonsterKind.Moth ? 3 + MathF.Sin(_time * 7) * 2 : 0;
            float tremble = view.Raising ? MathF.Sin(_time * 60) : 0;

            canvas.Fill(
                new Rectangle((int)position.X + 3, (int)position.Y + 14, 10, 2), Palette.Ink * (0.5f * view.Alpha));
            float scale = view.Kind == MonsterKind.Boss ? 1.75f : 1;
            var offset = new Vector2(tremble - (scale - 1) * Tile / 2, -hop - breathe - hover - (scale - 1) * Tile);
            Color tint = Color.Lerp(Color.White, new Color(255, 90, 80), view.Flash) * view.Alpha;
            canvas.Sprite(view.Sprite, position.X + offset.X, position.Y + offset.Y, tint, view.FacesLeft, scale);
        }
    }

    private void DrawGlows(Canvas canvas, Vector2 camera)
    {
        float flicker = 1 + 0.06f * MathF.Sin(_time * 11);
        ActorView player = _actors[_session.Player.Id];
        if (!_session.Player.Lantern.IsEmpty && !player.Dying)
        {
            Vector2 lantern = player.Position * Tile - camera + new Vector2(player.FacesLeft ? 3 : 13, 11);
            float strength = _session.Player.Lantern.Shuttered ? 0.25f : 0.55f;
            canvas.Glow(lantern, 18 * flicker, Palette.Flame * strength);
            canvas.Glow(lantern, _session.Player.LightRadius * Tile * 0.8f, Palette.Flame * 0.17f);
        }

        foreach (GridPos brazier in _session.Floor.FindTiles(Core.World.Tile.BrazierLit))
        {
            if (!_session.Floor.IsVisible(brazier)) continue;
            Vector2 flame = Center(brazier) - camera - new Vector2(0, 5);
            canvas.Glow(flame + new Vector2(0, -2), 9 * flicker, new Color(255, 200, 90));
            canvas.Glow(flame, 20 * flicker, new Color(255, 130, 40) * 0.8f);
            canvas.Glow(flame, 62, new Color(255, 120, 40) * 0.25f);
        }

        foreach (Projectile projectile in _projectiles.Where(p => p.Fiery))
        {
            canvas.Glow(PositionOf(projectile) - camera, 14, new Color(255, 120, 40));
        }
    }

    /// <summary>Monsters watching from the dark show only a pair of eyes.</summary>
    private void DrawEyes(Canvas canvas, Vector2 camera)
    {
        foreach (ActorView view in _actors.Values.Where(v => v.Eyes > 0 && !v.Dying))
        {
            if (MathF.Sin(_time * 1.3f + view.To.X) > 0.97f) continue; // blink
            Vector2 position = view.Position * Tile - camera;
            Color color = (view.Kind == MonsterKind.Shade ? Palette.Loot : new Color(255, 90, 70)) * view.Eyes;
            canvas.Fill(new Rectangle((int)position.X + 5, (int)position.Y + 6, 2, 1), color);
            canvas.Fill(new Rectangle((int)position.X + 9, (int)position.Y + 6, 2, 1), color);
        }
    }

    private void DrawMarkers(Canvas canvas, Vector2 camera)
    {
        float pulse = 0.35f + 0.2f * MathF.Sin(_time * 10);
        foreach (GridPos cell in _session.ThreatenedCells().Where(_session.Floor.IsVisible))
        {
            Rectangle area = CellArea(cell, camera);
            canvas.Fill(area, Palette.Blood * pulse);
            canvas.Frame(area, Palette.Bad);
        }

        if (Hovered is GridPos hovered && _map.IsExplored(hovered))
        {
            canvas.Frame(CellArea(hovered, camera), Palette.Text * 0.35f);
        }

        foreach (Monster monster in _session.Floor.Monsters.Where(m => _session.Floor.IsVisible(m.Position)))
        {
            if (!_actors.TryGetValue(monster.Id, out ActorView? view)) continue;
            Vector2 position = Vector2.Round(view.Position * Tile - camera);
            if (monster.Hp < monster.MaxHp && monster.Kind != MonsterKind.Boss)
            {
                canvas.Fill(new Rectangle((int)position.X + 2, (int)position.Y - 3, 12, 2), Palette.Ink);
                int width = Math.Max(1, (int)(12 * monster.HealthFraction));
                canvas.Fill(new Rectangle((int)position.X + 2, (int)position.Y - 3, width, 2), Palette.Blood);
            }

            string? mark = monster.StunTurns > 0 ? "*" : monster.State == MonsterState.Asleep ? "z" : null;
            if (mark != null) canvas.ShadowText(mark, position.X + 13, position.Y - 5, Palette.Loot);
            if (monster == Aimed) DrawReticle(canvas, position);
        }
    }

    private static void DrawReticle(Canvas canvas, Vector2 position)
    {
        int x = (int)position.X - 1;
        int y = (int)position.Y - 1;
        foreach ((int cx, int cy, int dx, int dy) in new[] { (0, 0, 1, 1), (17, 0, -1, 1), (0, 17, 1, -1), (17, 17, -1, -1) })
        {
            for (int i = 0; i < 4; i++)
            {
                canvas.Fill(new Rectangle(x + cx + dx * i, y + cy, 1, 1), Palette.Flame);
                canvas.Fill(new Rectangle(x + cx, y + cy + dy * i, 1, 1), Palette.Flame);
            }
        }
    }

    private void DrawProjectiles(Canvas canvas, Vector2 camera)
    {
        foreach (Projectile projectile in _projectiles)
        {
            Vector2 direction = Vector2.Normalize(projectile.To - projectile.From);
            float angle = MathF.Atan2(direction.Y, direction.X);
            Color color = projectile.Fiery ? Palette.Flame : Palette.Text;
            canvas.Batch.Draw(
                _sprites.Pixel, PositionOf(projectile) - camera, null, color, angle, new Vector2(0.5f),
                new Vector2(projectile.Fiery ? 4 : 9, projectile.Fiery ? 4 : 1.5f), SpriteEffects.None, 0);
        }
    }

    private static Vector2 PositionOf(Projectile projectile) =>
        Vector2.Lerp(projectile.From, projectile.To, projectile.Age / projectile.Duration);

    private static Rectangle CellArea(GridPos cell, Vector2 camera) =>
        new((int)(cell.X * Tile - camera.X), (int)(cell.Y * Tile - camera.Y), Tile, Tile);

    public void Dispose()
    {
        _target.Dispose();
        _lightTexture.Dispose();
    }
}
