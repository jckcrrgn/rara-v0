using UnityEngine;

/// <summary>
/// Day 263 (Jack): her legs drive the struggle. "Everything below the waist always holds
/// stock still in a way that's grating me."
///
/// THE BRIEF: she wants out, and her legs are the strongest thing she's got. They're roped
/// together, so all she can do is plant her feet and push. On every pull she drives off the
/// floor and her hips come up off the seat; the ropes hold; she sinks back, knees last.
///
/// HOW: her feet stay planted. The pelvis moves (her whole upper body rides it, so the torso
/// struggle underneath is untouched) and each leg bends to fit between the two, in PostApply,
/// after CassieHandsDriver has pinned the pelvis at rest. Order has to be ABOVE the hands
/// driver's. The ropes read her bones after all of this (BondRopes, 10000), so they follow.
///
/// The peak of the push is ON the beat, same as the torso's yank: players pull on her fastest
/// motion, so nothing here may peak anywhere else.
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

	[Header("The push, on every pull")]
	[Tooltip("How far her hips come up off the seat at full effort (m).")]
	[Range(0f, 0.12f)] [SerializeField] private float lift = 0.045f;
	[Tooltip("How far they go forward with it (m).")]
	[Range(-0.05f, 0.05f)] [SerializeField] private float liftForward = 0.01f;
	[Tooltip("Her chest goes forward as her hips come up, the way anyone stands up (deg, spine). " +
		"Without it the rise cancels the dip in her torso struggle and the whole move shrinks.")]
	[Range(0f, 12f)] [SerializeField] private float leanWithPush = 4f;
	[Tooltip("Her heels come up as she pushes: degrees, rolling over her toes. Lifts her knees.")]
	[Range(0f, 40f)] [SerializeField] private float heel = 12f;
	[Tooltip("Into the push. Higher = later and sharper, arriving on the beat.")]
	[Range(1f, 5f)] [SerializeField] private float pushShape = 3f;
	[Tooltip("Sinking back, in beats. She hangs at the top a moment, then gives.")]
	[Range(0.2f, 1f)] [SerializeField] private float sinkBeats = 0.7f;

	[Header("Her knees")]
	[Tooltip("Side to side with the struggle, both together because they're roped together (m).")]
	[Range(0f, 0.12f)] [SerializeField] private float kneeSway = 0.045f;
	[Tooltip("How far behind her shoulders the knees run (beats). Follow-through.")]
	[Range(0f, 0.5f)] [SerializeField] private float kneeLag = 0.12f;
	[Tooltip("-1 = her knees go the opposite way to her shoulders (a wriggle). 1 = the same way.")]
	[SerializeField] private float kneeSide = -1f;
	[Tooltip("Her weight goes with her knees (m, sideways, hips).")]
	[Range(0f, 0.05f)] [SerializeField] private float hipSway = 0.01f;

	[Header("A Perfect: she gets right up on her toes and hangs there")]
	[Range(0f, 0.08f)] [SerializeField] private float perfectLift = 0.025f;
	[Range(0f, 30f)] [SerializeField] private float perfectHeel = 12f;
	[SerializeField] private float perfectIn = 0.08f;
	[SerializeField] private float perfectHold = 0.14f;
	[SerializeField] private float perfectOut = 0.4f;

	[Header("Under his eye: same push, kept small")]
	[Tooltip("Share of the push that shows while he's watching up close.")]
	[Range(0f, 1f)] [SerializeField] private float watchedPush = 0.35f;
	[Tooltip("Share of the knee sway that shows.")]
	[Range(0f, 1f)] [SerializeField] private float watchedSway = 0.6f;
	[Tooltip("Covert Perfect: her knees press this much further against the turn of her shoulders " +
		"and hold there (m). Her hips stay put, so the shoulder drop itself is untouched.")]
	[Range(0f, 0.06f)] [SerializeField] private float covertKnees = 0.025f;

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

	private struct Leg
	{
		public Transform up, lo, foot;
		public Vector3 anklePos;       // seated rest, in the frame the pelvis hangs from
		public Quaternion footRot;
		public float thigh, shin;
	}
	private Leg _l, _r;
	private Transform _hips, _frame;
	private Vector3 _hipsRestPos;
	private bool _ok;

	private float _drive;       // 0..1, how much she's driving at all (hands at a knot = 0)
	private float _watched, _watchedVel;
	private float _perfectT = -1f, _covertT = -1f, _covertSide = 1f;

	// This frame's pose, worked out in Contribute and applied in PostApply.
	private Vector3 _hipMove;   // her frame: right, up, forward (m)
	private float _heelDeg, _knee;
	private bool _any;

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Spine);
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

	protected override void OnEnable()
	{
		base.OnEnable();
		if (struggle != null) struggle.OnPerfectPull += OnPerfect;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (struggle != null) struggle.OnPerfectPull -= OnPerfect;
		if (_hips != null && _ok) _hips.localPosition = _hipsRestPos;
	}

	private void OnPerfect(int streak)
	{
		if (struggle.LastPerfectCovert)
		{
			_covertT = 0f;
			_covertSide = Side(Mathf.RoundToInt(struggle.Beats));   // the shoulder CassieStruggleDriver drops
		}
		else _perfectT = 0f;
	}

	private static float Side(int beat) => (beat & 1) == 0 ? 1f : -1f;

	// 0..1..0, eased in, held, eased out. Runs the clock; -1 = done.
	private static float Envelope(ref float t, float dt, float tin, float hold, float tout)
	{
		if (t < 0f) return 0f;
		t += dt;
		if (t < tin) return Mathf.SmoothStep(0f, 1f, t / tin);
		if (t < tin + hold) return 1f;
		float u = (t - tin - hold) / Mathf.Max(0.01f, tout);
		if (u >= 1f) { t = -1f; return 0f; }
		return Mathf.SmoothStep(1f, 0f, u);
	}

	// The push over one beat: 1 on the beat. Up sharply into it, a moment at the top, then she sinks.
	private float Push(float beats)
	{
		float u = beats - Mathf.Floor(beats);
		float sink = Mathf.SmoothStep(1f, 0f, u / Mathf.Max(0.01f, sinkBeats));
		float rise = u > 0.5f ? Mathf.Pow((u - 0.5f) * 2f, pushShape) : 0f;
		return 1f - (1f - sink) * (1f - rise);
	}

	public override void Contribute(float dt)
	{
		_any = false;
		if (!_ok || struggle == null || torso == null) return;

		// The hands driver puts the pelvis back every frame too. Doing it here means nothing can
		// build up if that driver is ever switched off.
		_hips.localPosition = _hipsRestPos;

		bool still = struggle.HandsOut;
		_drive = Mathf.MoveTowards(_drive, still ? 0f : 1f, dt / Mathf.Max(0.01f, stillTime));
		bool watching = GuardController.Instance != null && GuardController.Instance.WatchingClosely;
		_watched = Mathf.SmoothDamp(_watched, watching ? 1f : 0f, ref _watchedVel, 0.35f, Mathf.Infinity, dt);
		float perfect = Envelope(ref _perfectT, dt, perfectIn, perfectHold, perfectOut);
		float covert = Envelope(ref _covertT, dt, perfectIn, perfectHold, perfectOut);

		float effort = torso.Effort * _drive;
		float brace = torso.BraceAmount * _drive;
		Vector2 tug = torso.TugPull * _drive;   // x = to her right, y = forward, 1 = a full yank

		// Between pulls she only rocks; a pull is the whole push. Squared, so the two read apart.
		float power = effort * effort;
		float beats = struggle.Beats;
		float push = Push(beats);
		push = 1f - (1f - push) * (1f - perfect);            // a Perfect holds her at the top
		float quiet = Mathf.Lerp(1f, watchedPush, _watched);
		float up = power * quiet * (lift * push + perfectLift * perfect);
		_heelDeg = power * quiet * (heel * push + perfectHeel * perfect);

		float c = Mathf.Cos(Mathf.PI * (beats - kneeLag));   // far side on the beat, less the lag
		float sway = kneeSide * c * effort * Mathf.Lerp(1f, watchedSway, _watched);
		_knee = kneeSway * sway + kneeSide * covertKnees * covert * _covertSide * effort;
		float side = hipSway * sway * (1f - _watched);   // under his eye her hips stay put

		// The duel: his pull takes her hips, her knees go the other way, and a brace sets her feet.
		up += braceLift * brace;
		side += tugHips * tug.x;
		_knee -= tugKnees * tug.x;
		float forward = (lift > 0.0001f ? liftForward * up / lift : 0f) + tugHips * tug.y;

		// Tipped over there's no floor under her feet to push off: the legs only twist.
		float upright = Mathf.Clamp01(Vector3.Dot(transform.up, Vector3.up));
		up *= upright;
		_heelDeg *= upright;
		if (up > 1e-5f && lift > 0.0001f)
			AddLocalEuler(HumanBodyBones.Spine, leanWithPush * up / lift, 0f, 0f);

		_hipMove = new Vector3(side, up, forward);
		_any = _hipMove.sqrMagnitude > 1e-10f || Mathf.Abs(_knee) > 1e-5f || _heelDeg > 0.001f;
	}

	public override void PostApply(float dt)
	{
		if (!_ok || !_any) return;
		Transform me = transform;   // Cassie's root: x her right, y up, z the way she faces
		_hips.position += me.right * _hipMove.x + me.up * _hipMove.y + me.forward * _hipMove.z;
		Plant(_l, me);
		Plant(_r, me);
	}

	// Bend one leg to fit between the moved hip and the planted foot.
	private void Plant(in Leg leg, Transform me)
	{
		Quaternion roll = Quaternion.AngleAxis(_heelDeg, me.right);   // heel up, over the ball of her foot
		Vector3 toe = me.right * toeFromAnkle.x + me.up * toeFromAnkle.y + me.forward * toeFromAnkle.z;
		Vector3 ankle = _frame.TransformPoint(leg.anklePos) + toe - roll * toe;

		Vector3 hip = leg.up.position;
		Vector3 line = ankle - hip;
		float reach = Mathf.Clamp(line.magnitude, Mathf.Abs(leg.thigh - leg.shin) + 0.001f, leg.thigh + leg.shin - 0.001f);
		Vector3 along = line.normalized;
		float at = (leg.thigh * leg.thigh - leg.shin * leg.shin + reach * reach) / (2f * reach);
		float off = Mathf.Sqrt(Mathf.Max(0f, leg.thigh * leg.thigh - at * at));

		// Her knee stays on the side it's on, swung sideways by the sway.
		Vector3 bend = Vector3.ProjectOnPlane(leg.lo.position - hip, along).normalized;
		if (off > 0.01f)
			bend = Quaternion.AngleAxis(Mathf.Asin(Mathf.Clamp(_knee / off, -0.9f, 0.9f)) * Mathf.Rad2Deg
				* Mathf.Sign(Vector3.Dot(Vector3.Cross(along, bend), me.right)), along) * bend;
		Vector3 knee = hip + along * at + bend * off;

		leg.up.rotation = Quaternion.FromToRotation(leg.lo.position - hip, knee - hip) * leg.up.rotation;
		leg.lo.rotation = Quaternion.FromToRotation(leg.foot.position - leg.lo.position, ankle - leg.lo.position) * leg.lo.rotation;
		leg.foot.rotation = roll * (_frame.rotation * leg.footRot);
	}
}
