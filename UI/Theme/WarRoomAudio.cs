using Godot;
using System;

public partial class WarRoomAudio : Node
{
	public bool Muted { get; set; } = false;

	private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[4];
	private int _poolIdx = 0;

	private AudioStreamWav _sfxSoftTick;
	private AudioStreamWav _sfxConfirm;
	private AudioStreamWav _sfxCancel;
	private AudioStreamWav _sfxTurnAdvance;
	private AudioStreamWav _sfxUndo;
	private AudioStreamWav _sfxResearch;
	private AudioStreamWav _sfxAlert;

	private const int MixRate = 22050;

	public override void _Ready()
	{
		for (int i = 0; i < _pool.Length; i++)
		{
			_pool[i] = new AudioStreamPlayer();
			AddChild(_pool[i]);
		}

		// Soft, dry tactile microswitch tick (non-fatiguing for frequent UI clicks)
		Random noiseRng = new Random(1337);
		_sfxSoftTick = BuildTone(0.018f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 240f);
			float body = Mathf.Sin(2f * Mathf.Pi * Mathf.Lerp(320f, 160f, t / d) * t);
			float snap = ((float)noiseRng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 420f);
			return (body * 0.45f + snap * 0.35f) * env;
		});

		// Crisp upward micro-chime for Save / Add / Transfer confirmations
		_sfxConfirm = BuildTone(0.065f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 58f);
			float freq = t < 0.025f ? 440f : 620f;
			return Mathf.Sin(2f * Mathf.Pi * freq * t) * env * 0.32f;
		});

		// Muted low thud for Cancel / Delete actions
		_sfxCancel = BuildTone(0.055f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 70f);
			float freq = Mathf.Lerp(230f, 125f, t / d);
			return Mathf.Sin(2f * Mathf.Pi * freq * t) * env * 0.34f;
		});

		_sfxTurnAdvance = BuildTone(0.38f, (t, d) =>
		{
			float env = Mathf.Sin(Mathf.Pi * Mathf.Min(1f, t / 0.04f)) * Mathf.Exp(-t * 6.5f);
			float s1 = Mathf.Sin(2f * Mathf.Pi * 392.0f * t);
			float s2 = Mathf.Sin(2f * Mathf.Pi * 587.3f * t) * (t > 0.05f ? 0.8f : 0f);
			float s3 = Mathf.Sin(2f * Mathf.Pi * 784.0f * t) * (t > 0.11f ? 0.55f : 0f);
			return (s1 + s2 + s3) * env * 0.24f;
		});

		_sfxUndo = BuildTone(0.20f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 14f);
			float freq = Mathf.Lerp(640f, 340f, t / d);
			return Mathf.Sin(2f * Mathf.Pi * freq * t) * env * 0.30f;
		});

		_sfxResearch = BuildTone(0.45f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 5.2f);
			float a = Mathf.Sin(2f * Mathf.Pi * 523.25f * t);
			float b = t > 0.07f ? Mathf.Sin(2f * Mathf.Pi * 659.25f * t) * 0.85f : 0f;
			float c = t > 0.14f ? Mathf.Sin(2f * Mathf.Pi * 783.99f * t) * 0.80f : 0f;
			float e = t > 0.21f ? Mathf.Sin(2f * Mathf.Pi * 1046.5f * t) * 0.65f : 0f;
			return (a + b + c + e) * env * 0.22f;
		});

		_sfxAlert = BuildTone(0.26f, (t, d) =>
		{
			bool beep1 = t < 0.09f;
			bool beep2 = t > 0.13f && t < 0.23f;
			if (!beep1 && !beep2) return 0f;
			float localT = beep1 ? t : t - 0.13f;
			float env = Mathf.Exp(-localT * 18f);
			return (Mathf.Sin(2f * Mathf.Pi * 260f * t) + 0.4f * Mathf.Sin(2f * Mathf.Pi * 390f * t)) * env * 0.28f;
		});
	}

	private AudioStreamWav BuildTone(float duration, Func<float, float, float> sampleFunc)
	{
		int totalSamples = (int)(MixRate * duration);
		byte[] pcm = new byte[totalSamples * 2];

		for (int i = 0; i < totalSamples; i++)
		{
			float t = (float)i / MixRate;
			float val = Math.Clamp(sampleFunc(t, duration), -1f, 1f);
			short s = (short)(val * 32767f);
			pcm[i * 2] = (byte)(s & 0xFF);
			pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
		}

		return new AudioStreamWav
		{
			Data = pcm,
			Format = AudioStreamWav.FormatEnum.Format16Bits,
			MixRate = MixRate,
			Stereo = false
		};
	}

	private void PlayStream(AudioStreamWav stream, float volumeDb)
	{
		if (Muted || stream == null) return;
		AudioStreamPlayer player = _pool[_poolIdx];
		_poolIdx = (_poolIdx + 1) % _pool.Length;
		player.Stream = stream;
		player.VolumeDb = volumeDb;
		player.Play();
	}

	public void PlaySoftTick() => PlayStream(_sfxSoftTick, -21f);
	public void PlayConfirm() => PlayStream(_sfxConfirm, -18f);
	public void PlayCancel() => PlayStream(_sfxCancel, -18f);
	public void PlayTurnAdvance() => PlayStream(_sfxTurnAdvance, -11f);
	public void PlayUndo() => PlayStream(_sfxUndo, -13f);
	public void PlayResearch() => PlayStream(_sfxResearch, -11f);
	public void PlayAlert() => PlayStream(_sfxAlert, -12f);
}
