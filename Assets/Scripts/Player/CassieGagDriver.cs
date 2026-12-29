using System.Collections;
using UnityEngine;

/// <summary>
/// Day 263. She's free, and before she says her line she pulls her gag down.
///
/// Jack: "she wants to deliver her line and show she's unbothered by her ordeal, so she hooks the gag
/// down with a little flourish reminiscent of a hair flip. She's sassy and self-possessed." It ends up
/// hanging loose round her neck.
///
/// Her left hand does it (after the strike the bottle is in her right). If she's lying on her left side, her
/// right does, and all of this is the other way round:
///   reach   the hand comes up and her head tips to meet it
///   hook    her fingers go in behind the cloth and it comes out from between her teeth
///   pull    down past her chin, which lifts over it
///   flick   she lets go, and the hand carries on out to her left and turns palm up while her head
///           tosses the other way, chin up. The hair flip
///   hold    she keeps it there, turns to the camera and starts talking
///   lower   the hand goes back where it was
///
/// BondRopes draws the cloth. This tells it how far down the cloth is (GagDown) and puts her fingers
/// on it (GagFront), so the two can't come apart. Both endings wait on BeforeHerLine: SliceCoordinator after
/// the strike, BondStruggle when she's slipped every rope. No gag in the scene, or this switched off: they
/// go straight to the line, as before.
///
/// Every angle and place here is on her body: x to her right, y up, z in front of her.
/// </summary>
public class CassieGagDriver : CassieRigLayer
{
	[Header("Scene (found by itself if empty)")]
	[SerializeField] private PlayerController player;
	[SerializeField] private BondRopes ropes;
	[SerializeField] private CassieStruggleDriver torso;
	[SerializeField] private Animator animator;

	[Header("Timing (s)")]
	[Tooltip("Her hand comes up to her mouth.")]
	[SerializeField] private float reach = 0.45f;
	[Tooltip("Her fingers go in behind the cloth and lift it out.")]
	[SerializeField] private float hook = 0.14f;
	[Tooltip("Down past her chin.")]
	[SerializeField] private float pull = 0.3f;
	[Tooltip("She lets go and the hand carries on out: the flourish.")]
	[SerializeField] private float flick = 0.34f;
	[Tooltip("She keeps it there while she starts talking.")]
	[SerializeField] private float hold = 0.9f;
	[Tooltip("The hand goes back where it was.")]
	[SerializeField] private float lower = 0.8f;
	[Tooltip("Her line starts this long after she lets go of the gag.")]
	[SerializeField] private float lineAfter = 0.5f;

	[Header("Her hand (written for her left)")]
	[Tooltip("How far round from the middle of her mouth she hooks it, towards her left (m).")]
	[SerializeField] private float hookSide = 0.024f;
	[Tooltip("Where her fingers end up, from the middle of her chest (m).")]
	[SerializeField] private Vector3 flickTo = new Vector3(-0.37f, 0.23f, 0.13f);
	[Tooltip("Which way they point.")]
	[SerializeField] private Vector3 flickFingers = new Vector3(-0.75f, 0.5f, 0.3f);
	[Tooltip("Which way her palm faces.")]
	[SerializeField] private Vector3 flickPalm = new Vector3(0.45f, 0.85f, 0.1f);
	[Tooltip("How far her fingers whip past the end before they settle, as a share of the whole turn.")]
	[Range(0f, 0.4f)] [SerializeField] private float whip = 0.14f;

	[Header("Her head (deg: x = chin down, y = turned to her right, z = tipped to her left)")]
	[Tooltip("Tipping to meet her hand.")]
	[SerializeField] private Vector3 meet = new Vector3(8f, -8f, 10f);
	[Tooltip("Chin up over the cloth as it goes by.")]
	[SerializeField] private Vector3 over = new Vector3(-12f, -4f, 5f);
	[Tooltip("The toss.")]
	[SerializeField] private Vector3 toss = new Vector3(-22f, 26f, -14f);
	[Tooltip("How she holds it to say her line, on top of facing the camera.")]
	[SerializeField] private Vector3 talk = new Vector3(-10f, 0f, 9f);
	[Tooltip("She turns her head to the camera to say it, as far as this (deg).")]
	[Range(0f, 70f)] [SerializeField] private float faceCamera = 50f;
	[Tooltip("How far she sits up out of her slouch (deg).")]
	[Range(0f, 20f)] [SerializeField] private float sitUp = 7f;

	[Header("Her mouth: a stand-in until her face has one")]
	[SerializeField] private CassieMouth mouth = new CassieMouth();

	const float NeckShare = 0.4f;
	/// In her left hand's own space her fingers run along +y and her palm faces -x (her right hand's faces +x).
	/// This is the crook of her curled fingers, where the cloth sits.
	static readonly Vector3 Crook = new Vector3(-0.030f, 0.092f, 0f);
	/// Neither her elbow nor her hand goes lower than this above the floor, if she's lying on it (m).
	const float OffFloor = 0.05f;

	static CassieGagDriver _her;
	private float _t = -1f;          // seconds since her hand started up. Under 0 = still gagged
	private float _cam;              // eased turn to the camera (deg)
	private float _camVel;

	/// <summary>One of her arms, as the avatar has it standing with her arms out. Turned from there, it never
	/// twists oddly.</summary>
	private class Arm
	{
		public Transform up, lo, hand;
		public Quaternion upOut, loOut, handOut;
		public Vector3 upAlong, loAlong;
		public float a, b;
	}
	private Transform _chest;
	private Arm _left, _right, _arm;   // the one she's using
	private float _side = 1f;          // 1 = her left, -1 = her right
	private bool _looked;
	private float _floor;
	private float _twist, _roll, _swing;   // how the pose underneath has her upper arm and forearm turned, and her elbow swung (deg)
	private bool _pick = true;             // choose which way round those three go

	// When she lets go of the cloth, from her chest: her hand carries on from there.
	private Vector3 _letGo, _letGoSpeed;
	private float _letGoTime;

	private float LetGo => reach + hook + pull;
	private float Done => LetGo + flick + hold + lower;

	/// <summary>The endings wait on this before her line. It ends at once if she has no gag to pull down,
	/// or already has.</summary>
	public static IEnumerator BeforeHerLine()
	{
		CassieGagDriver her = _her;
		if (her == null || !her.isActiveAndEnabled || !her.Begin()) yield break;
		float giveUp = Time.time + her.LetGo + her.lineAfter + 2f;
		while (her != null && her.isActiveAndEnabled && her._t < her.LetGo + her.lineAfter && Time.time < giveUp)
			yield return null;
	}

	/// <summary>Starts it. False if there's nothing to pull down.</summary>
	public bool Begin()
	{
		if (_t >= 0f || !FindArms() || !ropes.PartFrame(_chest, out Quaternion chest)
			|| !ropes.GagFront(hookSide, out _, out _, out _)) return false;
		bool onHerLeft = (chest * Vector3.right).y > 0.5f;
		_arm = onHerLeft && _right != null ? _right : _left;
		_side = _arm == _left ? 1f : -1f;
		_floor = ropes.FloorUnder(_chest.position);
		_t = 0f;
		_cam = _camVel = 0f;
		_pick = true;
		_letGoSpeed = Vector3.zero;
		ropes.GagDown = Down;
		return true;
	}

	[ContextMenu("Play it again (in play mode)")]
	private void Again()
	{
		_t = -1f;
		if (ropes != null) ropes.GagDown = null;
		mouth.Hide();
		Begin();
	}

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Spine);
		Declare(HumanBodyBones.Neck);
		Declare(HumanBodyBones.Head);
		Declare(HumanBodyBones.LeftUpperArm);
		Declare(HumanBodyBones.LeftLowerArm);
		Declare(HumanBodyBones.LeftHand);
		Declare(HumanBodyBones.RightUpperArm);
		Declare(HumanBodyBones.RightLowerArm);
		Declare(HumanBodyBones.RightHand);
	}

	protected override void Awake()
	{
		base.Awake();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (ropes == null && player != null) ropes = player.GetComponent<BondRopes>();
		if (ropes == null) ropes = FindFirstObjectByType<BondRopes>();
		if (torso == null) torso = GetComponent<CassieStruggleDriver>();
		if (animator == null) animator = GetComponent<Animator>();
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		_her = this;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (_her == this) _her = null;
		if (_t >= 0f) _t = Mathf.Max(_t, Done);   // the gag doesn't stop halfway down
		if (torso != null) torso.Composed = 0f;
		mouth.Hide();
	}

	private void OnDestroy() => mouth.Clear();

	private bool FindArms()
	{
		if (_looked) return _left != null;
		if (ropes == null || animator == null) return false;
		_looked = true;
		Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
		_chest = neck != null ? neck.parent : null;
		if (_chest == null) return false;
		_right = FindArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
		_left = FindArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
		return _left != null;
	}

	private Arm FindArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
	{
		var arm = new Arm
		{
			up = animator.GetBoneTransform(upper), lo = animator.GetBoneTransform(lower), hand = animator.GetBoneTransform(hand),
		};
		if (arm.up == null || arm.lo == null || arm.hand == null) return null;
		if (!ropes.PartFrame(arm.up, out Quaternion u) || !ropes.PartFrame(arm.lo, out Quaternion l)
			|| !ropes.PartFrame(arm.hand, out Quaternion h)) return null;
		arm.upOut = Quaternion.Inverse(u) * arm.up.rotation;
		arm.loOut = Quaternion.Inverse(l) * arm.lo.rotation;
		arm.handOut = Quaternion.Inverse(h) * arm.hand.rotation;
		Vector3 e = arm.lo.position - arm.up.position, w = arm.hand.position - arm.lo.position;
		arm.a = e.magnitude;
		arm.b = w.magnitude;
		if (arm.a < 1e-4f || arm.b < 1e-4f) return null;
		arm.upAlong = Quaternion.Inverse(arm.up.rotation) * (e / arm.a);
		arm.loAlong = Quaternion.Inverse(arm.lo.rotation) * (w / arm.b);
		return arm;
	}

	/// <summary>A place or direction written for her left, on the side she's using.</summary>
	private Vector3 Side(Vector3 v) => new Vector3(v.x * _side, v.y, v.z);
	private Vector3 Side(float x, float y, float z) => new Vector3(x * _side, y, z);

	// ---- The cloth ----------------------------------------------------------------------

	/// <summary>How far down the cloth was, `ago` seconds ago: 0 between her teeth, 1 hanging round her neck.</summary>
	private float Down(float ago)
	{
		const float lifted = 0.07f, held = 0.55f;   // out of her mouth; under her chin, where she lets it go
		float t = _t - reach - ago;
		if (t <= 0f) return 0f;
		if (t < hook) return lifted * Ease(t / hook);
		t -= hook;
		float speed = (held - lifted) / Mathf.Max(0.01f, pull);   // how fast it's going when she lets go
		if (t < pull) { float u = t / pull; return Mathf.Lerp(lifted, held, u * u * (2f - u)); }
		t -= pull;
		// Then it drops, and gives one small bounce.
		const float drag = 13f;
		float fall = (Mathf.Sqrt(speed * speed + 4f * drag * (1f - held)) - speed) / (2f * drag);
		if (t < fall) return held + speed * t + drag * t * t;
		t = (t - fall) / 0.17f;
		return t < 1f ? 1f - 0.05f * Mathf.Sin(Mathf.PI * t) : 1f;
	}

	// ---- Her head and back --------------------------------------------------------------

	public override void Contribute(float dt)
	{
		if (_t < 0f) return;
		_t += dt;
		float t = _t, up = Ease(t / reach), tossed = LetGo + 0.17f, settled = tossed + 0.42f;
		if (torso != null) torso.Composed = up;

		Vector3 head = Track(t, 0f, Vector3.zero, reach, meet, LetGo - 0.06f, over, tossed, toss, settled, talk);
		head.y *= _side;
		head.z *= _side;
		float turn = Ease((t - tossed + 0.1f) / 0.5f);
		_cam = Mathf.SmoothDamp(_cam, CameraSide() * turn, ref _camVel, 0.12f, Mathf.Infinity, dt);
		head.y += _cam;
		head.x -= 2.5f * mouth.Jaw;   // it works with her words
		AddLocalEuler(HumanBodyBones.Neck, head.x * NeckShare, head.y * NeckShare, head.z * NeckShare);
		AddLocalEuler(HumanBodyBones.Head, head.x * (1f - NeckShare), head.y * (1f - NeckShare), head.z * (1f - NeckShare));

		Vector3 back = Track(t, 0f, Vector3.zero, reach, new Vector3(-0.3f * sitUp, -2f, 1.5f), LetGo - 0.06f, new Vector3(-0.6f * sitUp, -3f, 1f),
			tossed, new Vector3(-1.2f * sitUp, 7f, -3f), settled, new Vector3(-sitUp, 2f, -1f));
		AddLocalEuler(HumanBodyBones.Spine, back.x, back.y * _side, back.z * _side);
	}

	/// <summary>How far round her chest the camera is, + = to her right (deg), no further than she can turn.</summary>
	private float CameraSide()
	{
		Camera cam = Camera.main;
		if (cam == null || _chest == null || !ropes.PartFrame(_chest, out Quaternion chest)) return 0f;
		Vector3 to = cam.orthographic ? -cam.transform.forward : cam.transform.position - _chest.position;
		to = Quaternion.Inverse(chest) * to;
		to.y = 0f;
		if (to.sqrMagnitude < 1e-6f) return 0f;
		return Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -faceCamera, faceCamera);
	}

	// ---- Her hand -----------------------------------------------------------------------

	public override void PostApply(float dt)
	{
		if (_t < 0f) return;
		DrawMouth(dt);
		if (_t >= Done || _arm == null || !ropes.PartFrame(_chest, out Quaternion chest)) return;
		if (!ropes.GagFront(hookSide * _side, out Vector3 front, out _, out _)) return;
		Quaternion toChest = Quaternion.Inverse(chest);
		front = toChest * (front - _chest.position);

		// Palm to her face, her fingers in behind the cloth from the side. Then trailing it down.
		Quaternion hooked = Turned(Side(0.72f, 0.69f, 0.05f), Side(0.05f, 0f, -1f));
		Quaternion pulled = Turned(Side(0.42f, 0.86f, -0.3f), Side(0.05f, -0.3f, -1f));
		Quaternion flicked = Turned(Side(flickFingers), Side(flickPalm));
		Vector3 elbowOut = Side(-1f, -0.7f, 0.1f).normalized, elbowIn = Side(-0.35f, -1f, -0.15f).normalized;

		// On her cloth, or out to her side: `under` is how much of it is still the pose underneath.
		Vector3 at, pole, endAt = front, endPole = elbowOut;
		Quaternion turned, endTurned = hooked;
		float under = 0f;
		if (_t < reach)
		{
			under = 1f - Ease(_t / reach);
			at = front;
			turned = hooked;
			pole = elbowOut;
		}
		else if (_t < LetGo)
		{
			at = front;
			turned = Quaternion.Slerp(hooked, pulled, Ease((_t - reach - hook * 0.5f) / (hook * 0.5f + pull)));
			pole = elbowOut;
			if (_letGoTime > 0f && dt > 0f) _letGoSpeed = (at - _letGo) / dt;
			_letGo = at;
			_letGoTime = _t;
		}
		else
		{
			// Her fingers come after her wrist, and whip past the end of it.
			float t = _t - _letGoTime, u = Mathf.Clamp01(t / flick);
			endAt = Side(flickTo) + Side(0.02f, -0.03f, 0f) * Ease((t - flick) / hold);
			endTurned = flicked;
			endPole = elbowIn;
			at = Swing(_letGo, _letGoSpeed * flick, endAt, Vector3.zero, u);
			turned = Quaternion.SlerpUnclamped(pulled, flicked, Whip(t - 0.04f, flick * 0.8f));
			pole = Vector3.Lerp(elbowOut, elbowIn, Ease(u));
			under = Ease((t - flick - hold) / lower);
		}

		if (under <= 0f)
		{
			_pick = true;
			Solve(_chest.position + chest * at, chest * turned, chest * pole, chest, _floor + OffFloor, out Quaternion u, out Quaternion l, out float palm);
			Bend(u, 0f, l, palm * 0.5f, chest * turned);
			return;
		}

		// Up from the pose underneath, or back to it. Her hand goes in an arc in front of her. Her elbow, and the
		// twist of her arm, go over with it, so where it's all the pose underneath it is that pose, to the degree.
		Quaternion wasTurned = _arm.hand.rotation, wasUp = _arm.up.rotation, wasLo = _arm.lo.rotation;
		Vector3 s = _arm.up.position, was = _arm.hand.position + wasTurned * Side(Crook), wasElbow = _arm.lo.position;
		Solve(was, wasTurned, wasElbow - (s + _arm.hand.position) * 0.5f, chest, float.NegativeInfinity,
			out Quaternion up0, out Quaternion lo0, out _);
		Vector3 end = _chest.position + chest * endAt;
		Solve(end, chest * endTurned, chest * endPole, chest, _floor + OffFloor, out Quaternion up1, out _, out float endPalm);
		float twist = TurnAbout(up0, wasUp, wasUp * _arm.upAlong), roll = TurnAbout(lo0, wasLo, wasLo * _arm.loAlong);
		_twist = Along(_pick ? 0f : _twist, twist);
		_roll = Along(_pick ? endPalm * 0.5f : _roll, roll);

		Vector3 hand = Vector3.Lerp(_chest.position + chest * at, was, under)
			+ chest * Side(-0.035f, 0f, 0.07f) * Mathf.Sin(Mathf.PI * under);
		hand.y = Mathf.Max(hand.y, Mathf.Min(_floor + OffFloor, Mathf.Min(end.y, was.y)));
		Quaternion turn = Quaternion.Slerp(chest * turned, wasTurned, under);

		// Both elbows brought round to where her hand is now, then from the one to the other.
		Vector3 n = (hand - turn * Side(Crook) - s).normalized;
		Vector3 from = Elbow(s, end - chest * endTurned * Side(Crook), s + up1 * _arm.upAlong * _arm.a, n);
		_swing = Along(_pick ? 0f : _swing, Vector3.SignedAngle(from, Elbow(s, _arm.hand.position, wasElbow, n), n));
		_pick = false;
		Solve(hand, turn, Quaternion.AngleAxis(_swing * under, n) * from, chest,
			Mathf.Lerp(_floor + OffFloor, Mathf.Min(_floor + OffFloor, wasElbow.y), under), out Quaternion up, out Quaternion lo, out _);
		Bend(up, _twist * under, lo, Mathf.Lerp(endPalm * 0.5f, _roll, under), turn);
	}

	/// <summary>Which way her elbow goes from the line shoulder to wrist, brought round with her arm to where her
	/// hand is that way (`n`) instead.</summary>
	private static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 elbow, Vector3 n)
	{
		Vector3 was = (wrist - shoulder).normalized;
		return Quaternion.FromToRotation(was, n) * Vector3.ProjectOnPlane(elbow - shoulder, was);
	}

	/// <summary>How she'd bend her arm to bring the crook of her fingers to `at`, with her hand turned like that,
	/// her elbow towards `pole` and no lower than `low`. `palm` is how far her hand is turned about her forearm
	/// (deg): turning her palm is her forearm's work, so half of it shows at her wrist and half at her elbow.</summary>
	private void Solve(Vector3 at, Quaternion turned, Vector3 pole, Quaternion chest, float low, out Quaternion up, out Quaternion lo, out float palm)
	{
		Arm arm = _arm;
		Vector3 s = arm.up.position, to = at - turned * Side(Crook) - s;
		float d = Mathf.Clamp(to.magnitude, Mathf.Abs(arm.a - arm.b) + 1e-3f, (arm.a + arm.b) * 0.9995f);
		Vector3 n = to.normalized, side = Vector3.ProjectOnPlane(pole, n);
		if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(chest * Vector3.down, n);
		side = side.normalized;
		float along = (arm.a * arm.a - arm.b * arm.b + d * d) / (2f * d), off = Mathf.Sqrt(Mathf.Max(0f, arm.a * arm.a - along * along));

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
		Quaternion straight = Quaternion.LookRotation(arm.upOut * arm.upAlong, Vector3.forward);
		up = (bend.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(elbow - s, bend) : chest * straight)
			* Quaternion.Inverse(straight) * arm.upOut;
		lo = up * Quaternion.Inverse(arm.upOut) * arm.loOut;
		lo = Quaternion.FromToRotation(lo * arm.loAlong, wrist - elbow) * lo;
		Quaternion hand = lo * Quaternion.Inverse(arm.loOut) * arm.handOut;
		palm = TurnAbout(hand, turned, (wrist - elbow).normalized);
	}

	private void Bend(Quaternion up, float twist, Quaternion lo, float roll, Quaternion hand)
	{
		_arm.up.rotation = Quaternion.AngleAxis(twist, up * _arm.upAlong) * up;
		_arm.lo.rotation = Quaternion.AngleAxis(roll, lo * _arm.loAlong) * lo;
		_arm.hand.rotation = hand;
	}

	/// <summary>How far `b` is turned from `a` about `axis` (deg, the short way).</summary>
	private static float TurnAbout(Quaternion a, Quaternion b, Vector3 axis)
	{
		Quaternion q = b * Quaternion.Inverse(a);
		return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.x * axis.x + q.y * axis.y + q.z * axis.z, q.w) * Mathf.Rad2Deg);
	}

	/// <summary>The angle `now`, counted the way round that's nearest to `last`, so it never jumps a whole turn.</summary>
	private static float Along(float last, float now) => last + Mathf.DeltaAngle(last, now);

	/// <summary>The hand she's using with its fingers this way and its palm that way.</summary>
	private Quaternion Turned(Vector3 fingers, Vector3 palm) =>
		Quaternion.LookRotation(Vector3.Cross(fingers, palm) * _side, fingers);

	// ---- Her mouth ----------------------------------------------------------------------

	private void DrawMouth(float dt)
	{
		Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
		if (Down(0f) < 0.12f || head == null || !ropes.PartFrame(head, out Quaternion frame)) { mouth.Hide(); return; }
		string line = null;
		float through = 0f;
		if (MutterSystem.Instance != null && !MutterSystem.Instance.Saying(MutterSystem.Speaker.Cassie, out line, out through))
			line = null;
		mouth.Show(head.position, frame, ropes.GagCloth, line, through, dt);
	}

	// ---- Shapes -------------------------------------------------------------------------

	private static float Ease(float x)
	{
		x = Mathf.Clamp01(x);
		return x * x * (3f - 2f * x);
	}

	/// <summary>0 to 1 like something springy: it starts softly, is past the end by `whip` after `rise` seconds, and
	/// settles.</summary>
	private float Whip(float t, float rise)
	{
		if (t <= 0f) return 0f;
		float w = Mathf.PI / rise, s = -Mathf.Log(Mathf.Clamp(whip, 0.001f, 0.6f)) / rise;
		return 1f - Mathf.Exp(-s * t) * (Mathf.Cos(w * t) + s / w * Mathf.Sin(w * t));
	}

	/// <summary>From a to b, leaving with `va` and arriving with `vb` (both per unit of u).</summary>
	private static Vector3 Swing(Vector3 a, Vector3 va, Vector3 b, Vector3 vb, float u)
	{
		float u2 = u * u, u3 = u2 * u;
		return a * (2f * u3 - 3f * u2 + 1f) + va * (u3 - 2f * u2 + u) + b * (3f * u2 - 2f * u3) + vb * (u3 - u2);
	}

	/// <summary>A smooth path through five poses at five times: no corners.</summary>
	private static Vector3 Track(float t, float t0, Vector3 a, float t1, Vector3 b, float t2, Vector3 c, float t3, Vector3 d, float t4, Vector3 e)
	{
		if (t <= t0) return a;
		if (t >= t4) return e;
		Vector3 vb = (c - a) / (t2 - t0), vc = (d - b) / (t3 - t1), vd = (e - c) / (t4 - t2);
		if (t < t1) return Swing(a, Vector3.zero, b, vb * (t1 - t0), (t - t0) / (t1 - t0));
		if (t < t2) return Swing(b, vb * (t2 - t1), c, vc * (t2 - t1), (t - t1) / (t2 - t1));
		if (t < t3) return Swing(c, vc * (t3 - t2), d, vd * (t3 - t2), (t - t2) / (t3 - t2));
		return Swing(d, vd * (t4 - t3), e, Vector3.zero, (t - t3) / (t4 - t3));
	}
}
