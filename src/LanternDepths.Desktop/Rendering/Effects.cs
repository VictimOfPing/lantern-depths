using Microsoft.Xna.Framework;

namespace LanternDepths.Desktop.Rendering;

/// <summary>Short-lived decoration in world pixels: sparks, floating numbers, expanding rings.</summary>
public sealed class Effects
{
    private sealed class Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Color Color;
        public float Gravity;
        public float Life;
        public float MaxLife;
    }

    private sealed class FloatingText
    {
        public required string Text;
        public Vector2 Position;
        public Color Color;
        public int Scale;
        public float Age;
    }

    private const float TextLife = 0.9f;

    private readonly List<Particle> _particles = [];
    private readonly List<FloatingText> _texts = [];
    private readonly Random _random = new(5);
    private Color _flashColor;
    private float _flash;
    private float _shake;

    /// <summary>Offset to add to the camera while the screen shakes.</summary>
    public Vector2 ShakeOffset =>
        _shake <= 0 ? Vector2.Zero : new Vector2(Spread(_shake), Spread(_shake));

    public void Burst(Vector2 center, Color color, int count, float speed, float gravity = 90, float life = 0.5f)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _random.NextDouble() * Math.Tau;
            float strength = speed * (0.3f + (float)_random.NextDouble() * 0.7f);
            float lifetime = life * (0.5f + (float)_random.NextDouble() * 0.5f);
            _particles.Add(new Particle
            {
                Position = center,
                Velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * strength,
                Color = color,
                Gravity = gravity,
                Life = lifetime,
                MaxLife = lifetime,
            });
        }
    }

    /// <summary>One spark drifting up from a flame.</summary>
    public void Ember(Vector2 position) => _particles.Add(new Particle
    {
        Position = position + new Vector2(Spread(3), 0),
        Velocity = new Vector2(Spread(6), -14 - (float)_random.NextDouble() * 12),
        Color = _random.Next(2) == 0 ? Palette.Flame : new Color(255, 120, 50),
        Gravity = -6,
        Life = 0.9f,
        MaxLife = 0.9f,
    });

    public void Number(Vector2 center, string text, Color color, bool big = false)
    {
        // Older numbers on the same spot are pushed up, so they form a readable stack.
        float ceiling = center.Y;
        foreach (FloatingText older in _texts
            .Where(t => Math.Abs(t.Position.X - center.X) < 16 && Math.Abs(t.Position.Y - center.Y) < 40)
            .OrderByDescending(t => t.Position.Y))
        {
            older.Position.Y = Math.Min(older.Position.Y, ceiling - 9 * older.Scale);
            ceiling = older.Position.Y;
        }

        _texts.Add(new FloatingText
        {
            Text = text,
            Position = center,
            Color = color,
            Scale = big ? 2 : 1,
        });
    }

    public void Flash(Color color, float strength)
    {
        _flashColor = color;
        _flash = strength;
    }

    public void Shake(float pixels) => _shake = Math.Max(_shake, pixels);

    public void Update(float seconds)
    {
        foreach (Particle particle in _particles)
        {
            particle.Life -= seconds;
            particle.Velocity.Y += particle.Gravity * seconds;
            particle.Position += particle.Velocity * seconds;
        }

        foreach (FloatingText text in _texts)
        {
            text.Age += seconds;
            text.Position.Y -= seconds * 34 * (1 - text.Age / TextLife);
        }

        _particles.RemoveAll(p => p.Life <= 0);
        _texts.RemoveAll(t => t.Age >= TextLife);
        _flash = Math.Max(0, _flash - seconds * 2.2f);
        _shake = Math.Max(0, _shake - seconds * 14);
    }

    public void DrawParticles(Canvas canvas, Vector2 camera)
    {
        foreach (Particle particle in _particles)
        {
            Vector2 position = particle.Position - camera;
            canvas.Fill(
                new Rectangle((int)position.X, (int)position.Y, 1, 1), particle.Color * (particle.Life / particle.MaxLife));
        }
    }

    public void DrawTexts(Canvas canvas, Vector2 camera)
    {
        foreach (FloatingText text in _texts)
        {
            float alpha = Math.Clamp((TextLife - text.Age) * 4, 0, 1);
            Vector2 position = text.Position - camera;
            canvas.CenteredText(text.Text, position.X, position.Y, text.Color * alpha, text.Scale);
        }
    }

    public void DrawFlash(Canvas canvas, Rectangle area)
    {
        if (_flash > 0) canvas.Fill(area, _flashColor * _flash);
    }

    private float Spread(float range) => ((float)_random.NextDouble() * 2 - 1) * range;
}
