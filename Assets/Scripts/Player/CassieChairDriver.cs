using UnityEngine;
using Act = ChairRestraint.Act;
using Part = ChairRestraint.Part;

/// <summary>
/// Day 267 (Jack): her body when she moves the chair. Before this the chair moved, and she sat in it.
///
/// HIS BRIEFS (in full in Design/day255-chair-animation-briefs.md):
///   Scoot   Her ankles are tied together. She braces them on the ground in front of her and pushes the chair backwards,
///           then replants her feet near the base of the chair. Caught once, they're tied to the chair's leg as well, and
///           she can only push against the ground little by little.
///   Hop     She wants to hop the chair forwards, but she's tied to it. She gathers herself and heaves her weight up and forwards.
///   Tip     She wants to tip the chair, but she's tied to it. She heaves herself to the side.
///   Inch    On the ground, still tied to the chair, she heaves to inch along.
///
/// HOW: ChairRestraint moves the chair, and says what she's in the middle of (Doing, At, Through). This makes it her doing.
/// Each part of a move is a pose (the table below), and she springs to it, so a heave overshoots and a landing goes through
/// her. Her feet aren't sprung: they step, and once they're planted they stay on their spot on the floor while the chair
/// moves, and her legs bend to fit.
///
/// It goes on top of the rest of her (her struggle, her breathing, where she's looking), after CassieHandsDriver has pinned
/// her pelvis and CassieLegsDriver has moved her legs. With nothing going on it does nothing at all.
///
/// Visual only: her weight, the chair's physics and its box don't know about any of it. ChairRestraint puts this on her when
/// the level starts. To keep numbers you've tuned in Play: Copy Component, stop, and Paste Component As New on Cassie_D136.
/// </summary>
public class CassieChairDriver : CassieRigLayer
{
	[Header("References (empty = found)")]
	[SerializeField] private PlayerController player;
	[SerializeField] private ChairRestraint chair;
	[SerializeField] private BondStruggle struggle;
	[SerializeField] private CassieStruggleDriver torso;
	[SerializeField] private CassieLegsDriver legs;
	[Tooltip("The chair you see. It tips a few degrees with her as she pushes, heaves and lands. Empty = the Player's child called Chair.")]
	[SerializeField] private Transform chairMesh;

	[Header("How much of each (1 = as built, 0 = she sits still for it)")]
	[Range(0f, 1.5f)] [SerializeField] private float scoot = 1f;
	[Range(0f, 1.5f)] [SerializeField] private float hop = 1f;
	[Range(0f, 1.5f)] [SerializeField] private float turn = 1f;
	[Range(0f, 1.5f)] [SerializeField] private float tip = 1f;
	[Range(0f, 1.5f)] [SerializeField] private float inch = 1f;
	[Tooltip("How much of it is left while her hands are out and busy with a knot.")]
	[Range(0f, 1f)] [SerializeField] private float handsOut = 0.35f;

	// ---- The poses -----------------------------------------------------------------------

	/// <summary>How she sits, from how she sits at rest. Degrees and metres; to the side means to her right.</summary>
	private struct Pose
	{
		public Vector3 back;   // folded forward, turned, leaning over to the side
		public Vector3 head;   // the same, on top of her back
		public Vector3 hips;   // to the side, up, forward
		public Vector3 chair;  // x: how far it tips forward over its front legs (less than 0: back over its back ones), with her in it
							   // y: her knees, to the side
	}

	private static Pose P(float fold = 0f, float twist = 0f, float lean = 0f, float nod = 0f, float look = 0f, float cock = 0f,
		float side = 0f, float up = 0f, float ahead = 0f, float chair = 0f, float knees = 0f) => new Pose
	{
		back = new Vector3(fold, twist, lean), head = new Vector3(nod, look, cock),
		hips = new Vector3(side, up, ahead), chair = new Vector3(chair, knees, 0f),
	};

	static readonly Pose Rest = P();

	// Back, her feet free of the chair: she looks down at them as she sets them, and then it's her back against the chair's.
	static readonly Pose Brace = P(fold: 9f, nod: 8f, ahead: -0.01f, chair: 0.5f);
	static readonly Pose Push = P(fold: -15f, nod: 9f, up: 0.02f, ahead: 0.06f, chair: -2.5f);
	static readonly Pose Replant = P(fold: 5f, nod: 3f);

	// Back, her ankles tied to its leg: all she has is her toes, and her weight thrown against the back of it. Then she
	// has to get her breath back.
	static readonly Pose NudgeGather = P(fold: 13f, nod: 8f, chair: 1.2f);
	static readonly Pose NudgePush = P(fold: -12f, nod: 2f, up: 0.014f, ahead: 0.014f, chair: -2.3f);
	static readonly Pose NudgeSpent = P(fold: 5f, nod: 7f);

	// Forwards.
	static readonly Pose HopGather = P(fold: 18f, nod: 9f, up: -0.008f, ahead: 0.015f, chair: 1.5f);
	static readonly Pose HopHeave = P(fold: -10f, nod: -9f, up: 0.055f, ahead: 0.035f, chair: 6f);
	static readonly Pose HopFall = P(fold: 8f, nod: 3f, up: 0.03f, ahead: 0.02f, chair: 2f);

	// Round (to her right; to her left it's the mirror of it). She winds the other way first.
	static readonly Pose TurnGather = P(fold: 9f, twist: -11f, lean: -4f, nod: 4f, look: -5f);
	static readonly Pose TurnHeave = P(fold: -4f, twist: 15f, lean: 7f, nod: -4f, look: 9f, side: 0.015f, up: 0.04f, ahead: 0.01f, chair: 3f);
	static readonly Pose TurnFall = P(fold: 2f, twist: 5f, lean: 2f, look: 4f, up: 0.02f);

	// Over (to her right). Thrown = the heave, and hanging out there while the chair makes up its mind. Over = it's going.
	static readonly Pose Thrown = P(fold: 5f, twist: 4f, lean: 21f, nod: 2f, cock: 9f, side: 0.04f, up: 0.008f, knees: 0.05f);
	static readonly Pose GoingOver = P(fold: 9f, lean: 15f, nod: 8f, cock: -20f, side: 0.03f, knees: 0.03f);

	// ---- State ---------------------------------------------------------------------------

	private Pose _now, _speed;
	private Vector3 _feet, _feetFrom;      // the balls of her feet, from where they rest (m, her frame). Both together: they're tied
	private float _heels, _heelsFrom;      // degrees: up on her toes, or (less than 0) down, and back on her heels
	private Vector3 _spot;                 // where on the floor they're planted (world)
	private int _begun = -1;
	private bool _still = true, _tilted, _wasTipped;
	private float _upSpeed, _fallSpeed, _lean, _leaning;
	private Vector3 _wasAt;

	private bool _ok;
	private CassieLegsDriver.Leg _l, _r;
	private Transform _hips, _frame;       // her pelvis, and what it hangs from
	private Vector3 _frameAt, _chairAt, _ballsAt;
	private Quaternion _frameTurn, _chairTurn;
	private float _floor;                  // in her root's frame

	// Her feet. At rest she's up on her toes, heels off the floor: that many degrees from flat.
	const float Flat = -24f;
	static readonly Vector3 HeelFromAnkle = new Vector3(0f, -0.064f, -0.045f);   // with her foot flat
	// The chair's legs, from her root: where the front and the back ones stand.
	const float FrontLegs = 0.235f, BackLegs = -0.12f;

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Spine);
		Declare(HumanBodyBones.Head);
	}

	protected override void Awake()
	{
		if (order == 0) order = 5;   // put on her in code: after everything else that moves her (CassieGagDriver is 4)
		base.Awake();
		if (player == null) player = GetComponentInParent<PlayerController>();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (player == null) return;
		if (chair == null) chair = player.GetComponent<ChairRestraint>();
		if (struggle == null) struggle = player.GetComponent<BondStruggle>();
		if (torso == null) torso = GetComponent<CassieStruggleDriver>();
		if (legs == null) legs = GetComponent<CassieLegsDriver>();
		if (chairMesh == null) chairMesh = player.transform.Find("Chair");

		Animator animator = GetComponent<Animator>();
		_hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
		_ok = chair != null && torso != null && legs != null && _hips != null && legs.Legs(out _l, out _r);
		if (!_ok) { Debug.LogWarning("[CassieChairDriver] Something of hers is missing: she sits still when the chair moves."); return; }

		_frame = _hips.parent;
		_frameAt = _frame.localPosition;
		_frameTurn = _frame.localRotation;
		if (chairMesh != null) { _chairAt = chairMesh.localPosition; _chairTurn = chairMesh.localRotation; }
		Vector3 ankles = (_frame.TransformPoint(_l.anklePos) + _frame.TransformPoint(_r.anklePos)) * 0.5f;
		_ballsAt = transform.InverseTransformPoint(ankles) + legs.ToeFromAnkle;
		_floor = _ballsAt.y - 0.014f;
		_wasAt = transform.position;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (_ok) Clear();
	}

	// Back to how she sits, at once: he's put her somewhere else, in the dark.
	private void Clear()
	{
		_now = _speed = Rest;
		_feet = _feetFrom = Vector3.zero;
		_heels = _heelsFrom = 0f;
		_still = true;
		Level();
	}

	// ---- Every frame ---------------------------------------------------------------------

	public override void Contribute(float dt)
	{
		if (!_ok) return;
		Level();   // the others pose her in a chair that stands straight; PostApply tips it, last
		if ((transform.position - _wasAt).sqrMagnitude > 0.09f) Clear();
		_wasAt = transform.position;

		if (chair.Begun != _begun)
		{
			// Something's just started. Wherever her feet are is where they go from, and the spot they'd be planted on.
			_begun = chair.Begun;
			_feetFrom = _feet;
			_heelsFrom = _heels;
			_spot = transform.TransformPoint(_ballsAt + _feet);
			if (chair.At == Part.Go) _upSpeed = _fallSpeed = 0f;
			if (chair.At == Part.Settle && (chair.Doing == Act.Hop || chair.Doing == Act.Turn)) Land();
		}
		Lean(dt);

		Pose to = Rest;
		float speed = 12f, damp = 0.9f;
		switch (chair.Doing)
		{
			case Act.Scoot: to = Scoot(ref speed, ref damp); break;
			case Act.Nudge: to = Nudge(ref speed, ref damp); break;
			case Act.Hop: to = Hop(ref speed, ref damp); break;
			case Act.Turn: to = Turn(ref speed, ref damp); break;
			case Act.Heave: to = Heave(ref speed, ref damp); break;
			default: to = Tip(ref speed, ref damp); Step(Vector3.zero, 0f, chair.Since / 0.2f, 0.01f); break;
		}

		Spring(ref _now.back, ref _speed.back, to.back, speed, damp, dt);
		Spring(ref _now.head, ref _speed.head, to.head, speed * 0.8f, damp * 0.85f, dt);   // her head's always a little behind
		Spring(ref _now.hips, ref _speed.hips, to.hips, speed, damp, dt);
		Spring(ref _now.chair, ref _speed.chair, to.chair, speed, damp, dt);

		_still = chair.Doing == Act.None && Small(_now, 0.01f, 0.00002f) && Small(_speed, 0.1f, 0.0002f)
			&& _feet.sqrMagnitude < 1e-10f && Mathf.Abs(_heels) < 0.01f;
		if (_still) { _now = _speed = Rest; _feet = Vector3.zero; _heels = 0f; return; }

		// Her back bends at her waist and at her chest. Leaning to her right is minus on her bones.
		Vector3 b = new Vector3(_now.back.x, _now.back.y, -_now.back.z);
		float low = torso.Wriggling ? 0.55f : 1f;
		AddLocalEuler(HumanBodyBones.Spine, b.x * low, b.y * low, b.z * low);
		torso.Ribs(b * (1f - low));
		AddLocalEuler(HumanBodyBones.Head, _now.head.x, _now.head.y, -_now.head.z);
	}

	// How much of a move she puts in: what its slider says, less with her hands busy, and nothing with a bottle swinging.
	private float Size(float slider) => player.IsStriking ? 0f : struggle != null && struggle.HandsOut ? slider * handsOut : slider;

	// Her hands are on a knot down there, or her ankles are tied to the chair: her feet go where the chair goes.
	private bool FeetStay => chair.TiedToLeg || (struggle != null && struggle.HandsOut);

	private Pose Scoot(ref float speed, ref float damp)
	{
		float size = Size(scoot), t = chair.Through;
		if (FeetStay) _spot = transform.TransformPoint(_ballsAt);
		switch (chair.At)
		{
			case Part.Gather:
				if (!FeetStay) Step(new Vector3(0.08f, 0f, 0.08f), -8f, t / 0.75f, 0.05f);
				speed = 24f;
				return Scaled(Brace, size);
			case Part.Go:
				Planted();
				if (!FeetStay) _heels = Mathf.Lerp(_heelsFrom, -36f, Smooth(t));   // from the balls of her feet to her heels, as her legs run out
				speed = 15f;
				return Scaled(Push, size);
			default:
				Step(Vector3.zero, 0f, chair.Since / 0.28f, 0.03f);
				speed = 15f;
				return chair.Since < 0.28f ? Scaled(Replant, size) : Rest;
		}
	}

	// Her ankles can't leave the chair's leg, so a push is only as long as her feet can roll: up on her toes, and down.
	private Pose Nudge(ref float speed, ref float damp)
	{
		if (struggle != null && struggle.HandsOut) return Scoot(ref speed, ref damp);
		float size = Size(scoot), t = chair.Through;
		switch (chair.At)
		{
			case Part.Gather:
				Step(new Vector3(0f, 0f, -0.034f), 0f, t / 0.7f, 0.01f);
				OnTheLeg();
				speed = 17f;
				return Scaled(NudgeGather, size);
			case Part.Go:
				Planted();
				OnTheLeg();
				speed = 30f;
				damp = 0.75f;
				return Scaled(NudgePush, size);
			default:
				Step(Vector3.zero, 0f, (chair.Since - 0.08f) / 0.24f, 0.01f);
				OnTheLeg();
				speed = 11f;
				damp = 0.85f;
				return Scaled(NudgeSpent, size * (1f - Smooth((t - 0.5f) / 0.4f)));
		}
	}

	private Pose Hop(ref float speed, ref float damp)
	{
		float size = Size(hop);
		if (chair.At == Part.Gather)
		{
			Step(Vector3.zero, FeetStay ? 6f : 12f, chair.Through, 0f);
			speed = 24f;
			return Scaled(HopGather, size);
		}
		if (chair.At == Part.Settle) { ComeDown(ref speed, ref damp); return Rest; }

		float air = Air();
		Jump(air, new Vector3(0.02f, 0f, 0.06f));
		speed = air < 0.5f ? 30f : 18f;
		damp = 0.75f;
		return Scaled(air < 0.5f ? HopHeave : HopFall, size);
	}

	private Pose Turn(ref float speed, ref float damp)
	{
		float size = Size(turn), side = Mathf.Sign(Vector3.Dot(chair.Way, transform.right));
		if (chair.At == Part.Gather)
		{
			Step(Vector3.zero, FeetStay ? 4f : 8f, chair.Through, 0f);
			speed = 34f;
			return Scaled(TurnGather, size, side);
		}
		if (chair.At == Part.Settle) { ComeDown(ref speed, ref damp); return Rest; }

		float air = Air();
		Jump(air, new Vector3(0.02f, 0f, 0.02f));
		speed = air < 0.5f ? 30f : 18f;
		damp = 0.75f;
		return Scaled(air < 0.5f ? TurnHeave : TurnFall, size, side);
	}

	// How far through the air she is, by how fast she's still going up: 0 as she leaves the floor, 1 as she's back on it.
	private float Air()
	{
		float v = player.Rb.linearVelocity.y;
		_upSpeed = Mathf.Max(_upSpeed, v);
		_fallSpeed = Mathf.Max(_fallSpeed, -v);
		return _upSpeed > 0.2f ? Mathf.Clamp01((1f - v / _upSpeed) * 0.5f) : 0f;
	}

	// Her feet in a hop: the last thing off the floor, pushing, and then out in front of her to land on. The chair's leg is right
	// behind them, so they go along with it from the start, and trail only downwards. Tied to it, they go up with it too.
	private void Jump(float air, Vector3 land)
	{
		const float Off = 0.15f, Down = 0.95f;
		if (FeetStay) { Step(Vector3.zero, 14f, air / 0.4f, 0f); return; }
		if (air < Off)
		{
			Planted();
			_feet = new Vector3(_feetFrom.x, _feet.y, _feetFrom.z);
			_heels = Mathf.Lerp(_heelsFrom, 34f, Smooth(air / Off));
			_kicked = _feet;
			_kickedAt = air;
			_trail = player.Rb.linearVelocity.y * 2f * _upSpeed / Physics.gravity.y;
			return;
		}
		// They hang back for a moment, at the speed they were at, and then swing up and out under her.
		float over = Down - _kickedAt, t = Mathf.Clamp01((air - _kickedAt) / over);
		_feet = Vector3.Lerp(_kicked, land, Smooth(t)) + Vector3.up * (_trail * over * t * (1f - t) * (1f - t));
		_heels = Mathf.Lerp(34f, -6f, Smooth(t));
	}
	private Vector3 _kicked;           // where her feet were as they left the floor
	private float _kickedAt, _trail;   // when (Air), and how fast they were falling behind (m per unit of Air)

	// The landing goes through her: it folds her, throws her head down after it, and drops her back in the seat.
	private void Land()
	{
		float hit = Mathf.Clamp(_fallSpeed / 2f, 0.55f, 1f) * Size(chair.Doing == Act.Hop ? hop : turn);
		if (chair.Doing == Act.Turn) hit *= 0.7f;
		_speed.back.x += 330f * hit;
		_speed.head.x += 260f * hit;
		_speed.hips.y -= 0.7f * hit;
		_speed.chair.x -= 90f * hit;
	}

	private void ComeDown(ref float speed, ref float damp)
	{
		Step(Vector3.zero, 0f, chair.Since / 0.25f, 0.012f);
		speed = 15f;
		damp = 0.5f;
	}

	// Rocking isn't a move with a beginning and an end: it's how far the chair's leaning, which way it's going, and when she last threw herself.
	private void Lean(float dt)
	{
		Transform t = player.transform;
		Vector3 ahead = Vector3.ProjectOnPlane(t.forward, Vector3.up);
		float lean = 0f;
		if (!chair.IsTipped && ahead.sqrMagnitude > 0.01f)
			lean = Mathf.Asin(Mathf.Clamp(Vector3.Dot(t.up, Vector3.Cross(Vector3.up, ahead.normalized)), -1f, 1f)) * Mathf.Rad2Deg;
		if (dt > 0f) _leaning = Mathf.Lerp(_leaning, (lean - _lean) / dt, 1f - Mathf.Exp(-dt * 30f));
		_lean = lean;

		if (chair.IsTipped && !_wasTipped)
		{
			// The floor. She goes on a little further than the chair does.
			float down = OnHerRight(), hit = Size(tip);
			_speed.back.z += 300f * down * hit;
			_speed.head.z += 380f * down * hit;
			_speed.hips.x += 0.6f * down * hit;
			_leaning = 0f;
		}
		_wasTipped = chair.IsTipped;
	}

	private float OnHerRight() => transform.right.y < 0f ? 1f : -1f;   // on her side: which one's down

	private Pose Tip(ref float speed, ref float damp)
	{
		if (chair.IsTipped) { speed = 16f; damp = 0.45f; return Rest; }
		float since = Time.time - chair.RockedAt, leaning = Mathf.Abs(_lean), way = Mathf.Sign(_lean);
		if (since > 1.5f && leaning < 1f) return Rest;

		float size = Size(tip);
		damp = 0.75f;
		if (leaning > 27f && _leaning * way > 0f)   // past the point where it can come back: she tucks her head away from the floor
		{
			speed = 16f;
			return Scaled(GoingOver, size, way);
		}
		// She throws herself over, then hangs out there for as long as it's still going. Once it swings back she goes with it.
		float thrown = chair.RockedTo * (1f - Smooth((since - 0.2f) / 0.3f));
		float hang = _leaning * way > -12f ? way * Mathf.InverseLerp(4f, 22f, leaning) : 0f;
		speed = since < 0.25f ? 26f : 13f;
		return Scaled(Thrown, size * Mathf.Clamp(thrown + hang, -1.15f, 1.15f), 1f, true);
	}

	private Pose Heave(ref float speed, ref float damp)
	{
		float size = Size(inch), down = OnHerRight();
		Vector3 way = transform.InverseTransformDirection(chair.Way);   // she's on her side: y is towards her head, z towards her front
		float front = way.z, head = way.y;
		switch (chair.At)
		{
			case Part.Gather:
				// She curls up away from where she wants to go, her shoulder off the floor.
				speed = 28f;
				return Scaled(P(fold: -13f * front + 15f * head, lean: -9f * down, nod: -5f * front + 8f * head, cock: -7f * down,
					side: -0.01f * down, up: -0.015f * head, ahead: -0.02f * front), size);
			case Part.Go:
				speed = 34f;
				damp = 0.7f;
				return Scaled(P(fold: 19f * front - 12f * head, lean: 3f * down, nod: 9f * front - 8f * head, cock: 4f * down,
					up: 0.03f * head, ahead: 0.035f * front), size);
			default:
				speed = 14f;
				damp = 0.6f;
				return Rest;
		}
	}

	// ---- Her feet ------------------------------------------------------------------------

	// On their way from where they were to `to`, a little off the floor in between.
	private void Step(Vector3 to, float heels, float t, float lift)
	{
		t = Mathf.Clamp01(t);
		_feet = Vector3.Lerp(_feetFrom, to, Smooth(t));
		if ((to - _feetFrom).sqrMagnitude > 1e-6f) _feet.y += lift * Mathf.Sin(Mathf.PI * t);
		_heels = Mathf.Lerp(_heelsFrom, heels, Smooth(t));
	}

	// On their spot on the floor, whatever the chair's doing.
	private void Planted() => _feet = transform.InverseTransformPoint(_spot) - _ballsAt;

	// Her ankles stay at the chair's leg: her toes reach as far in front of them as they are, and her heels go up or down to fit.
	private void OnTheLeg()
	{
		Vector3 toe = legs.ToeFromAnkle;
		float length = Mathf.Sqrt(toe.y * toe.y + toe.z * toe.z), rest = Mathf.Atan2(toe.z, -toe.y) * Mathf.Rad2Deg;
		_heels = rest - Mathf.Asin(Mathf.Clamp((toe.z + _feet.z) / length, -0.95f, 0.95f)) * Mathf.Rad2Deg;
	}

	// Where her ankle goes as her foot rolls that far, over the ball of it, and then from flat over her heel.
	private Vector3 Roll(float heels)
	{
		Vector3 toe = legs.ToeFromAnkle;
		if (heels >= Flat) return toe - Quaternion.Euler(heels, 0f, 0f) * toe;
		return toe - Quaternion.Euler(Flat, 0f, 0f) * toe + HeelFromAnkle - Quaternion.Euler(heels - Flat, 0f, 0f) * HeelFromAnkle;
	}

	// ---- On her, once the rest of her is posed -------------------------------------------

	public override void PostApply(float dt)
	{
		if (!_ok || _still) return;
		Transform me = transform;

		// Her feet as the rest of her has them (her struggle lifts her heels), and then this on top.
		Vector3 l = me.InverseTransformPoint(_l.foot.position), r = me.InverseTransformPoint(_r.foot.position);
		Quaternion lt = Quaternion.Inverse(me.rotation) * _l.foot.rotation, rt = Quaternion.Inverse(me.rotation) * _r.foot.rotation;

		Quaternion tipped = Tilt(_now.chair.x, out Vector3 over);
		_hips.position += _frame.rotation * Quaternion.Inverse(_frameTurn) * _now.hips;
		if (!chair.TiedToLeg) { tipped = Quaternion.identity; over = Vector3.zero; }   // her feet are on the floor, not on the chair
		Stand(_l, l, lt, tipped, over);
		Stand(_r, r, rt, tipped, over);
	}

	private void Stand(in CassieLegsDriver.Leg leg, Vector3 ankle, Quaternion foot, Quaternion tipped, Vector3 over)
	{
		ankle = over + tipped * (ankle + _feet + Roll(_heels) - over);
		CassieLegsDriver.Bend(leg, transform.TransformPoint(ankle), transform.right, _now.chair.y);
		leg.foot.rotation = transform.rotation * tipped * Quaternion.Euler(_heels, 0f, 0f) * foot;
	}

	// Tips the chair she's in, and her with it, over its front legs or its back ones. Only what you see: its box stays level.
	private Quaternion Tilt(float degrees, out Vector3 over)
	{
		over = new Vector3(0f, _floor, degrees > 0f ? FrontLegs : BackLegs);
		_tilted = true;
		Quaternion q = Quaternion.Euler(degrees, 0f, 0f);
		Quaternion world = transform.rotation * q * Quaternion.Inverse(transform.rotation);
		Vector3 pivot = transform.TransformPoint(over);
		_frame.SetPositionAndRotation(pivot + world * (_frame.position - pivot), world * _frame.rotation);
		if (chairMesh != null) chairMesh.SetPositionAndRotation(pivot + world * (chairMesh.position - pivot), world * chairMesh.rotation);
		return q;
	}

	private void Level()
	{
		if (!_tilted) return;
		_tilted = false;
		_frame.localPosition = _frameAt;
		_frame.localRotation = _frameTurn;
		if (chairMesh == null) return;
		chairMesh.localPosition = _chairAt;
		chairMesh.localRotation = _chairTurn;
	}

	// ---- Small things --------------------------------------------------------------------

	private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

	// side -1 = the mirror of it, for her left. all = the whole of it turns over with its size.
	private static Pose Scaled(Pose p, float size, float side = 1f, bool all = false)
	{
		float s = size * side, a = all ? Mathf.Abs(s) : size;
		return new Pose
		{
			back = new Vector3(p.back.x * a, p.back.y * s, p.back.z * s), head = new Vector3(p.head.x * a, p.head.y * s, p.head.z * s),
			hips = new Vector3(p.hips.x * s, p.hips.y * a, p.hips.z * a), chair = new Vector3(p.chair.x * a, p.chair.y * s, 0f),
		};
	}

	private static bool Small(Pose p, float degrees, float metres) =>
		p.back.sqrMagnitude < degrees * degrees && p.head.sqrMagnitude < degrees * degrees && p.hips.sqrMagnitude < metres * metres
		&& Mathf.Abs(p.chair.x) < degrees && Mathf.Abs(p.chair.y) < metres;

	// A spring, stepped exactly, so she moves the same at any frame rate. damp 1 = she doesn't overshoot.
	private static void Spring(ref Vector3 x, ref Vector3 v, Vector3 to, float speed, float damp, float dt)
	{
		float d = speed * damp, w = speed * Mathf.Sqrt(Mathf.Max(0.001f, 1f - damp * damp));
		float e = Mathf.Exp(-d * dt), c = Mathf.Cos(w * dt), s = Mathf.Sin(w * dt);
		Vector3 a = x - to, b = (v + a * d) / w;
		x = to + (a * c + b * s) * e;
		v = ((b * w - a * d) * c - (a * w + b * d) * s) * e;
	}
}
