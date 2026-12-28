using UnityEngine;

/// <summary>
/// Day 263, PROTOTYPE (Jack): feel for the give. Another way to struggle, next to the beat, behind
/// BondStruggle.feelForTheGive. If the beat wins the Jan 2 review, delete this file and what calls it.
///
/// THE IDEA (Jack, after Skyrim's lockpicking): feel around for the spot on each stick where the rope
/// gives, then rub back and forth along it to wear the bond down. "I'm a simulationist trying to capture
/// the feel of escaping when tied up."
///
/// HOW IT PLAYS
/// ------------
/// Hold RT and the two sticks are her two hands. Each has one line, straight through the middle of the
/// stick, along which the rope gives. Everywhere else is dead rope. Nothing on screen draws the line. She
/// moves further along it than off it, the pad purrs in that hand, and the rope rubs.
///
/// A STROKE is a push through the middle, one way. It's judged by how true it runs to the line, never by
/// when. Rolling the stick round its edge isn't a stroke: that's her feeling for it, and it's free. There
/// and back with both hands is a pull, and enough pulls slip the bond a notch: the rope jumps, she looks
/// round at it, and the line has moved.
///
/// Speed is noise. Slow is close to silent. Hard wears the rope faster and carries to him, and hard on
/// dead rope only makes it bite.
///
/// Each bond goes its own way. Wrists: a line for each hand. Elbows: she squeezes them together, so the
/// lines mirror. Ankles: they rub past each other, so it's the same line, one foot up as the other goes
/// down. Hands that fight each other get half as far, and she feels it: less purr, less room. The mouse
/// is both hands at once: one line.
///
/// This class only knows sticks and rope. BondStruggle turns what comes out into pulls (gain, noise,
/// tiers, sound, him), so everything that listens to the beat hears these the same way.
/// </summary>
[System.Serializable]
public class BondFeel
{
	[Header("Finding it")]
	[Tooltip("Degrees off the line that still count as dead on. A stroke this true, right across, is a Perfect.")]
	[Range(5f, 30f)] public float trueWithin = 16f;
	[Tooltip("This many degrees off the line, it's dead rope.")]
	[Range(25f, 80f)] public float deadPast = 50f;
	[Tooltip("How far she can move in dead rope. 1 = as far as along the line.")]
	[Range(0f, 1f)] public float deadReach = 0.25f;
	[Tooltip("The bond slips a notch each time this much of it wears away, and the line moves.")]
	[Range(0.05f, 1f)] public float notch = 0.2f;
	[Tooltip("The line moves at least this far when it slips (degrees).")]
	[Range(10f, 80f)] public float lineMoves = 40f;

	[Header("Working it (1 = the middle of the stick to its edge, so right across is 2)")]
	[Tooltip("Strokes shorter than this do nothing.")]
	public float shortStroke = 0.6f;
	[Tooltip("A stroke this long counts in full.")]
	public float fullStroke = 1.7f;
	[Tooltip("What a pull is worth next to one on the beat. Lower = longer on every notch.")]
	[Range(0.2f, 1.5f)] public float wear = 0.75f;
	[Tooltip("The mouse: how far one pixel moves the stick.")]
	public float mouseReach = 0.008f;

	[Header("Speed is noise (stick lengths a second)")]
	[Tooltip("Up to here a pull is as quiet as it gets, and with him close and looking, he sees nothing. " +
		"About one push right across every half second.")]
	public float quietSpeed = 3.5f;
	[Tooltip("From here on it's as loud as it gets.")]
	public float loudSpeed = 9f;
	[Tooltip("The noise one pull makes (there and back), quiet and loud. It fades at 0.1 a second, and he " +
		"calls out at 0.3 (GuardController.glanceNoise).")]
	public Vector2 noise = new Vector2(0.015f, 0.13f);

	[Header("Hauling on dead rope")]
	[Tooltip("Faster than this, off the line, is hauling. Slower is only feeling for it.")]
	public float haulSpeed = 6f;
	[Tooltip("This many hauls close together and the rope bites: a miss, and it tightens.")]
	public float haulStrokes = 3f;
	[Range(0f, 0.2f)] public float haulTightens = 0.02f;

	[Header("What she feels")]
	[Tooltip("Seconds her body takes to go where the stick does. Longer = softer.")]
	[Range(0.02f, 0.3f)] public float follow = 0.09f;
	[Tooltip("The pad's shake on the line. 0 = none.")]
	[Range(0f, 1f)] public float rumble = 0.55f;
	[Tooltip("The rope rubbing while it gives.")]
	[Range(0f, 1f)] public float rubVolume = 0.5f;
	[Tooltip("Empty = Resources/BondFeel/rub.")]
	public AudioClip rubClip;

	/// <summary>How a bond's two hands go together.</summary>
	public enum Pair { Free, Mirrored, Opposite }

	// ---- This frame, for BondStruggle -------------------------------------------------

	/// <summary>Good strokes just added up to a pull.</summary>
	public bool Pulled { get; private set; }
	/// <summary>How much of a pull it was. 1 = both hands right across once, dead on; 2 = and back again.</summary>
	public float Share { get; private set; }
	public BondStruggle.PullTier Tier { get; private set; }
	/// <summary>How hard it was, 0 (slow, and quiet) to 1 (loud).</summary>
	public float Hard { get; private set; }
	/// <summary>She hauled on dead rope once too often.</summary>
	public bool Hauled { get; private set; }

	// ---- For her body, the pad and the sound ------------------------------------------

	/// <summary>Her hands are on the rope (RT held).</summary>
	public bool Working { get; private set; }
	/// <summary>Where the rope has let that hand go, as the player sees it (x right, y up), eased. 0 = left stick.</summary>
	public Vector2 At(int hand) => hands[hand].at;
	/// <summary>How much the rope gives where that hand is pushing, 0 (dead) to 1.</summary>
	public float Give(int hand) => hands[hand].give;
	/// <summary>For the F1 readout: where that stick is, and the line it's looking for (degrees).</summary>
	public Vector2 Stick(int hand) => hands[hand].stick;
	public float LineNow(int hand) => hands[hand].line;
	/// <summary>How much she's putting into it, 0..1: pushing out, or on the move.</summary>
	public float Effort { get; private set; }
	/// <summary>How hard the rope is stopping her, 0..1.</summary>
	public float Strain { get; private set; }
	/// <summary>The purr in that hand, 0..1: soft when she leans on the line, more as she rubs along it.</summary>
	public float Purr(int hand)
	{
		if (!Working) return 0f;
		ref Hand h = ref hands[hand];
		float lean = 0.25f * Smooth(0.3f, 0.6f, h.stick.magnitude), rub = Mathf.Clamp01(h.speed / haulSpeed);
		return Mathf.Max(_thump, h.give * Mathf.Max(lean, rub) * Mathf.Lerp(Fight, 1f, _agree));
	}
	/// <summary>How hard that hand is rubbing along the give, 0..1: the sound of it.</summary>
	public float Rub(int hand) => Working ? hands[hand].give * Mathf.Clamp01((hands[hand].speed - 0.5f) / loudSpeed) * Mathf.Lerp(Fight, 1f, _agree) : 0f;
	/// <summary>How far through a stroke she is, -1..1 along the line, `ago` seconds back.</summary>
	public float Swing(float ago = 0f)
	{
		int n = Mathf.Clamp(Mathf.RoundToInt(ago / Tape), 0, _tape.Length - 1);
		return _tape[(_tapeAt - n + _tape.Length) % _tape.Length];
	}

	// ---- State ------------------------------------------------------------------------

	struct Hand
	{
		public Vector2 stick;          // raw, this frame
		public float line;             // where the rope gives for this hand (deg)
		public Vector2 from, to;       // the stroke so far
		public float began, path;      // when it started, how far it's gone
		public float time, tail;       // how long it's been moving, and how much of that is since `to`
		public Vector2 last;           // which way the last stroke went
		public float lastAt;           // and when it ended
		public float speed, busy, give;   // eased
		public Vector2 at, vel;
	}

	const float Step = 0.12f;          // the stroke is followed in steps this long
	const float Turn = 55f;            // a step this far off the stroke so far starts a new one (deg)
	const float Middle = 0.5f;         // a stroke passes within this of the middle; round the edge doesn't
	const float PullAt = 1.7f;         // there and back with both hands is 2, and this much resolves it
	const float LetGo = 12f;           // back to the middle faster than this is the stick's spring, not her
	const float Fight = 0.5f;          // what's left when a pair of hands works against itself
	const float Tape = 1f / 120f;      // seconds per sample of the swing's history

	readonly Hand[] hands = new Hand[2];
	float[] _lineL = new float[0], _lineR = new float[0];   // per bond, degrees. NaN = not tied yet
	int _bond = -1;
	Pair _pair;
	bool _one;
	float _share, _spans, _true, _worst = 1f, _straight = 1f, _shortest = 9f, _path, _time;   // the pull so far
	int _both;                         // which hands are in it
	float _haul, _calmUntil, _thump, _lead;
	float _carry;                      // what's left of the swing's jump from the last time the line moved
	float _agree = 1f;                 // 1 = her hands are working together
	float _took, _hunted;              // this notch: seconds at it, and how many of those with nothing giving
	int _strokes, _dead, _hauls;
	Vector2 _mouse;
	readonly float[] _tape = new float[64];
	int _tapeAt;
	float _tapeLeft;

	// ---- The rope ---------------------------------------------------------------------

	/// <summary>That bond's line for that hand (degrees, 0 = side to side, 90 = up and down).</summary>
	public float Line(int bond, int hand) => bond >= 0 && bond < _lineL.Length ? (hand == 0 ? _lineL[bond] : _lineR[bond]) : 0f;

	/// <summary>He's had his hands on it, or it has slipped: the give is somewhere else now. -1 = every bond.</summary>
	public void Retie(int bond)
	{
		for (int i = 0; i < _lineL.Length; i++)
			if (bond < 0 || i == bond) _lineL[i] = float.NaN;
		StartOver();
		NewNotch();
		_haul = 0f;
	}

	/// <summary>The bond slips a notch. The line moves, and she gets a moment to find it again.</summary>
	public void Slip(int bond, Pair pair, float now)
	{
		float was = Line(bond, 0), other = Line(bond, 1);
		Tie(bond, pair, was, other);
		StartOver();
		NewNotch();
		_haul = 0f;
		_calmUntil = now + 0.8f;
		_thump = 1f;
	}

	void Tie(int bond, Pair pair, float notL, float notR)
	{
		_lineL[bond] = Pick(notL, float.NaN);
		_lineR[bond] = pair == Pair.Mirrored ? 180f - _lineL[bond] : pair == Pair.Opposite ? _lineL[bond] : Pick(notR, _lineL[bond]);
	}

	// A line at least lineMoves from where it was, and clear of the other hand's.
	float Pick(float not, float other)
	{
		float a = 0f;
		for (int tries = 0; tries < 30; tries++)
		{
			a = Random.Range(0f, 180f);
			if (!float.IsNaN(not) && Between(a, not) < lineMoves) continue;
			if (!float.IsNaN(other) && Between(a, other) < 25f) continue;
			break;
		}
		return a;
	}

	/// <summary>How this notch went, for the log (Jan 2: is the finding too easy, too hard, or the good part?).</summary>
	public string Tally() => $"{_took:F1} s, {_hunted:F1} of them feeling for it, {_strokes} good strokes, {_dead} on dead rope, {_hauls} hauls";

	// The next pull starts from nothing.
	void StartOver()
	{
		_share = _spans = _true = _path = _time = 0f;
		_worst = _straight = 1f;
		_shortest = 9f;
		_both = 0;
	}

	// ---- Every frame ------------------------------------------------------------------

	/// <summary>The mouse as a stick: it goes where the mouse pushes it and drifts home when it stops.</summary>
	public Vector2 Mouse(Vector2 pixels, float dt)
	{
		_mouse = Vector2.ClampMagnitude(_mouse + pixels * mouseReach, 1f);
		if (pixels.sqrMagnitude < 0.01f) _mouse = Vector2.MoveTowards(_mouse, Vector2.zero, 1.5f * dt);
		return _mouse;
	}

	/// <summary>Her hands are off the rope: everything eases back to rest.</summary>
	public void Rest(float dt)
	{
		Pulled = Hauled = false;
		if (dt <= 0f) return;
		Working = false;
		_mouse = Vector2.zero;
		_haul = _thump = 0f;
		for (int i = 0; i < 2; i++)
		{
			ref Hand h = ref hands[i];
			h.stick = Vector2.zero;
			h.speed = h.busy = 0f;
			h.give = Mathf.MoveTowards(h.give, 0f, dt / 0.2f);
			h.at = Vector2.SmoothDamp(h.at, Vector2.zero, ref h.vel, follow * 2f, Mathf.Infinity, dt);
		}
		Body(dt);
	}

	/// <summary>RT held. `toolLine`: something sharp is doing the work, and it only saws one way (degrees).
	/// `one`: a single pointer for both hands (the mouse).</summary>
	public void Tick(int bond, Pair pair, float? toolLine, bool one, Vector2 left, Vector2 right, float now, float dt)
	{
		Pulled = Hauled = false;
		if (dt <= 0f) return;
		if (bond >= _lineL.Length)
		{
			int was = _lineL.Length;
			System.Array.Resize(ref _lineL, bond + 1);
			System.Array.Resize(ref _lineR, bond + 1);
			for (int i = was; i <= bond; i++) _lineL[i] = float.NaN;
		}
		if (float.IsNaN(_lineL[bond])) Tie(bond, pair, float.NaN, float.NaN);
		if (one) right = pair == Pair.Mirrored ? new Vector2(-left.x, left.y) : pair == Pair.Opposite ? -left : left;
		if (!Working || bond != _bond || one != _one)
		{
			StartOver();
			_calmUntil = now + 0.3f;
			hands[0].stick = hands[0].from = hands[0].to = left;    // wherever the sticks already are, that's not a stroke
			hands[1].stick = hands[1].from = hands[1].to = right;
			for (int i = 0; i < 2; i++) { hands[i].path = hands[i].time = hands[i].tail = 0f; hands[i].began = now; hands[i].lastAt = -9f; }
			_agree = 1f;
		}
		if (bond != _bond) NewNotch();
		float swing = SwingNow();
		_bond = bond; _pair = pair; _one = one;
		Working = true;
		_haul = Mathf.MoveTowards(_haul, 0f, dt / 0.6f);
		_thump = Mathf.MoveTowards(_thump, 0f, dt / 0.18f);

		hands[0].line = toolLine ?? _lineL[bond];
		hands[1].line = toolLine ?? (one && pair == Pair.Free ? _lineL[bond] : _lineR[bond]);
		_carry += swing - SwingNow();                 // the line jumps; she doesn't
		float wide = toolLine.HasValue ? 1.5f : 1f;   // an edge doesn't hide
		Move(0, left, wide, now, dt);
		Move(1, right, wide, now, dt);
		Body(dt);
		_took += dt;
		if (Mathf.Max(hands[0].give, hands[1].give) < 0.5f) _hunted += dt;
	}

	void NewNotch()
	{
		_took = _hunted = 0f;
		_strokes = _dead = _hauls = 0;
	}

	void Move(int i, Vector2 p, float wide, float now, float dt)
	{
		ref Hand h = ref hands[i];
		float line = h.line;
		Vector2 step = p - h.stick;
		float v = step.magnitude / Mathf.Max(1e-4f, dt);
		h.stick = p;
		h.speed = Mathf.Lerp(h.speed, v, 1f - Mathf.Exp(-dt / 0.07f));
		h.busy = Mathf.Lerp(h.busy, v, 1f - Mathf.Exp(-dt / 0.5f));
		if (v > 0.5f) h.tail += dt;   // a pause isn't part of the stroke

		// How much it gives here. Out at the edge that's where she's pushing; through the middle, which way she's going.
		float r = p.magnitude;
		float feels = r > 0.5f ? True(Off(p, line), wide) : v > 1.2f ? True(Off(step, line), wide) : h.give;
		h.give = Mathf.Lerp(h.give, feels, 1f - Mathf.Exp(-dt / 0.05f));

		// The rope lets her go along the line and hardly at all across it.
		Vector2 along = Dir(line), across = new Vector2(-along.y, along.x);
		float room = Mathf.Lerp(deadReach, 1f, h.give * Mathf.Lerp(Fight, 1f, _agree));
		Vector2 want = along * (Vector2.Dot(p, along) * room) + across * (Vector2.Dot(p, across) * deadReach);
		h.at = Vector2.SmoothDamp(h.at, want, ref h.vel, follow, Mathf.Infinity, dt);

		// The stroke: straight on until she turns.
		Vector2 seg = p - h.to;
		if (seg.sqrMagnitude < Step * Step) return;
		Vector2 chord = h.to - h.from;
		if (chord.sqrMagnitude > 1e-6f && Vector2.Angle(chord, seg) > Turn)
		{
			if (i == 0 || !_one) Stroke(i, wide, now);
			h.from = h.to;
			h.path = h.time = 0f;
			h.began = now;
		}
		h.path += seg.magnitude;
		h.time += h.tail;
		h.tail = 0f;
		h.to = p;
	}

	void Stroke(int i, float wide, float now)
	{
		ref Hand h = ref hands[i];
		Vector2 chord = h.to - h.from;
		float span = chord.magnitude;
		if (span < shortStroke) return;
		Vector2 dir = chord / span;
		if (Mathf.Abs(h.from.x * dir.y - h.from.y * dir.x) > Middle) return;   // round the edge: feeling for it
		float speed = h.path / Mathf.Max(0.02f, h.time), good = True(Off(dir, h.line), wide);
		if (speed > LetGo && h.to.magnitude < 0.35f) return;
		h.last = dir;
		h.lastAt = now;

		if (good < 0.1f)
		{
			// Dead rope. It spoils the pull she's on. Slow, she's only trying it; hard, she's hauling.
			_dead++;
			if (_share > 0f) _worst = 0f;
			if (speed <= haulSpeed || now < _calmUntil) return;
			_haul += _one ? 2f : 1f;
			if (_haul < haulStrokes) return;
			Hauled = true;
			_hauls++;
			StartOver();
			_haul = 0f;
			_calmUntil = now + 0.6f;
			return;
		}

		bool together = _one || Agrees(i, dir, now);
		_agree = Mathf.MoveTowards(_agree, together ? 1f : 0f, 0.4f);
		_strokes++;
		_share += good * Mathf.Min(1f, span / fullStroke) * (_one ? 1f : 0.5f) * (together ? 1f : Fight);
		_true += good * span;
		_path += h.path;
		_time += Mathf.Max(0.02f, h.time);
		_spans += span;
		_worst = together ? Mathf.Min(_worst, good) : 0f;
		_straight = Mathf.Min(_straight, span / Mathf.Max(span, h.path));
		_shortest = Mathf.Min(_shortest, span);
		_both |= 1 << i;
		if (_share < PullAt) return;

		float q = _true / _spans;
		Tier = _worst >= 0.9f && _straight >= 0.8f && _shortest >= 1.2f && (_one || _both == 3) ? BondStruggle.PullTier.Perfect
			: q >= 0.7f ? BondStruggle.PullTier.Great : BondStruggle.PullTier.Good;
		Share = Mathf.Min(2.2f, _share);
		Hard = Smooth(quietSpeed, loudSpeed, _path / _time);   // over the whole pull: one slip of the thumb isn't loud
		Pulled = true;
		StartOver();
	}

	// Elbows squeeze together, ankles rub past each other: is the other hand going the way it should?
	bool Agrees(int i, Vector2 dir, float now)
	{
		if (_pair == Pair.Free) return true;
		ref Hand o = ref hands[1 - i];
		// The stroke of the other hand's that went with this one: the one it's on, unless that only just began.
		Vector2 going = o.lastAt > (hands[i].began + now) * 0.5f ? o.last : o.to - o.from;
		Vector2 should = _pair == Pair.Mirrored ? new Vector2(-dir.x, dir.y) : -dir;
		return Vector2.Dot(going, should) >= 0f;
	}

	// What her body reads: how hard the rope is stopping her, and where she is in the swing.
	void Body(float dt)
	{
		float strain = 0f, effort = 0f;
		for (int i = 0; i < 2; i++)
		{
			ref Hand h = ref hands[i];
			effort = Mathf.Max(effort, Mathf.Max(h.stick.magnitude, h.speed / 3f));
			strain = Mathf.Max(strain, Mathf.Max(h.stick.magnitude * (1f - h.give), 0.7f * Smooth(0.7f, 1f, h.at.magnitude)));
		}
		Strain = Mathf.Lerp(Strain, Working ? strain : 0f, 1f - Mathf.Exp(-dt / 0.1f));
		Effort = Mathf.Lerp(Effort, Working ? Mathf.Min(1f, effort) : 0f, 1f - Mathf.Exp(-dt / 0.12f));

		// One hand leads: the busier, and it hands over slowly.
		float l = hands[0].busy, r = hands[1].busy;
		_lead = Mathf.MoveTowards(_lead, r > l * 1.5f + 0.3f ? 1f : l > r * 1.2f ? 0f : _lead, dt / 0.4f);
		_carry *= Mathf.Exp(-dt / 0.2f);
		float swing = SwingNow() + _carry;
		for (_tapeLeft += dt; _tapeLeft >= Tape; _tapeLeft -= Tape) { _tapeAt = (_tapeAt + 1) % _tape.Length; _tape[_tapeAt] = swing; }
	}

	float SwingNow() => Mathf.Lerp(Along(0), Along(1), Mathf.SmoothStep(0f, 1f, _lead));

	// How far along its line that hand is, + to the right. The second hand of a pair goes the other way, so it's turned round.
	float Along(int i)
	{
		Vector2 d = Dir(hands[i].line);
		if (d.x < 0f) d = -d;
		return Vector2.Dot(hands[i].at, d) * (i == 1 && _pair != Pair.Free ? -1f : 1f);
	}

	// ---- Angles. A line has no front: 0 and 180 are the same. ------------------------

	float True(float off, float wide) => 1f - Smooth(trueWithin * wide, deadPast * wide, off);
	static float Off(Vector2 v, float line) => Between(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, line);
	static float Between(float a, float b) { float d = Mathf.Abs(Mathf.DeltaAngle(a, b)); return d > 90f ? 180f - d : d; }
	static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
	static float Smooth(float from, float to, float x) { x = Mathf.Clamp01((x - from) / (to - from)); return x * x * (3f - 2f * x); }
}
