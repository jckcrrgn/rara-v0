using UnityEngine;

/// <summary>
/// One of Cassie's arms, for a layer that puts her hand somewhere: you say where her wrist goes, how her hand is turned
/// and which way her elbow points, and the rest of her arm follows.
///
/// Day 263 (CassieGagDriver), and its own file since Day 267: CassieStrikeDriver puts her hand on the chair's seat with it.
///
/// Call it from PostApply, when the rest of her is posed. In her left hand's own space her fingers run along +y, her palm
/// faces -x and her thumb is +z (her right hand's palm faces +x).
/// </summary>
public class CassieArm
{
	public readonly Transform up, lo, hand;
	/// <summary>1 = her left, -1 = her right.</summary>
	public readonly float side;

	// The avatar has them standing with her arms out. Turned from there, they never twist oddly.
	private readonly Quaternion _upOut, _loOut, _handOut;
	private readonly Vector3 _upAlong, _loAlong;
	private readonly float _a, _b;          // how long her upper arm and forearm are

	private float _twist, _roll, _swing;    // how the pose underneath has her upper arm and forearm turned, and her elbow swung (deg)
	private bool _pick = true;              // choose which way round those three go

	private CassieArm(Transform up, Transform lo, Transform hand, float side, Quaternion upOut, Quaternion loOut, Quaternion handOut)
	{
		this.up = up;
		this.lo = lo;
		this.hand = hand;
		this.side = side;
		_upOut = upOut;
		_loOut = loOut;
		_handOut = handOut;
		Vector3 e = lo.position - up.position, w = hand.position - lo.position;
		_a = e.magnitude;
		_b = w.magnitude;
		_upAlong = Quaternion.Inverse(up.rotation) * (e / Mathf.Max(1e-4f, _a));
		_loAlong = Quaternion.Inverse(lo.rotation) * (w / Mathf.Max(1e-4f, _b));
	}

	/// <summary>Null if her avatar doesn't have all of it.</summary>
	public static CassieArm Find(Animator animator, BondRopes ropes, bool left)
	{
		Transform up = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
		Transform lo = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
		Transform hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
		if (up == null || lo == null || hand == null) return null;
		if (!ropes.PartFrame(up, out Quaternion u) || !ropes.PartFrame(lo, out Quaternion l)
			|| !ropes.PartFrame(hand, out Quaternion h)) return null;
		var arm = new CassieArm(up, lo, hand, left ? 1f : -1f, Quaternion.Inverse(u) * up.rotation,
			Quaternion.Inverse(l) * lo.rotation, Quaternion.Inverse(h) * hand.rotation);
		return arm._a < 1e-4f || arm._b < 1e-4f ? null : arm;
	}

	/// <summary>A place or direction written for her left, on this side.</summary>
	public Vector3 Side(Vector3 v) => new Vector3(v.x * side, v.y, v.z);

	/// <summary>This hand with its fingers this way and its palm that way.</summary>
	public Quaternion Turned(Vector3 fingers, Vector3 palm) => Quaternion.LookRotation(Vector3.Cross(fingers, palm) * side, fingers);

	/// <summary>Puts her hand there: her wrist at `wrist`, her elbow towards `pole` and no lower than `low`.</summary>
	public void Put(Vector3 wrist, Quaternion turned, Vector3 pole, Quaternion chest, float low)
	{
		_pick = true;
		Solve(wrist, turned, pole, chest, low, out Quaternion u, out Quaternion l, out float palm);
		Bend(u, 0f, l, palm * 0.5f, turned);
	}

	/// <summary>Part of the way from the pose she's in to her hand being at `end`: `under` is how much of it is still the pose
	/// she's in, so at 1 it is that pose, to the degree. You say where her wrist is on the way (`wrist`, `turned`), and this
	/// takes her elbow, and the twist of her arm, over with it.</summary>
	public void Between(Vector3 wrist, Quaternion turned, Vector3 end, Quaternion endTurned, Vector3 endPole, Quaternion chest, float low, float under)
	{
		Quaternion wasTurned = hand.rotation, wasUp = up.rotation, wasLo = lo.rotation;
		Vector3 s = up.position, wasWrist = hand.position, wasElbow = lo.position;
		Solve(wasWrist, wasTurned, wasElbow - (s + wasWrist) * 0.5f, chest, float.NegativeInfinity,
			out Quaternion up0, out Quaternion lo0, out _);
		Solve(end, endTurned, endPole, chest, low, out Quaternion up1, out _, out float endPalm);
		float twist = TurnAbout(up0, wasUp, wasUp * _upAlong), roll = TurnAbout(lo0, wasLo, wasLo * _loAlong);
		_twist = Along(_pick ? 0f : _twist, twist);
		_roll = Along(_pick ? endPalm * 0.5f : _roll, roll);

		// Both elbows brought round to where her hand is now, then from the one to the other.
		Vector3 n = (wrist - s).normalized;
		Vector3 from = Elbow(s, end, s + up1 * _upAlong * _a, n);
		_swing = Along(_pick ? 0f : _swing, Vector3.SignedAngle(from, Elbow(s, wasWrist, wasElbow, n), n));
		_pick = false;
		Solve(wrist, turned, Quaternion.AngleAxis(_swing * under, n) * from, chest,
			Mathf.Lerp(low, Mathf.Min(low, wasElbow.y), under), out Quaternion u, out Quaternion l, out _);
		Bend(u, _twist * under, l, Mathf.Lerp(endPalm * 0.5f, _roll, under), turned);
	}

	/// <summary>The same, when you also say which way her elbow points on the way (`pole`), and her hand turns on her wrist as it
	/// goes: how it's turned is only given for the end (Day 267, CassieHandsDriver).</summary>
	public void Bring(Vector3 wrist, Vector3 pole, Vector3 end, Quaternion endTurned, Vector3 endPole, Quaternion chest, float under)
	{
		const float noFloor = float.NegativeInfinity;
		Quaternion wasTurned = hand.rotation, wasUp = up.rotation, wasLo = lo.rotation;
		Solve(hand.position, wasTurned, lo.position - (up.position + hand.position) * 0.5f, chest, noFloor, out Quaternion up0, out Quaternion lo0, out _);
		Solve(end, endTurned, endPole, chest, noFloor, out _, out Quaternion lo1, out float endPalm);
		_twist = Along(_pick ? 0f : _twist, TurnAbout(up0, wasUp, wasUp * _upAlong));
		_roll = Along(_pick ? endPalm * 0.5f : _roll, TurnAbout(lo0, wasLo, wasLo * _loAlong));
		_pick = false;

		Quaternion on0 = Quaternion.Inverse(Straight(lo0)) * wasTurned, on1 = Quaternion.Inverse(Straight(lo1)) * endTurned;
		Solve(wrist, endTurned, pole, chest, noFloor, out Quaternion u, out Quaternion l, out _);
		Bend(u, _twist * under, l, Mathf.Lerp(endPalm * 0.5f, _roll, under), Straight(l) * Quaternion.Slerp(on1, on0, under));
	}

	/// <summary>Her hand when it's straight on from her forearm, the way it is with her arms out.</summary>
	private Quaternion Straight(Quaternion lower) => lower * Quaternion.Inverse(_loOut) * _handOut;

	/// <summary>Which way her elbow goes from the line shoulder to wrist, brought round with her arm to where her
	/// hand is that way (`n`) instead.</summary>
	private static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 elbow, Vector3 n)
	{
		Vector3 was = (wrist - shoulder).normalized;
		return Quaternion.FromToRotation(was, n) * Vector3.ProjectOnPlane(elbow - shoulder, was);
	}

	/// <summary>How she'd bend her arm to bring her wrist there, with her hand turned like that, her elbow towards `pole` and no
	/// lower than `low`. `palm` is how far her hand is turned about her forearm (deg): turning her palm is her forearm's
	/// work, so half of it shows at her wrist and half at her elbow.</summary>
	private void Solve(Vector3 at, Quaternion turned, Vector3 pole, Quaternion chest, float low, out Quaternion upper, out Quaternion lower, out float palm)
	{
		Vector3 s = up.position, to = at - s;
		float d = Mathf.Clamp(to.magnitude, Mathf.Abs(_a - _b) + 1e-3f, (_a + _b) * 0.9995f);
		Vector3 n = to.normalized, side = Vector3.ProjectOnPlane(pole, n);
		if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(chest * Vector3.down, n);
		side = side.normalized;
		float along = (_a * _a - _b * _b + d * d) / (2f * d), off = Mathf.Sqrt(Mathf.Max(0f, _a * _a - along * along));

		// Lying on the floor: her elbow rests on it, not in it.
		Vector3 above = Vector3.ProjectOnPlane(Vector3.up, n);
		float steep = above.magnitude, need = (low - s.y - n.y * along) / Mathf.Max(1e-4f, off * steep);
		if (steep > 1e-3f && Vector3.Dot(side, above) < need * steep)
		{
			above /= steep;
			need = Mathf.Min(1f, need);
			Vector3 across = Vector3.ProjectOnPlane(side, above);
			if (across.sqrMagnitude < 1e-8f) across = Vector3.Cross(n, above);
			side = above * need + across.normalized * Mathf.Sqrt(1f - need * need);
		}
		Vector3 elbow = s + n * along + side * off, wrist = s + n * d;

		// Her elbow is a hinge: with her arm straight out it bends forward. So her upper arm turns to put that
		// bend where the elbow has to go, and nothing twists there.
		Vector3 bend = Vector3.ProjectOnPlane(wrist - elbow, elbow - s);
		Quaternion straight = Quaternion.LookRotation(_upOut * _upAlong, Vector3.forward);
		upper = (bend.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(elbow - s, bend) : chest * straight)
			* Quaternion.Inverse(straight) * _upOut;
		lower = upper * Quaternion.Inverse(_upOut) * _loOut;
		lower = Quaternion.FromToRotation(lower * _loAlong, wrist - elbow) * lower;
		palm = TurnAbout(Straight(lower), turned, (wrist - elbow).normalized);
	}

	private void Bend(Quaternion upper, float twist, Quaternion lower, float roll, Quaternion turned)
	{
		up.rotation = Quaternion.AngleAxis(twist, upper * _upAlong) * upper;
		lo.rotation = Quaternion.AngleAxis(roll, lower * _loAlong) * lower;
		hand.rotation = turned;
	}

	/// <summary>How far `b` is turned from `a` about `axis` (deg, the short way).</summary>
	private static float TurnAbout(Quaternion a, Quaternion b, Vector3 axis)
	{
		Quaternion q = b * Quaternion.Inverse(a);
		return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.x * axis.x + q.y * axis.y + q.z * axis.z, q.w) * Mathf.Rad2Deg);
	}

	/// <summary>The angle `now`, counted the way round that's nearest to `last`, so it never jumps a whole turn.</summary>
	private static float Along(float last, float now) => last + Mathf.DeltaAngle(last, now);
}
