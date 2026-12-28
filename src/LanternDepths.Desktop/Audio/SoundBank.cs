using Microsoft.Xna.Framework.Audio;

namespace LanternDepths.Desktop.Audio;

public enum Sound
{
    Step,
    Swing,
    Hit,
    Critical,
    Hurt,
    Miss,
    Shoot,
    Death,
    Pickup,
    Drink,
    Equip,
    Door,
    Ignite,
    Snuff,
    Fire,
    Flare,
    Teleport,
    WindUp,
    Slam,
    Summon,
    LevelUp,
    Descend,
    Alert,
    Shutter,
    Defeat,
    Victory,
    MenuMove,
    MenuSelect,
    Denied,
}

/// <summary>Synthesizes all sounds at start-up. Without an audio device the game simply stays silent.</summary>
public sealed class SoundBank
{
    private readonly Dictionary<Sound, SoundEffect> _effects = [];
    private readonly Random _random = new();
    private SoundEffectInstance? _ambience;
    private bool _muted;

    public SoundBank()
    {
        try
        {
            foreach (Sound sound in Enum.GetValues<Sound>())
            {
                _effects[sound] = new SoundEffect(Compose(sound).ToPcm(), Synth.SampleRate, AudioChannels.Mono);
            }

            // Two pairs of slightly detuned low notes: a slow, uneasy beat.
            byte[] drone = new Synth(12)
                .AddLoopingHum(55, 2, 0.16f).AddLoopingHum(55.5f, 3, 0.14f)
                .AddLoopingHum(82.4f, 1, 0.09f).AddLoopingHum(98, 5, 0.03f)
                .AddLoopingHum(164.8f, 4, 0.015f).ToPcm();
            _ambience = new SoundEffect(drone, Synth.SampleRate, AudioChannels.Mono).CreateInstance();
            _ambience.IsLooped = true;
            _ambience.Volume = 0.55f;
        }
        catch (NoAudioHardwareException)
        {
            _effects.Clear();
            _ambience = null;
        }
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (_ambience == null) return;
            if (value) _ambience.Pause();
            else _ambience.Play();
        }
    }

    /// <summary>A slight random pitch keeps repeated sounds from feeling mechanical.</summary>
    public void Play(Sound sound, float volume = 1)
    {
        if (!_muted && _effects.TryGetValue(sound, out SoundEffect? effect))
        {
            effect.Play(volume * 0.7f, (float)(_random.NextDouble() * 0.16 - 0.08), 0);
        }
    }

    private static Synth Compose(Sound sound) => sound switch
    {
        Sound.Step => new Synth(0.07f).Add(Wave.Noise, 1800, 500, 0, 0.07f, 0.16f, 6),
        Sound.Swing => new Synth(0.12f).Add(Wave.Noise, 3000, 7000, 0, 0.12f, 0.25f, 3),
        Sound.Hit => new Synth(0.16f)
            .Add(Wave.Noise, 5000, 900, 0, 0.1f, 0.5f, 6).Add(Wave.Triangle, 220, 70, 0, 0.16f, 0.6f, 5),
        Sound.Critical => new Synth(0.3f)
            .Add(Wave.Noise, 8000, 700, 0, 0.18f, 0.6f, 5).Add(Wave.Square, 330, 60, 0, 0.3f, 0.45f, 5)
            .Add(Wave.Sine, 90, 40, 0, 0.3f, 0.6f, 4),
        Sound.Hurt => new Synth(0.26f)
            .Add(Wave.Square, 190, 70, 0, 0.26f, 0.4f, 4).Add(Wave.Noise, 2000, 500, 0, 0.12f, 0.4f, 5),
        Sound.Miss => new Synth(0.12f).Add(Wave.Noise, 6000, 2500, 0, 0.12f, 0.16f, 4),
        Sound.Shoot => new Synth(0.16f)
            .Add(Wave.Noise, 9000, 3000, 0, 0.13f, 0.28f, 4).Add(Wave.Triangle, 700, 280, 0, 0.1f, 0.25f, 5),
        Sound.Death => new Synth(0.4f)
            .Add(Wave.Triangle, 240, 40, 0, 0.4f, 0.5f, 4).Add(Wave.Noise, 1500, 200, 0.03f, 0.35f, 0.35f, 5),
        Sound.Pickup => new Synth(0.2f)
            .Add(Wave.Triangle, 660, 660, 0, 0.08f, 0.35f, 3).Add(Wave.Triangle, 990, 990, 0.07f, 0.13f, 0.35f, 4),
        Sound.Drink => new Synth(0.4f)
            .Add(Wave.Sine, 280, 520, 0, 0.11f, 0.45f, 2).Add(Wave.Sine, 320, 600, 0.12f, 0.11f, 0.45f, 2)
            .Add(Wave.Sine, 360, 720, 0.24f, 0.15f, 0.45f, 3),
        Sound.Equip => new Synth(0.18f)
            .Add(Wave.Square, 900, 700, 0, 0.05f, 0.2f, 4).Add(Wave.Noise, 7000, 4000, 0.04f, 0.13f, 0.25f, 5),
        Sound.Door => new Synth(0.25f)
            .Add(Wave.Square, 95, 135, 0, 0.22f, 0.22f, 2).Add(Wave.Noise, 900, 500, 0, 0.08f, 0.35f, 4),
        Sound.Ignite => new Synth(0.6f)
            .Add(Wave.Noise, 1200, 5000, 0, 0.55f, 0.4f, 3).Add(Wave.Sine, 180, 360, 0, 0.5f, 0.35f, 3),
        Sound.Snuff => new Synth(0.7f)
            .Add(Wave.Noise, 5000, 300, 0, 0.6f, 0.45f, 3).Add(Wave.Sine, 220, 55, 0, 0.7f, 0.5f, 2),
        Sound.Fire => new Synth(0.9f)
            .Add(Wave.Noise, 700, 2600, 0, 0.9f, 0.65f, 3).Add(Wave.Sine, 110, 45, 0, 0.8f, 0.6f, 3),
        Sound.Flare => new Synth(0.8f)
            .Add(Wave.Sine, 500, 1900, 0, 0.7f, 0.3f, 2).Add(Wave.Noise, 9000, 9000, 0, 0.5f, 0.2f, 5),
        Sound.Teleport => new Synth(0.5f)
            .Add(Wave.Sine, 200, 1400, 0, 0.28f, 0.35f, 1).Add(Wave.Sine, 1400, 300, 0.22f, 0.28f, 0.35f, 2),
        Sound.WindUp => new Synth(0.4f).Add(Wave.Square, 60, 130, 0, 0.4f, 0.4f, 1),
        Sound.Slam => new Synth(0.55f)
            .Add(Wave.Sine, 120, 32, 0, 0.55f, 0.9f, 4).Add(Wave.Noise, 1800, 200, 0, 0.3f, 0.6f, 5),
        Sound.Summon => new Synth(0.5f)
            .Add(Wave.Square, 110, 220, 0, 0.45f, 0.22f, 2).Add(Wave.Sine, 311, 466, 0.05f, 0.4f, 0.25f, 2),
        Sound.LevelUp => new Synth(0.9f)
            .Add(Wave.Triangle, 392, 392, 0, 0.2f, 0.35f, 2).Add(Wave.Triangle, 494, 494, 0.12f, 0.2f, 0.35f, 2)
            .Add(Wave.Triangle, 587, 587, 0.24f, 0.2f, 0.35f, 2).Add(Wave.Triangle, 784, 784, 0.36f, 0.5f, 0.4f, 3),
        Sound.Descend => new Synth(0.7f)
            .Add(Wave.Noise, 900, 300, 0, 0.1f, 0.4f, 5).Add(Wave.Noise, 800, 280, 0.18f, 0.1f, 0.35f, 5)
            .Add(Wave.Noise, 700, 260, 0.36f, 0.1f, 0.3f, 5).Add(Wave.Sine, 150, 70, 0, 0.7f, 0.35f, 2),
        Sound.Alert => new Synth(0.16f).Add(Wave.Square, 520, 780, 0, 0.14f, 0.2f, 3),
        Sound.Shutter => new Synth(0.1f).Add(Wave.Square, 1300, 500, 0, 0.05f, 0.22f, 4),
        Sound.Defeat => new Synth(1.8f)
            .Add(Wave.Triangle, 220, 208, 0, 0.6f, 0.4f, 2).Add(Wave.Triangle, 175, 165, 0.45f, 0.6f, 0.4f, 2)
            .Add(Wave.Triangle, 131, 110, 0.9f, 0.9f, 0.5f, 3),
        Sound.Victory => new Synth(2f)
            .Add(Wave.Triangle, 262, 262, 0, 0.35f, 0.3f, 2).Add(Wave.Triangle, 330, 330, 0.2f, 0.35f, 0.3f, 2)
            .Add(Wave.Triangle, 392, 392, 0.4f, 0.35f, 0.3f, 2).Add(Wave.Triangle, 523, 523, 0.6f, 1.3f, 0.35f, 3)
            .Add(Wave.Triangle, 659, 659, 0.6f, 1.3f, 0.25f, 3),
        Sound.MenuMove => new Synth(0.05f).Add(Wave.Triangle, 480, 480, 0, 0.05f, 0.25f, 4),
        Sound.MenuSelect => new Synth(0.14f)
            .Add(Wave.Triangle, 520, 520, 0, 0.06f, 0.3f, 3).Add(Wave.Triangle, 780, 780, 0.05f, 0.09f, 0.3f, 4),
        _ => new Synth(0.14f).Add(Wave.Square, 150, 110, 0, 0.13f, 0.25f, 3),
    };
}
