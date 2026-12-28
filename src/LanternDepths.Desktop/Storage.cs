using System.Text.Json;
using LanternDepths.Core.Saving;
using LanternDepths.Core.Session;

namespace LanternDepths.Desktop;

/// <summary>The files on disk: one save slot and the sound setting, in the user's application data folder.</summary>
public sealed class Storage(string folder)
{
    private sealed record Settings(bool Muted);

    private string SavePath => Path.Combine(folder, "save.json");
    private string SettingsPath => Path.Combine(folder, "settings.json");

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LanternDepths");

    public bool HasSave => File.Exists(SavePath);

    public void SaveRun(GameSession session) => Write(SavePath, SaveCodec.Serialize(session));

    /// <summary>Returns null, and removes the file, when the save cannot be used.</summary>
    public GameSession? LoadRun()
    {
        try
        {
            return SaveCodec.Deserialize(File.ReadAllText(SavePath));
        }
        catch (Exception e) when (e is SaveFormatException or IOException or UnauthorizedAccessException)
        {
            DeleteRun();
            return null;
        }
    }

    /// <summary>Permadeath: called as soon as a run ends.</summary>
    public void DeleteRun() => Ignore(() => File.Delete(SavePath));

    public bool LoadMuted()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath))?.Muted ?? false;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void SaveMuted(bool muted) => Write(SettingsPath, JsonSerializer.Serialize(new Settings(muted)));

    /// <summary>Writes to a temporary file first, so a crash halfway never leaves a broken save.</summary>
    private void Write(string path, string text) => Ignore(() =>
    {
        Directory.CreateDirectory(folder);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, text);
        File.Move(temporary, path, overwrite: true);
    });

    /// <summary>A full or read-only disk should not take the running game down with it.</summary>
    private static void Ignore(Action fileOperation)
    {
        try
        {
            fileOperation();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e.Message);
        }
    }
}
