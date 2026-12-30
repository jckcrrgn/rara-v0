using UnityEngine;

/// <summary>
/// Day 263, PROTOTYPE (Jack): feel for the give. Another way to struggle, next to the beat, behind
/// BondStruggle.feelForTheGive. If the beat wins the Jan 2 review, delete this file and what calls it.
///
/// THE IDEA (Jack, after Skyrim's lockpicking): feel around for the spot on each stick where the rope
/// gives, then rub back and forth there to wear the bond down. "I'm a simulationist trying to capture
/// the feel of escaping when tied up."
///
/// DAY 265, version 2, in his words: "Instead of sweeping back and forth on a sweet spot that cuts across
/// the whole thumbstick, I want it to be a randomized point along the edge of each thumbstick, and rubbing
/// back and forth (i.e. if the sweet spot is at 90 degrees, rubbing from 85 degrees to 95 and back to 85
/// would constitute a successful struggle, one that finds purchase)... Perhaps crossing both thumbsticks'
/// sweet spots simultaneously constitutes a perfect."
///
/// DAY 265, version 3. The sticks used to move her directly, and it stopped reading "as a woman struggling
/// against bonds". So now they don't: "as the player settles into the groove of finding and working the sweet
/// spots, Cass settles into the good-looking animations... like it's a reward in itself. That could be our
/// positive feedback." That's Groove. CassieStruggleDriver turns it into her.
///
/// DAY 265, version 4: "there's promise there, but it feels opaque... it was unclear to me what was making noise
/// or arousing suspicion, and I usually got caught. I also don't think I ever got a perfect struggle." So there's
/// one rule for noise, you can hear it, and he answers. And nothing to hold: "Holding RT in addition to moving
/// the sticks is too much of a strain."
///
/// HOW IT PLAYS
/// ------------
/// The two sticks are her two hands. Each has one spot on its rim where the rope gives. Nothing on screen shows
/// it. Push a stick out and roll it round: near the spot the pad purrs in that hand and she tries the rope a bit
/// harder. (LT held, the sticks are the chair's: left moves it, right rocks it.)
///
/// A RUB is the stick crossing its spot, there or back, without having come from far off. Rolling on past
/// is only feeling for it, and free. Two rubs with each hand make a pull. Both sticks crossing their spots
/// at the same moment, every time, make it a Perfect: the rope gives, out loud, and she goes further into it.
/// Enough pulls slip the bond a notch: the rope jumps, she looks round at it, and the spots have moved.
///
/// THE GROOVE is a second or two of good rubs. She puts her head down and the whole of her works at it. It
/// goes when the rubs stop, so find the next spot quickly and she never loses it.
///
/// SPEED IS NOISE, and nothing else is. Slow is close to silent. Quick wears the rope faster and carries to him,
/// on the spot or off it. Go faster than she can get away with and the creak turns to a squeal (BondStruggle.TooFast):
/// what you hear is what he knows. Outside, his steps stop. Ease off and he walks on. Keep it up and he calls out,
/// then he comes. With him close and looking, only slow will do. Scrubbing hard at dead rope makes it bite, too.
///
/// Each bond goes its own way. Wrists: a spot for each hand. Elbows: she squeezes them together, so the
/// spots mirror. Ankles: they rub past each other, so the spots are opposite. Find one and you know the
/// other. The mouse is both hands at once: one spot, and it works like a dial. A Perfect there is keeping
/// the rub close round it.
///
/// This class only knows sticks and rope. BondStruggle turns what comes out into pulls (gain, noise,
/// tiers, him), so everything that listens to the beat hears these the same way.
/// </summary>
[System.Serializable]
public class BondFeel
{
	[Header("Finding it (degrees round the stick's edge)")]
	[Tooltip("This close to the spot is dead on. A rub that starts from here counts in full.")]
	[Range(5f, 40f)] public float trueWithin = 12f;
	[Tooltip("This far from it, it's dead rope. In between, the pad's purr tells you you're getting warmer.")]
	[Range(25f, 120f)] public float deadPast = 50f;
	[Tooltip("The bond slips a notch each time this much of it wears away, and the spots move.")]
	[Range(0.05f, 1f)] public float notch = 0.2f;
	[Tooltip("They move at least this far when it slips.")]
	[Range(10f, 170f)] public float spotMoves = 70f;

	[Header("Rubbing")]
	[Tooltip("Day 265: a stick pushed out this far is a hand on the rope. There's no button to hold.")]
	[Range(0.1f, 0.7f)] public float takeHold = 0.35f;
	[Tooltip("The stick has to be out this far to be on the rope. 1 = its edge.")]
	[Range(0.3f, 0.95f)] public float rim = 0.7f;
	[Tooltip("A rub has to start at least this far to one side of the spot (degrees), or it's only a shaky thumb.")]
	[Range(1f, 10f)] public float shortRub = 3f;
	[Tooltip("Both sticks cross their spots within this of each other, as a share of the time a rub takes: together.")]
	[Range(0.05f, 0.5f)] public float together = 0.3f;
	[Tooltip("What a pull is worth next to one on the beat. Lower = longer on every notch.")]
	[Range(0.1f, 1.5f)] public float wear = 1f;
	[Tooltip("The mouse: how far one pixel moves the stick (1 = from its middle to its edge).")]
	public float mouseReach = 0.008f;

	// Day 265, version 4. New names, so numbers saved in the scene for the old rule don't carry over.
	[Header("Speed is noise (rubs a second, each hand. There and back is two)")]
	[Tooltip("Up to here she's as quiet as she gets.")]
	public float quietPace = 3.2f;
	[Tooltip("From here on she's as loud as she gets.")]
	public float loudPace = 8f;
	[Tooltip("The noise she makes in a second, at her quietest and at her loudest. It fades at 0.1 a second " +
		"(BondStruggle.noiseDecay), so somewhere in between is the pace she can keep up all night. Past that the " +
		"creak is a squeal: it's adding up, and he'll hear it.")]
	public Vector2 noiseASecond = new Vector2(0.02f, 0.22f);
	[Tooltip("With him close and looking, how hard she can go (0 = quietPace, 1 = loudPace) before he sees it.")]
	[Range(0f, 1f)] public float seenPast = 0.1f;

	[Header("Scrubbing at dead rope")]
	[Tooltip("Quicker than this, with nothing giving, is hauling. Slower is only feeling for it.")]
	public float haulRate = 4f;
	[Tooltip("This many close together and the rope bites: she grunts, and it tightens.")]
	public float biteAfter = 8f;
	[Range(0f, 0.2f)] public float haulTightens = 0.02f;
	[Tooltip("The noise of that, on top of the scrubbing.")]
	public float biteNoise = 0.1f;

	[Header("The groove: how soon she's in it")]
	[Tooltip("Seconds of good rubs, both hands, before she's all the way in. Both crossing at once is half " +
		"as quick again; one hand alone takes twice as long.")]
	[Range(0.3f, 5f)] public float grooveIn = 1.6f;
	[Tooltip("Seconds for it to go while you're feeling for the next spot. Find it sooner and she never stops. " +
		"With the sticks still, it goes in a third of that. (Was grooveOut, 2.2: she'd come right out of it at " +
		"nearly every new spot.)")]
	[Range(0.3f, 8f)] public float grooveLasts = 3.2f;

	[Header("What you feel and hear")]
	[Tooltip("The pad's shake on the spot. 0 = none.")]
	[Range(0f, 1f)] public float rumble = 0.55f;
	[Tooltip("The rope creaking as it stops her, and the chair as her weight goes over. Quieter when she's " +
		"only trying it, or going gently: it's what he'd hear.")]
	[Range(0f, 1f)] public float ropeVolume = 0.8f;
	[Range(0f, 1f)] public float chairVolume = 0.6f;
	[Tooltip("The rope squealing: she's going faster than she can get away with.")]
	[Range(0f, 1f)] public float squealVolume = 0.7f;
	[Tooltip("A Perfect: the rope gives, with the sound it has on the beat, and climbs with the streak.")]
	[Range(0f, 1f)] public float givesVolume = 0.8f;
	[Tooltip("Pulls come fast here. Seconds between one Perfect you hear and the next.")]
	[Range(0f, 3f)] public float givesEvery = 0.9f;
	[Tooltip("Empty = the ones in Resources/BondFeel.")]
	public AudioClip[] ropeCreaks, chairCreaks, squeals;

	/// <summary>How a bond's two hands go together.</summary>
	public enum Pair { Free, Mirrored, Opposite }

	// ---- This frame, for BondStruggle -------------------------------------------------

	/// <summary>Good rubs just added up to a pull.</summary>
	public bool Pulled { get; private set; }
	/// <summary>How much of a pull it was. 1 = two rubs with each hand, dead on.</summary>
	public float Share { get; private set; }
	public BondStruggle.PullTier Tier { get; private set; }
	/// <summary>She scrubbed at dead rope once too often.</summary>
	public bool Hauled { get; private set; }

	// ---- For her body and the pad -----------------------------------------------------

	/// <summary>Her hands are on the rope.</summary>
	public bool Working { get; private set; }
	/// <summary>And going back and forth, on the spot or off it.</summary>
	public bool Rubbing { get; private set; }
	/// <summary>How far into it she is, 0 (feeling for it) to 1: goes up with every good rub, and goes when they stop.</summary>
	public float Groove { get; private set; }
	/// <summary>How fast she's rubbing just now, 0 (as quiet as it gets) to 1 (as loud), wherever she's doing it.</summary>
	public float Pace { get; private set; }
	/// <summary>How close to giving, 0 to 1, whichever hand is closer.</summary>
	public float Warm { get; private set; }
	/// <summary>How much the rope gives where that hand is pushing, 0 (dead) to 1. 0 = left stick.</summary>
	public float Give(int hand) => hands[hand].give;
	/// <summary>For the F1 readout: where that stick is, and the spot it's looking for (degrees, 0 = right, 90 = up).</summary>
	public Vector2 Stick(int hand) => hands[hand].stick;
	public float SpotNow(int hand) => hands[hand].spot;
	/// <summary>The purr in that hand, 0..1: soft as she leans near the spot, more as she rubs there, and a
	/// tick each time she crosses it.</summary>
	public float Purr(int hand)
	{
		if (!Working) return 0f;
		ref Hand h = ref hands[hand];
		float lean = 0.3f * Smooth(0.4f, rim, h.stick.magnitude), rub = 0.8f * Mathf.Clamp01(h.speed / Brisk);
		return Mathf.Max(_thump, Mathf.Max(h.tick, h.give * h.give * Mathf.Max(lean, rub)));
	}

	// ---- State ------------------------------------------------------------------------

	struct Hand
	{
		public Vector2 stick;          // raw, this frame
		public float spot;             // where the rope gives for this hand (deg)
		public bool on;                // out at the edge
		public float off;              // how far round from the spot (deg, + = anticlockwise), counted on past 180
		public float from, far;        // where this rub started, and the furthest it's got
		public int way;                // which way it's going, +1 or -1. 0 = not moved yet
		public float began, farAt;     // when it started, and when it got that far
		public bool crossed;           // it's been over the spot
		public bool whole;             // it started from a turn, so how long it takes means something
		public float crossAt, took;    // the last time it crossed, and how long that rub took
		public float rate, rateUntil, last;   // rubs a second, on the spot or off it, how long that holds without another, and how long the last one took
		public float speed, give, tick;   // eased
	}

	const float Turn = 5f;             // the stick has turned back when it's come this far the other way (deg). Less is only a shaky thumb
	const int PerPull = 4;             // rubs in a pull: two with each hand
	const float Brisk = 3f;            // stick lengths a second: an ordinary brisk rub

	readonly Hand[] hands = new Hand[2];
	float[] _spotL = new float[0], _spotR = new float[0];   // per bond, degrees. NaN = not tied yet
	int _bond = -1;
	bool _one;
	float _share, _good, _worst = 1f;  // the pull so far
	int _rubs, _both, _paired;         // rubs in it, which hands, and how many came with the other hand's
	float _haul, _calmUntil, _thump, _thumpAgain, _freshUntil;
	float _took, _hunted;              // this notch: seconds at it, and how many of those with nothing giving
	int _hits, _pairs, _hauls;
	Vector2 _mouse;

	// ---- The rope ---------------------------------------------------------------------

	/// <summary>That bond's spot for that hand (degrees round the stick: 0 = right, 90 = up).</summary>
	public float Spot(int bond, int hand) => bond >= 0 && bond < _spotL.Length ? (hand == 0 ? _spotL[bond] : _spotR[bond]) : 0f;

	/// <summary>He's had his hands on it, or it has slipped: the give is somewhere else now. -1 = every bond.</summary>
	public void Retie(int bond)
	{
		for (int i = 0; i < _spotL.Length; i++)
			if (bond < 0 || i == bond) _spotL[i] = float.NaN;
		StartOver();
		NewNotch();
		_haul = 0f;
	}

	/// <summary>The bond slips a notch. The spots move, and she gets a moment to find them again.</summary>
	public void Slip(int bond, Pair pair, float now)
	{
		Tie(bond, pair, Spot(bond, 0), Spot(bond, 1));
		StartOver();
		NewNotch();
		_haul = 0f;
		_calmUntil = now + 0.8f;
		_thump = 1f;
		_freshUntil = now + 0.4f;
	}

	/// <summary>The rope gave: she feels it in both hands, twice.</summary>
	public void Gave(float now)
	{
		_thump = 1f;
		_thumpAgain = now + 0.15f;
	}

	void Tie(int bond, Pair pair, float notL, float notR)
	{
		_spotL[bond] = Pick(notL);
		_spotR[bond] = pair == Pair.Mirrored ? Mathf.Repeat(180f - _spotL[bond], 360f)
			: pair == Pair.Opposite ? Mathf.Repeat(_spotL[bond] + 180f, 360f) : Pick(notR);
	}

	// Anywhere on the rim, at least spotMoves from where it was.
	float Pick(float not) => float.IsNaN(not) ? Random.Range(0f, 360f)
		: Mathf.Repeat(not + Random.Range(spotMoves, 360f - spotMoves), 360f);

	/// <summary>How this notch went, for the log (Jan 2: is the finding too easy, too hard, or the good part?).</summary>
	public string Tally() => $"{_took:F1} s, {_hunted:F1} of them feeling for it, {_hits} rubs on the spot, {_pairs} with both hands at once, {_hauls} bites";

	// The next pull starts from nothing.
	void StartOver()
	{
		_share = _good = 0f;
		_worst = 1f;
		_rubs = _both = _paired = 0;
	}

	void NewNotch()
	{
		_took = _hunted = 0f;
		_hits = _pairs = _hauls = 0;
	}

	// ---- Every frame ------------------------------------------------------------------

	/// <summary>The mouse as a stick: always out at the edge, and moving it turns it round like a dial. It stays
	/// where it was left.</summary>
	public Vector2 Mouse(Vector2 pixels)
	{
		Vector2 p = _mouse + pixels * mouseReach;
		if (p.sqrMagnitude > 1e-4f) _mouse = p.normalized;
		return _mouse;
	}

	/// <summary>Her hands are off the rope: everything eases back to rest.</summary>
	public void Rest(float dt)
	{
		Pulled = Hauled = false;
		if (dt <= 0f) return;
		Working = Rubbing = false;
		_haul = _thump = _thumpAgain = 0f;
		for (int i = 0; i < 2; i++)
		{
			ref Hand h = ref hands[i];
			h.stick = Vector2.zero;
			h.on = false;
			h.speed = h.tick = h.rate = h.rateUntil = h.last = 0f;
			h.give = Mathf.MoveTowards(h.give, 0f, dt / 0.2f);
		}
		Groove = Mathf.MoveTowards(Groove, 0f, dt / 0.6f);
		Settle(0f, 0f, dt);
	}

	/// <summary>Her hands are on the rope. `tool`: something sharp is doing the work, and this is where it wants each stick
	/// (degrees). `one`: a single pointer for both hands (the mouse).</summary>
	public void Tick(int bond, Pair pair, Vector2? tool, bool one, Vector2 left, Vector2 right, float now, float dt)
	{
		Pulled = Hauled = false;
		if (dt <= 0f) return;
		if (bond >= _spotL.Length)
		{
			int was = _spotL.Length;
			System.Array.Resize(ref _spotL, bond + 1);
			System.Array.Resize(ref _spotR, bond + 1);
			for (int i = was; i <= bond; i++) _spotL[i] = float.NaN;
		}
		if (float.IsNaN(_spotL[bond])) Tie(bond, pair, float.NaN, float.NaN);
		if (!Working || bond != _bond || one != _one)
		{
			StartOver();
			_calmUntil = now + 0.3f;
			for (int i = 0; i < 2; i++) { hands[i].on = false; hands[i].crossAt = -9f; hands[i].stick = i == 0 ? left : right; }
		}
		if (bond != _bond) NewNotch();
		_bond = bond; _one = one;
		Working = true;
		_haul = Mathf.MoveTowards(_haul, 0f, dt / 0.6f);
		_thump = Mathf.MoveTowards(_thump, 0f, dt / (_thumpAgain > 0f ? 0.1f : 0.18f));
		if (_thumpAgain > 0f && now >= _thumpAgain) { _thump = 1f; _thumpAgain = 0f; }

		float l = tool.HasValue ? tool.Value.x : _spotL[bond], r = tool.HasValue ? tool.Value.y : _spotR[bond];
		if (one)
		{
			// The other hand does what this one does, the way that bond goes.
			r = pair == Pair.Mirrored ? 180f - l : pair == Pair.Opposite ? l + 180f : l;
			right = pair == Pair.Mirrored ? new Vector2(-left.x, left.y) : pair == Pair.Opposite ? -left : left;
		}
		Move(0, left, l, now, dt);
		Move(1, right, r, now, dt);
		bool fresh = now <= _freshUntil;
		float moving = Mathf.Clamp01(Mathf.Max(hands[0].speed, hands[1].speed));
		if (!fresh) Groove = Mathf.MoveTowards(Groove, 0f, dt / Mathf.Max(0.05f, grooveLasts * Mathf.Lerp(0.33f, 1f, moving)));
		float rate = Mathf.Max(RateOf(0, now), RateOf(1, now));
		Rubbing = rate > 0f;
		Settle(rate, Mathf.Max(hands[0].give, hands[1].give), dt);
		_took += dt;
		if (Mathf.Max(hands[0].give, hands[1].give) < 0.5f) _hunted += dt;
	}

	void Move(int i, Vector2 p, float spot, float now, float dt)
	{
		ref Hand h = ref hands[i];
		float r = p.magnitude, v = (p - h.stick).magnitude / dt;
		if (h.spot != spot) { h.spot = spot; h.on = false; }   // it moved: whatever she was in the middle of isn't a rub now
		h.stick = p;
		h.speed = Mathf.Lerp(h.speed, v, 1f - Mathf.Exp(-dt / 0.07f));
		h.tick = Mathf.MoveTowards(h.tick, 0f, dt / 0.07f);

		float at = r > 0.01f ? Mathf.DeltaAngle(spot, Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg) : 180f;   // this side of the spot, or that
		float feels = Smooth(0.4f, rim, r) * True(at);
		h.give = Mathf.Lerp(h.give, feels, 1f - Mathf.Exp(-dt / 0.05f));

		// Out at the edge or not. Coming off it (the stick springs back when she lets go) ends the rub.
		if (h.on ? r < rim - 0.15f : r < rim) { h.on = false; return; }
		if (!h.on)
		{
			h.on = true;
			h.off = h.from = h.far = at;
			h.way = 0;
			h.began = h.farAt = now;
			h.crossed = h.whole = false;
			return;
		}
		float step = Mathf.DeltaAngle(h.off, at), was = h.off;
		h.off += step;
		if (h.way == 0)
		{
			if (Mathf.Abs(h.off - h.from) < Turn) return;
			h.way = h.off > h.from ? 1 : -1;
			h.far = h.off;
			h.farAt = now;
			if (h.from * h.off < 0f) Cross(i, now);   // it set off a hair from the spot
			return;
		}
		if ((h.off - h.far) * h.way > 0f)
		{
			h.far = h.off;
			h.farAt = now;
			// Over the spot: once a rub. (h.off is counted on past 180, so only the near side of the stick is 0.)
			if (!h.crossed && was * h.off <= 0f && Mathf.Abs(was) < 90f) Cross(i, now);
		}
		else if ((h.far - h.off) * h.way > Turn)
		{
			// She's turned back: that was a rub, on the spot or off it, and the next one starts from where it ended.
			if (h.whole) Rub(ref h, h.farAt - h.began, now);
			if (!h.crossed && (i == 0 || !_one)) Dead(ref h, now);
			h.from = h.far;
			while (h.from > 180f) { h.from -= 360f; h.off -= 360f; }
			while (h.from < -180f) { h.from += 360f; h.off += 360f; }
			h.far = h.off;
			h.way = -h.way;
			h.began = h.farAt;
			h.farAt = now;
			h.crossed = false;
			h.whole = true;
			if (h.from * h.off < 0f) Cross(i, now);   // she turned right on top of it
		}
	}

	// The stick goes over its spot. What it's worth depends on where the rub started: from close by it's a rub,
	// from far round it's her going past.
	void Cross(int i, float now)
	{
		ref Hand h = ref hands[i];
		h.crossed = true;
		if (Mathf.Abs(h.from) < shortRub) return;
		float good = True(h.from);
		if (good < 0.1f) return;
		h.tick = Mathf.Max(h.tick, 0.7f * good);
		if (i == 1 && _one) return;   // the other hand is only following

		// A rub is from one crossing to the next. The first one, all there is to go on is the way in: half of it.
		bool first = h.crossAt <= now - 1.5f;
		float took = Mathf.Clamp(first ? 2f * (now - h.began) : now - h.crossAt, 0.02f, 1.5f);
		h.took = took;
		h.crossAt = now;
		_rubs += _one ? 2 : 1;
		_share += good * (_one ? 2f : 1f) / PerPull;
		_good += good;
		_worst = Mathf.Min(_worst, good);
		_both |= _one ? 3 : 1 << i;
		_hits++;

		// Did the other stick just cross its own?
		ref Hand o = ref hands[1 - i];
		bool both = !_one && now - o.crossAt <= Mathf.Max(0.05f, together * Mathf.Max(took, o.took));
		if (_one) _paired += 2;
		else if (both)
		{
			_paired += 2;
			_pairs++;
			h.tick = o.tick = 1f;     // both hands at once: she feels that
		}

		// Every good rub puts her further into it, by how long it took: gentle and steady gets there as soon as quick.
		Groove = Mathf.Min(1f, Groove + good * took * (_one ? 1f : both ? 1f : 0.5f) / Mathf.Max(0.05f, grooveIn));
		_freshUntil = now + Mathf.Clamp(1.6f * took, 0.3f, 1f);
		if (_rubs < PerPull) return;

		float n = _one ? _rubs / 2 : _rubs;
		Tier = _both != 3 ? BondStruggle.PullTier.Good                       // one hand's work
			: _paired >= PerPull && _worst >= (_one ? 0.9f : 0.6f) ? BondStruggle.PullTier.Perfect   // both at once. The mouse: close round the spot
			: _good / n >= 0.75f ? BondStruggle.PullTier.Great : BondStruggle.PullTier.Good;
		Share = _share;
		Pulled = true;
		StartOver();
	}

	// How fast she's going: from one turn to the next, there and back together.
	void Rub(ref Hand h, float took, float now)
	{
		float each = h.last > 0f && now <= h.rateUntil ? 0.5f * (h.last + took) : took;
		h.rate = 1f / Mathf.Max(0.02f, each);
		h.rateUntil = now + Mathf.Clamp(1.6f * Mathf.Max(each, took), 0.3f, 1f);
		h.last = took;
	}
	float RateOf(int i, float now) => now <= hands[i].rateUntil ? hands[i].rate : 0f;

	// Back and forth where nothing gives. Slow, she's only trying it. Hard and fast, the rope bites.
	void Dead(ref Hand h, float now)
	{
		float span = Mathf.Abs(h.far - h.from);
		if (span < 8f || span > 150f || Mathf.Max(True(h.from), True(h.far)) >= 0.1f) return;
		if ((now - h.began) * haulRate > 1f || now < _calmUntil) return;
		_haul += _one ? 2f : 1f;
		if (_haul < biteAfter) return;
		Hauled = true;
		_hauls++;
		StartOver();
		_haul = 0f;
		_calmUntil = now + 0.6f;
	}

	// What her body and he go by, eased: rubs a second, and how close to giving.
	void Settle(float rate, float warm, float dt)
	{
		Pace = Mathf.Lerp(Pace, Smooth(quietPace, loudPace, rate), 1f - Mathf.Exp(-dt / 0.3f));
		Warm = Mathf.Lerp(Warm, warm, 1f - Mathf.Exp(-dt / 0.15f));
	}

	// ---- Angles -----------------------------------------------------------------------

	float True(float off) => 1f - Smooth(trueWithin, deadPast, Mathf.Abs(off));
	static float Smooth(float from, float to, float x) { x = Mathf.Clamp01((x - from) / (to - from)); return x * x * (3f - 2f * x); }
}
