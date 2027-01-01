using Godot;
using System;

public partial class WarRoomAudio : Node
{
	public bool Muted { get; set; } = false;

	private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[6];
	private int _poolIdx = 0;

	private AudioStreamWav _sfxSoftTick;
	private AudioStreamWav _sfxConfirm;
	private AudioStreamWav _sfxCancel;
	private AudioStreamWav _sfxTurnAdvance;
	private AudioStreamWav _sfxUndo;
	private AudioStreamWav _sfxResearch;
	private AudioStreamWav _sfxAlert;
	private AudioStreamWav _sfxUplinkRising;
	private AudioStreamWav _sfxPeerJoined;
	private AudioStreamWav _sfxNotify;
	private AudioStreamWav _sfxTradeIncoming;
	private AudioStreamWav _sfxBattleStart;
	private AudioStreamWav _sfxBattleVictory;
	private AudioStreamWav _sfxBattleDefeat;
	private AudioStreamWav _sfxBattleWithdrawal;
	private AudioStreamWav _sfxStampSlam;
	private AudioStreamWav _sfxDispatchSent;
	private AudioStreamWav _sfxIncomingDispatch;
	private AudioStreamWav _sfxBreakingNews;

	private const int MixRate = 22050;

	public override void _Ready()
	{
		for (int i = 0; i < _pool.Length; i++)
		{
			_pool[i] = new AudioStreamPlayer();
			AddChild(_pool[i]);
		}

		Random noiseRng = new Random(1337);
		_sfxSoftTick = BuildTone(0.018f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 240f);
			float body = Mathf.Sin(2f * Mathf.Pi * Mathf.Lerp(320f, 160f, t / d) * t);
			float snap = ((float)noiseRng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 420f);
			return (body * 0.45f + snap * 0.35f) * env;
		});

		_sfxConfirm = BuildTone(0.065f, (t, d) =>
		{
			float env = Mathf.Exp(-t * 58f);
			float freq = t < 0.025f ? 440f : 620f;
			return Mathf.Sin(2f * Mathf.Pi * freq * t) * env * 0.32f;
		});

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

		// ~2.1s rising CIC uplink carrier sweep
		_sfxUplinkRising = BuildTone(2.10f, (t, d) =>
		{
			float p = t / d;
			float fadeIn = Mathf.Min(1f, t / 0.22f);
			float fadeOut = Mathf.Min(1f, (d - t) / 0.18f);
			float env = fadeIn * fadeOut;

			// Integrated phase for smooth pitch rise (130 Hz -> 430 Hz)
			float f0 = 130f, f1 = 430f;
			float phase = 2f * Mathf.Pi * (f0 * t + 0.5f * (f1 - f0) * t * t / d);
			float pulse = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.Pi * Mathf.Lerp(4.5f, 13.0f, p) * t);

			float baseWave = Mathf.Sin(phase) * 0.50f;
			float fifth = Mathf.Sin(phase * 1.5f) * 0.24f * p;
			float octave = Mathf.Sin(phase * 2.0f) * 0.14f * (p * p);
			return (baseWave + fifth + octave) * pulse * env * 0.34f;
		});

		// Crisp intercom two-tone join chime (D5 -> A5)
		_sfxPeerJoined = BuildTone(0.32f, (t, d) =>
		{
			float s1 = t < 0.13f ? Mathf.Sin(2f * Mathf.Pi * 587.33f * t) * Mathf.Exp(-t * 16f) : 0f;
			float s2 = t >= 0.10f ? Mathf.Sin(2f * Mathf.Pi * 880.00f * (t - 0.10f)) * Mathf.Exp(-(t - 0.10f) * 11f) : 0f;
			return (s1 * 0.65f + s2 * 0.85f) * 0.32f;
		});

		// Subtle telemetry ping for fleet/station updates
		_sfxNotify = BuildTone(0.22f, (t, d) =>
		{
			float s1 = t < 0.09f ? Mathf.Sin(2f * Mathf.Pi * 739.99f * t) * Mathf.Exp(-t * 22f) : 0f;
			float s2 = t >= 0.08f ? Mathf.Sin(2f * Mathf.Pi * 987.77f * (t - 0.08f)) * Mathf.Exp(-(t - 0.08f) * 16f) : 0f;
			return (s1 + s2) * 0.28f;
		});

		// Distinct 3-note comms hail for incoming Trade Requests
		_sfxTradeIncoming = BuildTone(0.36f, (t, d) =>
		{
			float n1 = t < 0.10f ? Mathf.Sin(2f * Mathf.Pi * 523.25f * t) * Mathf.Exp(-t * 18f) : 0f;
			float n2 = (t >= 0.10f && t < 0.21f) ? Mathf.Sin(2f * Mathf.Pi * 659.25f * (t - 0.10f)) * Mathf.Exp(-(t - 0.10f) * 18f) : 0f;
			float n3 = t >= 0.21f ? Mathf.Sin(2f * Mathf.Pi * 783.99f * (t - 0.21f)) * Mathf.Exp(-(t - 0.21f) * 12f) : 0f;
			return (n1 + n2 + n3) * 0.32f;
		});

		// Dual-pulse battle stations klaxon + low sub-carrier
		_sfxBattleStart = BuildTone(0.95f, (t, d) =>
		{
			float sub = Mathf.Sin(2f * Mathf.Pi * 82f * t) * 0.25f * Mathf.Min(1f, (d - t) / 0.2f);
			bool p1 = t < 0.36f;
			bool p2 = t >= 0.48f && t < 0.88f;
			float horn = 0f;
			if (p1 || p2)
			{
				float lt = p1 ? t : t - 0.48f;
				float freq = Mathf.Lerp(290f, 220f, lt / 0.38f);
				float env = Mathf.Sin(Mathf.Pi * Mathf.Min(1f, lt / 0.04f)) * Mathf.Exp(-lt * 3.8f);
				horn = (Mathf.Sin(2f * Mathf.Pi * freq * t) * 0.65f +
						Mathf.Sin(2f * Mathf.Pi * freq * 1.5f * t) * 0.35f) * env;
			}
			return (sub + horn * 0.55f) * 0.45f;
		});

		// Ascending triumphant major fanfare (C4 -> G4 -> C5 -> E5)
		_sfxBattleVictory = BuildTone(1.15f, (t, d) =>
		{
			float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 2.4f);
			float c4 = Mathf.Sin(2f * Mathf.Pi * 261.63f * t) * 0.45f;
			float g4 = t > 0.09f ? Mathf.Sin(2f * Mathf.Pi * 392.00f * t) * 0.45f : 0f;
			float c5 = t > 0.20f ? Mathf.Sin(2f * Mathf.Pi * 523.25f * t) * 0.50f : 0f;
			float e5 = t > 0.32f ? Mathf.Sin(2f * Mathf.Pi * 659.25f * t) * 0.45f : 0f;
			float g5 = t > 0.44f ? Mathf.Sin(2f * Mathf.Pi * 783.99f * t) * 0.35f : 0f;
			return (c4 + g4 + c5 + e5 + g5) * env * 0.26f;
		});

		// Solemn descending minor brass tone (D3 -> C3 -> A2)
		_sfxBattleDefeat = BuildTone(1.25f, (t, d) =>
		{
			float env = Mathf.Min(1f, t / 0.08f) * Mathf.Exp(-t * 1.9f);
			float freq = t < 0.40f ? 146.83f : (t < 0.80f ? 130.81f : 110.00f);
			float s1 = Mathf.Sin(2f * Mathf.Pi * freq * t) * 0.55f;
			float s2 = Mathf.Sin(2f * Mathf.Pi * (freq * 1.498f) * t) * 0.28f;
			float s3 = Mathf.Sin(2f * Mathf.Pi * (freq * 2.0f) * t) * 0.14f;
			return (s1 + s2 + s3) * env * 0.40f;
		});

		// Crisp two-tone tactical disengage ping (A4 -> E4)
		_sfxBattleWithdrawal = BuildTone(0.65f, (t, d) =>
		{
			float n1 = t < 0.25f ? Mathf.Sin(2f * Mathf.Pi * 440.0f * t) * Mathf.Exp(-t * 9f) : 0f;
			float n2 = t >= 0.22f ? Mathf.Sin(2f * Mathf.Pi * 329.63f * (t - 0.22f)) * Mathf.Exp(-(t - 0.22f) * 6.5f) : 0f;
			return (n1 * 0.55f + n2 * 0.65f) * 0.38f;
		});

		// Heavy rubber stamp desk slam + crisp ink/paper slap
		_sfxStampSlam = BuildTone(0.24f, (t, d) =>
		{
			float freq = Mathf.Lerp(145f, 44f, Mathf.Min(1f, t / 0.09f));
			float thud = Mathf.Sin(2f * Mathf.Pi * freq * t) * Mathf.Exp(-t * 24f);
			float slapNoise = Mathf.Sin(t * 17321.5f) * Mathf.Sin(t * 5391.1f) * Mathf.Exp(-t * 55f);
			float springClick = t > 0.075f ? Mathf.Sin(2f * Mathf.Pi * 720f * (t - 0.075f)) * Mathf.Exp(-(t - 0.075f) * 42f) * 0.25f : 0f;
			return (thud * 0.78f + slapNoise * 0.42f + springClick) * 0.62f;
		});

		// CENTCOM encrypted teletype / fax transmission burst + confirm tone
		_sfxDispatchSent = BuildTone(0.52f, (t, d) =>
		{
			if (t < 0.28f)
			{
				int step = (int)(t / 0.045f);
				float lt = t - step * 0.045f;
				float f = (step % 2 == 0) ? 1040f + step * 70f : 1480f + step * 55f;
				float gate = lt < 0.032f ? 1f : 0f;
				return Mathf.Sin(2f * Mathf.Pi * f * t) * gate * 0.28f;
			}
			float ct = t - 0.28f;
			float chime = (Mathf.Sin(2f * Mathf.Pi * 880f * ct) * 0.55f +
						   Mathf.Sin(2f * Mathf.Pi * 1318.5f * ct) * 0.45f) * Mathf.Exp(-ct * 9.5f);
			return chime * 0.36f;
		});

		// Teletype incoming dispatch: quick mechanical clicks + two-tone desk chime
		_sfxIncomingDispatch = BuildTone(0.60f, (t, d) =>
		{
			if (t < 0.18f)
			{
				int tick = (int)(t / 0.036f);
				float lt = t - tick * 0.036f;
				float click = Mathf.Sin(lt * 12400f) * Mathf.Exp(-lt * 120f);
				return click * 0.32f;
			}
			float dt = t - 0.18f;
			float p1 = dt < 0.18f ? Mathf.Sin(2f * Mathf.Pi * 659.25f * dt) * Mathf.Exp(-dt * 11f) : 0f;
			float p2 = dt >= 0.14f ? Mathf.Sin(2f * Mathf.Pi * 880.0f * (dt - 0.14f)) * Mathf.Exp(-(dt - 0.14f) * 8f) : 0f;
			return (p1 * 0.55f + p2 * 0.65f) * 0.36f;
		});

		// Breaking News urgent 3-pulse newsroom sting
		_sfxBreakingNews = BuildTone(0.86f, (t, d) =>
		{
			float wave = 0f;
			if (t < 0.16f)
				wave = (Mathf.Sin(2f * Mathf.Pi * 880f * t) + 0.35f * Mathf.Sin(2f * Mathf.Pi * 1320f * t)) * Mathf.Exp(-t * 14f);
			else if (t >= 0.19f && t < 0.35f)
			{
				float lt = t - 0.19f;
				wave = (Mathf.Sin(2f * Mathf.Pi * 880f * lt) + 0.35f * Mathf.Sin(2f * Mathf.Pi * 1320f * lt)) * Mathf.Exp(-lt * 14f);
			}
			else if (t >= 0.38f)
			{
				float lt = t - 0.38f;
				wave = (Mathf.Sin(2f * Mathf.Pi * 1174.66f * lt) * 0.7f +
						Mathf.Sin(2f * Mathf.Pi * 587.33f * lt) * 0.45f) * Mathf.Exp(-lt * 5.2f);
			}
			return wave * 0.34f;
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
	public void PlayUplinkRising() => PlayStream(_sfxUplinkRising, -15f);
	public void PlayPeerJoined() => PlayStream(_sfxPeerJoined, -13f);
	public void PlayNotify() => PlayStream(_sfxNotify, -15f);
	public void PlayTradeIncoming() => PlayStream(_sfxTradeIncoming, -12f);
	public void PlayBattleStart() => PlayStream(_sfxBattleStart, -10f);
	public void PlayBattleVictory() => PlayStream(_sfxBattleVictory, -10f);
	public void PlayBattleDefeat() => PlayStream(_sfxBattleDefeat, -10f);
	public void PlayBattleWithdrawal() => PlayStream(_sfxBattleWithdrawal, -11f);
	public void PlayStampSlam() => PlayStream(_sfxStampSlam, -7f);
	public void PlayDispatchSent() => PlayStream(_sfxDispatchSent, -10f);
	public void PlayIncomingDispatch() => PlayStream(_sfxIncomingDispatch, -10f);
	public void PlayBreakingNews() => PlayStream(_sfxBreakingNews, -9f);
}
