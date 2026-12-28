namespace LanternDepths.Desktop.Audio;

public enum Wave
{
    Sine,
    Triangle,
    Square,
    Noise,
}

/// <summary>Tiny software synthesizer: layers are mixed into a float buffer and exported as 16-bit PCM.</summary>
public sealed class Synth
{
    public const int SampleRate = 22050;

    private readonly float[] _samples;
    private readonly Random _noise = new(1);

    public Synth(float seconds)
    {
        _samples = new float[(int)(seconds * SampleRate)];
    }

    /// <summary>
    /// Adds a tone gliding between two frequencies with a short attack and an exponential decay.
    /// For noise the frequency sets how often a new random value is picked, so low values rumble.
    /// </summary>
    public Synth Add(Wave wave, float fromHz, float toHz, float start, float length, float volume, float decay = 5)
    {
        int first = (int)(start * SampleRate);
        int count = Math.Min((int)(length * SampleRate), _samples.Length - first);
        double phase = 0;
        float held = 0;
        for (int i = 0; i < count; i++)
        {
            float t = i / (length * SampleRate);
            double previousPhase = phase;
            phase += (fromHz + (toHz - fromHz) * t) / SampleRate;
            if (wave == Wave.Noise && Math.Floor(phase) > Math.Floor(previousPhase))
            {
                held = (float)(_noise.NextDouble() * 2 - 1);
            }

            double cycle = phase - Math.Floor(phase);
            double value = wave switch
            {
                Wave.Sine => Math.Sin(cycle * Math.Tau),
                Wave.Triangle => 4 * Math.Abs(cycle - 0.5) - 1,
                Wave.Square => cycle < 0.5 ? 0.6 : -0.6,
                _ => held,
            };
            float attack = Math.Min(1, i / (0.004f * SampleRate));
            float release = Math.Min(1, (count - i) / (0.01f * SampleRate));
            _samples[first + i] += (float)value * volume * attack * release * MathF.Exp(-decay * t);
        }

        return this;
    }

    /// <summary>
    /// Adds a steady hum that fits a whole number of cycles into the buffer, so the result loops cleanly.
    /// </summary>
    public Synth AddLoopingHum(float hz, float swellsPerLoop, float volume)
    {
        double seconds = _samples.Length / (double)SampleRate;
        double cycles = Math.Round(hz * seconds);
        for (int i = 0; i < _samples.Length; i++)
        {
            double t = i / (double)_samples.Length;
            double swell = 0.6 + 0.4 * Math.Sin(t * swellsPerLoop * Math.Tau);
            _samples[i] += (float)(Math.Sin(t * cycles * Math.Tau) * swell * volume);
        }

        return this;
    }

    public byte[] ToPcm()
    {
        var bytes = new byte[_samples.Length * 2];
        for (int i = 0; i < _samples.Length; i++)
        {
            short value = (short)(Math.Clamp(_samples[i], -1, 1) * short.MaxValue);
            bytes[i * 2] = (byte)value;
            bytes[i * 2 + 1] = (byte)(value >> 8);
        }

        return bytes;
    }
}
