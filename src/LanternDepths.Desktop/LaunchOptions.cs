using LanternDepths.Core.Session;
using LanternDepths.Core.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace LanternDepths.Desktop;

/// <summary>One scripted input: a key tap or a click at a canvas position.</summary>
public readonly record struct ScriptStep(Keys? Key, Point? Click);

/// <summary>Command line options. Playing needs none of them.</summary>
public sealed class LaunchOptions
{
    public const string Usage = """
        Lantern Depths
          (no options)            play
          --seed TEXT             start directly in the dungeon with this seed
          --demo                  let the bot play
          --simulate N            play N runs without a window and print statistics
          --screenshot FILE.png   run a script, save the picture and exit
              --steps N             bot decisions taken before the window opens
              --frames N            frames to run before the picture (default 60)
              --keys A,Right*3,@320x180
                                    keys to press and canvas points to click, one every few frames
        """;

    public string? Seed { get; private set; }
    public bool Demo { get; private set; }
    public int Simulate { get; private set; }
    public string? ScreenshotPath { get; private set; }
    public int Steps { get; private set; }
    public int Frames { get; private set; } = 60;
    public List<ScriptStep> Script { get; } = [];

    public static LaunchOptions Parse(string[] args)
    {
        var options = new LaunchOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i] : throw new ArgumentException($"{args[i - 1]} needs a value.");
            int Number() => int.TryParse(Value(), out int n) && n > 0 ? n : throw new ArgumentException($"{args[i]} is not a positive number.");
            switch (args[i])
            {
                case "--seed":
                    options.Seed = Value();
                    break;
                case "--demo":
                    options.Demo = true;
                    break;
                case "--simulate":
                    options.Simulate = Number();
                    break;
                case "--screenshot":
                    options.ScreenshotPath = Path.GetFullPath(Value());
                    break;
                case "--steps":
                    options.Steps = Number();
                    break;
                case "--frames":
                    options.Frames = Number();
                    break;
                case "--keys":
                    options.Script.AddRange(Value().Split(',').SelectMany(ParseStep));
                    break;
                default:
                    throw new ArgumentException($"Unknown option {args[i]}.");
            }
        }

        return options;
    }

    /// <summary>Fast-forwards a new session with the bot, so a capture can start deep in the dungeon.</summary>
    public void Prepare(GameSession session)
    {
        var bot = new AutoPlayer(session);
        for (int i = 0; i < Steps; i++) bot.Step();
        session.TakeEvents();
    }

    /// <summary>"Right*3" is a key pressed three times, "@320x180" a click.</summary>
    private static IEnumerable<ScriptStep> ParseStep(string text)
    {
        if (text.StartsWith('@'))
        {
            int[] point = text[1..].Split('x').Select(n => int.TryParse(n, out int value) ? value : -1).ToArray();
            if (point.Length != 2 || point.Contains(-1)) throw new ArgumentException($"Unknown point {text}.");
            return [new ScriptStep(null, new Point(point[0], point[1]))];
        }

        string[] parts = text.Split('*');
        if (!Enum.TryParse(parts[0], ignoreCase: true, out Keys key)) throw new ArgumentException($"Unknown key {parts[0]}.");
        int count = parts.Length > 1 && int.TryParse(parts[1], out int n) ? n : 1;
        return Enumerable.Repeat(new ScriptStep(key, null), count);
    }
}
