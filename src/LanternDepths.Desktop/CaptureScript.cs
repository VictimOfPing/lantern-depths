using LanternDepths.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop;

/// <summary>
/// Drives an automated run: feeds scripted input instead of the real devices, then writes the back buffer
/// to a PNG. It exercises the same input and drawing code as a normal game.
/// </summary>
public sealed class CaptureScript(LaunchOptions options)
{
    private const int FramesPerStep = 14;
    private int _frame;

    public string TemporaryFolder { get; } = Directory.CreateTempSubdirectory("LanternDepths-").FullName;

    public bool IsFinished => _frame >= options.Frames + options.Script.Count * FramesPerStep;

    /// <summary>Each key is held for a few frames and then released, like a real tap.</summary>
    public ScriptedFrame NextFrame()
    {
        int index = _frame / FramesPerStep;
        int phase = _frame % FramesPerStep;
        _frame++;
        if (index >= options.Script.Count) return new ScriptedFrame([], null);
        ScriptStep step = options.Script[index];
        return new ScriptedFrame(step.Key is Keys key && phase < 4 ? [key] : [], phase == 0 ? step.Click : null);
    }

    public void SaveBackBuffer(GraphicsDevice device)
    {
        int width = device.PresentationParameters.BackBufferWidth;
        int height = device.PresentationParameters.BackBufferHeight;
        var pixels = new Color[width * height];
        device.GetBackBufferData(pixels);
        for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;

        using var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        Directory.CreateDirectory(Path.GetDirectoryName(options.ScreenshotPath!)!);
        using FileStream file = File.Create(options.ScreenshotPath!);
        texture.SaveAsPng(file, width, height);
    }

    public void CleanUp() => Directory.Delete(TemporaryFolder, recursive: true);
}
