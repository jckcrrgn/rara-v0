using UnityEngine;

/// <summary>
/// Day 263 (Jack): her legs are part of the struggle. "Everything below the waist always holds stock
/// still in a way that's grating me."
///
/// THE BRIEF: her legs follow the momentum of her struggle, shifting and straining against the ropes.
/// (The first pass had her drive off the floor on every pull. It was too violent, so what's left of
/// that is a slow press.) As the rope stops her she presses her feet into the floor and comes up a
/// little off the seat; as she swings back across she settles. Her knees go the opposite way to her
/// shoulders. When it's her ankles she's working on, her feet do the wriggling: one heel up, then the
/// other, rubbing past each other in the rope.
///
/// HOW: the balls of her feet stay planted. The pelvis moves (her whole upper body rides it) and each
/// leg bends to fit between the two, in PostApply, after CassieHandsDriver has pinned the pelvis at
/// rest. Order has to be ABOVE the hands driver's. The ropes read her bones after all of this
/// (BondRopes, 10000), so they follow.
///
/// It all runs on CassieStruggleDriver's clock (Swing, Strain, Working, SwingSize), so nothing here can
/// peak on its own and blur the beat.
///
/// Visual only. Nothing in the simulation reads it.
/// </summary>
public class CassieLegsDriver : CassieRigLayer
{
	[Header("References")]
	[SerializeField] private PlayerController player;
	[SerializeField] private BondStruggle struggle;
	[SerializeField] private CassieStruggleDriver torso;
	[SerializeField] private Animator animator;

	[Header("The press, as the rope stops her")]
	[Tooltip("How far her hips come up off the seat at full effort (m).")]
	[Range(0f, 0.06f)] [SerializeField] private float lift = 0.012f;
	[Tooltip("Her heels come up with it: degrees, rolling over her toes.")]
	[Range(0f, 20f)] [SerializeField] private float pressHeel = 4f;

	[Header("Her knees, opposite to her shoulders")]
	[Tooltip("Side to side with the struggle, both together because they're roped together (m).")]
	[Range(0f, 0.12f)] [SerializeField] private float kneeSway = 0.03f;
	[Tooltip("How far behind her shoulders they run (beats). Follow-through.")]
	[Range(0f, 0.5f)] [SerializeField] private float kneeLag = 0.14f;
	[Tooltip("-1 = her knees go the opposite way to her shoulders (a wriggle). 1 = the same way.")]
	[SerializeField] private float kneeSide = -1f;
	[Tooltip("Her weight goes with her knees (m, sideways, hips).")]
	[Range(0f, 0.05f)] [SerializeField] private float hipSway = 0.012f;

	[Header("Working her ankles: her feet do the wriggling")]
	[Tooltip("One heel up, then the other (deg).")]
	[Range(0f, 30f)] [SerializeField] private float footRub = 18f;
	[Tooltip("Her knees swing this much wider than when she's working something else.")]
	[Range(1f, 3f)] [SerializeField] private float ankleKnees = 1.4f;

	[Header("Covert Perfect")]
	[Tooltip("Her knees press this much further against the turn of her shoulders and hold there (m). " +
		"Her hips stay put, so the shoulder drop itself is untouched.")]
	[Range(0f, 0.06f)] [SerializeField] private float covertKnees = 0.018f;

	[Header("The duel")]
	[Tooltip("Braced: she sets her feet and comes up off the seat this little (m).")]
	[Range(0f, 0.05f)] [SerializeField] private float braceLift = 0.008f;
	[Tooltip("His yank: her hips go with it, her knees swing the other way (m, at a full yank).")]
	[Range(0f, 0.05f)] [SerializeField] private float tugHips = 0.012f;
	[Range(0f, 0.08f)] [SerializeField] private float tugKnees = 0.03f;

	[Header("Rig")]
	[Tooltip("Where the ball of her foot meets the floor, from her ankle, in her own frame " +
		"(x out to the side, y up, z forward). Cassie_D136, seated.")]
	[SerializeField] private Vector3 toeFromAnkle = new Vector3(0f, -0.122f, 0.11f);
	[Tooltip("Seconds to stop driving when her hands come round to work a knot. They need her legs still.")]
	[SerializeField] private float stillTime = 0.15f;

	/// <summary>One of her legs, as she sits at rest.</summary>
	public struct Leg
	{
		public Transform up, lo, foot;
		public Vector3 anklePos;       // seated rest, in the frame the pelvis hangs from
		public Quaternion footRot;
		public float thigh, shin;
	}
	private Leg _l, _r;

	/// <summary>Day 267, for CassieChairDriver: her legs, false if her model hasn't got them.</summary>
	public bool Legs(out Leg left, out Leg right) { left = _l; right = _r; return _ok; }
	/// <summary>Where the ball of her foot meets the floor, from her ankle, in her own frame.</summary>
	public Vector3 ToeFromAnkle => toeFromAnkle;
	private Transform _hips, _frame;
	private Vector3 _hipsRestPos;
	private bool _ok;

	private float _drive;       // 0..1, how much her legs join in at all (hands at a knot = 0)

	// This frame's pose, worked out in Contribute and applied in PostApply.
	private Vector3 _hipMove;   // her frame: right, up, forward (m)
	private float _heelL, _heelR, _knee;
	private bool _any;

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.LeftUpperLeg);   // claimed so the rig puts them back at rest each frame
		Declare(HumanBodyBones.RightUpperLeg);
		Declare(HumanBodyBones.LeftLowerLeg);
		Declare(HumanBodyBones.RightLowerLeg);
		Declare(HumanBodyBones.LeftFoot);
		Declare(HumanBodyBones.RightFoot);
	}

	protected override void Awake()
	{
		base.Awake();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (struggle == null && player != null) struggle = player.GetComponent<BondStruggle>();
		if (torso == null) torso = GetComponent<CassieStruggleDriver>();
		if (animator == null) animator = GetComponent<Animator>();
		if (animator == null) return;

		// Same moment CassieRig captures rest: the authored seated pose.
		_hips = animator.GetBoneTransform(HumanBodyBones.Hips);
		_frame = _hips != null ? _hips.parent : null;
		_ok = _frame != null
			&& Capture(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, out _l)
			&& Capture(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, out _r);
		if (_hips != null) _hipsRestPos = _hips.localPosition;
		if (!_ok) Debug.LogWarning("[CassieLegsDriver] Leg bones missing: her legs stay still.");
	}

	private bool Capture(HumanBodyBones up, HumanBodyBones lo, HumanBodyBones foot, out Leg leg)
	{
		leg = new Leg { up = animator.GetBoneTransform(up), lo = animator.GetBoneTransform(lo), foot = animator.GetBoneTransform(foot) };
		if (leg.up == null || leg.lo == null || leg.foot == null) return false;
		leg.anklePos = _frame.InverseTransformPoint(leg.foot.position);
		leg.footRot = Quaternion.Inverse(_frame.rotation) * leg.foot.rotation;
		leg.thigh = (leg.lo.position - leg.up.position).magnitude;
		leg.shin = (leg.foot.position - leg.lo.position).magnitude;
		return leg.thigh > 0.01f && leg.shin > 0.01f;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (_hips != null && _ok) _hips.localPosition = _hipsRestPos;
	}

	public override void Contribute(float dt)
	{
		_any = false;
		if (!_ok || struggle == null || torso == null) return;

		// The hands driver puts the pelvis back every frame too. Doing it here means nothing can
		// build up if that driver is ever switched off.
		_hips.localPosition = _hipsRestPos;

		_drive = Mathf.MoveTowards(_drive, struggle.HandsOut ? 0f : 1f, dt / Mathf.Max(0.01f, stillTime));

		float effort = torso.Effort * _drive, size = effort * torso.SwingSize;
		float brace = torso.BraceAmount * _drive;
		Vector2 tug = torso.TugPull * _drive;      // x = to her right, y = forward, 1 = a full yank
		float feet = torso.Working.z;              // 1 = her ankles are what she's working

		// The rope stops her and she presses against the floor; swinging back across, she settles.
		float up = lift * torso.Strain * size;
		float press = pressHeel * torso.Strain * size;
		float w = torso.Swing(kneeLag * (1f - feet)) * size;   // on her ankles her legs lead
		float rub = footRub * feet;
		_heelL = press + rub * 0.5f * (size + w);
		_heelR = press + rub * 0.5f * (size - w);

		float sway = kneeSide * w;
		_knee = kneeSway * Mathf.Lerp(1f, ankleKnees, feet) * sway + kneeSide * covertKnees * torso.ShoulderDrop * _drive;
		float side = hipSway * sway;

		// The duel: his pull takes her hips, her knees go the other way, and a brace sets her feet.
		up += braceLift * brace;
		side += tugHips * tug.x;
		_knee -= tugKnees * tug.x;

		// Tipped over there's no floor under her feet to push off: the legs only twist.
		float upright = Mathf.Clamp01(Vector3.Dot(transform.up, Vector3.up));
		up *= upright;
		_heelL *= upright;
		_heelR *= upright;

		_hipMove = new Vector3(side, up, tugHips * tug.y);
		_any = _hipMove.sqrMagnitude > 1e-10f || Mathf.Abs(_knee) > 1e-5f || _heelL > 0.001f || _heelR > 0.001f;
	}

	public override void PostApply(float dt)
	{
		if (!_ok || !_any) return;
		Transform me = transform;   // Cassie's root: x her right, y up, z the way she faces
		_hips.position += me.right * _hipMove.x + me.up * _hipMove.y + me.forward * _hipMove.z;
		Plant(_l, me, _heelL);
		Plant(_r, me, _heelR);
	}

	// Bend one leg to fit between the moved hip and the planted foot.
	private void Plant(in Leg leg, Transform me, float heel)
	{
		Quaternion roll = Quaternion.AngleAxis(heel, me.right);   // heel up, over the ball of her foot
		Vector3 toe = me.right * toeFromAnkle.x + me.up * toeFromAnkle.y + me.forward * toeFromAnkle.z;
		Vector3 ankle = _frame.TransformPoint(leg.anklePos) + toe - roll * toe;
		Bend(leg, ankle, me.right, _knee);
		leg.foot.rotation = roll * (_frame.rotation * leg.footRot);
	}

	/// <summary>Bends one leg so her ankle gets there from wherever her hip is, her knee swung that far to her right (m).
	/// Out of reach, her leg goes straight and points at it. Her foot keeps the turn her shin gives it: set that after.</summary>
	public static void Bend(in Leg leg, Vector3 ankle, Vector3 right, float sway)
	{
		Vector3 hip = leg.up.position;
		Vector3 line = ankle - hip;
		float reach = Mathf.Clamp(line.magnitude, Mathf.Abs(leg.thigh - leg.shin) + 0.001f, leg.thigh + leg.shin - 0.001f);
		Vector3 along = line.normalized;
		float at = (leg.thigh * leg.thigh - leg.shin * leg.shin + reach * reach) / (2f * reach);
		float off = Mathf.Sqrt(Mathf.Max(0f, leg.thigh * leg.thigh - at * at));

		// Her knee stays on the side it's on, swung sideways by the sway.
		Vector3 bend = Vector3.ProjectOnPlane(leg.lo.position - hip, along).normalized;
		if (off > 0.01f)
			bend = Quaternion.AngleAxis(Mathf.Asin(Mathf.Clamp(sway / off, -0.9f, 0.9f)) * Mathf.Rad2Deg
				* Mathf.Sign(Vector3.Dot(Vector3.Cross(along, bend), right)), along) * bend;
		Vector3 knee = hip + along * at + bend * off;

		leg.up.rotation = Quaternion.FromToRotation(leg.lo.position - hip, knee - hip) * leg.up.rotation;
		leg.lo.rotation = Quaternion.FromToRotation(leg.foot.position - leg.lo.position, ankle - leg.lo.position) * leg.lo.rotation;
	}
}
