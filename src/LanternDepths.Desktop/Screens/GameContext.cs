using LanternDepths.Desktop.Audio;
using LanternDepths.Desktop.Input;
using LanternDepths.Desktop.Rendering;
using Microsoft.Xna.Framework.Graphics;

namespace LanternDepths.Desktop.Screens;

/// <summary>Services shared by all screens, passed explicitly instead of living in globals.</summary>
public sealed class GameContext(
    GraphicsDevice device, SpriteAtlas sprites, SoundBank sounds, InputState input, Storage storage,
    Action<IScreen> show, Action quit)
{
    public GraphicsDevice Device { get; } = device;
    public SpriteAtlas Sprites { get; } = sprites;
    public SoundBank Sounds { get; } = sounds;
    public InputState Input { get; } = input;
    public Storage Storage { get; } = storage;

    public void Show(IScreen screen) => show(screen);
    public void Quit() => quit();

    public void ToggleMute()
    {
        Sounds.Muted = !Sounds.Muted;
        Storage.SaveMuted(Sounds.Muted);
    }
}

public interface IScreen
{
    void Update(float seconds);

    /// <summary>Off-screen work that must happen before the canvas is bound.</summary>
    void Prepare(Canvas canvas);

    void Draw(Canvas canvas);

    /// <summary>The screen is being replaced or the program is closing.</summary>
    void Leave();
}
