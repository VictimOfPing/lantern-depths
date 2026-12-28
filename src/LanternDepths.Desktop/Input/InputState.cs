using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop.Input;

/// <summary>Input of one frame of an automated run; replaces the real devices.</summary>
public sealed record ScriptedFrame(Keys[] Down, Point? Click);

/// <summary>Keyboard and mouse for the current frame, with "just pressed" and auto-repeat queries.</summary>
public sealed class InputState
{
    private const float RepeatDelay = 0.3f;
    private const float RepeatInterval = 0.09f;

    private readonly Dictionary<Keys, float> _heldFor = [];
    private readonly HashSet<Keys> _pressed = [];
    private readonly HashSet<Keys> _repeated = [];
    private KeyboardState _keys;
    private MouseState _mouse;
    private MouseState _previousMouse;

    /// <summary>Mouse position in virtual canvas pixels.</summary>
    public Point Mouse { get; private set; }
    public bool MouseMoved { get; private set; }
    public bool LeftClicked { get; private set; }

    /// <summary>
    /// <paramref name="scripted"/> replaces the real devices during automated runs; null means normal play.
    /// </summary>
    public void Update(float seconds, bool isActive, Func<Point, Point> toCanvas, ScriptedFrame? scripted)
    {
        _pressed.Clear();
        _repeated.Clear();
        _previousMouse = _mouse;
        _keys = scripted != null ? new KeyboardState(scripted.Down) : isActive ? Keyboard.GetState() : default;

        Keys[] down = _keys.GetPressedKeys();
        foreach (Keys released in _heldFor.Keys.Except(down).ToList())
        {
            _heldFor.Remove(released);
        }

        foreach (Keys key in down)
        {
            if (!_heldFor.TryGetValue(key, out float time))
            {
                _pressed.Add(key);
                _repeated.Add(key);
                _heldFor[key] = 0;
                continue;
            }

            float next = time + seconds;
            if (next >= RepeatDelay)
            {
                _repeated.Add(key);
                next -= RepeatInterval;
            }

            _heldFor[key] = next;
        }

        if (scripted != null)
        {
            MouseMoved = LeftClicked = scripted.Click != null;
            Mouse = scripted.Click ?? new Point(-1, -1);
            return;
        }

        _mouse = Microsoft.Xna.Framework.Input.Mouse.GetState();
        Mouse = toCanvas(_mouse.Position);
        MouseMoved = isActive && _mouse.Position != _previousMouse.Position;
        LeftClicked = isActive
            && _mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
    }

    public bool Pressed(params Keys[] keys) => keys.Any(_pressed.Contains);

    /// <summary>Pressed now, or held long enough to repeat.</summary>
    public bool Repeated(params Keys[] keys) => keys.Any(_repeated.Contains);

    public bool IsDown(params Keys[] keys) => keys.Any(k => _keys.IsKeyDown(k));

    /// <summary>True once a key has been held long enough to count as holding rather than tapping.</summary>
    public bool HeldFor(Keys key, float seconds) => _heldFor.TryGetValue(key, out float time) && time >= seconds;

    public bool AnyPressed => _pressed.Count > 0 || LeftClicked;

    /// <summary>Letters and digits typed this frame, for the seed box.</summary>
    public IEnumerable<char> TypedCharacters()
    {
        foreach (Keys key in _repeated)
        {
            if (key is >= Keys.A and <= Keys.Z) yield return (char)('A' + (key - Keys.A));
            if (key is >= Keys.D0 and <= Keys.D9) yield return (char)('0' + (key - Keys.D0));
            if (key is >= Keys.NumPad0 and <= Keys.NumPad9) yield return (char)('0' + (key - Keys.NumPad0));
        }
    }
}
