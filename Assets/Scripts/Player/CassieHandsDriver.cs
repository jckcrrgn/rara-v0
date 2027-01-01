using UnityEngine;

/// <summary>
/// Hands layer (Day 208). Mechanically there are three hand states; this is the layer that
/// makes the third one visible.
///
///   Bound      wrists behind her back, together. Rest pose + CassieStruggleDriver's grind.
///   Feigning   free but hidden: the SAME pose as bound. He must not be able to tell.
///              This layer contributes nothing. CassieSitDriver adds the compliant dip.
///   Hands out  both hands forward on the selected knot, working it. This layer.
///
/// HOW
/// ---
/// Two-bone IK per arm (upper arm + forearm), aimed at the knot of the selected bond: the one
/// BondRopes draws (Day 267). A bond it draws no knot for gets a computed one, its anchor
/// midpoint on her body (BondStruggle.TryAnchorWorld) plus knotOffset, so this needs no scene
/// setup. Hands out with nothing untieable selected: hands rest in her lap.
/// From one to the other they travel, in front of her knees (Day 266).
///
/// DOWN HER LEGS (Day 267)
/// -----------------------
/// Each rope on her legs is untied on its own: above her knees, below them, her ankles. She turns
/// to face her legs, leans as far as that knot needs, and when the rope falls her hands go on to
/// the next one's knot.
/// Never while the wrists are bound: a bound bond is worked by the bound + struggle pose.
/// Lives on Cassie_D136 (the live model), next to CassieRig and the other layers.
///
/// FOLD (Day 209): seated, a fixed lean leaves the ankle knot ~0.2 m out of reach. Now the
/// reach decides the lean: PostApply measures how far the shoulders must tip for both wrists
/// to land, Contribute eases the spine + chest pitch there next frame (cap maxFoldPitch). The
/// deep fold is the tell: the further she reaches, the more it shows. Comes back inside
/// handsBackTime with the hands.
///
/// The IK has to see where the torso lean leaves the shoulders, so it runs in PostApply,
/// after CassieRig has written every bone. The torso lean that makes the reach possible
/// is contributed normally, in Contribute, so it's in the pose the IK reads.
///
/// IK sets world rotations on top of the composed pose and never touches the skeleton,
/// so the bone-roll invariant holds.
///
/// THE WAY BEHIND HER (Day 266, Jack: "Right now they just snap back there.")
/// --------------------------------------------------------------------------
/// It used to blend one pose into the other. From her lap that was a single frame, because the
/// place her hands were aimed at went as soon as she hid them, and from her ankles they went
/// through the seat and her hips. Now each hand travels: elbows out, round her side, in behind
/// her. Her right wrist lands first and the left one lands across it, while she sits up. Bringing
/// them out is the same way round. It ends in exactly the pose underneath, so he can't tell.
///
/// TIMING = THE MECHANIC
/// ---------------------
/// Out: reachTime (0.25 s). Back: BondStruggle.handsBackTime (0.4 s), which IS the hide
/// budget — BondStruggle clears handsOut at the end of the same 0.4 s, so what the player
/// sees matches what the guard sees.
///
/// YIELDS
/// ------
/// The strike owns the arms while it plays or holds (CassieStrikeDriver.OwnsArms) and takes them
/// from wherever they are, over reachTime. Day 214: a held item (the bottle) no longer yields. Out,
/// it rides to her lap with the hands; hidden, it's back behind her (heldItemShowsOut).
///
/// WORK MOTION
/// -----------
/// Each untie input tugs both hands along the pressed direction in screen space — the
/// same direction the bight will point. A fumble is a short, smaller tug back.
///
/// ELBOWS TIED (Day 262, Jack)
/// ---------------------------
/// The first tie crosses her wrists behind her: that's her rest pose, and this layer leaves it
/// alone. Once he's tied her elbows too (the first catch), her elbows are pulled together behind
/// her back and her wrists are tied side by side instead. It rides her lean, and keeps the wrist
/// grind the struggle adds. Working the elbow rope loose lets her elbows drift apart a little;
/// when it falls they spring apart, and her wrists stay side by side, because that's how he tied
/// them. The switch from crossed happens under the catch's black screen. Pose only: nothing in
/// BondStruggle reads it. BondRopes draws the rope to match.
///
/// Unverified on this rig: pole side, knot offset, hand spread. All set by eye in the
/// scene. Gizmos draw the targets and poles with the component selected.
/// </summary>
public class CassieHandsDriver : CassieRigLayer
{
	[Header("Sources")]
	[Tooltip("Cassie's PlayerController. Empty = found in scene.")]
	[SerializeField] private PlayerController player;
	[Tooltip("Empty = found on the player.")]
	[SerializeField] private BondStruggle struggle;
	[Tooltip("Empty = found on this object. Yields the arms to it while it plays or holds.")]
	[SerializeField] private CassieStrikeDriver strike;
	[Tooltip("Empty = found on this object. The wriggle's clock and size come from it.")]
	[SerializeField] private CassieStruggleDriver torso;
	[Tooltip("Cassie's Humanoid Animator. Empty = found on this object, parents, children.")]
	[SerializeField] private Animator animator;
	[Tooltip("Empty = found in the scene. Where the knot on each leg rope is drawn.")]
	[SerializeField] private BondRopes ropes;

	[Header("Timing")]
	[Tooltip("Seconds for the hands to come out to the knot. Back uses BondStruggle.handsBackTime.")]
	[SerializeField] private float reachTime = 0.25f;
	[Tooltip("Day 267: one rope's off. Seconds for her hands to go on to the next one's knot.")]
	[SerializeField] private float nextKnotTime = 0.5f;

	[Header("Torso (makes the reach possible)")]
	[Tooltip("Spine pitch (degrees, + forward like the struggle lean) while reaching a knot.")]
	[SerializeField] private float reachSpinePitch = 25f;
	[Tooltip("Chest pitch while reaching a knot.")]
	[SerializeField] private float reachChestPitch = 12f;
	[Tooltip("Share of the lean kept for the lap rest (hands out, no knot).")]
	[Range(0f, 1f)] [SerializeField] private float lapLeanShare = 0.25f;
	[Tooltip("Day 267: her legs swing off to one side of the chair. How far she turns to face them at a knot: " +
		"1 = square to them, 0 = she leans straight ahead.")]
	[Range(0f, 1f)] [SerializeField] private float turnToLegs = 1f;

	[Header("Fold (Day 209: the reach decides the lean)")]
	[Tooltip("Total forward pitch cap (spine + chest, degrees) at a knot. The two pitches above " +
		"are the MINIMUM lean and the spine/chest split. Past the minimum she folds exactly as far " +
		"as the knot needs, up to this.")]
	[SerializeField] private float maxFoldPitch = 60f;
	[Tooltip("Metres short of a dead-straight arm the fold aims for. Keeps a little elbow bend.")]
	[SerializeField] private float reachMargin = 0.03f;
	[Tooltip("Day 209: share of the fold PAST the minimum lean that goes to the pelvis (hip " +
		"flexion), not the spine. People fold at the hip. The thighs are counter-rotated so the " +
		"legs and the seat contact stay put. 0 = old spine-only fold.")]
	[Range(0f, 1f)] [SerializeField] private float hipFoldShare = 0.6f;

	[Header("Her knees (Day 267)")]
	[Tooltip("The least she leans at the knots above and below her knees, in place of the two pitches above (deg, " +
		"spine + chest). They're close to her, so she needn't lean as far.")]
	[SerializeField] private float kneeLean = 42f;

	[Header("Targets")]
	[Tooltip("Only for a bond BondRopes draws no knot for. Knot = bond anchor midpoint + this, in her facing " +
		"frame (x right, y up, z forward).")]
	[SerializeField] private Vector3 knotOffset = new Vector3(0f, 0.06f, 0.05f);
	[Tooltip("Lap rest, as a blend from her hips (0) to her knees (1), plus lapLift up.")]
	[Range(0f, 1f)] [SerializeField] private float lapAlongThigh = 0.55f;
	[SerializeField] private float lapLift = 0.06f;
	[Tooltip("Distance between the two hand targets, metres, across her facing.")]
	[SerializeField] private float handSpread = 0.08f;
	[Tooltip("Wrist sits this far short of the target, towards the shoulder: the fingers do the " +
		"work, not the wrist bone. ~half her hand length (0.16).")]
	[SerializeField] private float wristBack = 0.07f;
	[Tooltip("Day 267: at a knot, how much of that is straight off her, not up toward her shoulder, so her hands come at it " +
		"from in front of her legs and not through her knees. 1 = half and half.")]
	[SerializeField] private float wristOff = 1f;

	[Header("Elbow pole")]
	[Tooltip("Where each elbow points, from the shoulder, in her facing frame. x is mirrored per " +
		"side (+ = outward). Flip y or z if the elbows bend the wrong way.")]
	[SerializeField] private Vector3 elbowPole = new Vector3(0.35f, -0.1f, -0.1f);

	[Header("Hiding her hands (Day 266)")]
	[Tooltip("On the way behind her and back, each hand goes round her side here (m): out, up and forward from between her hip joints.")]
	[SerializeField] private Vector3 roundHerSide = new Vector3(0.25f, 0.15f, 0.04f);
	[Tooltip("...then in here, between her back and the back of the chair.")]
	[SerializeField] private Vector3 inBehindHer = new Vector3(0.175f, 0.13f, -0.155f);
	[Tooltip("Coming from her ankles they swing this far out and forward first, to clear her knees and the seat (m).")]
	[SerializeField] private Vector2 clearHerKnees = new Vector2(0.17f, 0.17f);
	[Tooltip("Where her elbows point on the way round: out, up, forward.")]
	[SerializeField] private Vector3 elbowsGoingRound = new Vector3(1f, -0.5f, -0.35f);
	[Tooltip("Her right hand gets there first, and the left one lands across it. How far behind it is, as a share of handsBackTime.")]
	[Range(0f, 0.5f)] [SerializeField] private float secondHandLate = 0.12f;

	[Header("Elbows tied (Day 262)")]
	[Tooltip("Once he's tied her elbows: elbows pulled together behind her, wrists side by side. Off = she " +
		"keeps the crossed wrists of the first tie.")]
	[SerializeField] private bool elbowPose = true;
	[Tooltip("How far apart her elbows are when that rope is tight (m, middle to middle). Her arms are 0.074 across.")]
	[SerializeField] private float elbowGap = 0.088f;
	[Tooltip("How far apart they go once that rope is off but her wrists are still tied (m).")]
	[SerializeField] private float elbowGapFree = 0.31f;
	[Tooltip("How much of that she wins back by working the elbow rope loose, before it falls.")]
	[Range(0f, 1f)] [SerializeField] private float elbowGive = 0.25f;
	[Tooltip("How far apart her wrists are, side by side (m, middle to middle). Her forearms are 0.056 across.")]
	[SerializeField] private float wristGap = 0.064f;
	[Tooltip("Where her wrists hang, from between her shoulders (m): x = down her back, y = out behind her. " +
		"Under 0.23 out, her thumbs go into the chair's seat.")]
	[SerializeField] private Vector2 wristsHang = new Vector2(0.395f, 0.25f);
	[Tooltip("Seconds for her elbows to spring apart when the rope falls.")]
	[SerializeField] private float elbowTime = 0.35f;

	[Header("Wriggling in the rope (Day 263)")]
	[Tooltip("Her wrists work past each other, one up as the other goes down (m each, at full effort).")]
	[Range(0f, 0.03f)] [SerializeField] private float wristSaw = 0.018f;
	[Tooltip("Working her elbows, the pair of them shift this far side to side behind her (m).")]
	[Range(0f, 0.04f)] [SerializeField] private float elbowShift = 0.016f;

	[Header("Work motion")]
	[Tooltip("Tug distance per correct untie input, metres, along the pressed direction.")]
	[SerializeField] private float workAmplitude = 0.035f;
	[Tooltip("Tug duration, seconds. Out and back.")]
	[SerializeField] private float workTime = 0.16f;
	[Tooltip("Fumble tug, as a share of workAmplitude, back toward the knot.")]
	[Range(0f, 1f)] [SerializeField] private float fumbleShare = 0.4f;

	[Header("Debug")]
	[Tooltip("Tuning only. Holds the reach on the selected bond's knot even while her wrists " +
		"are bound, so you can set knotOffset / pole / lean without freeing her first. Only for " +
		"bonds that have a knot (untieable: the ropes on her legs). Wrists or elbows selected = " +
		"nothing, as in play. Remember to untick.")]
	[SerializeField] private bool debugForceReach = false;
	[Tooltip("Day 214: holding the bottle with hands out shows it — hands in her lap, bottle in " +
		"front. LB tucks it behind her back. Off = the old Day 208 yield: the bottle always " +
		"sits behind her back, even while the guard counts her hands as out.")]
	[SerializeField] private bool heldItemShowsOut = true;

	private float _weight;        // her torso: 0 = sitting (bound / feigning), 1 = leaning to where her hands are
	private float _left, _right;  // Day 266: each hand. 0 = behind her, 1 = at the knot or in her lap
	private float _hidingFor;     // seconds since she started to hide them
	private float _yield;         // 1 = the strike has her arms
	private float _atKnot;        // where in front: 0 = her lap, 1 = the knot
	private Vector3 _knotAt;      // the last knot, in the rig's space
	private Vector3 _knotOff;     // ...and which way is off her there
	private Vector3 _offHer;      // that in the world, as much of it as her hands are at a knot (wristOff)
	private int _knotOn = -1;     // Day 267: whose knot it is
	private float _next = 1f;     // going on to the next one: 0 = at the last, 1 = there
	private Vector3 _lastAt, _lastOff;     // the last one
	private float _lastLeast, _lastFold;   // and how far she was leaning there
	private float _lean;          // eased torso share: 1 at a knot, lapLeanShare in the lap
	private float _workT = 1f;    // 0..1 through the current tug; 1 = idle
	private Vector3 _workDir;     // world-space tug direction, signed
	private float _least;         // Day 267: eased minimum pitch, degrees. Less at her knees
	private float _fold;          // eased extra pitch past the minimum, degrees
	private float _foldWanted;    // what the last PostApply asked for
	private float _applied;       // total pitch applied this frame (hips + spine + chest)
	private Quaternion _hipsRest;                       // seated rest local rotation
	private Vector3 _hipsRestPos;                       // seated rest local position
	private Quaternion _legRelL, _legRelR;              // thigh world rotation, in the Hips PARENT's frame
	private Vector3 _jointsRel;                         // hip-joint midpoint, in the Hips parent's frame
	private float _hipsDeg;                             // pelvis pitch applied this frame
	private bool _hipsOk;
	private Vector3 _gizL, _gizR, _gizPoleL, _gizPoleR;
	private bool _gizValid;

	// Day 262: her arms at rest, for the elbows-tied pose.
	private struct ArmRest
	{
		public Transform up, lo, hand;
		public Quaternion upRel;               // upper arm, seen from her chest
		public Quaternion loLocal, handLocal;  // forearm and hand
		public Vector3 upAlong, loAlong;       // which way each bone runs, in its own space
		public float a, b;                     // how long each is
	}
	private ArmRest _armL, _armR;
	private Transform _chest;                      // the bone her neck grows out of
	private Vector3 _chestUp;                      // up her back, in that bone's space
	private Vector3 _midRest, _upRest, _fwdRest;   // between her shoulders, and her chest's up and front, in the rig's space
	private bool _armsOk;
	private float _shift;                          // Day 263: her tied elbows, off centre (m)
	private float _side = -1f;                     // her wrists are side by side: 0 = crossed, 1 = side by side. Under 0 = not started
	private float _elbows;                         // her elbows are pulled together: 1 = tight
	private float _elbowNeat;                      // the elbow rope's progress when he last tightened it
	private bool _elbowTied, _duelWas;             // last frame's, to see him tie it
	private int _catchWas;

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Hips);             // Day 209: the fold at the hip
		Declare(HumanBodyBones.LeftUpperLeg);     // counter-rotated: legs stay put
		Declare(HumanBodyBones.RightUpperLeg);
		Declare(HumanBodyBones.Spine);
		Declare(HumanBodyBones.Chest);            // optional
		Declare(HumanBodyBones.LeftUpperArm);
		Declare(HumanBodyBones.LeftLowerArm);
		Declare(HumanBodyBones.RightUpperArm);
		Declare(HumanBodyBones.RightLowerArm);
		Declare(HumanBodyBones.LeftHand);         // Day 262: laid flat together, elbows tied
		Declare(HumanBodyBones.RightHand);
	}

	protected override void Awake()
	{
		base.Awake();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (struggle == null && player != null) struggle = player.GetComponent<BondStruggle>();
		if (strike == null) strike = GetComponent<CassieStrikeDriver>();
		if (torso == null) torso = GetComponent<CassieStruggleDriver>();
		if (ropes == null) ropes = FindFirstObjectByType<BondRopes>();
		if (animator == null) animator = GetComponent<Animator>();
		if (animator == null) animator = GetComponentInParent<Animator>();
		if (animator == null) animator = GetComponentInChildren<Animator>();
		if (struggle == null)
			Debug.LogWarning("[CassieHandsDriver] No BondStruggle — hands never come out (legacy level).");

		// Same moment CassieRig captures rest (Declare, above): the authored seated pose.
		if (animator != null)
		{
			Transform h = animator.GetBoneTransform(HumanBodyBones.Hips);
			Transform l = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
			Transform r = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
			_hipsOk = h != null && l != null && r != null && h.parent != null;
			if (_hipsOk)
			{
				// Rest, measured in the frame of whatever the pelvis hangs from (not driven by
				// any layer). Pinning to this frame is independent of what bones sit between
				// Hips and the thighs.
				Transform hp = h.parent;
				_hipsRest = h.localRotation;
				_hipsRestPos = h.localPosition;
				_legRelL = Quaternion.Inverse(hp.rotation) * l.rotation;
				_legRelR = Quaternion.Inverse(hp.rotation) * r.rotation;
				_jointsRel = hp.InverseTransformPoint((l.position + r.position) * 0.5f);
			}
			_armsOk = CaptureArms();   // Day 262
		}
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (struggle != null) struggle.OnUntieInput += OnUntie;
		if (struggle != null) struggle.OnPullResolved += OnPull;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (struggle != null) struggle.OnUntieInput -= OnUntie;
		if (struggle != null) struggle.OnPullResolved -= OnPull;
	}

	// ---- state ------------------------------------------------------------------------

	// Day 214: the bottle used to yield always, so she looked concealed while BondStruggle
	// (and the guard) had her hands out. Now it yields only when heldItemShowsOut is off.
	bool Yielding => (strike != null && strike.OwnsArms)
		|| (!heldItemShowsOut && player != null && player.GetHeldItem() != null);

	// Day 208 rule: her hands only leave the bound pose when they're free AND out. A
	// bound bond (wrists, elbows) is worked by the bound + struggle pose, never by reaching.
	bool RealOut => struggle != null && struggle.HandsOut && !struggle.IsHidingHands && !Yielding;

	/// <summary>Debug: the selected bond has a knot to reach, whatever her hands are doing.</summary>
	bool DebugKnot
	{
		get
		{
			if (!debugForceReach || struggle == null) return false;
			int i = struggle.Selected;
			return i >= 0 && i < struggle.bonds.Length && struggle.bonds[i].untieable && struggle.bonds[i].Bound;
		}
	}

	bool WantOut => DebugKnot || RealOut;

	bool AtKnot => DebugKnot || (struggle != null
		&& (struggle.CanUntie(struggle.Selected) || struggle.CanCut(struggle.Selected)));

	bool AtKnees => AtKnot && RoundKnees(struggle.Selected);
	bool RoundKnees(int i) => i >= 0 && i < struggle.bonds.Length && (struggle.bonds[i].limb & BoundLimbs.Knees) != 0;

	void OnUntie(int dir, bool correct)
	{
		Camera cam = Camera.main;
		if (cam == null) return;
		Vector3 up = cam.transform.up, right = cam.transform.right;
		Vector3 d = AlongHer(dir == 0 ? up : dir == 1 ? right : dir == 2 ? -up : -right, cam);
		_workDir = correct ? d : -d * fumbleShare;
		_workT = 0f;
	}

	// Day 220: a snip at the knot (scissors in hand). One short dip into the rope, the
	// same tug the untie uses, no back-and-forth.
	void OnPull(BondStruggle.PullKind kind, bool toolEngaged)
	{
		if (kind != BondStruggle.PullKind.Hit) return;
		if (struggle == null || !struggle.CanCut(struggle.Selected)) return;
		Camera cam = Camera.main;
		if (cam == null) return;
		_workDir = AlongHer(-cam.transform.up, cam);
		_workT = 0f;
	}

	/// <summary>Day 267: a tug at her knees slides along her leg. On screen it still goes the way the arrow points, but it
	/// doesn't pull her hands through her.</summary>
	Vector3 AlongHer(Vector3 d, Camera cam)
	{
		if (!AtKnees || _knotOff == Vector3.zero) return d;
		Vector3 n = animator.transform.TransformDirection(_knotOff), see = cam.transform.forward;
		float facing = Vector3.Dot(see, n);
		if (Mathf.Abs(facing) < 0.15f) return Vector3.ProjectOnPlane(d, n);   // she's side on to us there
		return Vector3.ClampMagnitude(d - see * (Vector3.Dot(d, n) / facing), 1.5f);
	}

	// ---- Contribute: weights + the torso lean ----------------------------------------

	public override void Contribute(float dt)
	{
		EaseElbows(dt);
		NextKnot(dt);
		bool hiding = struggle != null && struggle.IsHidingHands;
		float time = Mathf.Max(0.01f, hiding ? struggle.handsBackTime : reachTime), to = WantOut ? 1f : 0f;
		bool resting = _weight <= 0f;
		_weight = Mathf.MoveTowards(_weight, to, dt / time);
		MoveHands(to, time, hiding, dt);
		_lean = Mathf.MoveTowards(_lean, AtKnot ? 1f : lapLeanShare,
			dt / Mathf.Max(0.01f, reachTime));
		if (_workT < 1f) _workT = Mathf.Min(1f, _workT + dt / Mathf.Max(0.01f, workTime));

		// Fold: eases toward what the reach asked for last frame. Comes back on the same clock
		// as the hands (handsBackTime while hiding), so the fold never outlives the hide budget.
		// Day 266: on the way back it's _weight alone that brings her up, so she comes up evenly.
		float baseP = reachSpinePitch + reachChestPitch, least = Least;
		float foldMax = Mathf.Max(0f, maxFoldPitch - least), step = Mathf.Max(maxFoldPitch - baseP, 1f) * dt / time;
		float foldGoal = AtKnot ? Mathf.Clamp(_foldWanted, 0f, foldMax) : 0f;
		if (_next < 1f)
		{
			// Day 267: on to the next rope, she leans over to it as her hands go.
			_least = Mathf.Lerp(_lastLeast, least, Ease(_next));
			_fold = Mathf.Lerp(_lastFold, foldGoal, Ease(_next));
		}
		else if (WantOut)
		{
			_least = resting ? least : Mathf.MoveTowards(_least, least, step);
			_fold = Mathf.MoveTowards(_fold, foldGoal, step);
		}
		else if (_weight <= 0f) _fold = 0f;

		float e = Ease(_weight) * _lean;
		_applied = 0f;
		_hipsDeg = 0f;
		if (e <= 0.0001f) return;
		float total = (_least + _fold) * e;
		float hipsDeg = HipsFold(_fold * e * hipFoldShare);
		_hipsDeg = hipsDeg;
		float torso = total - hipsDeg;
		float spineShare = baseP > 0.01f ? reachSpinePitch / baseP : 0.67f;
		float turn = turnToLegs * LegsAside() * Ease(_weight) * Ease(_atKnot);   // not with her hands in her lap
		AddLocalEuler(HumanBodyBones.Spine, torso * spineShare, turn, 0f);
		AddLocalEuler(HumanBodyBones.Chest, torso * (1f - spineShare), 0f, 0f);
		_applied = total;
	}

	/// <summary>How far to her right her legs swing off the way she's sitting (deg).</summary>
	float LegsAside() => Facing(out _, out Vector3 up, out Vector3 fwd) ? Vector3.SignedAngle(animator.transform.forward, fwd, up) : 0f;

	float Least => AtKnees ? kneeLean : reachSpinePitch + reachChestPitch;

	/// <summary>Day 267: that rope's off, and there's another. Her hands go on to its knot from the last one.</summary>
	void NextKnot(float dt)
	{
		_next = Mathf.MoveTowards(_next, 1f, dt / Mathf.Max(0.01f, nextKnotTime));
		int on = AtKnot ? struggle.Selected : -1;
		if (on >= 0 && _knotOn >= 0 && on != _knotOn && _weight > 0f && _atKnot > 0f)
		{
			_next = 0f;
			_lastAt = _knotAt;
			_lastOff = _knotOff;
			_lastLeast = _least;
			_lastFold = _fold;
		}
		_knotOn = on;
	}

	/// <summary>Day 266: her two hands, each on its own clock. Hiding them, the right one gets there first and the left
	/// one lands across it, both inside handsBackTime. Tied up again, they're behind her at once: he did that, in the dark.</summary>
	void MoveHands(float to, float time, bool hiding, float dt)
	{
		_yield = Mathf.MoveTowards(_yield, Yielding ? 1f : 0f, dt / Mathf.Max(0.01f, reachTime));
		bool his = _yield >= 1f || (struggle != null && !struggle.HandsFree && !DebugKnot);
		if (his) _left = _right = 0f;
		if (Yielding || his) return;   // the strike takes her arms from wherever they are
		_hidingFor = hiding ? _hidingFor + dt : 0f;
		float late = hiding ? secondHandLate * time : 0f, step = dt / Mathf.Max(0.01f, time - late);
		_right = Mathf.MoveTowards(_right, to, step);
		if (!hiding || _hidingFor > late) _left = Mathf.MoveTowards(_left, to, step);
	}

	/// <summary>
	/// Day 209. Pitches the pelvis forward `deg` about her right axis, in WORLD space (so the
	/// Hips bone's own axes don't matter). The legs are put back in PostApply (PinLegs).
	/// Returns the degrees actually applied (0 if it couldn't).
	/// </summary>
	float HipsFold(float deg)
	{
		if (deg <= 0.0001f || !_hipsOk || animator == null) return 0f;
		if (!Facing(out Vector3 right, out _, out _)) return 0f;
		Transform h = animator.GetBoneTransform(HumanBodyBones.Hips);
		Quaternion parent = h.parent != null ? h.parent.rotation : Quaternion.identity;
		Quaternion w0 = parent * _hipsRest;
		Quaternion q = Quaternion.Inverse(w0) * Quaternion.AngleAxis(deg, right) * w0;   // world pitch → hips local
		AddOffset(HumanBodyBones.Hips, q);
		return deg;
	}

	/// <summary>
	/// Day 209, v2. Runs first in PostApply, on the written pose. The pelvis turned about the
	/// Hips bone, which isn't at the hip joints, and the thighs turned with it. Undo both:
	/// slide the pelvis so the hip-joint midpoint is back at rest, then set each thigh's WORLD
	/// rotation back to rest. Legs, knees and feet end exactly where they were. Hips position
	/// is rewritten from rest every frame, so nothing accumulates.
	/// </summary>
	void PinLegs()
	{
		if (!_hipsOk || animator == null) return;
		Transform h = animator.GetBoneTransform(HumanBodyBones.Hips);
		Transform l = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform r = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Transform hp = h.parent;
		h.localPosition = _hipsRestPos;
		if (_hipsDeg <= 0.0001f) return;

		Vector3 want = hp.TransformPoint(_jointsRel);
		Vector3 now = (l.position + r.position) * 0.5f;
		h.position += want - now;
		l.rotation = hp.rotation * _legRelL;
		r.rotation = hp.rotation * _legRelR;
	}

	/// <summary>
	/// Day 209. How much MORE pitch (degrees, can be negative) the shoulders need so both wrists
	/// reach their targets. Rotates the measured shoulders about the Spine bone around her right
	/// axis and bisects for the smallest pitch that reaches. Treats the chest share as pivoting
	/// at the spine too, which overshoots a little; next frame re-measures, so it self-corrects.
	/// </summary>
	float FoldDelta(Vector3 tL, Vector3 tR, Vector3 right, float baseP)
	{
		Transform sp = animator.GetBoneTransform(HumanBodyBones.Spine);
		if (sp == null) return 0f;
		// Pivot between spine and the hip joints by the hip share: the fold bends at both.
		Transform tl = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform tr = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Vector3 joints = tl != null && tr != null ? (tl.position + tr.position) * 0.5f : sp.position;
		Vector3 P = Vector3.Lerp(sp.position, joints, hipFoldShare);
		if (!Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, out Vector3 sL, out float rL)) return 0f;
		if (!Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, out Vector3 sR, out float rR)) return 0f;

		bool Reaches(float deg)
		{
			Quaternion q = Quaternion.AngleAxis(deg, right);   // + tips the shoulders forward
			Vector3 l = P + q * (sL - P), r = P + q * (sR - P);
			return (WristAt(tL, l) - l).magnitude <= rL - reachMargin && (WristAt(tR, r) - r).magnitude <= rR - reachMargin;
		}

		float lo = baseP - _applied, hi = maxFoldPitch - _applied;
		if (hi <= lo) return lo;
		if (Reaches(lo)) return lo;
		if (!Reaches(hi)) return hi;
		for (int k = 0; k < 12; k++)
		{
			float mid = (lo + hi) * 0.5f;
			if (Reaches(mid)) hi = mid; else lo = mid;
		}
		return hi;
	}

	/// <summary>The wrist stops short of the target, so the fingers sit on the knot.</summary>
	Vector3 WristAt(Vector3 target, Vector3 shoulder) =>
		target + ((shoulder - target).normalized + _offHer).normalized * wristBack;

	bool Arm(HumanBodyBones upB, HumanBodyBones loB, HumanBodyBones handB, out Vector3 shoulder, out float reach)
	{
		shoulder = Vector3.zero; reach = 0f;
		Transform u = animator.GetBoneTransform(upB), l = animator.GetBoneTransform(loB), h = animator.GetBoneTransform(handB);
		if (u == null || l == null || h == null) return false;
		shoulder = u.position;
		reach = (l.position - u.position).magnitude + (h.position - l.position).magnitude;
		return true;
	}

	// ---- PostApply: the IK, on the final pose ---------------------------------------

	public override void PostApply(float dt)
	{
		_gizValid = false;
		PinLegs();   // before anything reads the pose
		float left = Go(_left), right = Go(_right), side = Ease(_side);
		_shift = Wriggle(out float saw) * elbowShift;
		bool reaching = _left > 0f || _right > 0f;
		Vector3 wristL = Vector3.zero, elbowL = Vector3.zero, wristR = Vector3.zero, elbowR = Vector3.zero;
		if (reaching && _armsOk) Behind(side, out wristL, out elbowL, out wristR, out elbowR);
		// Day 262: fades out as her hands come round to a knot or her lap, back in as they go behind her.
		TieElbows(side * (1f - left), side * (1f - right));
		if (Mathf.Abs(saw) > 1e-5f)
		{
			// Day 263: along each forearm, one toward her hand and the other back.
			Nudge(_armL, (_armL.hand.position - _armL.lo.position).normalized * (saw * (1f - left)));
			Nudge(_armR, (_armR.hand.position - _armR.lo.position).normalized * (-saw * (1f - right)));
		}
		if (!reaching || !_armsOk) return;
		if (!Facing(out Vector3 across, out Vector3 up, out Vector3 fwd)) return;
		if (!InFront(up, dt, out Vector3 center, out Vector3 goal)) return;
		// Off her at the knot, but never to one side: her two hands come at it alike.
		_offHer = Vector3.ProjectOnPlane(animator.transform.TransformDirection(_knotOff), across).normalized * (wristOff * Ease(_atKnot));

		Vector3 half = across * (handSpread * 0.5f);
		_foldWanted = 0f;
		if (AtKnot)
		{
			// Measured before the tug, so a tug never pumps the fold.
			float least = Least;
			_foldWanted = Mathf.Max(0f, _applied + FoldDelta(goal - half, goal + half, across, least) - least);
		}
		if (_workT < 1f) center += _workDir * workAmplitude * Mathf.Sin(Mathf.PI * _workT);

		_gizL = center - half;
		_gizR = center + half;
		_gizPoleL = Reach(_armL, _gizL, wristL, elbowL, -1f, left, across, up, fwd);
		_gizPoleR = Reach(_armR, _gizR, wristR, elbowR, +1f, right, across, up, fwd);
		_gizValid = true;
	}

	/// <summary>Where her hands go in front of her: the knot, or her lap. Changing from one to the other they travel,
	/// in front of her knees. Day 267: going on from one knot to the next, `goal` is the one she's going to.</summary>
	bool InFront(Vector3 up, float dt, out Vector3 center, out Vector3 goal)
	{
		goal = Vector3.zero;
		Vector3 off = Vector3.zero;
		Transform root = animator.transform;
		bool knot = AtKnot && TryKnotWorld(struggle.Selected, out goal, out off);
		if (knot)
		{
			_knotAt = root.InverseTransformPoint(goal);
			_knotOff = root.InverseTransformDirection(off);
			if (_next < 1f)
			{
				_knotAt = Round(_lastAt, _lastOff, _knotAt, _knotOff, Ease(_next));
				_knotOff = Vector3.Lerp(_lastOff, _knotOff, Ease(_next)).normalized;
			}
		}
		center = knot ? root.TransformPoint(_knotAt) : Vector3.zero;
		if (!Lap(up, out Vector3 lap)) return knot;
		bool started = Mathf.Max(_left, _right) <= dt / Mathf.Max(0.01f, reachTime) + 1e-4f && WantOut;
		if (started) _atKnot = knot ? 1f : 0f;
		else if (WantOut) _atKnot = Mathf.MoveTowards(_atKnot, knot ? 1f : 0f, dt / Mathf.Max(0.01f, reachTime));
		if (_atKnot >= 1f) center = root.TransformPoint(_knotAt);
		else
		{
			center = lap;
			if (_atKnot > 0f) center = Vector3.Lerp(lap, root.TransformPoint(_knotAt), Ease(_atKnot)) + root.forward * (0.25f * Mathf.Sin(Mathf.PI * Ease(_atKnot)));
		}
		if (_next >= 1f) goal = center;
		return true;
	}

	/// <summary>`t` of the way from knot `a` to knot `b`: off her at the one and back onto her at the other, so it goes over
	/// her knees and down in front of her shins.</summary>
	static Vector3 Round(Vector3 a, Vector3 offA, Vector3 b, Vector3 offB, float t)
	{
		float h = (b - a).magnitude * 0.45f, u = 1f - t;
		return a * (u * u * u) + (a + offA * h) * (3f * u * u * t) + (b + offB * h) * (3f * u * t * t) + b * (t * t * t);
	}

	/// <summary>Where her wrists and elbows are behind her, as he tied them: crossed, or side by side.</summary>
	void Behind(float side, out Vector3 wristL, out Vector3 elbowL, out Vector3 wristR, out Vector3 elbowR)
	{
		Quaternion a = _armL.up.localRotation, b = _armL.lo.localRotation, c = _armL.hand.localRotation;
		Quaternion d = _armR.up.localRotation, e = _armR.lo.localRotation, f = _armR.hand.localRotation;
		TieElbows(side, side);
		wristL = _armL.hand.position; elbowL = _armL.lo.position;
		wristR = _armR.hand.position; elbowR = _armR.lo.position;
		_armL.up.localRotation = a; _armL.lo.localRotation = b; _armL.hand.localRotation = c;
		_armR.up.localRotation = d; _armR.lo.localRotation = e; _armR.hand.localRotation = f;
	}

	/// <summary>
	/// Day 266. One arm, `p` of the way from behind her (0) to `target` (1). Her hand goes round her side, never
	/// through her or the seat, and her elbow points outward on the way. At 0 it's the pose underneath, exactly.
	/// Analytic two-bone IK: the elbow bends in the plane of her shoulder, her wrist and the pole. Returns the pole.
	/// </summary>
	Vector3 Reach(in ArmRest arm, Vector3 target, Vector3 wristBehind, Vector3 elbowBehind, float side, float p,
		Vector3 across, Vector3 up, Vector3 fwd)
	{
		if (p <= 0f) return arm.up.position;
		Quaternion up0 = arm.up.localRotation, lo0 = arm.lo.localRotation;
		Vector3 s = arm.up.position, e = arm.lo.position, w = arm.hand.position;

		Vector3 front = WristAt(target, s);
		Transform root = animator.transform;
		Vector3 x = root.right * side, y = root.up, z = root.forward;
		Vector3 hips = (animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position + animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position) * 0.5f;
		Vector3 round = hips + x * roundHerSide.x + y * roundHerSide.y + z * roundHerSide.z;
		Vector3 inside = hips + x * inBehindHer.x + y * inBehindHer.y + z * inBehindHer.z;
		float far = Mathf.InverseLerp(0.25f, 0.5f, (front - round).magnitude);   // from her lap there's nothing to clear
		Vector3 clear = Vector3.Lerp(round, front, 0.5f) + (x * clearHerKnees.x + z * clearHerKnees.y) * far;
		Vector3 at = Along(p, wristBehind, inside, round, clear, front);

		Vector3 to = at - s;
		float most = (arm.a + arm.b) * 0.999f, d = Mathf.Clamp(to.magnitude, Mathf.Abs(arm.a - arm.b) + 1e-3f, most);
		// Day 267: out in front the last of her reach comes on softly, or her elbow snaps straight as her hand gets to her ankles.
		float soft = most * 0.94f;
		if (d > soft) d = Mathf.Lerp(d, soft + (most - soft) * (1f - Mathf.Exp((soft - to.magnitude) / (most - soft))), p);
		Vector3 dir = to.normalized;
		Vector3 poleFront = across * (elbowPole.x * side) + up * elbowPole.y + fwd * elbowPole.z;
		Vector3 poleRound = x * elbowsGoingRound.x + y * elbowsGoingRound.y + z * elbowsGoingRound.z;
		Vector3 poleBehind = Off(elbowBehind - s, (wristBehind - s).normalized);
		float q = 1f - p;
		Vector3 bend = Off(Off(poleBehind, dir) * (q * q) + Off(poleRound, dir) * (2f * p * q) + Off(poleFront, dir) * (p * p), dir);
		if (bend.sqrMagnitude < 0.5f) bend = Off(e - s, dir);
		if (bend.sqrMagnitude < 0.5f) return s;

		float cosA = Mathf.Clamp((arm.a * arm.a + d * d - arm.b * arm.b) / (2f * arm.a * d), -1f, 1f);
		Vector3 elbow = s + (dir * cosA + bend * Mathf.Sqrt(1f - cosA * cosA)) * arm.a;
		arm.up.rotation = Quaternion.FromToRotation(e - s, elbow - s) * arm.up.rotation;
		arm.lo.rotation = Quaternion.FromToRotation(arm.hand.position - arm.lo.position, s + dir * d - arm.lo.position) * arm.lo.rotation;
		if (_yield > 0f)
		{
			float keep = 1f - Ease(_yield);
			arm.up.localRotation = Quaternion.Slerp(up0, arm.up.localRotation, keep);
			arm.lo.localRotation = Quaternion.Slerp(lo0, arm.lo.localRotation, keep);
		}
		return s + bend * 0.35f;
	}

	/// <summary>The part of v square to dir, length 1 (or 0 if there's none).</summary>
	static Vector3 Off(Vector3 v, Vector3 dir)
	{
		v -= dir * Vector3.Dot(v, dir);
		float m = v.magnitude;
		return m > 1e-4f ? v / m : Vector3.zero;
	}

	/// <summary>A smooth line through five points, `p` of the way along it by distance.</summary>
	static Vector3 Along(float p, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e)
	{
		Vector3 P(int i) => i <= 0 ? a : i == 1 ? b : i == 2 ? c : i == 3 ? d : e;
		float T(int i) => i <= 0 ? 0f : T(i - 1) + Mathf.Max(1e-4f, (P(i) - P(i - 1)).magnitude);
		float t = p * T(4);
		int k = 0;
		while (k < 3 && t > T(k + 1)) k++;
		Vector3 Slope(int i) => i == 0 ? (P(1) - P(0)) / T(1) : i == 4 ? (P(4) - P(3)) / (T(4) - T(3)) : (P(i + 1) - P(i - 1)) / (T(i + 1) - T(i - 1));
		float h = T(k + 1) - T(k), u = Mathf.Clamp01((t - T(k)) / h), u2 = u * u, u3 = u2 * u;
		return P(k) * (2f * u3 - 3f * u2 + 1f) + Slope(k) * (h * (u3 - 2f * u2 + u))
			+ P(k + 1) * (3f * u2 - 2f * u3) + Slope(k + 1) * (h * (u3 - u2));
	}

	// ---- Elbows tied (Day 262) ---------------------------------------------------------

	bool CaptureArms()
	{
		Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
		Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
		if (neck == null || spine == null) return false;
		_chest = neck.parent != null ? neck.parent : spine;   // her avatar maps no Chest bone
		if (!CaptureArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, out _armL)) return false;
		if (!CaptureArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, out _armR)) return false;
		Vector3 right = _armR.up.position - _armL.up.position;
		Vector3 up = Vector3.ProjectOnPlane(neck.position - spine.position, right);
		if (right.sqrMagnitude < 1e-6f || up.sqrMagnitude < 1e-6f) return false;
		right.Normalize();
		up.Normalize();
		_chestUp = Quaternion.Inverse(_chest.rotation) * up;
		Transform root = animator.transform;
		Quaternion undo = Quaternion.Inverse(root.rotation);
		_midRest = undo * ((_armL.up.position + _armR.up.position) * 0.5f - root.position);
		_upRest = undo * up;
		_fwdRest = undo * Vector3.Cross(right, up);
		return true;
	}

	bool CaptureArm(HumanBodyBones upB, HumanBodyBones loB, HumanBodyBones handB, out ArmRest arm)
	{
		arm = default;
		arm.up = animator.GetBoneTransform(upB);
		arm.lo = animator.GetBoneTransform(loB);
		arm.hand = animator.GetBoneTransform(handB);
		if (arm.up == null || arm.lo == null || arm.hand == null) return false;
		Vector3 e = arm.lo.position - arm.up.position, h = arm.hand.position - arm.lo.position;
		arm.a = e.magnitude;
		arm.b = h.magnitude;
		if (arm.a < 1e-4f || arm.b < 1e-4f) return false;
		arm.upRel = Quaternion.Inverse(_chest.rotation) * arm.up.rotation;
		arm.loLocal = arm.lo.localRotation;
		arm.handLocal = arm.hand.localRotation;
		arm.upAlong = Quaternion.Inverse(arm.up.rotation) * (e / arm.a);
		arm.loAlong = Quaternion.Inverse(arm.lo.rotation) * (h / arm.b);
		return true;
	}

	/// <summary>Eases the pose toward how she's tied now. The first frame snaps, so a level that starts
	/// with her elbows tied starts in the pose.</summary>
	void EaseElbows(float dt)
	{
		int i = -1;
		if (elbowPose && struggle != null && struggle.bonds != null)
			i = System.Array.FindIndex(struggle.bonds, x => (x.limb & BoundLimbs.Elbows) != 0);
		BondStruggle.StruggleBond b = i >= 0 ? struggle.bonds[i] : null;

		bool striking = strike != null && strike.OwnsArms;   // its poses are offsets from the crossed rest pose
		bool tied = b != null && b.Bound;
		float side = b != null && b.active && !striking ? 1f : 0f, together = 0f;
		if (tied)
		{
			// Tight from where he last tied it, looser as she works it from there: the rule BondRopes draws by.
			bool takesIt = struggle.InDuel && !_duelWas && struggle.DuelBond == i;
			if (!_elbowTied || struggle.Catches != _catchWas || takesIt || b.progress < _elbowNeat) _elbowNeat = b.progress;
			together = 1f - elbowGive * Mathf.Clamp01((b.progress - _elbowNeat) / Mathf.Max(0.01f, 1f - _elbowNeat));
		}
		_elbowTied = tied;
		_duelWas = struggle != null && struggle.InDuel;
		_catchWas = struggle != null ? struggle.Catches : 0;

		if (_side < 0f) { _side = side; _elbows = together; return; }
		_side = Mathf.MoveTowards(_side, side, dt / Mathf.Max(0.01f, striking ? 0.15f : elbowTime));
		_elbows = Mathf.Lerp(_elbows, together, 1f - Mathf.Exp(-3f * dt / Mathf.Max(0.01f, elbowTime)));
	}

	/// <summary>Day 263: where the wriggle has her arms now. Returns how far her tied elbows are shifted, -1..1;
	/// `saw` is how far her wrists have slid past each other (m). Timing and size are the torso's.</summary>
	float Wriggle(out float saw)
	{
		saw = 0f;
		if (!_armsOk || torso == null || !torso.Wriggling || (strike != null && strike.OwnsArms)) return 0f;
		float size = torso.Effort * torso.SwingSize;
		if (size <= 1e-4f) return 0f;
		float w = torso.Swing(0.06f) * size;   // a touch behind her shoulders
		Vector3 on = torso.Working;            // wrists, elbows, ankles
		if (!struggle.HandsFree) saw = wristSaw * w * (on.x + 0.5f * on.y + 0.25f * on.z);
		return struggle.ElbowsBound ? w * (0.35f * on.x + on.y + 0.15f * on.z) : 0f;
	}

	/// <summary>Moves her wrist by `by`. Her elbow stays on the side it's on, her hand keeps its turn.</summary>
	static void Nudge(in ArmRest arm, Vector3 by)
	{
		Vector3 s = arm.up.position, e = arm.lo.position, to = arm.hand.position + by - s;
		Quaternion hand = arm.hand.rotation;
		// Day 265: the last bit of her reach comes on softly, or her elbow stops dead as the arm goes straight.
		float reach = (arm.a + arm.b) * 0.998f, d = Mathf.Clamp(to.magnitude, Mathf.Abs(arm.a - arm.b) + 1e-3f, arm.a + arm.b);
		float from = Mathf.Max((arm.hand.position - s).magnitude, reach * 0.96f), left = reach - from;
		if (d > from) d = left > 1e-4f ? from + left * (1f - Mathf.Exp((from - d) / left)) : Mathf.Min(d, reach);
		Vector3 n = to.normalized, side = Vector3.ProjectOnPlane(e - s, n);
		if (side.sqrMagnitude < 1e-8f) return;
		float at = (arm.a * arm.a - arm.b * arm.b + d * d) / (2f * d);
		Vector3 elbow = s + n * at + side.normalized * Mathf.Sqrt(Mathf.Max(0f, arm.a * arm.a - at * at));
		arm.up.rotation = Quaternion.FromToRotation(e - s, elbow - s) * arm.up.rotation;
		arm.lo.rotation = Quaternion.FromToRotation(arm.hand.position - arm.lo.position, s + n * d - arm.lo.position) * arm.lo.rotation;
		arm.hand.rotation = hand;
	}

	/// <summary>
	/// Elbows pulled together behind her back, forearms straight down, hands flat together, by w. Runs on the
	/// pose CassieRig has just written, so it follows her chest through every lean and yank.
	/// </summary>
	void TieElbows(float byLeft, float byRight)
	{
		if (!_armsOk || Mathf.Max(byLeft, byRight) <= 0.0001f) return;
		Vector3 sL = _armL.up.position, sR = _armR.up.position, mid = (sL + sR) * 0.5f;
		Vector3 right = (sR - sL).normalized;
		Vector3 up = Vector3.ProjectOnPlane(_chest.rotation * _chestUp, right).normalized;
		Vector3 fwd = Vector3.Cross(right, up);
		Vector3 hang = -up * wristsHang.x - fwd * wristsHang.y;   // from there to her wrists

		// Her hands hang behind the chair's seat. Leaning back (his yank, the brace) must not swing them
		// through it, so her arms swing out behind her: her hands stay as far back as when she sits still.
		Transform root = animator.transform;
		Vector3 front = root.rotation * Vector3.forward, ahead = Vector3.ProjectOnPlane(front, right);
		float still = _midRest.z - _upRest.z * wristsHang.x - _fwdRest.z * wristsHang.y;
		float past = Vector3.Dot(mid + hang - root.position, front) - still;
		if (past > 0f && ahead.sqrMagnitude > 0.1f)
		{
			float len = hang.magnitude, share = ahead.magnitude;
			ahead /= share;
			Vector3 down = Vector3.Cross(right, ahead);
			if (Vector3.Dot(down, hang) < 0f) down = -down;
			float a = Mathf.Max(Vector3.Dot(hang, ahead) - past / share, -0.95f * len);
			hang = ahead * a + down * Mathf.Sqrt(Mathf.Max(0f, len * len - a * a));
		}
		Vector3 wrists = mid + hang;

		float gap = Mathf.Lerp(elbowGapFree, elbowGap, _elbows);
		Vector3 wL = wrists - right * (wristGap * 0.5f), wR = wrists + right * (wristGap * 0.5f);
		Vector3 eL = ElbowAt(_armL, -gap * 0.5f + _shift, mid, right, fwd, ref wL);
		Vector3 eR = ElbowAt(_armR, gap * 0.5f + _shift, mid, right, fwd, ref wR);
		Vector3 along = (wL - eL).normalized + (wR - eR).normalized;
		BendArm(_armL, eL, wL, along, byLeft);
		BendArm(_armR, eR, wR, along, byRight);
	}

	/// <summary>Where the elbow goes: `x` out from the middle of her back, on the circle the two bones allow,
	/// on the side away from her. A wrist past the arm's reach is brought in.</summary>
	static Vector3 ElbowAt(in ArmRest arm, float x, Vector3 mid, Vector3 right, Vector3 fwd, ref Vector3 wrist)
	{
		Vector3 s = arm.up.position, to = wrist - s;
		Vector3 n = to.sqrMagnitude > 1e-8f ? to.normalized : -fwd;
		float d = Mathf.Clamp(to.magnitude, Mathf.Abs(arm.a - arm.b) + 1e-3f, (arm.a + arm.b) * 0.999f);
		wrist = s + n * d;
		float h = (arm.a * arm.a - arm.b * arm.b + d * d) / (2f * d);
		float r = Mathf.Sqrt(Mathf.Max(0f, arm.a * arm.a - h * h));
		Vector3 p = Vector3.ProjectOnPlane(right, n).normalized, q = Vector3.Cross(n, p);
		if (Vector3.Dot(q, fwd) > 0f) q = -q;
		Vector3 c = s + n * h;
		float cos = Mathf.Clamp((x - Vector3.Dot(c - mid, right)) / Mathf.Max(1e-4f, r * Vector3.Dot(p, right)), -1f, 1f);
		return c + p * (r * cos) + q * (r * Mathf.Sqrt(1f - cos * cos));
	}

	/// <summary>Turns the arm's bones to put the elbow and wrist there, from her rest pose by the shortest way,
	/// so no bone rolls. The hand lies `along`. What the struggle added to her forearm goes back on top.</summary>
	void BendArm(in ArmRest arm, Vector3 elbow, Vector3 wrist, Vector3 along, float w)
	{
		Quaternion up0 = arm.up.localRotation, lo0 = arm.lo.localRotation, hand0 = arm.hand.localRotation;

		// Split what's on the forearm into a roll about its length (the grind) and a swing (the covert brace,
		// wrists pushed apart). That swing is set for crossed wrists: side by side, apart is the other way.
		Quaternion added = Quaternion.Inverse(arm.loLocal) * lo0;
		Vector3 v = arm.loAlong * Vector3.Dot(new Vector3(added.x, added.y, added.z), arm.loAlong);
		Quaternion roll = Quaternion.Normalize(new Quaternion(v.x, v.y, v.z, added.w));
		Quaternion swing = added * Quaternion.Inverse(roll);

		Quaternion u = _chest.rotation * arm.upRel;
		u = Quaternion.FromToRotation(u * arm.upAlong, elbow - arm.up.position) * u;
		Quaternion l = u * arm.loLocal;
		l = Quaternion.FromToRotation(l * arm.loAlong, wrist - elbow) * l;
		Quaternion h = Quaternion.FromToRotation(wrist - elbow, along) * l * arm.handLocal;

		Quaternion upTied = Quaternion.Inverse(arm.up.parent.rotation) * u;
		Quaternion loTied = Quaternion.Inverse(u) * l * Quaternion.Inverse(swing) * roll;
		Quaternion handTied = Quaternion.Inverse(l) * h;
		arm.up.localRotation = Quaternion.Slerp(up0, upTied, w);
		arm.lo.localRotation = Quaternion.Slerp(lo0, loTied, w);
		arm.hand.localRotation = Quaternion.Slerp(hand0, handTied, w);
	}

	/// <summary>
	/// Day 212: where bond i's knot sits in the world. The bond's anchor midpoint plus
	/// knotOffset in her facing frame. The hands reach for it (PostApply), and
	/// BondStruggleHUD pins the bight cue to it, so the two can't drift apart.
	/// Day 213: if the bond has a rope with an authored knotPoint, that wins.
	/// Day 267: if not, it's the knot BondRopes draws on that bond's rope.
	/// </summary>
	public bool TryKnotWorld(int bond, out Vector3 world) => TryKnotWorld(bond, out world, out _);

	/// `off` = straight off her there.
	bool TryKnotWorld(int bond, out Vector3 world, out Vector3 off)
	{
		world = off = Vector3.zero;
		if (struggle == null || animator == null) return false;
		if (!Facing(out Vector3 right, out Vector3 up, out Vector3 fwd)) return struggle.TryKnotPoint(bond, out world);
		off = fwd;
		if (struggle.TryKnotPoint(bond, out world)) return true;
		if (ropes != null && ropes.TryKnot(bond, out Vector3 at, out Vector3 away)) { world = at; off = away; return true; }
		if (!struggle.TryAnchorWorld(bond, out Vector3 anchor)) return false;
		world = anchor + right * knotOffset.x + up * knotOffset.y + fwd * knotOffset.z;
		return true;
	}

	/// <summary>Her facing, from the seated pose: forward = hips → knees, flattened.</summary>
	bool Facing(out Vector3 right, out Vector3 up, out Vector3 fwd)
	{
		up = animator.transform.up;   // Day 266: hers, not the room's, so it holds with her chair on its side
		right = fwd = Vector3.zero;
		Transform hl = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform hr = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Transform kl = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
		Transform kr = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
		if (hl == null || hr == null || kl == null || kr == null) return false;
		Vector3 f = (kl.position + kr.position - hl.position - hr.position) * 0.5f;
		f = Vector3.ProjectOnPlane(f, up);
		if (f.sqrMagnitude < 1e-6f) return false;
		fwd = f.normalized;
		right = Vector3.Cross(up, fwd);
		return true;
	}

	bool Lap(Vector3 up, out Vector3 p)
	{
		p = Vector3.zero;
		Transform hl = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform hr = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Transform kl = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
		Transform kr = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
		if (hl == null || hr == null || kl == null || kr == null) return false;
		Vector3 hips = (hl.position + hr.position) * 0.5f, knees = (kl.position + kr.position) * 0.5f;
		p = Vector3.Lerp(hips, knees, lapAlongThigh) + up * lapLift;
		return true;
	}

	static float Ease(float x) => x * x * (3f - 2f * x);   // smoothstep
	static float Go(float x) => Mathf.Lerp(x, Ease(x), 0.7f);   // her hands: off at once, and they land

	void OnDrawGizmosSelected()
	{
		if (!_gizValid) return;
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(_gizL, 0.015f);
		Gizmos.DrawWireSphere(_gizR, 0.015f);
		Gizmos.color = Color.cyan;
		Gizmos.DrawWireSphere(_gizPoleL, 0.02f);
		Gizmos.DrawWireSphere(_gizPoleR, 0.02f);
	}
}
