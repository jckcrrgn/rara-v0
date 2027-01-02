using UnityEngine;
using Box = GuardBoxes.Box;

/// <summary>
/// Day 268: him, running at her. Jack: "he should rush over and she should get caught."
///
/// THE BRIEF: he wants his hands on her before she's out of that chair. Against him are the length of the room and his
/// own weight: he's big, and he wasn't planning to hurry. So he throws himself at it and his feet have to keep up with
/// him, and on the last stride he goes for her with both hands. What ends it is the dark.
///
/// HOW: his legs are straight boxes (GuardBoxes), so they swing from the hip, and get shorter as they come through. From
/// the camera that reads as a knee. A foot comes down with every step you hear (GuardSteps.Taken) and stays put
/// until he's past it.
///
/// GuardController owns one of these. It starts him off with Begin, says every frame how he's going, and ends it with Stop.
/// </summary>
[System.Serializable]
public class GuardRun
{
	[Tooltip("He leans into it (deg).")]
	[SerializeField] private float lean = 18f;
	[Tooltip("How far in front of him a foot comes down, and how far behind him it leaves the floor (m).")]
	[SerializeField] private Vector2 reach = new Vector2(0.30f, 0.48f);
	[Tooltip("How high he picks them up (m).")]
	[SerializeField] private float lift = 0.24f;
	[Tooltip("His hips go round with his legs, his shoulders the other way (deg).")]
	[SerializeField] private Vector2 twist = new Vector2(7f, 11f);
	[Tooltip("Up and down with every step (m).")]
	[SerializeField] private float bounce = 0.035f;
	[Tooltip("How far he leans when he's got her (deg).")]
	[SerializeField] private float grabLean = 26f;

	const float HipsAt = 0.74f, WaistAt = 0.92f, NeckAt = 1.53f;
	const float Sole = 0.055f;                                             // his ankle off the floor
	static readonly Vector3 Grab = new Vector3(0.17f, 1.10f, 0.78f);      // where his hands end up, from the middle of him

	float _go, _lean, _leaning, _hands;

	/// <summary>From standing.</summary>
	public void Begin() => _go = _lean = _leaning = _hands = 0f;

	/// <param name="taken">GuardSteps.Taken.</param>
	/// <param name="stride">How far this step takes him (m).</param>
	/// <param name="speed">m/s.</param>
	/// <param name="into">How hard he's leaning into it: below 0 he's taken aback, 1 he's running.</param>
	/// <param name="hasHer">He's close enough. Both hands.</param>
	public void Draw(GuardBoxes b, float taken, float stride, float speed, float into, bool hasHer, float dt)
	{
		if (b == null || !b.Ready) return;
		_hands = Mathf.MoveTowards(_hands, hasHer ? 1f : 0f, dt / 0.16f);
		float hands = Mathf.SmoothStep(0f, 1f, _hands);
		_go = Mathf.MoveTowards(_go, Mathf.Max(Mathf.Clamp01(speed / 2.6f), 0.55f * hands), dt / 0.14f);
		_lean = Mathf.SmoothDamp(_lean, hasHer ? grabLean : lean * into, ref _leaning, 0.08f, Mathf.Infinity, Mathf.Max(dt, 0.0001f));

		// Round and round: his right foot comes down on the even steps, his left on the odd ones.
		float turn = taken * Mathf.PI, down = Mathf.Clamp((reach.x + reach.y) * _go / (2f * Mathf.Max(0.1f, stride)), 0.28f, 0.6f);
		float round = Mathf.Cos(turn) * _go * (1f - hands);
		Vector3 mid = b.Mid;
		Vector3 hips = new Vector3(mid.x, HipsAt, mid.z), waist = new Vector3(mid.x, WaistAt, mid.z), neck = new Vector3(mid.x, NeckAt, mid.z);
		Quaternion hipsTurn = Quaternion.Euler(_lean * 0.4f, -twist.x * round, 0f);
		Quaternion chestTurn = Quaternion.Euler(_lean, twist.y * round, 0f);
		Quaternion headTurn = Quaternion.Euler(_lean * 0.55f, 0f, 0f);   // his eyes stay on her
		Vector3 hipsAt = hips + new Vector3(0f, -0.03f * _go - bounce * Mathf.Cos(2f * (turn - down * Mathf.PI)) * _go * (1f - hands), 0.0035f * _lean);
		Vector3 waistAt = hipsAt + hipsTurn * (waist - hips), neckAt = waistAt + chestTurn * (neck - waist);

		// --- his arms: one forward with the other leg, and then both of them at her ---
		var armR = new Limb(b.ShoulderR, b.HandR, waistAt + chestTurn * (b.ShoulderR - waist), chestTurn, 0.68f);
		var armL = new Limb(b.ShoulderL, b.HandL, waistAt + chestTurn * (b.ShoulderL - waist), chestTurn, 0.68f);
		armR.Reach(Vector3.Lerp(armR.Rest, Vector3.Lerp(armR.at + chestTurn * Pump(-Mathf.Cos(turn), -1f), mid + Grab, hands), Mathf.Max(_go, hands)));
		armL.Reach(Vector3.Lerp(armL.Rest, Vector3.Lerp(armL.at + chestTurn * Pump(Mathf.Cos(turn), 1f), mid + Vector3.Scale(Grab, new Vector3(-1f, 1f, 1f)), hands), Mathf.Max(_go, hands)));

		// --- his legs ---
		Vector3 hipR = new Vector3(b.AnkleR.x, HipsAt, b.AnkleR.z), hipL = new Vector3(b.AnkleL.x, HipsAt, b.AnkleL.z);
		var legR = new Limb(hipR, b.AnkleR + Vector3.up * Sole, hipsAt + hipsTurn * (hipR - hips), Quaternion.identity, 0.5f);
		var legL = new Limb(hipL, b.AnkleL + Vector3.up * Sole, hipsAt + hipsTurn * (hipL - hips), Quaternion.identity, 0.5f);
		Foot(taken * 0.5f, down, hands, out Vector3 stepR, out float toeR);
		Foot(taken * 0.5f + 0.5f, down, hands, out Vector3 stepL, out float toeL);
		Vector3 footR = legR.hand + stepR, footL = legL.hand + stepL;
		legR.Reach(footR);
		legL.Reach(footL);
		Quaternion solesR = Quaternion.Euler(toeR, 0f, 0f), solesL = Quaternion.Euler(toeL, 0f, 0f);

		for (int i = 0; i < b.Count; i++)
		{
			Vector3 p = b.At(i), n = b.Normal(i);
			switch (b.Of(i))
			{
				case Box.Hips: p = hipsAt + hipsTurn * (p - hips); n = hipsTurn * n; break;
				case Box.Chest: p = waistAt + chestTurn * (p - waist); n = chestTurn * n; break;
				case Box.Head: p = neckAt + headTurn * (p - neck); n = headTurn * n; break;
				case Box.ArmR: p = armR.Move(p); n = armR.turn * n; break;
				case Box.ArmL: p = armL.Move(p); n = armL.turn * n; break;
				case Box.HandR: p = armR.End + armR.turn * (p - b.HandR); n = armR.turn * n; break;
				case Box.HandL: p = armL.End + armL.turn * (p - b.HandL); n = armL.turn * n; break;
				case Box.LegR: p = legR.Move(p); n = legR.turn * n; break;
				case Box.LegL: p = legL.Move(p); n = legL.turn * n; break;
				case Box.FootR: p = footR + solesR * (p - legR.hand); n = solesR * n; break;
				case Box.FootL: p = footL + solesL * (p - legL.hand); n = solesL * n; break;
			}
			b.Put(i, p, n);
		}
		b.Draw();
		b.Show(true);
	}

	/// <summary>It's dark, or he's been put somewhere else. Back to the model as it is.</summary>
	public void Stop(GuardBoxes b) => b?.Show(false);

	/// <summary>Where a hand is from its shoulder, elbows bent: 1 out in front at chest height, -1 back by his hip.</summary>
	static Vector3 Pump(float swing, float inward) => new Vector3(
		inward * Mathf.Lerp(-0.02f, 0.09f, swing * 0.5f + 0.5f),
		-0.42f + 0.07f * swing + 0.05f * swing * swing,
		0.06f + 0.29f * swing);

	/// <summary>One foot, `round` times round (a whole number = it's just come down): how far it is from where it stands, and how far
	/// its toes point down (deg). On the floor for the first `down` of it, going back under him as fast as he goes forward.</summary>
	void Foot(float round, float down, float planted, out Vector3 at, out float toe)
	{
		round = Mathf.Repeat(round, 1f);
		float z, y;
		if (round < down)
		{
			float k = round / down, off = Mathf.Clamp01((k - 0.55f) / 0.45f);
			z = Mathf.Lerp(reach.x, -reach.y, k);
			toe = Mathf.Lerp(-16f, 0f, k / 0.25f) + 42f * off * off;       // heel, flat, toes
			y = 0.1f * off * off + 0.03f * Mathf.Clamp01(1f - k / 0.25f);
		}
		else
		{
			float k = (round - down) / (1f - down);
			// It trails on behind him for a moment before he can bring it through, and comes back a little before it lands.
			z = Hermite(-reach.y, reach.x, -0.9f, -0.5f, k);
			y = Mathf.Lerp(0.1f, 0.03f, k) + lift * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.75f));
			toe = Mathf.Lerp(42f, -16f, Mathf.SmoothStep(0f, 1f, k)) + 34f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.5f));
		}
		at = new Vector3(0f, y * (1f - planted), z) * _go;
		toe *= _go * (1f - planted);
	}

	static float Hermite(float a, float b, float outOf, float into, float t)
	{
		float t2 = t * t, t3 = t2 * t;
		return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * outOf + (3f * t2 - 2f * t3) * b + (t3 - t2) * into;
	}

	/// <summary>A straight box from a joint to whatever's on the end of it: it swings, and it's as long as it has to be.</summary>
	struct Limb
	{
		public readonly Vector3 joint, hand, at;
		public Quaternion turn;
		readonly Quaternion carried;
		readonly float shortest;
		float stretch;

		/// <param name="at">Where the joint is now.</param>
		/// <param name="carried">How what it hangs from has turned.</param>
		public Limb(Vector3 joint, Vector3 hand, Vector3 at, Quaternion carried, float shortest)
		{
			this.joint = joint; this.hand = hand; this.at = at; this.carried = carried; this.shortest = shortest;
			turn = carried;
			stretch = 1f;
		}

		Vector3 Hang => hand - joint;
		/// <summary>Where the end is if it just hangs there.</summary>
		public Vector3 Rest => at + carried * Hang;
		public Vector3 End => at + turn * (Hang * stretch);

		public void Reach(Vector3 to)
		{
			Vector3 d = to - at;
			stretch = Mathf.Clamp(d.magnitude / Hang.magnitude, shortest, 1.2f);
			turn = Quaternion.FromToRotation(carried * Hang, d) * carried;
		}

		public Vector3 Move(Vector3 p) => at + turn * GuardBoxes.Stretch(p - joint, Hang.normalized, stretch);
	}
}
