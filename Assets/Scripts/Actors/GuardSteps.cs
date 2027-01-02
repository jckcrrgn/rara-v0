using UnityEngine;

/// <summary>
/// Day 265: his feet. Jack, after playing feel for the give: "it was unclear to me what was making noise or
/// arousing suspicion, and I usually got caught." So he answers, and she can hear it:
///
///   muffled steps, up and down     he's outside, and hasn't heard a thing. There's a shut door in between (GuardDoor)
///   the steps stop                 he's heard something, and he's listening. Ease off and he walks on. Don't,
///                                  and he calls out, and then he comes
///   steps fading to nothing        he's gone off for the broom, and he can't hear a thing (Day 266)
///   steps getting louder           he's on his way in. The door opens, and they're clear
///
/// In the room it's a step for every stride he takes. That's also the fix for the approach: the old clip
/// (footsteps_approach) measured 9 dB quieter than her own creaks and its first step came two seconds in, so most
/// of the warning went unheard. These are its steps, cut out one by one, with a heel put under each. Stand-ins.
///
/// GuardController owns one of these and calls one of the four verbs every frame.
/// </summary>
[System.Serializable]
public class GuardSteps
{
	[Header("How loud")]
	[Tooltip("Pacing outside.")]
	[Range(0f, 1f)] public float outsideVolume = 0.45f;
	[Tooltip("On his way in. Plainer than the pacing: this is her warning.")]
	[Range(0f, 1f)] public float comingVolume = 0.7f;
	[Range(0f, 1f)] public float insideVolume = 0.5f;
	[Tooltip("Day 268: running at her.")]
	[Range(0f, 1f)] public float runningVolume = 0.9f;

	[Header("Walking")]
	[Tooltip("Metres between steps at an ordinary walk. In a hurry they're longer.")]
	public float stride = 0.72f;
	[Tooltip("Seconds between steps, pacing outside.")]
	public float paceEvery = 0.62f;
	[Tooltip("How many he takes one way before he turns round (at least, at most).")]
	public Vector2Int paceSteps = new Vector2Int(6, 9);

	[Header("Listening (BondStruggle.Noise. He calls out at glanceNoise, 0.3)")]
	[Tooltip("The noise that stops him in his tracks.")]
	[Range(0f, 1f)] public float stopsAt = 0.12f;
	[Tooltip("He walks on once it has faded to this, and he has listened for long enough.")]
	[Range(0f, 1f)] public float goesOnAt = 0.06f;
	public float listensFor = 1.2f;
	[Tooltip("Feel for the give: once he has called out, this much more brings him in.")]
	[Range(0f, 1f)] public float comesAt = 0.2f;

	[Header("Gone for the broom (Day 266)")]
	[Tooltip("His steps go off down the hall and fade to nothing in this long (s).")]
	public float goneAfter = 4f;

	[Tooltip("Empty = the ones in Resources/GuardSteps (out... and in...).")]
	public AudioClip[] outsideClips, insideClips;

	/// <summary>He's outside, he's heard something, and his steps have stopped.</summary>
	public bool Listening { get; private set; }

	/// <summary>Day 268: how many steps he's taken, and how far he is into the next. His legs go by it (GuardRun), so a foot
	/// comes down with every step you hear.</summary>
	public float Taken => _taken + Mathf.Clamp01(_gone / Mathf.Max(0.01f, stride));

	/// <summary>How far one step takes him at that speed (m/s).</summary>
	public float StrideAt(float speed) => stride * Longer(speed);
	static float Longer(float speed) => Mathf.Sqrt(Mathf.Max(1f, speed / 1.3f));

	bool _pacing, _walking, _away;
	float _along, _next, _since, _stepAt = -9f, _gone, _goneAt;
	int _way, _left, _taken;
	Vector3 _was;
	AudioClip _last;
	AudioClip[] _loaded;

	/// <summary>There's something to play.</summary>
	public bool Ready => Clips(true) != null && Clips(false) != null;

	AudioClip[] Clips(bool outside)
	{
		AudioClip[] mine = outside ? outsideClips : insideClips;
		if (mine != null && mine.Length > 0) return mine;
		_loaded ??= Resources.LoadAll<AudioClip>("GuardSteps");
		return _loaded.Length > 0 ? _loaded : null;
	}

	/// <summary>Out of sight, up and down the hall between those two ends. `heard` is the noise she's made; `alert`
	/// holds him where he is, listening.</summary>
	public void Outside(Vector3 near, Vector3 far, Vector3 her, float heard, bool alert, float now)
	{
		_away = false;
		if (!_pacing)
		{
			// He's just got to the far end of it.
			_pacing = true;
			_walking = Listening = false;
			_along = 1f;
			_way = -1;
			_left = Random.Range(paceSteps.x, paceSteps.y + 1);
			_next = now + paceEvery;
		}
		Vector3 at = Vector3.Lerp(near, far, _along);
		if (!Listening && (alert || heard >= stopsAt))
		{
			Listening = true;
			_since = now;
			// One foot down, harder than the rest, and then nothing. A step you hear says "stopped" sooner than a gap does.
			if (now - _stepAt > 0.2f) Step(at, her, true, outsideVolume * 1.5f, 0.88f, now);
			return;
		}
		if (Listening)
		{
			if (alert || heard > goesOnAt || now - _since < listensFor) return;
			Listening = false;
			_next = now + 0.25f;
		}
		if (now < _next) return;
		Step(at, her, true, outsideVolume, 1f, now);
		_along = Mathf.Clamp01(_along + _way / (float)Mathf.Max(1, paceSteps.y));
		_next = now + paceEvery * Random.Range(0.96f, 1.04f);
		if (--_left > 0) return;
		_way = -_way;
		_left = Random.Range(paceSteps.x, paceSteps.y + 1);
		_next += 0.2f;
	}

	/// <summary>Day 266: he's gone off for something. The same steps, fainter every time, and then nothing until he's on his
	/// way back. No hard step at the end of it: that one means he's listening.</summary>
	public void Away(Vector3 at, Vector3 her, float now)
	{
		_pacing = _walking = Listening = false;
		if (!_away)
		{
			_away = true;
			_goneAt = now;
			_next = Mathf.Max(now, _stepAt + paceEvery);
		}
		float near = 1f - (now - _goneAt) / Mathf.Max(0.01f, goneAfter);
		if (near <= 0f || now < _next) return;
		Step(at, her, true, outsideVolume * near, 1f, now);
		_next = now + paceEvery * Random.Range(0.96f, 1.04f);
	}

	/// <summary>Where you can see him, or on his way there: a step for every stride. `outside`: the door's shut between them.</summary>
	public void Walk(Vector3 at, Vector3 her, bool outside, float volume, float now, float dt)
	{
		_pacing = _away = Listening = false;
		float moved = Flat(at - _was);
		_was = at;
		if (!_walking || moved > 0.5f)
		{
			// Setting off, or he's been put somewhere else.
			_walking = true;
			_gone = stride * 0.7f;
			return;
		}
		if (dt <= 0f || moved < 0.05f * dt) return;
		_gone += moved / Longer(moved / dt);
		if (_gone < stride) return;
		_gone -= stride;
		_taken++;
		Step(at, her, outside, volume, 1f, now);
	}

	/// <summary>Not going anywhere: he's caught her, or he's on the floor.</summary>
	public void Still() => _pacing = _walking = _away = Listening = false;

	void Step(Vector3 at, Vector3 her, bool outside, float volume, float pitch, float now)
	{
		_stepAt = now;
		if (AudioManager.Instance == null) return;
		string name = outside ? "out" : "in";
		AudioClip[] from = Clips(outside);
		if (from == null) return;
		AudioClip pick = null;
		int seen = 0;
		foreach (AudioClip c in from)
			if (c != null && c != _last && (from != _loaded || c.name.StartsWith(name)) && Random.Range(0, ++seen) == 0) pick = c;
		if (pick == null) return;
		_last = pick;
		volume *= Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(9f, 2f, Flat(at - her)));
		AudioManager.Instance.PlaySFX(pick, volume, pitch * Random.Range(0.96f, 1.04f), Side(at));
	}

	/// <summary>For the speakers: the side of the picture that's on.</summary>
	public static float Side(Vector3 at)
	{
		Camera cam = Camera.main;
		return cam != null ? Mathf.Clamp(1.2f * (cam.WorldToViewportPoint(at).x - 0.5f), -0.6f, 0.6f) : 0f;
	}

	static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
