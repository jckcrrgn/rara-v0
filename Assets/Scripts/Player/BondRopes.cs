using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Day 262: rope you can see on her bonds, and her gag.
///
/// Every frame, after CassieRig has posed her (and the arm IK has run), this draws rope around
/// each bond's bones, so it follows her through the struggle, the shimmy, the tip and the haul.
/// Its look comes from the bond's own numbers:
///
///   re-tied          neat: snug, evenly spaced turns, cinch hard against them, short tails.
///                    A catch, his re-tie in the cinch duel, and a fresh tie all count. A catch
///                    only takes 0.3 off her progress, but the rope still looks freshly tied.
///   worked loose     from there to free, the rope stands off her, the turns tilt, spread and
///                    slide, the underside sags, the cinch goes slack, the tails hang longer.
///   free             every piece of that bond falls to the floor, slumps into a pile and
///                    plays the drop sound. A re-tie picks it up again.
///   tightness        each catch adds 0.3 (BondStruggle.tightenPerCatch); each tightnessPerTurn
///                    of it adds a turn on the wrists and ankles.
///   catches          some ties only go on from a catch number (fromCatch): above her knees and
///                    under her bust on the first, below her knees and over her bust on the second.
///
/// Purely visual: it reads BondStruggle and CassieHandsDriver and writes to neither, so no
/// gameplay value changes. The hands still reach for CassieHandsDriver's knot.
///
/// Shapes:
///   Bundle   turns around both limbs together, cinches between them, ends running over the
///            turns into a knot, two tails (wrists, ankles, knees).
///   Pair     a loop around each limb, joined by two strands across her back (elbows).
///   Band     turns around her chest and both upper arms, knot at her back (chest wraps).
///
/// The gag is a cloth cleave gag on her Head bone: between her lips, along her cheeks, knotted
/// at the back of her head. It's on the whole time (she's gagged for the whole demo).
///
/// Everything is built in world space on its own object at the scene root ("Rope (Wrists)",
/// "Gag", "Dropped rope (Ankles)", Play mode only). The Day 154 Rope_Wrists pieces' renderers
/// are switched off at Start while hideOldRopes is on; nothing is deleted.
///
/// Sizes come from Cassie_D136.fbx, her model in VS_Demo: forearm 0.029 x 0.028 half at the
/// wrist (corners 0.041), shin 0.041 x 0.048, thigh 0.049 x 0.052 a hand above the knee, torso
/// 0.086 half-wide under the bust, head 0.055 half-wide at the mouth with the lips 0.117 in
/// front of the Head bone. The rope is 1.5 cm across because real 6-8 mm rope is 2-3 pixels at
/// VS_Demo's camera.
/// </summary>
[DefaultExecutionOrder(10000)]   // after CassieRig.LateUpdate (order 0) has written the pose
public class BondRopes : MonoBehaviour
{
	public enum TieShape
	{
		Bundle,   // both limbs inside the same turns, cinch between them
		Pair,     // a loop on each limb, a span between them
		Band,     // around her chest and both upper arms
	}

	[System.Serializable]
	public class Tie
	{
		[Tooltip("The BondStruggle bond this rope belongs to, by name (Wrists, Ankles, Elbows). It loosens, " +
			"drops and comes back with that bond.")]
		public string bond = "Wrists";
		[Tooltip("Only on once he's caught her this many times (1 = from his first catch). 0 = whenever the bond is on.")]
		public int fromCatch;
		public TieShape shape = TieShape.Bundle;
		[Tooltip("Bundle / Pair: the joint each side of the rope sits near (wrist = Hand, ankle = Foot, " +
			"elbow = LowerArm, knee = LowerLeg). Band: the shoulders (UpperArm).")]
		public HumanBodyBones jointA = HumanBodyBones.LeftHand;
		public HumanBodyBones jointB = HumanBodyBones.RightHand;
		[Tooltip("Bundle / Pair: the other end of that limb; the rope sits upLimb from the joint toward it. " +
			"Band: the elbows (LowerArm).")]
		public HumanBodyBones aboveA = HumanBodyBones.LeftLowerArm;
		public HumanBodyBones aboveB = HumanBodyBones.RightLowerArm;
		[Tooltip("How far along the limb from the joint the rope sits (m).")]
		public float upLimb = 0.03f;
		[Tooltip("The limb's radius where the rope sits (m). Band: her upper arms.")]
		public float limbRadius = 0.042f;
		[Tooltip("Bundle: the limb's flat sides where the rope sits, half-width across her and half-depth (m). " +
			"Zero = round (limbRadius).")]
		public Vector2 limbBox;
		[Tooltip("Turns of rope at tightness 1. Pair: turns on each limb.")]
		public int turns = 4;
		[Tooltip("Most turns a re-tie adds (one per tightnessPerTurn of tightness).")]
		public int maxExtraTurns = 3;
		[Tooltip("Bundle only: cinch turns between the limbs. 0 = none.")]
		public int cinches = 2;
		[Tooltip("Length of the two tails hanging from the knot when tight (m).")]
		public float tail = 0.045f;
		[Tooltip("The knot sits where her hands reach for it (wrists, ankles). Off = on Knot Side.")]
		public bool knotAtHands = true;
		[Tooltip("With Knot At Hands off: the side the knot sits on, in her facing frame (x right, y up, z forward).")]
		public Vector3 knotSide = Vector3.up;
		[Tooltip("Loose turns slide toward the joint (off her hands / feet). Off = away from it (down her shins).")]
		public bool slideToJoint = true;
		[Tooltip("The tails lie along the limb instead of hanging (a knot on top of her thighs).")]
		public bool tailsAlongLimb;
		[Tooltip("Nudge the whole tie in her facing frame (x right, y up, z forward), m.")]
		public Vector3 offset;

		[Header("Band only")]
		[Tooltip("Height above her Chest bone, along her spine (m).")]
		public float bandHeight;
		[Tooltip("Her torso where the band sits, measured from her spine's line (m).")]
		public float torsoHalfWidth = 0.086f;
		public float torsoFront = 0.088f;
		[Tooltip("How far forward her front is at the sides of her torso (m). Under her front for a rounded chest.")]
		public float torsoFrontAtSides = 0.088f;
		public float torsoBack = 0.034f;
	}

	[Header("Sources")]
	[Tooltip("Empty = found on this object, then in the scene.")]
	[SerializeField] private BondStruggle struggle;
	[Tooltip("Cassie's Humanoid Animator. Empty = found under this object, then via CassieRig.")]
	[SerializeField] private Animator rig;
	[Tooltip("For where each knot goes: the hands reach for its knot. Empty = found in the scene; " +
		"none = the knot sits on top of the turns.")]
	[SerializeField] private CassieHandsDriver hands;

	[Header("Ties")]
	public Tie[] ropeTies =
	{
		new Tie { bond = "Wrists", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftHand, jointB = HumanBodyBones.RightHand,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			upLimb = 0.03f, limbRadius = 0.042f, turns = 4, cinches = 2, tail = 0.045f },
		new Tie { bond = "Ankles", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftFoot, jointB = HumanBodyBones.RightFoot,
			aboveA = HumanBodyBones.LeftLowerLeg, aboveB = HumanBodyBones.RightLowerLeg,
			upLimb = 0.06f, limbRadius = 0.063f, limbBox = new Vector2(0.041f, 0.048f),
			turns = 4, cinches = 2, tail = 0.05f },
		new Tie { bond = "Elbows", shape = TieShape.Pair,
			jointA = HumanBodyBones.LeftLowerArm, jointB = HumanBodyBones.RightLowerArm,
			aboveA = HumanBodyBones.LeftUpperArm, aboveB = HumanBodyBones.RightUpperArm,
			upLimb = 0.04f, limbRadius = 0.052f, turns = 2, maxExtraTurns = 0, cinches = 0, tail = 0.04f },
		// Jack, Dec 27: a couple of wraps under her bust with the elbows, a couple over it on the
		// second catch; above her knees on the first catch, below them on the second.
		new Tie { bond = "Elbows", shape = TieShape.Band,
			jointA = HumanBodyBones.LeftUpperArm, jointB = HumanBodyBones.RightUpperArm,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			limbRadius = 0.045f, turns = 2, maxExtraTurns = 0, cinches = 0, tail = 0.04f,
			knotAtHands = false, knotSide = new Vector3(0f, 0f, -1f),
			bandHeight = 0.017f, torsoHalfWidth = 0.086f, torsoFront = 0.088f, torsoFrontAtSides = 0.088f,
			torsoBack = 0.034f },
		new Tie { bond = "Elbows", fromCatch = 2, shape = TieShape.Band,
			jointA = HumanBodyBones.LeftUpperArm, jointB = HumanBodyBones.RightUpperArm,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			limbRadius = 0.05f, turns = 2, maxExtraTurns = 0, cinches = 0, tail = 0.04f,
			knotAtHands = false, knotSide = new Vector3(0f, 0f, -1f),
			bandHeight = 0.124f, torsoHalfWidth = 0.15f, torsoFront = 0.095f, torsoFrontAtSides = 0.08f,
			torsoBack = 0.065f },
		new Tie { bond = "Ankles", fromCatch = 1, shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftLowerLeg, jointB = HumanBodyBones.RightLowerLeg,
			aboveA = HumanBodyBones.LeftUpperLeg, aboveB = HumanBodyBones.RightUpperLeg,
			upLimb = 0.07f, limbRadius = 0.075f, limbBox = new Vector2(0.049f, 0.052f),
			turns = 3, maxExtraTurns = 0, cinches = 2, tail = 0.045f,
			knotAtHands = false, knotSide = Vector3.up, tailsAlongLimb = true },
		new Tie { bond = "Ankles", fromCatch = 2, shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftLowerLeg, jointB = HumanBodyBones.RightLowerLeg,
			aboveA = HumanBodyBones.LeftFoot, aboveB = HumanBodyBones.RightFoot,
			upLimb = 0.07f, limbRadius = 0.064f, limbBox = new Vector2(0.041f, 0.048f),
			turns = 3, maxExtraTurns = 0, cinches = 2, tail = 0.045f,
			knotAtHands = false, knotSide = Vector3.forward, slideToJoint = false },
	};

	[Header("Rope")]
	[Tooltip("Mat_Rope_Cel, the room's rope (thin outline already).")]
	[SerializeField] private Material ropeMaterial;
	[Tooltip("Rope radius (m). 0.0075 = 1.5 cm across.")]
	public float ropeRadius = 0.0075f;
	[Range(3, 12)] public int sides = 6;
	[Range(8, 64)] public int samplesPerTurn = 28;
	[Tooltip("Corner rounding on box limbs and on her torso and head outlines (m), so the rope bends round " +
		"a corner instead of folding.")]
	public float cornerRound = 0.006f;

	[Header("Neat to loose (her progress since he last tied it, 0 to 1)")]
	[Tooltip("How that progress maps to looseness. Under 1 shows early work sooner.")]
	[Range(0.3f, 2f)] public float loosePower = 0.8f;
	[Tooltip("How far the rope stands off her when fully loose (m).")]
	public float looseGap = 0.018f;
	[Tooltip("Extra spacing between turns when fully loose, in rope widths.")]
	public float looseSpread = 0.9f;
	[Tooltip("How far each turn tilts when fully loose (m, at the rim).")]
	public float looseTilt = 0.012f;
	[Tooltip("How far the turns slide when fully loose (m).")]
	public float looseSlide = 0.02f;
	[Tooltip("How far the underside droops when fully loose (m).")]
	public float looseSag = 0.012f;
	[Tooltip("Extra tail length when fully loose (m).")]
	public float looseTail = 0.05f;
	[Tooltip("Seconds to ease to a new looseness, so a tug or a re-tie reads as motion, not a pop.")]
	public float settleTime = 0.12f;

	[Header("Re-ties")]
	[Tooltip("Tightness per extra turn. A catch adds 0.3, so 0.3 = one more turn per catch.")]
	public float tightnessPerTurn = 0.3f;

	[Header("Elbows (Pair)")]
	[Tooltip("The span between the elbows stays at least this far behind her spine bone (m).")]
	public float spanClearance = 0.14f;

	[Header("Dropped rope")]
	[Tooltip("Played as each piece hits the floor. Empty = Resources/BondRopes/ropeDrop, a stand-in for the SFX pass.")]
	[SerializeField] private AudioClip dropClip;
	[Range(0f, 1f)] public float dropVolume = 0.7f;
	public float dropGravity = 9.81f;
	[Tooltip("Seconds a landed rope takes to lie down: loops flat, turns slumped, ends flopped out.")]
	public float dropSettle = 0.3f;
	[Tooltip("How far the turns slump onto each other, as a fraction of the height they land with.")]
	[Range(0.05f, 1f)] public float pileSquash = 0.25f;
	[Tooltip("Floors the rope lands on. Nothing = the Ground layer.")]
	[SerializeField] private LayerMask floorMask;

	[Header("Gag (cloth cleave gag)")]
	public bool gag = true;
	[Tooltip("Cloth colour. The material is a copy of the rope's, recoloured.")]
	public Color gagColor = new Color(0.93f, 0.91f, 0.86f);
	[Tooltip("Cloth radius (m). 0.009 = 1.8 cm thick.")]
	public float gagRadius = 0.009f;
	[Tooltip("Mouth height above her Head bone (m).")]
	public float gagHeight = 0.034f;
	[Tooltip("How much higher the knot sits at the back of her head than her mouth (m).")]
	public float gagRise = 0.022f;
	[Tooltip("How deep the cloth sits between her lips (m).")]
	public float gagBite = 0.007f;
	[Tooltip("Half-width of her mouth, where the cloth sinks in (m).")]
	public float gagMouthHalfWidth = 0.022f;
	[Tooltip("How round the cloth takes the corners of her face's outline (m). Under the cloth's own\nthickness, it creases at the corners of her mouth.")]
	public float gagRound = 0.013f;
	[Tooltip("How hard it presses into her cheeks: 1 = resting on them, 0 = sunk to its middle.")]
	[Range(0f, 1.2f)] public float gagPress = 0.8f;
	[Tooltip("Scale her head's shape at the mouth: x across, y front to back.")]
	public Vector2 gagHeadScale = Vector2.one;
	[Tooltip("Length of the two tails at the back of her head (m).")]
	public float gagTail = 0.085f;
	[Tooltip("Tip the whole gag around her ear-to-ear axis (degrees, + = front down).")]
	public float gagPitch;
	[Tooltip("Nudge in her head's frame (x right, y up, z forward), m.")]
	public Vector3 gagOffset;

	[Header("Old ropes")]
	[Tooltip("The Day 154 Rope_Wrists pieces. Their renderers go off at Start while hideOldRopes is on.")]
	[SerializeField] private GameObject[] oldRopes;
	[SerializeField] private bool hideOldRopes = true;

	// ---------------------------------------------------------------------------------------

	/// <summary>A mesh being built, and the centre line of every strand in it (for a drop).</summary>
	class Buf
	{
		public Mesh mesh;
		public readonly List<Vector3> verts = new List<Vector3>();
		public readonly List<Vector3> norms = new List<Vector3>();
		public readonly List<Vector2> uvs = new List<Vector2>();
		public readonly List<int> tris = new List<int>();
		public readonly List<int> topo = new List<int>();
		public readonly List<int> lastTopo = new List<int>();
		public readonly List<Vector3> line = new List<Vector3>();
		public readonly List<int> lineCounts = new List<int>();
		public readonly List<float> lineRadii = new List<float>();
		public readonly List<byte> lineKinds = new List<byte>();

		public void Begin()
		{
			verts.Clear(); norms.Clear(); uvs.Clear(); tris.Clear(); topo.Clear();
			line.Clear(); lineCounts.Clear(); lineRadii.Clear(); lineKinds.Clear();
		}
	}

	class Live
	{
		public int bond = -1;
		public GameObject go;
		public MeshRenderer mr;
		public readonly Buf buf = new Buf();
		public float loose, looseVel;
		public bool shown;
		public float[] jitter, phase, amp;   // per turn, seeded: the same sloppiness every frame
	}

	/// <summary>A freed bond's rope on its way to the floor, then lying there.</summary>
	class Drop
	{
		public int bond;
		public GameObject go;
		public readonly Buf buf = new Buf();
		public List<Vector3> from, landed;
		public List<int> counts;
		public List<float> radii;
		public List<byte> kinds;
		public Vector3 centre;
		public readonly List<Quaternion> tips = new List<Quaternion>();   // per strand: lays its loop flat
		public readonly List<Vector3> mids = new List<Vector3>();         // per strand: what it turns about
		public readonly List<bool> loops = new List<bool>();              // per strand: it winds
		public float lowest, floorY, fallen, speed, settle;
		public bool hit, done;
	}

	/// <summary>Strand kinds. A tail is a loose end: it flops onto the floor when the rope drops.</summary>
	const byte BodyKind = 0, TailKind = 1;

	const int Seeds = 64;
	Live[] live;
	Live gagLive;
	bool gagFrame;
	Quaternion gagLocal = Quaternion.identity;
	Vector2[] gagShape;
	readonly List<Drop> drops = new List<Drop>();
	readonly List<Vector3> pts = new List<Vector3>();
	readonly List<Vector3> dropPts = new List<Vector3>();
	readonly List<Vector3> pts2 = new List<Vector3>();
	readonly Vector2[] torsoPoly = new Vector2[6];
	readonly Vector2[] torsoInset = new Vector2[6];
	float torsoRound;
	Vector2[] gagScaled, gagInset;
	bool[] wasBound;
	float[] neatAt;   // per bond: her progress when he last tied it
	int lastCatches;
	bool lastInDuel;
	Material fallback, gagMaterial;

	// D136's head at her mouth, half of it (x >= 0): x across, y forward from the Head bone (m).
	static readonly Vector2[] HeadAtMouth =
	{
		new Vector2(0f, 0.117f), new Vector2(0.019f, 0.117f), new Vector2(0.042f, 0.103f),
		new Vector2(0.054f, 0.092f), new Vector2(0.055f, 0.077f), new Vector2(0.055f, -0.056f),
		new Vector2(0.053f, -0.077f), new Vector2(0.043f, -0.083f), new Vector2(0f, -0.083f),
	};

	void Start()
	{
		if (struggle == null) struggle = GetComponent<BondStruggle>();
		if (struggle == null) struggle = FindFirstObjectByType<BondStruggle>();
		if (hands == null) hands = FindFirstObjectByType<CassieHandsDriver>();
		ResolveRig();
		if (floorMask.value == 0) floorMask = LayerMask.GetMask("Ground");
		if (dropClip == null) dropClip = Resources.Load<AudioClip>("BondRopes/ropeDrop");

		if (hideOldRopes && oldRopes != null)
			foreach (GameObject old in oldRopes)
				if (old != null)
					foreach (Renderer r in old.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

		Material ropeMat = ropeMaterial != null ? ropeMaterial : Fallback();
		live = new Live[ropeTies.Length];
		for (int i = 0; i < ropeTies.Length; i++)
		{
			Live L = MakeLive("Rope (" + ropeTies[i].bond + (ropeTies[i].fromCatch > 0 || ropeTies[i].shape == TieShape.Band
				? " " + ropeTies[i].shape + " " + i : "") + ")", ropeMat, i);
			L.bond = FindBond(ropeTies[i].bond);
			if (L.bond < 0) Debug.LogWarning($"[BondRopes] No bond named '{ropeTies[i].bond}' on BondStruggle.");
			live[i] = L;
		}

		gagMaterial = new Material(ropeMat) { name = "Gag cloth (runtime)" };
		if (gagMaterial.HasProperty("_BaseColor")) gagMaterial.SetColor("_BaseColor", gagColor);
		if (gagMaterial.HasProperty("_Color")) gagMaterial.SetColor("_Color", gagColor);
		gagLive = MakeLive("Gag", gagMaterial, 97);

		// The head's outline all the way round, front to back down her right, back to front up her left.
		gagShape = new Vector2[HeadAtMouth.Length * 2 - 2];
		int g = 0;
		for (int i = 0; i < HeadAtMouth.Length; i++) gagShape[g++] = HeadAtMouth[i];
		for (int i = HeadAtMouth.Length - 2; i >= 1; i--) gagShape[g++] = new Vector2(-HeadAtMouth[i].x, HeadAtMouth[i].y);
	}

	Live MakeLive(string name, Material mat, int seed)
	{
		var L = new Live();
		L.go = new GameObject(name);   // world space: stays at the origin
		L.buf.mesh = new Mesh { name = name };
		L.buf.mesh.MarkDynamic();
		L.go.AddComponent<MeshFilter>().sharedMesh = L.buf.mesh;
		L.mr = L.go.AddComponent<MeshRenderer>();
		L.mr.sharedMaterial = mat;
		L.mr.enabled = false;

		var rnd = new System.Random(1009 + 7919 * seed);
		L.jitter = new float[Seeds]; L.phase = new float[Seeds]; L.amp = new float[Seeds];
		for (int k = 0; k < Seeds; k++)
		{
			L.jitter[k] = (float)rnd.NextDouble() * 2f - 1f;
			L.phase[k] = (float)rnd.NextDouble() * Mathf.PI * 2f;
			L.amp[k] = 0.4f + 0.6f * (float)rnd.NextDouble();
		}
		return L;
	}

	void OnDisable()
	{
		if (live != null) foreach (Live L in live) if (L != null && L.mr != null) L.mr.enabled = false;
		if (gagLive != null && gagLive.mr != null) gagLive.mr.enabled = false;
	}

	void OnDestroy()
	{
		if (live != null)
			foreach (Live L in live)
			{
				if (L == null) continue;
				if (L.go != null) Destroy(L.go);
				if (L.buf.mesh != null) Destroy(L.buf.mesh);
			}
		if (gagLive != null)
		{
			if (gagLive.go != null) Destroy(gagLive.go);
			if (gagLive.buf.mesh != null) Destroy(gagLive.buf.mesh);
		}
		foreach (Drop d in drops) KillDrop(d);
		drops.Clear();
		if (fallback != null) Destroy(fallback);
		if (gagMaterial != null) Destroy(gagMaterial);
	}

	void LateUpdate()
	{
		if (live == null || struggle == null || struggle.bonds == null) return;
		if (rig == null) ResolveRig();
		if (rig == null) return;

		bool facing = Facing(out Vector3 right, out Vector3 up, out Vector3 fwd);
		float dt = Time.deltaTime;

		TrackBonds();

		for (int i = 0; i < live.Length; i++)
		{
			Live L = live[i];
			Tie t = ropeTies[i];
			if (L.bond < 0 || L.bond >= struggle.bonds.Length) L.bond = FindBond(t.bond);
			if (L.bond < 0) { Hide(L); continue; }

			BondStruggle.StruggleBond b = struggle.bonds[L.bond];
			if (!b.Bound || struggle.Catches < t.fromCatch) { Hide(L); continue; }

			float target = Mathf.Pow(Looseness(L.bond), loosePower);
			if (!L.shown) { L.loose = target; L.looseVel = 0f; }   // a fresh tie appears as it is
			L.loose = settleTime > 0f
				? Mathf.SmoothDamp(L.loose, target, ref L.looseVel, settleTime, Mathf.Infinity, dt)
				: target;

			int extra = Mathf.Clamp(Mathf.RoundToInt((b.tightness - 1f) / Mathf.Max(0.01f, tightnessPerTurn)),
				0, Mathf.Max(0, t.maxExtraTurns));
			int turns = Mathf.Clamp(t.turns + extra, 1, Seeds - 2);
			bool ok = Build(L, t, Mathf.Clamp01(L.loose), turns, facing, right, up, fwd);
			L.mr.enabled = ok;
			L.shown = ok;
		}

		UpdateDrops(dt);
		UpdateGag(facing, up, fwd);
	}

	void Hide(Live L)
	{
		L.mr.enabled = false;
		L.shown = false;
	}

	// ---------------------------------------------------------------------------------------
	// Bond state: re-ties, frees

	/// <summary>Watches each bond: a tie, a catch or his re-tie makes it neat from where it is now;
	/// coming free drops its rope; being tied again picks the dropped rope back up.</summary>
	void TrackBonds()
	{
		BondStruggle.StruggleBond[] bonds = struggle.bonds;
		if (wasBound == null || wasBound.Length != bonds.Length)
		{
			wasBound = new bool[bonds.Length];
			neatAt = new float[bonds.Length];
			for (int j = 0; j < bonds.Length; j++) { wasBound[j] = bonds[j].Bound; neatAt[j] = bonds[j].progress; }
			lastCatches = struggle.Catches;
			lastInDuel = struggle.InDuel;
		}

		bool caught = struggle.Catches != lastCatches;
		bool duelStarts = struggle.InDuel && !lastInDuel;
		for (int j = 0; j < bonds.Length; j++)
		{
			BondStruggle.StruggleBond b = bonds[j];
			bool bound = b.Bound;
			if (bound && (!wasBound[j] || caught)) { neatAt[j] = b.progress; ClearDrops(j); }
			if (duelStarts && struggle.DuelBond == j) neatAt[j] = b.progress;   // he takes this rope
			if (b.progress < neatAt[j]) neatAt[j] = b.progress;                 // he cinched it tighter
			if (wasBound[j] && !bound) DropBond(j);
			wasBound[j] = bound;
		}
		lastCatches = struggle.Catches;
		lastInDuel = struggle.InDuel;
	}

	float Looseness(int j)
	{
		float p = Mathf.Clamp01(struggle.bonds[j].progress);
		float p0 = neatAt != null && j < neatAt.Length ? Mathf.Clamp01(neatAt[j]) : 0f;
		return Mathf.Clamp01((p - p0) / Mathf.Max(0.01f, 1f - p0));
	}

	// ---------------------------------------------------------------------------------------
	// Dropped rope

	void DropBond(int j)
	{
		for (int i = 0; i < live.Length; i++)
		{
			Live L = live[i];
			if (L.bond != j || !L.shown || L.buf.line.Count == 0) continue;
			var d = new Drop
			{
				bond = j,
				from = new List<Vector3>(L.buf.line),
				counts = new List<int>(L.buf.lineCounts),
				radii = new List<float>(L.buf.lineRadii),
				kinds = new List<byte>(L.buf.lineKinds),
			};
			d.go = new GameObject("Dropped rope (" + ropeTies[i].bond + ")");
			d.buf.mesh = new Mesh { name = d.go.name };
			d.buf.mesh.MarkDynamic();
			d.go.AddComponent<MeshFilter>().sharedMesh = d.buf.mesh;
			d.go.AddComponent<MeshRenderer>().sharedMaterial = L.mr.sharedMaterial;

			Vector3 sum = Vector3.zero;
			foreach (Vector3 p in d.from) sum += p;
			d.centre = sum / d.from.Count;
			d.lowest = BodyLowest(d, d.from);
			d.floorY = FloorUnder(d.centre, d.lowest);
			LoopTips(d);
			drops.Add(d);
			BuildDrop(d);
			Hide(L);
		}
	}

	float FloorUnder(Vector3 c, float low)
	{
		if (floorMask.value != 0 && Physics.Raycast(c + Vector3.up * 0.05f, Vector3.down, out RaycastHit hit, 5f,
			floorMask, QueryTriggerInteraction.Ignore))
			return Mathf.Min(hit.point.y, low);
		// No floor found: just under her feet.
		Transform lf = rig.GetBoneTransform(HumanBodyBones.LeftFoot), rf = rig.GetBoneTransform(HumanBodyBones.RightFoot);
		float y = lf != null && rf != null ? Mathf.Min(lf.position.y, rf.position.y) - 0.06f : low - 0.5f;
		return Mathf.Min(y, low);
	}

	void UpdateDrops(float dt)
	{
		foreach (Drop d in drops)
		{
			if (d.done) continue;
			if (!d.hit)
			{
				d.speed += dropGravity * dt;
				d.fallen += d.speed * dt;
				if (d.lowest - d.fallen <= d.floorY)
				{
					d.fallen = d.lowest - d.floorY;
					d.hit = true;
					d.landed = new List<Vector3>(d.from.Count);
					foreach (Vector3 p in d.from) d.landed.Add(p + Vector3.down * d.fallen);
					PlayDrop();
				}
			}
			else
			{
				d.settle = dropSettle > 0f ? Mathf.Min(1f, d.settle + dt / dropSettle) : 1f;
				if (d.settle >= 1f) d.done = true;
			}
			BuildDrop(d);
		}
	}

	/// <summary>Falling, the rope keeps its tied shape. Landed, it lies down: each loop flat (the
	/// coil on its side, a cinch or a knot's loop on the floor), the turns slumped onto each
	/// other, and the loose ends flopped out along the floor.</summary>
	void BuildDrop(Drop d)
	{
		Buf B = d.buf;
		B.Begin();
		float s = d.hit ? Smooth(d.settle) : 0f;
		Vector3 down = Vector3.down * d.fallen;
		dropPts.Clear();
		for (int i = 0; i < d.from.Count; i++) dropPts.Add(d.from[i] + down);

		if (d.hit)
		{
			int at = 0;
			if (s > 0f)
				for (int k = 0; k < d.counts.Count; k++)
				{
					int n = d.counts[k];
					if (k < d.tips.Count && KindOf(d, k) != TailKind)
					{
						Quaternion R = Quaternion.Slerp(Quaternion.identity, d.tips[k], s);
						Vector3 c = d.mids[k] + down;
						for (int i = 0; i < n; i++) dropPts[at + i] = c + R * (dropPts[at + i] - c);
					}
					at += n;
				}

			// On the floor, never through it, all the way down by the end; then slumped. Loops
			// slump point by point (lying flat, that only presses their turns together); a short
			// open piece (a lead into the knot, the span) moves down whole, so it can't crumple.
			float gap = d.floorY - BodyLowest(d, dropPts);   // + = through the floor
			float lift = Mathf.Max(gap, gap * s);
			float squash = Mathf.Lerp(1f, pileSquash, s);
			at = 0;
			for (int k = 0; k < d.counts.Count; k++)
			{
				int n = d.counts[k];
				float rest = d.floorY + (k < d.radii.Count ? d.radii[k] : ropeRadius);
				bool whole = KindOf(d, k) != TailKind && k < d.loops.Count && !d.loops[k];
				float shift = 0f;
				if (whole)
				{
					float cy = 0f, lowY = float.MaxValue;
					for (int i = 0; i < n; i++)
					{
						cy += dropPts[at + i].y + lift;
						lowY = Mathf.Min(lowY, dropPts[at + i].y + lift);
					}
					cy /= Mathf.Max(1, n);
					shift = Mathf.Max(rest + Mathf.Max(0f, cy - rest) * squash - cy, rest - lowY);
				}
				for (int i = 0; i < n; i++)
				{
					Vector3 p = dropPts[at + i];
					p.y = whole ? p.y + lift + shift : rest + Mathf.Max(0f, p.y + lift - rest) * squash;
					dropPts[at + i] = p;
				}
				at += n;
			}
		}

		int from = 0;
		for (int k = 0; k < d.counts.Count; k++)
		{
			int n = d.counts[k];
			float rk = k < d.radii.Count ? d.radii[k] : ropeRadius;
			pts.Clear();
			for (int i = 0; i < n; i++)
			{
				Vector3 p = dropPts[from + i];
				p.y = Mathf.Max(p.y, d.floorY + rk);
				pts.Add(p);
			}
			if (s > 0f && KindOf(d, k) == TailKind) LayTail(pts, d.from, from, d.floorY + rk, d.centre + down, rk, s);
			Tube(B, pts, rk, false);
			from += n;
		}
		End(B);
	}

	/// <summary>For each strand that winds (a coil, a cinch, a knot's loop): the turn that lays it
	/// flat, about its own middle. Open strands (leads, the elbow span) stay as they are.</summary>
	static void LoopTips(Drop d)
	{
		d.tips.Clear();
		d.mids.Clear();
		d.loops.Clear();
		int at = 0;
		for (int k = 0; k < d.counts.Count; k++)
		{
			int n = d.counts[k];
			Vector3 c = Vector3.zero;
			for (int i = 0; i < n; i++) c += d.from[at + i];
			c /= Mathf.Max(1, n);
			Quaternion q = Quaternion.identity;
			bool loop = false;
			if (KindOf(d, k) != TailKind && n > 2)
			{
				Vector3 w = Vector3.zero;
				float far = 0f;
				for (int i = 0; i < n; i++)
				{
					if (i + 1 < n) w += Vector3.Cross(d.from[at + i] - c, d.from[at + i + 1] - c);
					far = Mathf.Max(far, (d.from[at + i] - c).sqrMagnitude);
				}
				// A circle scores 2 pi here, a straight piece 0.
				if (far > 1e-10f && w.magnitude / far > 1.5f)
				{
					Vector3 axis = w.normalized;
					if (axis.y < 0f) axis = -axis;
					q = Quaternion.FromToRotation(axis, Vector3.up);
					loop = true;
				}
			}
			d.tips.Add(q);
			d.mids.Add(c);
			d.loops.Add(loop);
			at += n;
		}
	}

	static byte KindOf(Drop d, int k) => d.kinds != null && k < d.kinds.Count ? d.kinds[k] : BodyKind;

	/// <summary>The underside of the lowest strand that isn't a loose end.</summary>
	float BodyLowest(Drop d, List<Vector3> line)
	{
		float low = float.MaxValue, any = float.MaxValue;
		int at = 0;
		for (int k = 0; k < d.counts.Count; k++)
		{
			int n = d.counts[k];
			float rk = k < d.radii.Count ? d.radii[k] : ropeRadius;
			bool body = KindOf(d, k) != TailKind;
			for (int i = 0; i < n; i++)
			{
				float y = line[at + i].y - rk;
				any = Mathf.Min(any, y);
				if (body) low = Mathf.Min(low, y);
			}
			at += n;
		}
		return low < float.MaxValue ? low : any;
	}

	/// <summary>A loose end once the rope is down: from where it leaves the knot, straight down,
	/// round a bend a few rope-widths across, and out along the floor the way it was heading.</summary>
	/// `tied` from `at` is the same end as it was tied: its length is the rope's real length.
	void LayTail(List<Vector3> line, List<Vector3> tied, int at, float restY, Vector3 centre, float rk, float s)
	{
		int n = line.Count;
		if (n < 2) return;
		Vector3 root = line[0];
		Vector3 run = line[n - 1] - root;
		run.y = 0f;
		if (run.sqrMagnitude < 1e-6f) { run = root - centre; run.y = 0f; }
		if (run.sqrMagnitude < 1e-6f) { run = transform.forward; run.y = 0f; }
		run = run.sqrMagnitude > 1e-8f ? run.normalized : Vector3.forward;

		float drop = Mathf.Max(0f, root.y - restY);
		float bend = rk * 3f;
		float theta = drop >= bend ? Mathf.PI * 0.5f : Mathf.Acos(1f - drop / bend);
		float straight = Mathf.Max(0f, drop - bend);
		float arc = bend * theta;
		float along = 0f;
		for (int i = 1; i < n; i++)
		{
			along += (tied[at + i] - tied[at + i - 1]).magnitude;
			float x, y;
			if (along <= straight) { x = 0f; y = -along; }
			else if (along <= straight + arc)
			{
				float a = theta - (along - straight) / bend;   // its angle below level
				x = bend * (Mathf.Sin(theta) - Mathf.Sin(a));
				y = -straight + bend * (Mathf.Cos(theta) - Mathf.Cos(a));
			}
			else
			{
				x = bend * Mathf.Sin(theta) + (along - straight - arc);
				y = -drop;
			}
			line[i] = Vector3.Lerp(line[i], root + run * x + Vector3.up * y, s);
		}
	}

	void PlayDrop()
	{
		if (dropClip == null || AudioManager.Instance == null) return;
		AudioManager.Instance.PlaySFX(dropClip, dropVolume, 1f + Random.Range(-0.08f, 0.08f));
	}

	void ClearDrops(int j)
	{
		for (int k = drops.Count - 1; k >= 0; k--)
		{
			if (drops[k].bond != j) continue;
			KillDrop(drops[k]);
			drops.RemoveAt(k);
		}
	}

	void KillDrop(Drop d)
	{
		if (d.go != null) Destroy(d.go);
		if (d.buf.mesh != null) Destroy(d.buf.mesh);
	}

	// ---------------------------------------------------------------------------------------
	// Building

	bool Build(Live L, Tie t, float loose, int turns, bool facing, Vector3 right, Vector3 up, Vector3 fwd)
	{
		Transform jA = rig.GetBoneTransform(t.jointA), jB = rig.GetBoneTransform(t.jointB);
		Transform aA = rig.GetBoneTransform(t.aboveA), aB = rig.GetBoneTransform(t.aboveB);
		if (jA == null || jB == null || aA == null || aB == null) return false;
		Vector3 nudge = facing ? right * t.offset.x + up * t.offset.y + fwd * t.offset.z : Vector3.zero;

		L.buf.Begin();
		if (t.shape == TieShape.Band)
		{
			if (!BuildBand(L, t, loose, turns, jA, jB, aA, aB, nudge, facing, right, up, fwd)) return false;
		}
		else
		{
			Vector3 dA = jA.position - aA.position, dB = jB.position - aB.position;
			if (dA.sqrMagnitude < 1e-8f || dB.sqrMagnitude < 1e-8f) return false;
			dA.Normalize();
			dB.Normalize();
			Vector3 cA = jA.position - dA * t.upLimb + nudge;
			Vector3 cB = jB.position - dB * t.upLimb + nudge;
			if (t.shape == TieShape.Bundle) BuildBundle(L, t, loose, turns, cA, cB, dA, dB, facing, right, up, fwd);
			else BuildPair(L, t, loose, turns, cA, cB, dA, dB, facing, fwd);
		}
		End(L.buf);
		return true;
	}

	Vector3 KnotDir(Tie t, bool facing, Vector3 right, Vector3 up, Vector3 fwd)
	{
		if (!facing) return Vector3.up;
		Vector3 k = right * t.knotSide.x + up * t.knotSide.y + fwd * t.knotSide.z;
		return k.sqrMagnitude > 1e-8f ? k.normalized : Vector3.up;
	}

	void BuildBundle(Live L, Tie t, float loose, int turns, Vector3 cA, Vector3 cB, Vector3 dA, Vector3 dB,
		bool facing, Vector3 right, Vector3 up, Vector3 fwd)
	{
		float rho = ropeRadius;
		Vector3 axis = dA + dB;
		axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : dA;     // points toward the joints
		Vector3 m = (cA + cB) * 0.5f;
		Vector3 u = Vector3.ProjectOnPlane(cB - cA, axis);
		u = u.sqrMagnitude > 1e-8f ? u.normalized : AnyPerp(axis);
		Vector3 v = Vector3.Cross(axis, u);

		// Box limbs: their sides face across her.
		bool box = t.limbBox.x > 0f && t.limbBox.y > 0f;
		Vector2 side = new Vector2(1f, 0f);
		if (box && facing)
		{
			Vector3 s3 = Vector3.ProjectOnPlane(right, axis);
			if (s3.sqrMagnitude > 1e-6f)
			{
				s3.Normalize();
				side = new Vector2(Vector3.Dot(s3, u), Vector3.Dot(s3, v));
				side = side.sqrMagnitude > 1e-8f ? side / side.magnitude : new Vector2(1f, 0f);
			}
		}

		float off = rho * 1.05f + looseGap * loose;   // rope centre line, out from her skin
		float pitch = 2f * rho * (1.08f + looseSpread * loose);
		float length = turns * pitch;
		float z0 = -length * 0.5f + looseSlide * loose * (t.slideToJoint ? 1f : -1f);
		float zMid = z0 + length * 0.5f;

		// Where the knot goes: toward the spot the hands reach for, or the tie's own side.
		Vector3 want = m + KnotDir(t, facing, right, up, fwd);
		if (t.knotAtHands && hands != null && hands.TryKnotWorld(L.bond, out Vector3 k)) want = k;
		LimbAt(cA, dA, m, axis, u, v, zMid, t, box, side, cornerRound, out Limb2 midA);
		LimbAt(cB, dB, m, axis, u, v, zMid, t, box, side, cornerRound, out Limb2 midB);
		Vector2 centre = (midA.c + midB.c) * 0.5f;
		Vector2 want2 = new Vector2(Vector3.Dot(want - m, u), Vector3.Dot(want - m, v)) - centre;
		float phiK = want2.sqrMagnitude > 1e-10f ? Mathf.Atan2(want2.y, want2.x) : Mathf.PI * 0.5f;

		// 1. The turns: one coil around both limbs, starting and ending under the knot. At each
		//    point the two limbs are cut where they really cross that slice (they converge, and a
		//    slanted limb's slice is an ellipse), so the rope rides on them instead of through them.
		int spt = Mathf.Max(8, samplesPerTurn);
		int n = spt * turns;
		pts.Clear();
		for (int i = 0; i <= n; i++)
		{
			float tau = (float)i / spt;
			int turn = Mathf.Min((int)tau, turns - 1);
			float frac = tau - turn;
			float jt = Mathf.Lerp(L.jitter[turn], L.jitter[turn + 1], Smooth(frac));
			float wob = L.amp[turn] * Mathf.Sin(frac * 2f * Mathf.PI + L.phase[turn]);
			float z = z0 + tau * pitch + loose * (looseTilt * wob + 0.6f * rho * jt);
			float phi = phiK + frac * 2f * Mathf.PI;
			Vector2 nrm = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			LimbAt(cA, dA, m, axis, u, v, z, t, box, side, cornerRound, out Limb2 la);
			LimbAt(cB, dB, m, axis, u, v, z, t, box, side, cornerRound, out Limb2 lb);
			Vector2 p2 = Hull(la, lb, nrm, out _) + nrm * off;
			pts.Add(Sag(m + u * p2.x + v * p2.y + axis * z, u * nrm.x + v * nrm.y, loose));
		}
		Tube(L.buf, pts, rho);

		// The knot: on the outside of the turns, mid-coil, at the knot's angle.
		Vector2 nk = new Vector2(Mathf.Cos(phiK), Mathf.Sin(phiK));
		Vector2 kp = Hull(midA, midB, nk, out _) + nk * off;
		Vector3 out3 = u * nk.x + v * nk.y;
		Vector3 tangent = Vector3.Cross(axis, out3).normalized;
		Vector3 knot = m + u * kp.x + v * kp.y + axis * zMid + out3 * (rho * 2.2f);

		// 2. The two ends run over the turns into the knot.
		Vector3 start = pts[0], end = pts[pts.Count - 1];
		Lead(L, start + out3 * rho * 1.6f, knot, out3, rho);
		Lead(L, end + out3 * rho * 1.6f, knot, out3, rho);

		// 3. Cinch turns between the limbs, around the turns, in the plane of the axis and the
		//    across-the-bridge direction.
		if (t.cinches > 0)
		{
			Vector2 e = midB.c - midA.c;
			e = e.sqrMagnitude > 1e-10f ? e / e.magnitude : new Vector2(1f, 0f);
			Vector2 f = new Vector2(-e.y, e.x);
			float slack = looseGap * 0.6f * loose;
			Hull(midA, midB, f, out float upSide);
			Hull(midA, midB, f * -1f, out float downSide);
			float reach = Mathf.Max(upSide - Dot2(centre, f), downSide + Dot2(centre, f));
			float A = length * 0.5f + rho * 2.1f + slack;
			float B = reach + off + rho * 2.1f + slack;
			Vector3 f3 = u * f.x + v * f.y;
			for (int c = 0; c < t.cinches; c++)
			{
				Vector2 cc2 = centre + e * ((c - (t.cinches - 1) * 0.5f) * rho * 2.1f);
				Vector3 cc = m + u * cc2.x + v * cc2.y + axis * zMid;
				pts.Clear();
				int cn = 40;
				for (int i = 0; i <= cn; i++)
				{
					float a = (float)i / cn * Mathf.PI * 2f;
					Vector2 q = SuperEllipse(a, A, B, 6f);
					Vector3 o = (axis * Mathf.Cos(a) + f3 * Mathf.Sin(a)).normalized;
					pts.Add(Sag(cc + axis * q.x + f3 * q.y, o, loose));
				}
				Tube(L.buf, pts, rho);
			}
		}

		// 4. The knot itself: two crossed loops make a lump.
		KnotLump(L.buf, knot, axis, tangent, out3, rho, rho * 1.7f);

		// 5. Two tails: hanging from it, or lying along the limb either side of it.
		float tail = t.tail + looseTail * loose;
		if (t.tailsAlongLimb)
		{
			float drop = rho * 2.2f;
			TailAlong(L.buf, knot, axis, out3, tail, drop, rho);
			TailAlong(L.buf, knot, -axis, out3, tail * 0.8f, drop, rho);
		}
		else
		{
			Tail(L.buf, knot, tangent, tail, 0.35f, rho);
			Tail(L.buf, knot, -tangent, tail * 0.8f, 0.25f, rho);
		}
	}

	/// <summary>An end leaving a knot along the limb and settling onto the turns' outside.</summary>
	void TailAlong(Buf B, Vector3 from, Vector3 dir, Vector3 outward, float len, float drop, float rho)
	{
		pts2.Clear();
		int n = 8;
		for (int i = 0; i <= n; i++)
		{
			float f = (float)i / n;
			pts2.Add(from + dir * (len * f) - outward * (drop * Smooth(Mathf.Min(1f, f * 2.5f))));
		}
		Tube(B, pts2, rho, true, TailKind);
	}

	/// <summary>One limb's slice at axial position z: where its centre line crosses the plane, and
	/// its outline there. Round limbs: the ellipse a slanted cylinder makes (long axis along the
	/// slant). Box limbs: their flat sides, side along her across.</summary>
	struct Limb2
	{
		public Vector2 c, p, q;
		public float a, b, rr;
		public bool box;
	}

	static void LimbAt(Vector3 cI, Vector3 dI, Vector3 m, Vector3 axis, Vector3 u, Vector3 v, float z, Tie t,
		bool box, Vector2 side, float round, out Limb2 l)
	{
		float cos = Mathf.Max(0.35f, Vector3.Dot(dI, axis));
		float s = (z - Vector3.Dot(cI - m, axis)) / cos;
		Vector3 P = cI + dI * s - m;
		l.c = new Vector2(Vector3.Dot(P, u), Vector3.Dot(P, v));
		l.box = box;
		if (box)
		{
			l.p = side;
			l.q = new Vector2(-side.y, side.x);
			l.a = t.limbBox.x;
			l.b = t.limbBox.y;
			l.rr = Mathf.Clamp(round, 0f, Mathf.Min(l.a, l.b));
			return;
		}
		Vector2 pp = new Vector2(Vector3.Dot(dI, u), Vector3.Dot(dI, v));
		float pm = pp.magnitude;
		l.p = pm > 1e-4f ? pp / pm : new Vector2(1f, 0f);
		l.q = new Vector2(-l.p.y, l.p.x);
		l.a = t.limbRadius / cos;
		l.b = t.limbRadius;
		l.rr = 0f;
	}

	/// <summary>The point of the two slices' convex hull whose outward normal is n (unit), and
	/// how far out it is along n. A rope pulled around both limbs follows this hull.</summary>
	static Vector2 Hull(in Limb2 A, in Limb2 B, Vector2 n, out float reach)
	{
		float ra = Support(A, n, out Vector2 pa);
		float rb = Support(B, n, out Vector2 pb);
		reach = Mathf.Max(ra, rb);
		return ra >= rb ? pa : pb;
	}

	static float Support(in Limb2 l, Vector2 n, out Vector2 point)
	{
		float pn = Dot2(l.p, n), qn = Dot2(l.q, n);
		if (l.box)
		{
			float ia = l.a - l.rr, ib = l.b - l.rr;
			point = l.c + l.p * (pn >= 0f ? ia : -ia) + l.q * (qn >= 0f ? ib : -ib) + n * l.rr;
			return Dot2(point, n);
		}
		float k = Mathf.Sqrt(l.a * l.a * pn * pn + l.b * l.b * qn * qn);
		float ik = k > 1e-8f ? 1f / k : 0f;
		point = l.c + (l.p * (l.a * l.a * pn) + l.q * (l.b * l.b * qn)) * ik;
		return Dot2(l.c, n) + k;
	}

	static float SupportPoly(Vector2[] poly, Vector2 n, out Vector2 point)
	{
		float best = float.MinValue;
		point = Vector2.zero;
		foreach (Vector2 p in poly)
		{
			float d = Dot2(p, n);
			if (d > best) { best = d; point = p; }
		}
		return best;
	}

	static float Dot2(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;

	void BuildPair(Live L, Tie t, float loose, int turns, Vector3 cA, Vector3 cB, Vector3 dA, Vector3 dB,
		bool facing, Vector3 fwd)
	{
		float rho = ropeRadius;
		float R = t.limbRadius + rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (1.08f + looseSpread * loose);
		float length = turns * pitch;
		int spt = Mathf.Max(8, samplesPerTurn);

		Vector3 inA = Loop(L, t, loose, turns, cA, dA, cB, R, pitch, length, spt, 0);
		Vector3 inB = Loop(L, t, loose, turns, cB, dB, cA, R, pitch, length, spt, Seeds / 2);

		// The span: two strands across her back, kept behind her spine, sagging when loose.
		Vector3 mid = (inA + inB) * 0.5f;
		if (facing)
		{
			Transform spine = rig.GetBoneTransform(HumanBodyBones.Spine);
			if (spine == null) spine = rig.GetBoneTransform(HumanBodyBones.Chest);
			if (spine != null)
			{
				float ahead = Vector3.Dot(mid - spine.position, fwd) + spanClearance;
				if (ahead > 0f) mid -= fwd * ahead;
			}
		}
		mid += Vector3.down * (looseSag * 2f * loose);
		Vector3 avgDir = (dA + dB).sqrMagnitude > 1e-6f ? (dA + dB).normalized : dA;
		for (int sIdx = 0; sIdx < 2; sIdx++)
		{
			Vector3 off = avgDir * ((sIdx - 0.5f) * rho * 2.2f);
			pts.Clear();
			int sn = 20;
			for (int i = 0; i <= sn; i++)
			{
				float b = (float)i / sn;
				pts.Add(Bezier(inA + off, mid + off, inB + off, b));
			}
			Tube(L.buf, pts, rho);
		}

		// The knot in the middle of the span, with its tails.
		Vector3 across = (inB - inA).sqrMagnitude > 1e-8f ? (inB - inA).normalized : AnyPerp(avgDir);
		Vector3 knot = Bezier(inA, mid, inB, 0.5f);
		Vector3 outK = facing ? -fwd : Vector3.Cross(across, avgDir).normalized;
		KnotLump(L.buf, knot, avgDir, across, outK, rho, rho * 1.7f);
		float tail = t.tail + looseTail * loose;
		Tail(L.buf, knot, across, tail, 0.3f, rho);
		Tail(L.buf, knot, -across, tail * 0.8f, 0.2f, rho);
	}

	/// <summary>A few turns around one limb, starting and ending on its inner side (toward the
	/// other limb). Returns the inner point, where the span leaves.</summary>
	Vector3 Loop(Live L, Tie t, float loose, int turns, Vector3 c, Vector3 dir, Vector3 other,
		float R, float pitch, float length, int spt, int seedBase)
	{
		Vector3 u = Vector3.ProjectOnPlane(other - c, dir);
		u = u.sqrMagnitude > 1e-8f ? u.normalized : AnyPerp(dir);
		Vector3 v = Vector3.Cross(dir, u);
		float z0 = -length * 0.5f + looseSlide * loose;   // + = toward the elbow
		int n = spt * turns;
		pts2.Clear();
		for (int i = 0; i <= n; i++)
		{
			float tau = (float)i / spt;
			int turn = Mathf.Min((int)tau, turns - 1);
			float frac = tau - turn;
			int sk = Mathf.Min(seedBase + turn, Seeds - 2);
			float a = frac * Mathf.PI * 2f;
			Vector3 o = u * Mathf.Cos(a) + v * Mathf.Sin(a);
			float jt = Mathf.Lerp(L.jitter[sk], L.jitter[sk + 1], Smooth(frac));
			float wob = L.amp[sk] * Mathf.Sin(a + L.phase[sk]);
			float z = z0 + tau * pitch + loose * (looseTilt * wob + 0.6f * ropeRadius * jt);
			pts2.Add(Sag(c + o * R + dir * z, o, loose));
		}
		Tube(L.buf, pts2, ropeRadius);
		return c + u * (R + ropeRadius * 0.5f) + dir * (z0 + length * 0.5f);
	}

	/// <summary>A few turns around her chest and both upper arms at bandHeight above her Chest
	/// bone, knotted at her back. Her torso's outline there comes from the tie's torso numbers;
	/// each arm is cut where it crosses the band, so the turns bind her arms to her sides.</summary>
	bool BuildBand(Live L, Tie t, float loose, int turns, Transform shoulderA, Transform shoulderB,
		Transform elbowA, Transform elbowB, Vector3 nudge, bool facing, Vector3 right, Vector3 up, Vector3 fwd)
	{
		Transform chest = rig.GetBoneTransform(HumanBodyBones.Chest);
		Transform spine = rig.GetBoneTransform(HumanBodyBones.Spine);
		Transform neck = rig.GetBoneTransform(HumanBodyBones.Neck);
		if (chest == null) chest = spine;
		if (chest == null || neck == null) return false;

		Vector3 tUp = neck.position - (spine != null ? spine.position : chest.position);
		tUp = tUp.sqrMagnitude > 1e-8f ? tUp.normalized : Vector3.up;
		Vector3 u = Vector3.ProjectOnPlane(shoulderB.position - shoulderA.position, tUp);   // left to right
		if (u.sqrMagnitude < 1e-8f) u = Vector3.ProjectOnPlane(right, tUp);
		if (u.sqrMagnitude < 1e-8f) return false;
		u.Normalize();
		Vector3 v = Vector3.Cross(u, tUp);   // her front
		Vector3 o = chest.position + tUp * t.bandHeight + nudge;

		float hw = t.torsoHalfWidth, cw = hw * 0.14f;
		torsoPoly[0] = new Vector2(-hw, -t.torsoBack);
		torsoPoly[1] = new Vector2(hw, -t.torsoBack);
		torsoPoly[2] = new Vector2(hw, t.torsoFrontAtSides);
		torsoPoly[3] = new Vector2(cw, t.torsoFront);
		torsoPoly[4] = new Vector2(-cw, t.torsoFront);
		torsoPoly[5] = new Vector2(-hw, t.torsoFrontAtSides);
		torsoRound = Mathf.Clamp(cornerRound, 0f, Mathf.Min(hw, (t.torsoFront + t.torsoBack) * 0.5f) * 0.5f);
		Inset(torsoPoly, torsoRound, torsoInset);

		Vector3 dA = shoulderA.position - elbowA.position, dB = shoulderB.position - elbowB.position;   // up her arms
		if (dA.sqrMagnitude < 1e-8f || dB.sqrMagnitude < 1e-8f) return false;
		dA.Normalize();
		dB.Normalize();

		float rho = ropeRadius;
		float off = rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (1.08f + looseSpread * loose);
		float length = turns * pitch;
		float z0 = -length * 0.5f - looseSlide * loose;   // a loose band slips down her
		float zMid = z0 + length * 0.5f;

		Vector3 ks = KnotDir(t, facing, right, up, fwd);
		Vector2 want2 = new Vector2(Vector3.Dot(ks, u), Vector3.Dot(ks, v));
		float phiK = want2.sqrMagnitude > 1e-10f ? Mathf.Atan2(want2.y, want2.x) : -Mathf.PI * 0.5f;

		int spt = Mathf.Max(16, samplesPerTurn * 2);
		int n = spt * turns;
		pts.Clear();
		for (int i = 0; i <= n; i++)
		{
			float tau = (float)i / spt;
			int turn = Mathf.Min((int)tau, turns - 1);
			float frac = tau - turn;
			float jt = Mathf.Lerp(L.jitter[turn], L.jitter[turn + 1], Smooth(frac));
			float wob = L.amp[turn] * Mathf.Sin(frac * 2f * Mathf.PI + L.phase[turn]);
			float z = z0 + tau * pitch + loose * (looseTilt * wob + 0.6f * rho * jt);
			float phi = phiK + frac * 2f * Mathf.PI;
			Vector2 nrm = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			Vector2 p2 = BandHull(elbowA.position, dA, elbowB.position, dB, o, tUp, u, v, z, t, nrm) + nrm * off;
			pts.Add(Sag(o + u * p2.x + v * p2.y + tUp * z, u * nrm.x + v * nrm.y, loose));
		}
		Tube(L.buf, pts, rho);

		// The knot at her back, over the turns, with the ends running into it and two tails.
		Vector2 nk = new Vector2(Mathf.Cos(phiK), Mathf.Sin(phiK));
		Vector2 kp = BandHull(elbowA.position, dA, elbowB.position, dB, o, tUp, u, v, zMid, t, nk) + nk * off;
		Vector3 out3 = u * nk.x + v * nk.y;
		Vector3 tangent = Vector3.Cross(tUp, out3).normalized;
		Vector3 knot = o + u * kp.x + v * kp.y + tUp * zMid + out3 * (rho * 2.2f);
		Lead(L, pts[0] + out3 * rho * 1.6f, knot, out3, rho);
		Lead(L, pts[pts.Count - 1] + out3 * rho * 1.6f, knot, out3, rho);
		KnotLump(L.buf, knot, tUp, tangent, out3, rho, rho * 1.7f);
		float tail = t.tail + looseTail * loose;
		Tail(L.buf, knot, tangent, tail, 0.3f, rho);
		Tail(L.buf, knot, -tangent, tail * 0.8f, 0.2f, rho);
		return true;
	}

	Vector2 BandHull(Vector3 eA, Vector3 dA, Vector3 eB, Vector3 dB, Vector3 o, Vector3 tUp, Vector3 u, Vector3 v,
		float z, Tie t, Vector2 n)
	{
		// Her torso, its corners rounded by cornerRound: the inset outline pushed back out along n.
		float best = SupportPoly(torsoInset, n, out Vector2 point);
		point += n * torsoRound;
		best += torsoRound;
		LimbAt(eA, dA, o, tUp, u, v, z, t, false, Vector2.zero, 0f, out Limb2 la);
		LimbAt(eB, dB, o, tUp, u, v, z, t, false, Vector2.zero, 0f, out Limb2 lb);
		float ra = Support(la, n, out Vector2 pa);
		if (ra > best) { best = ra; point = pa; }
		float rb = Support(lb, n, out Vector2 pb);
		if (rb > best) point = pb;
		return point;
	}

	void Lead(Live L, Vector3 from, Vector3 to, Vector3 lift, float rho)
	{
		pts2.Clear();
		int n = 8;
		Vector3 bow = (from + to) * 0.5f + lift * rho;
		for (int i = 0; i <= n; i++) pts2.Add(Bezier(from, bow, to, (float)i / n));
		Tube(L.buf, pts2, rho);
	}

	void KnotLump(Buf B, Vector3 c, Vector3 a, Vector3 b, Vector3 outward, float rho, float r)
	{
		for (int loop = 0; loop < 2; loop++)
		{
			Vector3 e1 = Vector3.ProjectOnPlane(loop == 0 ? a : b, outward);
			e1 = e1.sqrMagnitude > 1e-8f ? e1.normalized : AnyPerp(outward);
			pts2.Clear();
			int n = 14;
			for (int i = 0; i <= n; i++)
			{
				float ang = (float)i / n * Mathf.PI * 2f;
				pts2.Add(c + (e1 * Mathf.Cos(ang) + outward * Mathf.Sin(ang)) * r);
			}
			Tube(B, pts2, rho);
		}
	}

	/// <summary>An end hanging from a knot: leaves along `side`, then falls.</summary>
	void Tail(Buf B, Vector3 from, Vector3 side, float len, float spread, float rho)
	{
		pts2.Clear();
		int n = 8;
		Vector3 dir0 = (side * spread + Vector3.down).normalized;
		Vector3 p = from;
		pts2.Add(p);
		for (int i = 1; i <= n; i++)
		{
			float f = (float)i / n;
			Vector3 d = Vector3.Slerp(dir0, Vector3.down, f);
			p += d * (len / n);
			pts2.Add(p);
		}
		Tube(B, pts2, rho, true, TailKind);
	}

	Vector3 Sag(Vector3 p, Vector3 outward, float loose)
	{
		float under = Mathf.Max(0f, -Vector3.Dot(outward, Vector3.up));
		return p + Vector3.down * (looseSag * loose * under);
	}

	// ---------------------------------------------------------------------------------------
	// Gag

	void UpdateGag(bool facing, Vector3 up, Vector3 fwd)
	{
		if (gagLive == null) return;
		Transform head = gag ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
		if (head == null) { gagLive.mr.enabled = false; return; }
		if (!gagFrame)
		{
			// Her head's own frame, taken once from her facing frame while she sits facing front.
			if (!facing) { gagLive.mr.enabled = false; return; }
			gagLocal = Quaternion.Inverse(head.rotation) * Quaternion.LookRotation(fwd, up);
			gagFrame = true;
		}
		Quaternion frame = head.rotation * gagLocal * Quaternion.Euler(gagPitch, 0f, 0f);
		Vector3 hx = frame * Vector3.right, hy = frame * Vector3.up, hz = frame * Vector3.forward;
		Vector3 o = head.position + hx * gagOffset.x + hy * gagOffset.y + hz * gagOffset.z;

		Buf B = gagLive.buf;
		B.Begin();
		BuildGag(B, o, hx, hy, hz);
		End(B);
		gagLive.mr.enabled = true;
	}

	/// <summary>A cleave gag: a twist of cloth between her lips, pressed along her cheeks, round the
	/// back of her head a little higher, and knotted there with two tails.</summary>
	void BuildGag(Buf B, Vector3 o, Vector3 hx, Vector3 hy, Vector3 hz)
	{
		float r = gagRadius;
		float rest = r * gagPress;
		Vector2 sc = new Vector2(Mathf.Max(0.1f, gagHeadScale.x), Mathf.Max(0.1f, gagHeadScale.y));
		if (gagScaled == null || gagScaled.Length != gagShape.Length)
		{
			gagScaled = new Vector2[gagShape.Length];
			gagInset = new Vector2[gagShape.Length];
		}
		for (int i = 0; i < gagShape.Length; i++) gagScaled[i] = new Vector2(gagShape[i].x * sc.x, gagShape[i].y * sc.y);
		float ins = Mathf.Max(0f, gagRound);
		Inset(gagScaled, ins, gagInset);
		rest += ins;

		int n = 72;
		pts.Clear();
		for (int i = 0; i <= n; i++)
		{
			// From the back of her head (the knot) round one cheek, her mouth, the other cheek, back.
			float phi = -Mathf.PI * 0.5f - (float)i / n * Mathf.PI * 2f;
			Vector2 nrm = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			SupportPoly(gagInset, nrm, out Vector2 p);
			p += nrm * rest;
			// How far round from her mouth: from the point itself, so it changes smoothly along the
			// flats too. (The outline's normal only turns at its corners: heights by it make steps.)
			float front = p.sqrMagnitude > 1e-10f ? p.y / p.magnitude : 0f;
			if (front > 0f) p.y -= gagBite * Mathf.Exp(-(p.x * p.x) / (gagMouthHalfWidth * gagMouthHalfWidth)) * front;
			float h = gagHeight + gagRise * (1f - front) * 0.5f;
			pts.Add(o + hx * p.x + hy * h + hz * p.y);
		}
		Tube(B, pts, r);

		// The knot at the back of her head, and two tails.
		SupportPoly(gagInset, new Vector2(0f, -1f), out Vector2 back);
		back += new Vector2(0f, -1f) * (rest + r * 1.2f);
		Vector3 knot = o + hx * back.x + hy * (gagHeight + gagRise) + hz * back.y;
		KnotLump(B, knot, hy, hx, -hz, r * 0.85f, r * 1.5f);
		Tail(B, knot - hz * r * 0.5f, hx, gagTail, 0.25f, r * 0.75f);
		Tail(B, knot - hz * r * 0.5f, -hx, gagTail * 0.85f, 0.2f, r * 0.75f);
	}

	/// <summary>A convex outline moved in by d on every side (corners mitred). Pushed back out by d
	/// along the normal, it's the same outline with its corners rounded to d.</summary>
	static void Inset(Vector2[] poly, float d, Vector2[] result)
	{
		int n = poly.Length;
		Vector2 c = Vector2.zero;
		for (int i = 0; i < n; i++) c += poly[i];
		c /= n;
		for (int i = 0; i < n; i++)
		{
			Vector2 n1 = EdgeOut(poly[(i + n - 1) % n], poly[i], c);
			Vector2 n2 = EdgeOut(poly[i], poly[(i + 1) % n], c);
			float k = 1f + Dot2(n1, n2);
			result[i] = k > 1e-4f ? poly[i] - (n1 + n2) * (d / k) : poly[i] - n1 * d;
		}
	}

	static Vector2 EdgeOut(Vector2 a, Vector2 b, Vector2 centre)
	{
		Vector2 e = b - a;
		float len = e.magnitude;
		if (len < 1e-6f) { Vector2 r = a - centre; return r.sqrMagnitude > 1e-12f ? r / r.magnitude : new Vector2(1f, 0f); }
		Vector2 n = new Vector2(e.y, -e.x) / len;
		return Dot2(n, (a + b) * 0.5f - centre) >= 0f ? n : n * -1f;
	}

	// ---------------------------------------------------------------------------------------
	// Shapes

	static Vector2 SuperEllipse(float a, float A, float B, float e)
	{
		float c = Mathf.Cos(a), s = Mathf.Sin(a);
		float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / e) * A;
		float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / e) * B;
		return new Vector2(x, y);
	}

	static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
	{
		float it = 1f - t;
		return a * (it * it) + b * (2f * it * t) + c * (t * t);
	}

	static float Smooth(float x) => x * x * (3f - 2f * x);

	static Vector3 AnyPerp(Vector3 a)
	{
		Vector3 p = Vector3.Cross(a, Vector3.up);
		if (p.sqrMagnitude < 1e-6f) p = Vector3.Cross(a, Vector3.right);
		return p.normalized;
	}

	// ---------------------------------------------------------------------------------------
	// Mesh

	void End(Buf B)
	{
		bool same = B.topo.Count == B.lastTopo.Count;
		for (int i = 0; same && i < B.topo.Count; i++) same = B.topo[i] == B.lastTopo[i];
		if (!same)
		{
			B.mesh.Clear();
			B.mesh.SetVertices(B.verts);
			B.mesh.SetNormals(B.norms);
			B.mesh.SetUVs(0, B.uvs);
			B.mesh.SetTriangles(B.tris, 0);
			B.lastTopo.Clear();
			B.lastTopo.AddRange(B.topo);
		}
		else
		{
			B.mesh.SetVertices(B.verts);
			B.mesh.SetNormals(B.norms);
			B.mesh.SetUVs(0, B.uvs);
		}
		B.mesh.RecalculateBounds();
	}

	/// <summary>A tube of the given radius along the polyline, capped at both ends. Frames are
	/// parallel-transported, so the rope doesn't twist along the turns. Its centre line is kept
	/// (record) so the piece can be dropped later.</summary>
	void Tube(Buf B, List<Vector3> line, float rho, bool record = true, byte kind = BodyKind)
	{
		int count = line.Count;
		if (count < 2) return;
		int sd = Mathf.Max(3, sides);
		int ring = sd + 1;
		int baseIndex = B.verts.Count;
		B.topo.Add(count);
		if (record)
		{
			B.line.AddRange(line);
			B.lineCounts.Add(count);
			B.lineRadii.Add(rho);
			B.lineKinds.Add(kind);
		}

		Vector3 prevT = (line[1] - line[0]);
		prevT = prevT.sqrMagnitude > 1e-12f ? prevT.normalized : Vector3.forward;
		Vector3 N = AnyPerp(prevT);
		float along = 0f;

		for (int i = 0; i < count; i++)
		{
			// Each ring faces along the bisector of its two segments, not the chord across them:
			// where a short arc step meets a long straight run, the chord would swing the ring
			// most of the way round in one step and fold the inside of the bend.
			Vector3 d = i == 0 ? line[1] - line[0]
				: i == count - 1 ? line[i] - line[i - 1]
				: Unit(line[i] - line[i - 1]) + Unit(line[i + 1] - line[i]);
			if (d.sqrMagnitude < 1e-8f && i > 0 && i < count - 1) d = line[i + 1] - line[i - 1];
			Vector3 T = d.sqrMagnitude > 1e-12f ? d.normalized : prevT;
			N = Vector3.ProjectOnPlane(N, T);
			N = N.sqrMagnitude > 1e-10f ? N.normalized : AnyPerp(T);
			Vector3 Bn = Vector3.Cross(T, N);
			if (i > 0) along += (line[i] - line[i - 1]).magnitude;
			for (int j = 0; j <= sd; j++)
			{
				float a = (float)j / sd * Mathf.PI * 2f;
				Vector3 dir = N * Mathf.Cos(a) + Bn * Mathf.Sin(a);
				B.verts.Add(line[i] + dir * rho);
				B.norms.Add(dir);
				B.uvs.Add(new Vector2(along / (4f * Mathf.PI * rho), (float)j / sd));
			}
			prevT = T;
		}

		for (int i = 0; i < count - 1; i++)
		{
			int r0 = baseIndex + i * ring, r1 = r0 + ring;
			for (int j = 0; j < sd; j++)
			{
				int v00 = r0 + j, v01 = r0 + j + 1, v10 = r1 + j, v11 = r1 + j + 1;
				B.tris.Add(v00); B.tris.Add(v11); B.tris.Add(v10);
				B.tris.Add(v00); B.tris.Add(v01); B.tris.Add(v11);
			}
		}

		// Caps: a centre vertex and a fan, facing out of each end.
		Vector3 t0 = (line[1] - line[0]).normalized;
		Vector3 t1 = (line[count - 1] - line[count - 2]).normalized;
		int c0 = B.verts.Count;
		B.verts.Add(line[0]); B.norms.Add(-t0); B.uvs.Add(Vector2.zero);
		int c1 = B.verts.Count;
		B.verts.Add(line[count - 1]); B.norms.Add(t1); B.uvs.Add(Vector2.zero);
		int first = baseIndex, last = baseIndex + (count - 1) * ring;
		for (int j = 0; j < sd; j++)
		{
			B.tris.Add(c0); B.tris.Add(first + j + 1); B.tris.Add(first + j);
			B.tris.Add(c1); B.tris.Add(last + j); B.tris.Add(last + j + 1);
		}
	}

	static Vector3 Unit(Vector3 v) => v.sqrMagnitude > 1e-14f ? v.normalized : Vector3.zero;

	// ---------------------------------------------------------------------------------------
	// Lookups

	int FindBond(string name)
	{
		if (struggle == null || struggle.bonds == null) return -1;
		for (int i = 0; i < struggle.bonds.Length; i++)
			if (string.Equals(struggle.bonds[i].name, name, System.StringComparison.OrdinalIgnoreCase)) return i;
		return -1;
	}

	void ResolveRig()
	{
		if (rig != null && rig.isHuman) return;
		rig = GetComponentInChildren<Animator>();
		if (rig == null || !rig.isHuman)
		{
			CassieRig cr = FindFirstObjectByType<CassieRig>();
			if (cr != null)
			{
				rig = cr.GetComponent<Animator>();
				if (rig == null) rig = cr.GetComponentInParent<Animator>();
				if (rig == null) rig = cr.GetComponentInChildren<Animator>();
			}
		}
		if (rig != null && !rig.isHuman) rig = null;
	}

	/// <summary>Her facing frame, the same way CassieHandsDriver gets it: hips to knees,
	/// flattened.</summary>
	bool Facing(out Vector3 right, out Vector3 up, out Vector3 fwd)
	{
		up = Vector3.up;
		right = fwd = Vector3.zero;
		Transform hl = rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform hr = rig.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Transform kl = rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
		Transform kr = rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);
		if (hl == null || hr == null || kl == null || kr == null) return false;
		Vector3 f = Vector3.ProjectOnPlane((kl.position + kr.position - hl.position - hr.position) * 0.5f, up);
		if (f.sqrMagnitude < 1e-6f) return false;
		fwd = f.normalized;
		right = Vector3.Cross(up, fwd);
		return true;
	}

	Material Fallback()
	{
		if (fallback != null) return fallback;
		Shader sh = Shader.Find("Universal Render Pipeline/Lit");
		if (sh == null) sh = Shader.Find("Standard");
		fallback = new Material(sh) { color = new Color(0.886f, 0.812f, 0.627f) };
		return fallback;
	}
}
