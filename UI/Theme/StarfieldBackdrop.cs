using Godot;
using System;

public partial class StarfieldBackdrop : Control
{
	private struct Star
	{
		public Vector2 Pos;
		public float Size;
		public float Speed;
		public float Phase;
		public float TwinkleSpeed;
		public Color Tint;
	}

	private readonly Star[] _stars = new Star[170];
	private float _time = 0f;
	private float _pulseProgress = -1f;

	private Color _colBase = new Color(0.035f, 0.050f, 0.082f);
	private Color _colNebula1 = new Color(0.05f, 0.14f, 0.24f, 0.14f);
	private Color _colNebula2 = new Color(0.11f, 0.08f, 0.20f, 0.12f);
	private Color _colGrid = new Color(0.22f, 0.55f, 0.78f, 0.045f);
	private Color _colPulse = new Color(0.35f, 0.90f, 1.00f);

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		ZIndex = -100;

		Random rng = new Random(4219);
		Color[] palette =
		{
			new Color(0.82f, 0.90f, 1.00f),
			new Color(0.65f, 0.85f, 1.00f),
			new Color(1.00f, 0.95f, 0.85f),
			new Color(0.75f, 0.80f, 0.95f)
		};

		for (int i = 0; i < _stars.Length; i++)
		{
			float depth = (float)rng.NextDouble();
			_stars[i] = new Star
			{
				Pos = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()),
				Size = Mathf.Lerp(0.8f, 2.3f, depth * depth),
				Speed = Mathf.Lerp(0.0012f, 0.0055f, depth),
				Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
				TwinkleSpeed = Mathf.Lerp(0.6f, 2.4f, (float)rng.NextDouble()),
				Tint = palette[rng.Next(palette.Length)]
			};
		}
	}

	public void SetPalette(Color bgBase, Color primary, Color secondary)
	{
		_colBase = bgBase;
		_colNebula1 = new Color(primary.R, primary.G, primary.B, 0.10f);
		_colNebula2 = new Color(secondary.R, secondary.G, secondary.B, 0.08f);
		_colGrid = new Color(primary.R, primary.G, primary.B, 0.045f);
		_colPulse = primary;
		QueueRedraw();
	}

	public void TriggerCyclePulse()
	{
		_pulseProgress = 0f;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		for (int i = 0; i < _stars.Length; i++)
		{
			_stars[i].Pos.X -= _stars[i].Speed * dt;
			if (_stars[i].Pos.X < 0f) _stars[i].Pos.X += 1f;
		}

		if (_pulseProgress >= 0f)
		{
			_pulseProgress += dt * 1.45f;
			if (_pulseProgress > 1f) _pulseProgress = -1f;
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 sz = Size;
		if (sz.X <= 1f || sz.Y <= 1f) return;

		DrawRect(new Rect2(Vector2.Zero, sz), _colBase);

		DrawCircle(new Vector2(sz.X * 0.18f, sz.Y * 0.25f), sz.X * 0.34f, _colNebula1);
		DrawCircle(new Vector2(sz.X * 0.82f, sz.Y * 0.78f), sz.X * 0.38f, _colNebula2);

		const float gridStep = 64f;
		for (float x = 0f; x < sz.X; x += gridStep)
			DrawLine(new Vector2(x, 0f), new Vector2(x, sz.Y), _colGrid, 1f);
		for (float y = 0f; y < sz.Y; y += gridStep)
			DrawLine(new Vector2(0f, y), new Vector2(sz.X, y), _colGrid, 1f);

		for (int i = 0; i < _stars.Length; i++)
		{
			Star s = _stars[i];
			float twinkle = 0.55f + 0.45f * Mathf.Sin(_time * s.TwinkleSpeed + s.Phase);
			Color c = new Color(s.Tint.R, s.Tint.G, s.Tint.B, twinkle * 0.85f);
			Vector2 p = new Vector2(s.Pos.X * sz.X, s.Pos.Y * sz.Y);
			DrawCircle(p, s.Size, c);
		}

		if (_pulseProgress >= 0f)
		{
			float scanX = Mathf.Lerp(-80f, sz.X + 80f, _pulseProgress);
			float fade = Mathf.Sin(_pulseProgress * Mathf.Pi);
			DrawRect(new Rect2(scanX - 55f, 0f, 55f, sz.Y), new Color(_colPulse.R, _colPulse.G, _colPulse.B, 0.08f * fade));
			DrawLine(new Vector2(scanX, 0f), new Vector2(scanX, sz.Y), new Color(_colPulse.R, _colPulse.G, _colPulse.B, 0.48f * fade), 2f);
		}
	}
}
