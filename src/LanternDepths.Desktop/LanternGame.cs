using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Input;
using LanternDepths.Desktop.Rendering;
using LanternDepths.Desktop.Screens;
using LanternDepths.Core.Session;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop;

/// <summary>Window, main loop and scaling of the virtual canvas. Everything else lives in the screens.</summary>
public sealed class LanternGame : Game
{
    private readonly LaunchOptions _options;
    private readonly GraphicsDeviceManager _graphics;
    private readonly InputState _input = new();
    private readonly CaptureScript? _capture;

    private GameContext _context = null!;
    private Canvas _canvas = null!;
    private RenderTarget2D _target = null!;
    private IScreen? _screen;
    private IScreen? _nextScreen;

    public LanternGame(LaunchOptions options)
    {
        _options = options;
        _capture = options.ScreenshotPath != null ? new CaptureScript(options) : null;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = Canvas.Width * 2,
            PreferredBackBufferHeight = Canvas.Height * 2,
            HardwareModeSwitch = false,
        };
        Window.Title = "Lantern Depths";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        var sprites = new SpriteAtlas(GraphicsDevice);
        _canvas = new Canvas(new SpriteBatch(GraphicsDevice), new PixelFont(GraphicsDevice), sprites);
        _target = new RenderTarget2D(GraphicsDevice, Canvas.Width, Canvas.Height);

        // Captures must not touch the player's own save or make noise.
        string folder = _capture != null ? _capture.TemporaryFolder : Storage.DefaultFolder;
        var storage = new Storage(folder);
        var sounds = new SoundBank { Muted = _capture != null || storage.LoadMuted() };
        _context = new GameContext(GraphicsDevice, sprites, sounds, _input, storage, s => _nextScreen = s, Exit);
        _nextScreen = CreateFirstScreen();
    }

    private IScreen CreateFirstScreen()
    {
        if (_options.Seed == null && !_options.Demo) return new TitleScreen(_context);
        GameSession session = GameSession.NewGame(_options.Seed ?? "DEMO");
        _options.Prepare(session);
        return new PlayScreen(_context, session, _options.Demo);
    }

    protected override void Update(GameTime gameTime)
    {
        // Long pauses (window dragged, debugger) must not make animations jump.
        float seconds = Math.Min(0.05f, (float)gameTime.ElapsedGameTime.TotalSeconds);
        _input.Update(seconds, IsActive, ToCanvas, _capture?.NextFrame());
        if (_input.Pressed(Keys.F11)) ToggleFullScreen();

        if (_nextScreen != null)
        {
            _screen?.Leave();
            _screen = _nextScreen;
            _nextScreen = null;
        }

        _screen!.Update(seconds);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_screen == null) return;
        _screen.Prepare(_canvas);

        GraphicsDevice.SetRenderTarget(_target);
        GraphicsDevice.Clear(Palette.Ink);
        _canvas.Batch.Begin(samplerState: SamplerState.PointClamp);
        _screen.Draw(_canvas);
        _canvas.Batch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        _canvas.Batch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.Opaque);
        _canvas.Batch.Draw(_target, Destination(), Color.White);
        _canvas.Batch.End();

        if (_capture != null && _capture.IsFinished)
        {
            _capture.SaveBackBuffer(GraphicsDevice);
            Exit();
        }

        base.Draw(gameTime);
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        // Closing the window counts as "save and quit".
        _screen?.Leave();
        _screen = null;
        _capture?.CleanUp();
        base.OnExiting(sender, args);
    }

    /// <summary>
    /// Largest area with the right proportions. Whole multiples keep pixels perfectly square, so they are
    /// used whenever they fill most of the window.
    /// </summary>
    private Rectangle Destination()
    {
        PresentationParameters screen = GraphicsDevice.PresentationParameters;
        float scale = Math.Min(
            screen.BackBufferWidth / (float)Canvas.Width, screen.BackBufferHeight / (float)Canvas.Height);
        float whole = MathF.Floor(scale);
        if (whole >= 1 && whole / scale > 0.9f) scale = whole;
        int width = (int)(Canvas.Width * scale);
        int height = (int)(Canvas.Height * scale);
        return new Rectangle(
            (screen.BackBufferWidth - width) / 2, (screen.BackBufferHeight - height) / 2, width, height);
    }

    private Point ToCanvas(Point window)
    {
        Rectangle area = Destination();
        return new Point(
            (int)MathF.Floor((window.X - area.X) * (float)Canvas.Width / area.Width),
            (int)MathF.Floor((window.Y - area.Y) * (float)Canvas.Height / area.Height));
    }

    private void ToggleFullScreen()
    {
        bool enable = !_graphics.IsFullScreen;
        DisplayMode display = GraphicsDevice.Adapter.CurrentDisplayMode;
        _graphics.PreferredBackBufferWidth = enable ? display.Width : Canvas.Width * 2;
        _graphics.PreferredBackBufferHeight = enable ? display.Height : Canvas.Height * 2;
        _graphics.IsFullScreen = enable;
        _graphics.ApplyChanges();
    }
}
