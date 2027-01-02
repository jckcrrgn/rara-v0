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
///   catches          some ties only go on from a catch number (fromCatch): over her bust on the second.
///
/// Her leg ropes are three bonds (Day 267): Knees, above them, from the first catch; Shins, below them, from
/// the second; Ankles. Each comes off on its own.
///
/// From the first catch her ankles are tied to a leg of the chair as well (BondStruggle.chairLegFromCatch), with a rope
/// round it and both her legs above the one round her ankles. It's the same bond: it comes off with the ankle rope.
///
/// Purely visual: it reads BondStruggle and her bones and writes to neither, so no gameplay value
/// changes. CassieHandsDriver asks where a knot is (TryKnot), so her hands work the one you see.
///
/// Shapes:
///   Bundle   turns around both limbs together, cinched between them, the knot and its two tails
///            on the cinch (ankles, knees).
///   Lash     for limbs that cross: turns around the crossing both ways (her wrists, first tie).
///   Pair     a loop around each limb, joined by two strands across her back (elbows left apart).
///   Band     turns around her chest and both upper arms, the knot and a cinch at the middle of
///            her back (chest wraps). Under her bust, a cinch at each armpit too.
///   ToChair  turns around both her legs and the leg of the chair behind them, cinched between her and it.
/// Once her elbows are tied, CassieHandsDriver pulls them together and lays her wrists side by side.
/// A Lash or a Pair then goes on as a cinched Bundle (Abreast).
///
/// Fit (Jack, Dec 27): "rounded and snug". Her body is boxy, so the rope doesn't trace it. Every
/// turn follows a rounded version of what it goes around, her corners pressing a little way into
/// the rope, so she reads as rounder than her mesh is.
///
/// Legs (Jack, Dec 27, second look): no open air between the rope and her legs, and tight cinches.
/// The turns hug each leg nearly all the way round, then dive into the gap between them, where the
/// cinch pulls them in (cinchPull) and squeezes them together (cinchSqueeze). Fitted to her legs as
/// cassie_legs_nose.py shapes them, eight sides instead of four: on the old legs the corners would show.
///
/// Chest (Jack, Dec 27, third look): each turn runs level around her and climbs to the next under the
/// cinch at her back. A turn that climbs all the way round sits higher on one arm than the other, and
/// that reads as crooked. Fourth look: no open air here either. Under her bust the turns hug her chest and
/// her arms like the leg ropes, held in the crease between the two by a cinch at each armpit. Over her bust
/// that crease is too high up for a cinch to go under her arm: there they only ease into it (armpitBend).
///
/// Which way each part of her faces comes from the avatar's rest pose (PartFrame), not from where
/// her knees point: her legs swing about 23 degrees off her chest in the chair, and her head turns
/// up to 45 more. So knots stay put when she tips over, and the gag turns with her head.
///
/// The gag is a cloth cleave gag: pinched between her teeth, opening out over her cheeks, knotted
/// at the back of her head. It's on until she's free: then CassieGagDriver hooks it down (GagDown), the
/// front first and the knot after it, and it hangs loose round her neck.
///
/// Everything is built in world space on its own object at the scene root ("Rope (Wrists)",
/// "Gag", "Dropped rope (Ankles)", Play mode only). The Day 154 Rope_Wrists pieces' renderers
/// are switched off at Start while hideOldRopes is on; nothing is deleted.
///
/// Sizes come from Cassie_D136.fbx, her model in VS_Demo, cut where each rope sits in the pose the
/// scene gives her. Her avatar has no Chest bone mapped, so chest wraps measure from her Spine. Move one
/// (bandHeight) and it needs her outline at the new height (torsoOutline), or it won't be snug.
/// The rope is 1.5 cm across because real 6-8 mm rope is 2-3 pixels at VS_Demo's camera.
/// </summary>
[DefaultExecutionOrder(10000)]   // after CassieRig.LateUpdate (order 0) has written the pose
public class BondRopes : MonoBehaviour
{
	public enum TieShape
	{
		Bundle,   // both limbs inside the same turns, cinch between them
		Pair,     // a loop on each limb, a span between them. Limbs pulled together: a cinched bundle
		Band,     // around her chest and both upper arms
		Lash,     // crossed limbs: turns around the crossing both ways. Side by side: a cinched bundle
		ToChair,  // both her legs and a leg of the chair inside the same turns, cinch between her and it
	}

	[System.Serializable]
	public class Tie
	{
		[Tooltip("The BondStruggle bond this rope belongs to, by name (Wrists, Elbows, Knees, Shins, Ankles). It " +
			"loosens, drops and comes back with that bond.")]
		public string bond = "Wrists";
		[Tooltip("Only on once he's caught her this many times (1 = from his first catch). 0 = whenever the bond is on.")]
		public int fromCatch;
		public TieShape shape = TieShape.Bundle;
		[Tooltip("The joint each side of the rope sits near (wrist = Hand, ankle = Foot, elbow = LowerArm, " +
			"knee = LowerLeg). Band: the shoulders (UpperArm).")]
		public HumanBodyBones jointA = HumanBodyBones.LeftHand;
		public HumanBodyBones jointB = HumanBodyBones.RightHand;
		[Tooltip("The other end of that limb; the rope sits upLimb from the joint toward it. Band: the elbows (LowerArm).")]
		public HumanBodyBones aboveA = HumanBodyBones.LeftLowerArm;
		public HumanBodyBones aboveB = HumanBodyBones.RightLowerArm;
		[Tooltip("How far along the limb from the joint the rope sits (m). Lash: only if the limbs don't cross.")]
		public float upLimb = 0.03f;
		[Tooltip("Corners of the limb where the rope sits, as modelled (m), going round: x = away from her other " +
			"limb, y = to its front, from the bone. Band: her upper arms. Pair doesn't use it.")]
		public Vector2[] limbOutline = Box(0.028f, 0.028f);
		[Tooltip("Pair: the radius of the loop around each limb, inside the rope (m).")]
		public float limbRadius = 0.05f;
		[Tooltip("Turns of rope at tightness 1. Pair: turns on each limb. Lash: both ways together.")]
		public int turns = 4;
		[Tooltip("Most turns a re-tie adds (one per tightnessPerTurn of tightness).")]
		public int maxExtraTurns = 3;
		[Tooltip("Cinch turns between the limbs. 0 = none. Lash and Pair use them once the limbs are side by side.")]
		public int cinches = 2;
		[Tooltip("Length of the two tails hanging from the knot when tight (m).")]
		public float tail = 0.045f;
		[Tooltip("The side the knot sits on, seen from that part of her: x = her right, z = its front (top of " +
			"her thighs, front of her shins, her chest).")]
		public Vector3 knotSide = Vector3.forward;
		[Tooltip("Loose turns slide toward the joint (off her hands / feet). Off = away from it (down her shins).")]
		public bool slideToJoint = true;
		[Tooltip("The tails lie along the limb instead of hanging (a knot on top of her thighs).")]
		public bool tailsAlongLimb;
		[Tooltip("Nudge the whole tie (x her right, y up her body, z its front), m.")]
		public Vector3 offset;

		[Header("Band only")]
		[Tooltip("Height above her Spine bone, along her back (m).")]
		public float bandHeight;
		[Tooltip("Corners of her torso at that height, as modelled (m), going round: x = her right, y = her front, " +
			"from her spine. It sits a little to her right: her legs swing that way in the chair, and her skin follows.")]
		public Vector2[] torsoOutline = new Vector2[0];
		[Tooltip("How much further out it comes per metre going up there: x = each side, y = her front, z = her back.")]
		public Vector3 torsoGrow;
		[Tooltip("limbOutline at the top turn, where her arm thins into her shoulder (same number of corners). Empty = the same.")]
		public Vector2[] limbOutlineTop = new Vector2[0];
		[Tooltip("Cinch turns at each armpit, holding the wrap in the crease between her chest and her arm. 0 = none.")]
		public int armpitCinches;
		[Tooltip("With no cinch there, how tightly the wrap bends into that crease: a radius (m). Bigger = straighter across.")]
		public float armpitBend = 0.14f;
	}

	[Header("Sources")]
	[Tooltip("Empty = found on this object, then in the scene.")]
	[SerializeField] private BondStruggle struggle;
	[Tooltip("Cassie's Humanoid Animator. Empty = found under this object, then via CassieRig.")]
	[SerializeField] private Animator rig;

	[Header("Ties")]
	public Tie[] ropeTies = DefaultTies();

	static Tie[] DefaultTies() => new[]
	{
		// Her wrists cross behind her in the first tie; with her elbows tied they're side by side.
		new Tie { bond = "Wrists", shape = TieShape.Lash,
			jointA = HumanBodyBones.LeftHand, jointB = HumanBodyBones.RightHand,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			upLimb = 0.03f, limbOutline = Box(0.028f, 0.028f), turns = 4, cinches = 2, tail = 0.045f,
			knotSide = Vector3.back },
		new Tie { bond = "Ankles", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftFoot, jointB = HumanBodyBones.RightFoot,
			aboveA = HumanBodyBones.LeftLowerLeg, aboveB = HumanBodyBones.RightLowerLeg,
			upLimb = 0.06f, limbOutline = Eight(0.2929f, Box(0.0405f, 0.0475f)), turns = 4, cinches = 2, tail = 0.05f },
		new Tie { bond = "Elbows", shape = TieShape.Pair,
			jointA = HumanBodyBones.LeftLowerArm, jointB = HumanBodyBones.RightLowerArm,
			aboveA = HumanBodyBones.LeftUpperArm, aboveB = HumanBodyBones.RightUpperArm,
			upLimb = 0.02f, limbOutline = Box(0.037f, 0.037f), limbRadius = 0.048f,
			turns = 3, maxExtraTurns = 0, cinches = 2, tail = 0.04f, knotSide = Vector3.back },
		// Jack, Dec 27: a couple of wraps under her bust with the elbows, a couple over it on the
		// second catch (0.16 and 0.24 up her spine are his numbers); above her knees on the first
		// catch, below them on the second. Day 267: those two are bonds (BondStruggle.kneeRopes), which say when.
		new Tie { bond = "Elbows", shape = TieShape.Band,
			jointA = HumanBodyBones.LeftUpperArm, jointB = HumanBodyBones.RightUpperArm,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			limbOutline = Box(0.037f, 0.037f), turns = 2, maxExtraTurns = 0, cinches = 2, tail = 0.04f,
			knotSide = Vector3.back, bandHeight = 0.16f, armpitCinches = 2, torsoGrow = new Vector3(0.73f, 1f, 0.44f),
			torsoOutline = new[] { new Vector2(-0.0927f, -0.057f), new Vector2(0.108f, -0.056f), new Vector2(0.1005f, 0.0855f),
				new Vector2(0.008f, 0.0925f), new Vector2(-0.0862f, 0.0835f) } },
		new Tie { bond = "Elbows", fromCatch = 2, shape = TieShape.Band,
			jointA = HumanBodyBones.LeftUpperArm, jointB = HumanBodyBones.RightUpperArm,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			limbOutline = new[] { new Vector2(-0.037f, -0.037f), new Vector2(0.037f, -0.037f),
				new Vector2(0.037f, 0.045f), new Vector2(-0.037f, 0.041f) },
			limbOutlineTop = new[] { new Vector2(-0.037f, -0.037f), new Vector2(0.037f, -0.037f),
				new Vector2(0.037f, 0.01f), new Vector2(-0.037f, 0.033f) },
			turns = 2, maxExtraTurns = 0, cinches = 2, tail = 0.04f, knotSide = Vector3.back,
			bandHeight = 0.24f, torsoGrow = new Vector3(0.5f, -0.8f, 0.14f),
			torsoOutline = new[] { new Vector2(-0.14f, -0.076f), new Vector2(0.153f, -0.075f), new Vector2(0.148f, 0.084f),
				new Vector2(0.019f, 0.108f), new Vector2(-0.019f, 0.108f), new Vector2(-0.136f, 0.084f) } },
		new Tie { bond = "Knees", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftLowerLeg, jointB = HumanBodyBones.RightLowerLeg,
			aboveA = HumanBodyBones.LeftUpperLeg, aboveB = HumanBodyBones.RightUpperLeg,
			upLimb = 0.085f, limbOutline = Eight(0.2f, new Vector2(-0.059f, 0.0685f), new Vector2(0.048f, 0.068f),
					new Vector2(0.0355f, -0.0505f), new Vector2(-0.058f, -0.058f)),
			turns = 3, maxExtraTurns = 0, cinches = 2, tail = 0.045f, tailsAlongLimb = true },
		new Tie { bond = "Shins", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftLowerLeg, jointB = HumanBodyBones.RightLowerLeg,
			aboveA = HumanBodyBones.LeftFoot, aboveB = HumanBodyBones.RightFoot,
			upLimb = 0.08f, limbOutline = Eight(0.255f, Box(0.0433f, 0.051f)),
			turns = 3, maxExtraTurns = 0, cinches = 2, tail = 0.045f, slideToJoint = false },
		// Day 267, Jack: after a catch "her ankles are bound together TO the chairleg". Above the rope round her ankles,
		// which is hers to work at: keep this one after it (TryKnot takes the first).
		new Tie { bond = "Ankles", shape = TieShape.ToChair,
			jointA = HumanBodyBones.LeftFoot, jointB = HumanBodyBones.RightFoot,
			aboveA = HumanBodyBones.LeftLowerLeg, aboveB = HumanBodyBones.RightLowerLeg,
			upLimb = 0.184f, limbOutline = Eight(0.27f, Box(0.042f, 0.0495f)), turns = 3, maxExtraTurns = 0,
			cinches = 1, tail = 0.04f, knotSide = Vector3.left, slideToJoint = false },
	};

	static Vector2[] Box(float x, float y) =>
		new[] { new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y) };

	/// Four corners cut to eight, `corner` of the way along the sides either way: how
	/// ArtSource/Characters/cassie_legs_nose.py rounds her legs.
	static Vector2[] Eight(float corner, params Vector2[] c)
	{
		var r = new Vector2[c.Length * 2];
		for (int i = 0; i < c.Length; i++)
		{
			Vector2 before = c[(i + c.Length - 1) % c.Length], after = c[(i + 1) % c.Length];
			r[i * 2] = c[i] + (before - c[i]) * corner;
			r[i * 2 + 1] = c[i] + (after - c[i]) * corner;
		}
		return r;
	}

	[Header("Rope")]
	[Tooltip("Mat_Rope_Cel, the room's rope (thin outline already). What's on her is a copy of it, recoloured below.")]
	[SerializeField] private Material ropeMaterial;
	[Tooltip("Rope radius (m). 0.0115 = 2.3 cm across: about 8 pixels wide from the room's camera.")]
	public float ropeRadius = 0.0115f;
	[Range(3, 12)] public int sides = 6;
	[Range(8, 64)] public int samplesPerTurn = 28;

	// Day 265, Jack: "The bonds themselves are too dull-colored from the game camera's view. I want them to pop more, be
	// more eye-catching, while still reading as ropes. To highlight the escalation of bonds." He picked this from
	// pictures. The old rope was the tan of her sweater and her trousers, and it went as dark as they did.
	[Header("Colour (Day 265: lit-up hemp)")]
	public Color ropeColor = new Color(1f, 0.83f, 0.42f);
	[Tooltip("However dark it gets where she's sitting, the rope on her gets no darker than this. 1 = its own colour.")]
	[Range(0f, 1f)] public float ropeGlow = 0.75f;
	[Tooltip("How dark the lines are where its strands turn into each other. 0 = none.")]
	[Range(0f, 1f)] public float ropeTwist = 0.65f;
	[Tooltip("The dark line round it (m).")]
	[Range(0f, 0.02f)] public float ropeOutline = 0.006f;
	[Tooltip("After a catch, the rope she didn't have on before shines when the lights come back: this bright...")]
	[Range(0f, 2f)] public float newRopeGlow = 1.6f;
	[Tooltip("...and for this long (s).")]
	public float newRopeSeconds = 2.5f;

	[Header("Fit")]
	[Tooltip("Her boxy limbs are rounded off to this radius under the rope (m). Bigger = rounder.")]
	public float limbRound = 0.024f;
	[Tooltip("The furthest her corners may press into the rope (m). Past half the rope, they show between the turns.")]
	public float cornerPress = 0.007f;
	[Tooltip("How far a cinch pulls the turns in between the two limbs (m). They stop where they touch her.")]
	public float cinchPull = 0.03f;
	[Tooltip("How much a cinch squeezes the turns together where it crosses them: 0 = not at all, 0.3 = by a third.")]
	[Range(0f, 0.6f)] public float cinchSqueeze = 0.42f;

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
	public float spanClearance = 0.09f;

	[Header("The leg of the chair (ToChair)")]
	[Tooltip("The chair she's on. Empty = the child called Chair, next to BondStruggle.")]
	[SerializeField] private Transform chairMesh;
	[Tooltip("The leg of it he ties her ankles to: its foot, seen from the object BondStruggle is on, with the chair standing straight (m).")]
	public Vector3 chairLegFoot = new Vector3(-0.235f, -0.669f, 0.22f);
	[Tooltip("...and its top, under the seat.")]
	public Vector3 chairLegTop = new Vector3(-0.185f, -0.08f, 0.175f);
	[Tooltip("Half as thick as that leg is (m).")]
	public float chairLegRadius = 0.016f;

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
	[Tooltip("How wide the cloth is on her cheeks (m).")]
	public float gagWidth = 0.037f;
	[Tooltip("How narrow it gets between her teeth (m). This is what says she's biting down on it.")]
	public float gagPinch = 0.01f;
	[Tooltip("How thick it is on her cheeks (m). Between her teeth it bunches up thicker.")]
	public float gagThickness = 0.008f;
	[Tooltip("Half-width of her mouth: the pinched part (m).")]
	public float gagMouthHalfWidth = 0.017f;
	[Tooltip("How far past the corners of her mouth it takes to open out to full width (m).")]
	public float gagFlare = 0.024f;
	[Tooltip("How deep it sits between her teeth (m).")]
	public float gagBite = 0.008f;
	[Tooltip("Mouth height above her Head bone (m).")]
	public float gagHeight = 0.029f;
	[Tooltip("How much higher the knot sits at the back of her head than her mouth (m).")]
	public float gagRise = 0.022f;
	[Tooltip("Depth of the folds running along the cloth (m). 0 = smooth.")]
	public float gagFolds = 0.0012f;
	[Tooltip("Length of the two ends at the back of her head (m).")]
	public float gagTail = 0.09f;
	[Tooltip("Lifts the whole gag off her head (m). For checking its fit; 0 to play.")]
	public float gagLift;
	[Tooltip("Scale her head's shape at the mouth: x across, y front to back.")]
	public Vector2 gagHeadScale = Vector2.one;
	[Tooltip("Tip the whole gag around her ear-to-ear axis (degrees, + = front down).")]
	public float gagPitch;
	[Tooltip("Nudge in her head's frame (x right, y up, z forward), m.")]
	public Vector3 gagOffset;
	[Tooltip("Coming down: how long after the front the knot at the back of her head starts down (s).")]
	public float gagTrail = 0.08f;
	[Tooltip("Coming down: how far the front swings out past her lips and her chin (m).")]
	public float gagClear = 0.036f;
	[Tooltip("Hanging round her neck: how wide the cloth is once it's limp (m). It opens out: nothing's pulling it tight.")]
	public float gagLimpWidth = 0.048f;
	[Tooltip("Hanging round her neck: the dark line round it (m). White cloth on a pale sweater gets lost in the " +
		"light through the blinds without one. Between her teeth it keeps the rope's.")]
	public float gagLimpOutline = 0.004f;

	[Header("Old ropes")]
	[Tooltip("The Day 154 Rope_Wrists pieces. Their renderers go off at Start while hideOldRopes is on.")]
	[SerializeField] private GameObject[] oldRopes;
	[SerializeField] private bool hideOldRopes = true;

	/// Bump this whenever the defaults above change, once Jack's own saved numbers are folded in. A
	/// scene saved with an older set keeps its old numbers otherwise, and the new ones never show.
	const int Tuning = 10;
	[SerializeField, HideInInspector] private int tuning;   // 0 in a scene saved before this existed

	void OnValidate()
	{
		Retune();
		if (hemp != null) Paint(hemp, ropeGlow);   // in play: the colours above, as you move them
	}

	void Retune()
	{
		if (tuning == Tuning) return;
		tuning = Tuning;
		ropeTies = DefaultTies();
		ropeRadius = 0.0115f;
		limbRound = 0.024f; cornerPress = 0.007f; cinchPull = 0.03f; cinchSqueeze = 0.42f;
		spanClearance = 0.09f;
		gagWidth = 0.037f; gagPinch = 0.01f; gagThickness = 0.008f; gagMouthHalfWidth = 0.017f;
		gagFlare = 0.024f; gagBite = 0.008f; gagHeight = 0.029f; gagRise = 0.022f; gagFolds = 0.0012f;
		gagTail = 0.09f; gagLift = 0f; gagHeadScale = Vector2.one; gagPitch = 0f; gagOffset = Vector3.zero;
	}

	void Awake() => Retune();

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
		public bool shown, abreast;
		public bool fresh;                   // Day 265: he's just added it
		public Vector3 knot, knotOut;        // Day 267: a bundle's knot, and which way is off her there, in the rig's space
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
	Vector2[] gagShape;
	readonly List<Drop> drops = new List<Drop>();
	readonly List<Vector3> pts = new List<Vector3>();
	readonly List<Vector3> dropPts = new List<Vector3>();
	readonly List<Vector3> pts2 = new List<Vector3>();
	Vector2[] limbInset = new Vector2[0], cutA = new Vector2[0], cutB = new Vector2[0];
	Vector2[] boxA = new Vector2[0], boxB = new Vector2[0];
	Vector2[] torsoBox = new Vector2[0], torsoCut = new Vector2[0];
	float round;
	readonly Vector2[] rawP = new Vector2[Normals + 1], rawN = new Vector2[Normals + 1];
	readonly float[] rawAt = new float[Normals + 1];
	readonly Ring ringLo = new Ring(), ringHi = new Ring(), gagRing = new Ring();
	readonly List<Vector3> clothOut = new List<Vector3>(), clothWide = new List<Vector3>();
	readonly List<Vector2> clothHalf = new List<Vector2>();
	readonly List<float> clothFold = new List<float>();
	Vector2[] gagScaled, gagInset;
	readonly Dictionary<Transform, Quaternion> fromRest = new Dictionary<Transform, Quaternion>();
	bool warnedFrame;
	CassieHandsDriver hands;   // Day 267: which end of a knot she has hold of
	Vector3 legFoot, legTop;   // Day 267: the chair's leg, in the chair's own space
	Vector2[] withPost = new Vector2[0];
	bool[] wasBound;
	float[] neatAt;   // per bond: her progress when he last tied it
	int lastCatches;
	bool lastInDuel;
	Material fallback, gagMaterial;
	Material hemp, freshHemp;   // Day 265: the rope on her, and the rope he's just added while it shines
	Texture2D twist;
	float shineFrom = -1f;      // when the lights came back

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
		ResolveRig();
		hands = FindFirstObjectByType<CassieHandsDriver>();
		if (chairMesh == null && struggle != null) chairMesh = struggle.transform.Find("Chair");
		if (chairMesh != null && struggle != null)
		{
			legFoot = chairMesh.InverseTransformPoint(struggle.transform.TransformPoint(chairLegFoot));
			legTop = chairMesh.InverseTransformPoint(struggle.transform.TransformPoint(chairLegTop));
		}
		if (floorMask.value == 0) floorMask = LayerMask.GetMask("Ground");
		if (dropClip == null) dropClip = Resources.Load<AudioClip>("BondRopes/ropeDrop");

		if (hideOldRopes && oldRopes != null)
			foreach (GameObject old in oldRopes)
				if (old != null)
					foreach (Renderer r in old.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

		Material ropeMat = ropeMaterial != null ? ropeMaterial : Fallback();
		hemp = Hemp(ropeMat, "Rope on her (runtime)");
		freshHemp = Hemp(ropeMat, "Rope he's just added (runtime)");
		if (struggle != null) struggle.OnLightsBack += Shine;
		live = new Live[ropeTies.Length];
		for (int i = 0; i < ropeTies.Length; i++)
		{
			Live L = MakeLive("Rope (" + ropeTies[i].bond + (ropeTies[i].fromCatch > 0 || ropeTies[i].shape == TieShape.Band
				|| ropeTies[i].shape == TieShape.ToChair ? " " + ropeTies[i].shape + " " + i : "") + ")", hemp, i);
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
		if (hemp != null) Destroy(hemp);
		if (freshHemp != null) Destroy(freshHemp);
		if (twist != null) Destroy(twist);
		if (struggle != null) struggle.OnLightsBack -= Shine;
	}

	// ---------------------------------------------------------------------------------------
	// Colour (Day 265)

	Material Hemp(Material from, string name)
	{
		var m = new Material(from) { name = name };
		if (ropeTwist > 0f && m.HasProperty("_BaseMap"))
		{
			if (twist == null) twist = Strands(1f - ropeTwist);
			m.SetTexture("_BaseMap", twist);
			m.SetTextureScale("_BaseMap", new Vector2(6f, 3f));   // three strands, once round for every 2 pi of its radius along (Tube's UVs)
		}
		Paint(m, ropeGlow);
		return m;
	}

	void Paint(Material m, float glow)
	{
		if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", ropeColor);
		if (m.HasProperty("_Color")) m.SetColor("_Color", ropeColor);
		if (m.HasProperty("_MinLight")) m.SetFloat("_MinLight", glow);
		if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", ropeOutline);
	}

	// One strand, as a tile: a dark line across it corner to corner, a third of it wide.
	static Texture2D Strands(float dark)
	{
		const int Size = 32;
		var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
			{ name = "Rope strands (runtime)", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
		var px = new Color[Size * Size];
		for (int y = 0; y < Size; y++)
			for (int x = 0; x < Size; x++)
			{
				float across = Mathf.Abs(Mathf.Repeat((y - x) / (float)Size, 1f) - 0.5f);
				float k = Mathf.Lerp(dark, 1f, Mathf.Clamp01((across - 0.16f) * Size + 0.5f));
				px[y * Size + x] = new Color(k, k, k, 1f);
			}
		t.SetPixels(px);
		t.Apply(true, true);
		return t;
	}

	// The lights are back on after a catch. What he's added to her shines, then settles to the look of the rest.
	void Shine() => shineFrom = Time.time;

	void TickShine()
	{
		if (shineFrom < 0f || live == null) return;
		float t = (Time.time - shineFrom) / Mathf.Max(0.01f, newRopeSeconds);
		Paint(freshHemp, Mathf.Lerp(newRopeGlow, ropeGlow, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, t))));
		if (t < 1f) return;
		shineFrom = -1f;
		foreach (Live L in live) Fresh(L, false);
	}

	void Fresh(Live L, bool on)
	{
		if (L == null || L.fresh == on) return;
		L.fresh = on;
		L.mr.sharedMaterial = on ? freshHemp : hemp;
	}

	void LateUpdate()
	{
		if (live == null || struggle == null || struggle.bonds == null) return;
		if (rig == null) ResolveRig();
		if (rig == null) return;

		float dt = Time.deltaTime;
		TrackBonds();
		TickShine();

		for (int i = 0; i < live.Length; i++)
		{
			Live L = live[i];
			Tie t = ropeTies[i];
			if (L.bond < 0 || L.bond >= struggle.bonds.Length) L.bond = FindBond(t.bond);
			if (L.bond < 0) { Hide(L); continue; }

			BondStruggle.StruggleBond b = struggle.bonds[L.bond];
			if (!b.Bound || struggle.Catches < t.fromCatch || (t.shape == TieShape.ToChair && !struggle.AnklesToChair))
			{
				Hide(L);
				continue;
			}

			float target = Mathf.Pow(Looseness(L.bond), loosePower);
			if (!L.shown) { L.loose = target; L.looseVel = 0f; }   // a fresh tie appears as it is
			L.loose = settleTime > 0f
				? Mathf.SmoothDamp(L.loose, target, ref L.looseVel, settleTime, Mathf.Infinity, dt)
				: target;

			int extra = Mathf.Clamp(Mathf.RoundToInt((b.tightness - 1f) / Mathf.Max(0.01f, tightnessPerTurn)),
				0, Mathf.Max(0, t.maxExtraTurns));
			int turns = Mathf.Clamp(t.turns + extra, 1, Seeds - 2);
			bool ok = Build(L, t, Mathf.Clamp01(L.loose), turns);
			L.mr.enabled = ok;
			L.shown = ok;
		}

		UpdateDrops(dt);
		UpdateGag();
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
		if (caught)
		{
			// It's dark. Whatever she wasn't wearing before is new, and it shines when the lights come back.
			foreach (Live L in live) Fresh(L, !L.shown);
			Paint(freshHemp, newRopeGlow);
			shineFrom = -1f;
		}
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
			d.go.AddComponent<MeshRenderer>().sharedMaterial = hemp;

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

	/// <summary>Day 267: where the knot on that bond's rope is, and which way is straight off her there. From the last
	/// frame drawn, on her as she is now. Only a cinched bundle has one her hands can work.</summary>
	public bool TryKnot(int bond, out Vector3 at, out Vector3 off)
	{
		at = off = Vector3.zero;
		if (live == null || rig == null) return false;
		foreach (Live L in live)
		{
			if (L == null || L.bond != bond || !L.shown || L.knotOut == Vector3.zero) continue;
			at = rig.transform.TransformPoint(L.knot);
			off = rig.transform.TransformDirection(L.knotOut);
			return true;
		}
		return false;
	}

	/// <summary>How high the floor is under a point (her own height there if nothing's below it).</summary>
	public float FloorUnder(Vector3 at) => FloorUnder(at, at.y);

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
				// A circle scores 2 pi here, a straight piece 0. A cinch pulled tight is long and thin.
				bool closed = (d.from[at] - d.from[at + n - 1]).sqrMagnitude < 1e-6f;
				if (far > 1e-10f && w.magnitude / far > (closed ? 0.1f : 1.5f))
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
	// Which way each part of her faces

	/// D136's Head bone is turned this far about its own length in the rest pose (degrees). Only
	/// used if the avatar's rest pose can't be read.
	const float HeadTurn = 4.54f;

	/// <summary>The frame of the part of her that this bone moves: forward is the way that part
	/// faces, right is her right, up is up her body, as she stands in her rest pose. It comes from
	/// the avatar, so it holds in any pose: seated, turned, or tipped over on the floor.</summary>
	public bool PartFrame(Transform bone, out Quaternion frame)
	{
		frame = Quaternion.identity;
		if (bone == null) return false;
		if (!fromRest.TryGetValue(bone, out Quaternion undo))
		{
			SkeletonBone[] rest = rig.avatar != null ? rig.avatar.humanDescription.skeleton : null;
			Quaternion q = Quaternion.identity;
			bool found = rest != null && rest.Length > 0;
			Transform t = bone;
			while (found && t != rig.transform)
			{
				int k = -1;
				if (t != null)
					for (int i = 0; i < rest.Length && k < 0; i++)
						if (rest[i].name == t.name) k = i;
				found = k >= 0;
				if (!found) break;
				q = rest[k].rotation * q;
				t = t.parent;
			}
			undo = found ? Quaternion.Inverse(q) : new Quaternion(0f, 0f, 0f, 0f);
			fromRest[bone] = undo;
			if (!found && !warnedFrame)
			{
				warnedFrame = true;
				Debug.LogWarning("[BondRopes] Can't read " + bone.name + " in the avatar's rest pose. Ropes and " +
					"gag fall back to her shoulders, her hips and a fixed head angle.");
			}
		}
		if (undo.x * undo.x + undo.y * undo.y + undo.z * undo.z + undo.w * undo.w < 0.5f) return false;
		frame = bone.rotation * undo;
		return true;
	}

	/// <summary>Her chest's own right, up and front, from the bone her neck grows out of (her avatar
	/// doesn't map a Chest). `at` is the point `height` up her back from the Spine bone.</summary>
	bool TorsoFrame(float height, out Vector3 at, out Vector3 right, out Vector3 up, out Vector3 fwd)
	{
		at = right = up = fwd = Vector3.zero;
		Transform neck = rig.GetBoneTransform(HumanBodyBones.Neck);
		Transform spine = rig.GetBoneTransform(HumanBodyBones.Spine);
		if (neck == null || spine == null) return false;
		Transform chest = neck.parent != null ? neck.parent : spine;
		if (PartFrame(chest, out Quaternion q))
		{
			right = q * Vector3.right;
			up = q * Vector3.up;
			fwd = q * Vector3.forward;
			at = chest.position + up * (height - (chest.position - spine.position).magnitude);
			return true;
		}
		Transform sl = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
		Transform sr = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
		if (sl == null || sr == null) return false;
		up = (neck.position - spine.position).normalized;
		right = Vector3.ProjectOnPlane(sr.position - sl.position, up).normalized;
		fwd = Vector3.Cross(right, up);
		at = spine.position + up * height;
		return fwd.sqrMagnitude > 0.5f;
	}

	/// <summary>One limb where a rope goes around it.</summary>
	struct Limb
	{
		public Vector3 c, d;          // its bone at the rope; along it, toward the tie's joint
		public Vector3 away, front;   // away from her other limb, and its own front, square to it
		public float end;             // how far along d it runs straight. Past that it carries on beside the other limb
	}

	bool GetLimb(Transform joint, Transform above, Tie t, float outSide, out Limb l)
	{
		l = default;
		Vector3 d = joint.position - above.position;
		if (d.sqrMagnitude < 1e-8f) return false;
		l.d = d.normalized;
		bool outward = joint.parent == above;               // the joint is the far end (hand, foot, knee)
		Vector3 inward = outward ? -l.d : l.d;               // toward her body
		if (PartFrame(outward ? above : joint, out Quaternion q))
			l.front = Vector3.ProjectOnPlane(q * Vector3.forward, l.d);
		else
		{
			Transform hl = rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
			Transform hr = rig.GetBoneTransform(HumanBodyBones.RightUpperLeg);
			if (hl != null && hr != null) l.front = Vector3.Cross(hr.position - hl.position, inward);
		}
		l.front = l.front.sqrMagnitude > 1e-8f ? l.front.normalized : AnyPerp(l.d);
		l.away = Vector3.Cross(inward, l.front) * outSide;
		l.c = joint.position - l.d * t.upLimb;
		l.end = float.MaxValue;
		return true;
	}

	// ---------------------------------------------------------------------------------------
	// Building

	bool Build(Live L, Tie t, float loose, int turns)
	{
		Transform jA = rig.GetBoneTransform(t.jointA), jB = rig.GetBoneTransform(t.jointB);
		Transform aA = rig.GetBoneTransform(t.aboveA), aB = rig.GetBoneTransform(t.aboveB);
		if (jA == null || jB == null || aA == null || aB == null) return false;
		if (!GetLimb(jA, aA, t, -1f, out Limb A) || !GetLimb(jB, aB, t, 1f, out Limb B)) return false;

		// The tie's own right, up and front: her legs' for a bundle, her chest's for the rest.
		Vector3 right, up, fwd, at = Vector3.zero;
		if (t.shape == TieShape.Bundle || t.shape == TieShape.ToChair)
		{
			right = Unit(B.away - A.away);
			fwd = Unit(A.front + B.front);
			up = Vector3.Cross(fwd, right);
		}
		else if (!TorsoFrame(t.bandHeight, out at, out right, out up, out fwd)) return false;
		Vector3 nudge = right * t.offset.x + up * t.offset.y + fwd * t.offset.z;
		Vector3 knotSide = right * t.knotSide.x + up * t.knotSide.y + fwd * t.knotSide.z;
		A.c += nudge;
		B.c += nudge;
		if (t.shape == TieShape.ToChair)
		{
			RoundOff(t.limbOutline, chairLegRadius);
			if (!ChairLeg((A.c + B.c) * 0.5f, out Limb post)) return false;
			L.buf.Begin();
			BuildBundle(L, t, loose, turns, A, B, knotSide, post);
			End(L.buf);
			return true;
		}
		RoundOff(t.limbOutline);

		TieShape shape = t.shape;
		if (shape == TieShape.Lash || shape == TieShape.Pair)
		{
			L.abreast = Abreast(L.abreast, shape, A.c - B.c, jB.position - jA.position, aB.position - aA.position);
			if (L.abreast)
			{
				shape = TieShape.Bundle;
				A.end = B.end = t.upLimb;   // past her wrists her hands lie side by side, past her elbows her forearms do
			}
		}

		L.buf.Begin();
		switch (shape)
		{
			case TieShape.Bundle: BuildBundle(L, t, loose, turns, A, B, knotSide); break;
			case TieShape.Lash: BuildLash(L, t, loose, turns, A, B, knotSide); break;
			case TieShape.Pair: BuildPair(L, t, loose, turns, A, B, fwd); break;
			default: BuildBand(L, t, loose, turns, A, B, at + nudge, right, up, fwd, knotSide); break;
		}
		End(L.buf);
		return true;
	}

	/// <summary>Are the two limbs side by side? Then one cinched bundle holds them. Crossed: her hands are the
	/// other way round from her elbows. A pair: close enough to pull together. `was` keeps it from flickering.</summary>
	static bool Abreast(bool was, TieShape shape, Vector3 gap, Vector3 joints, Vector3 aboves)
	{
		if (shape == TieShape.Pair) return gap.magnitude < (was ? 0.24f : 0.2f);
		float apart = Vector3.Dot(joints, Unit(aboves));   // under 0 = crossed
		return apart > (was ? -0.01f : 0.01f);
	}

	/// <summary>Day 267: the leg of the chair he ties her ankles to, where it passes `beside`.</summary>
	bool ChairLeg(Vector3 beside, out Limb l)
	{
		l = default;
		if (chairMesh == null) return false;
		Vector3 foot = chairMesh.TransformPoint(legFoot), top = chairMesh.TransformPoint(legTop);
		l.d = Unit(foot - top);
		if (l.d.sqrMagnitude < 0.5f) return false;
		l.c = top + l.d * Vector3.Dot(beside - top, l.d);
		l.end = float.MaxValue;
		return true;
	}

	/// <summary>Turns around both limbs and a cinch between them. With a `post` (a leg of the chair), the turns go around
	/// both limbs and the post behind them, and the cinch goes between her and it.</summary>
	void BuildBundle(Live L, Tie t, float loose, int turns, in Limb A, in Limb B, Vector3 knotSide, Limb? post = null)
	{
		float rho = ropeRadius;
		Vector3 axis = Unit(A.d + B.d);     // toward the joints
		if (axis.sqrMagnitude < 0.5f) axis = A.d;
		Vector3 m = (A.c + B.c) * 0.5f, toB = B.c - A.c;
		if (post is Limb leg)
		{
			axis = Unit(axis + leg.d);
			toB = leg.c - m;
			m = (m + leg.c) * 0.5f;
		}
		Vector3 u = Vector3.ProjectOnPlane(toB, axis);
		u = u.sqrMagnitude > 1e-8f ? u.normalized : AnyPerp(axis);
		Vector3 v = Vector3.Cross(axis, u);

		float off = rho * 1.05f + looseGap * loose;   // rope centre line, out from her skin
		float pitch = 2f * rho * (1.05f + looseSpread * loose);
		float length = turns * pitch;
		float z0 = -length * 0.5f + looseSlide * loose * (t.slideToJoint ? 1f : -1f);
		float zMid = z0 + length * 0.5f;
		Vector2 toKnot = Unit2(new Vector2(Vector3.Dot(knotSide, u), Vector3.Dot(knotSide, v)), new Vector2(0f, 1f));

		// 1. The turns: one coil around both limbs, starting and ending under the knot. A cinch pulls them
		//    into the gap between the limbs, front and back, so they hug each limb most of the way round.
		int spt = Mathf.Max(12, samplesPerTurn * 3 / 2);
		float band = Mathf.Max(0, t.cinches - 1) * rho * 1.03f;   // half the cinch's width, to its outer strands
		Vector2 across = Vector2.zero, middle = Vector2.zero;
		float front = 0f, behind = 0f;
		for (int end = 0; end < 2; end++)
		{
			float z = z0 + length * end;
			Vector2 cA = Cut(t.limbOutline, boxA, cutA, A, m, axis, u, v, z);
			Vector2 cB = Cut(t.limbOutline, boxB, cutB, B, m, axis, u, v, z);
			if (post is Limb chairs) Behind(chairs, z, ref cA, ref cB);
			Vector2 c = (cA + cB) * 0.5f, e = Unit2(cB - cA, new Vector2(1f, 0f));
			Ring r = end == 0 ? ringLo : ringHi;
			if (t.cinches > 0)
			{
				float f, b;
				if (post == null) RingCinched(r, spt, e, off, c, Toward(e, toKnot), band + rho * 0.4f, cinchPull * (1f - loose), out f, out b);
				else RingTaut(r, spt, e, off, c, Toward(e, toKnot), band + rho * 0.4f, withPost, out f, out b);
				front += f * 0.5f;
				behind += b * 0.5f;
			}
			else RingAround(r, spt, e, 0.35f, off, c, toKnot);
			across += e;
			middle += c * 0.5f;
		}
		across = Unit2(across, new Vector2(1f, 0f));

		Vector3 knot, out3, tangent;
		if (t.cinches <= 0)
		{
			KnotAt(m, axis, u, v, zMid, out knot, out out3, out tangent);
			Coil(L, m, axis, u, v, z0, pitch, turns, loose, 0, spt, 0.035f, knot, out3);
		}
		else
		{
			Coil(L, m, axis, u, v, z0, pitch, turns, loose, 0, spt);

			// 2. The cinch: between the limbs, round the turns where they dip, hard against them.
			Vector2 ahead = new Vector2(-across.y, across.x);
			bool knotAhead = Dot2(ahead, toKnot) >= 0f;
			float near = knotAhead ? front : behind, far = knotAhead ? behind : front;
			if (!knotAhead) ahead = ahead * -1f;
			out3 = u * ahead.x + v * ahead.y;
			tangent = Vector3.Cross(axis, out3);
			float grip = 1f - cinchSqueeze * (1f - loose);
			float hNear = length * 0.5f * grip, hFar = (length - pitch) * 0.5f * grip;   // to the outer turns there
			float bend = rho * Mathf.Lerp(1.5f, 2f, loose) + looseGap * 0.6f * loose;   // tight, it bites into them
			Vector3 mid = m + u * middle.x + v * middle.y + axis * zMid, side = u * across.x + v * across.y;
			for (int c = 0; c < t.cinches; c++)
			{
				Vector3 c3 = mid + side * ((c - (t.cinches - 1) * 0.5f) * rho * 2.06f);
				pts.Clear();
				for (int q = 0; q < 4; q++)
				{
					// Round each corner in turn: over the outermost turn there, then straight to the next.
					bool isNear = q == 0 || q == 3, top = q < 2;
					Vector3 corner = c3 + out3 * (isNear ? near : -far) + axis * (top ? hNear : -hNear) * (isNear ? 1f : hFar / hNear);
					Vector3 a0 = q == 0 ? out3 : q == 1 ? axis : q == 2 ? -out3 : -axis;
					Vector3 a1 = q == 0 ? axis : q == 1 ? -out3 : q == 2 ? -axis : out3;
					const int steps = 6;
					for (int i = 0; i <= steps; i++)
					{
						float ang = (float)i / steps * Mathf.PI * 0.5f;
						Vector3 o = a0 * Mathf.Cos(ang) + a1 * Mathf.Sin(ang);
						pts.Add(Sag(corner + o * bend, o, loose));
					}
					if (q == 1 || q == 3) continue;
					// From here it runs between her legs to the other side. Tight, it dives in behind the turns.
					Vector3 start = pts[pts.Count - 1];
					Vector3 other = c3 + out3 * (isNear ? -far : near) + a1 * ((isNear ? hFar : hNear) + bend);
					for (int i = 1; i < 8; i++)
					{
						float f = i / 8f, edge = Mathf.Abs(2f * f - 1f);
						pts.Add(Vector3.Lerp(start, other, f) - a1 * ((hFar + bend * 0.8f) * (1f - loose) * (1f - edge * edge * edge)));
					}
				}
				pts.Add(pts[0]);
				Tube(L.buf, pts, rho);
			}
			knot = Sag(mid + out3 * (near + bend + rho), out3, loose);
		}

		// 3. The knot and its two tails: hanging from it, or lying along her thighs either side of it.
		L.knot = rig.transform.InverseTransformPoint(knot);
		L.knotOut = rig.transform.InverseTransformDirection(out3);
		KnotLump(L.buf, knot, axis, tangent, out3, rho, rho * 1.7f);
		float tail = t.tail + looseTail * loose;
		if (t.tailsAlongLimb)
		{
			float drop = rho * (t.cinches > 0 ? 1.6f : 0.4f);
			TailAlong(L.buf, knot, Unit(axis + tangent * 0.6f), out3, tail, drop, rho, L.bond, true);
			TailAlong(L.buf, knot, Unit(-axis - tangent * 0.6f), out3, tail * 0.8f, drop, rho, L.bond, false);
		}
		else
		{
			int hers = post == null ? L.bond : -1;   // the ends she works at are on the rope round her ankles, not on this one
			Tail(L.buf, knot, tangent, tail, 0.35f, rho, hers, true);
			Tail(L.buf, knot, -tangent, tail * 0.8f, 0.25f, rho, hers, false);
		}

		// Both her legs together on one side, the chair's on the other: cA and cB either side of the middle of the gap between them.
		void Behind(in Limb chairs, float z, ref Vector2 cA, ref Vector2 cB)
		{
			int corners = cutA.Length;
			if (withPost.Length != corners * 2 + 1) withPost = new Vector2[corners * 2 + 1];
			Vector3 p = chairs.c - m;
			float along = Vector3.Dot(chairs.d, axis);
			p += chairs.d * ((z - Vector3.Dot(p, axis)) / (Mathf.Abs(along) < 0.35f ? 0.35f : along));
			Vector2 hers = (cA + cB) * 0.5f, its = new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));
			Vector2 e = Unit2(its - hers, new Vector2(1f, 0f));
			for (int i = 0; i < corners; i++) { withPost[i] = cutA[i]; withPost[i + corners] = cutB[i]; }
			withPost[corners * 2] = its;   // thinner than her legs are rounded: its middle is all it takes
			float far = Dot2(its, e), near = Mathf.Max(SupportPoly(cutA, e, out _), SupportPoly(cutB, e, out _)), from = Dot2(hers, e);
			Vector2 gap = Vector2.Lerp(hers, its, Mathf.InverseLerp(from, far, (near + far) * 0.5f));
			cA = gap - e;
			cB = gap + e;
		}
	}

	/// <summary>Square to `across`, on the side `side` points to. Leans toward `side` as the two line up,
	/// so a knot slides round to it instead of jumping to the back.</summary>
	static Vector2 Toward(Vector2 across, Vector2 side)
	{
		Vector2 n = new Vector2(-across.y, across.x);
		return Unit2(n * Dot2(n, side) + side * 0.2f, side);
	}

	/// <summary>Two limbs that cross. The rope goes where it would really settle, on the crossing:
	/// half the turns one way across it, half the other way over the top of them, and the knot
	/// where they cross on the outside.</summary>
	void BuildLash(Live L, Tie t, float loose, int turns, in Limb A, in Limb B, Vector3 knotSide)
	{
		float rho = ropeRadius;
		// Where the two limbs pass closest, kept on this side of her hands.
		Vector3 w = A.c - B.c;
		float ab = Vector3.Dot(A.d, B.d), den = 1f - ab * ab, sA = 0f, sB = 0f;
		if (den > 0.05f)
		{
			float da = Vector3.Dot(A.d, w), db = Vector3.Dot(B.d, w);
			sA = Mathf.Clamp((ab * db - da) / den, -0.05f, t.upLimb);
			sB = Mathf.Clamp((db - ab * da) / den, -0.05f, t.upLimb);
		}
		Vector3 pA = A.c + A.d * sA, pB = B.c + B.d * sB, m = (pA + pB) * 0.5f;

		Vector3 e = Vector3.Cross(A.d, B.d);          // straight out of the crossing
		if (e.sqrMagnitude < 0.05f) e = pA - pB;
		if (e.sqrMagnitude < 1e-8f) e = knotSide;
		e = e.normalized;
		if (Vector3.Dot(e, knotSide) < 0f) e = -e;     // on the knot's side
		Vector3 a1 = Vector3.ProjectOnPlane(A.d + B.d, e);   // toward her hands
		a1 = a1.sqrMagnitude > 1e-6f ? a1.normalized : AnyPerp(e);
		Vector3 a2 = Vector3.Cross(e, a1);

		float off = rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (1.05f + looseSpread * loose);
		int spt = Mathf.Max(12, samplesPerTurn * 5 / 4);
		Vector2 outward = new Vector2(0f, 1f);
		int first = Mathf.Max(1, (turns + 1) / 2), second = Mathf.Max(1, turns - first);
		Vector3 slide = a1 * (looseSlide * loose);

		LashTurns(L, t.limbOutline, A, B, m, a1, a2, e, slide, first, pitch, off, 0f, loose, 0, spt, outward,
			false, out _, out _);
		LashTurns(L, t.limbOutline, A, B, m, a2, a1, e, slide, second, pitch, off, rho * 2.05f, loose, Seeds / 2, spt,
			outward, true, out Vector3 knot, out Vector3 out3);

		KnotLump(L.buf, knot, a2, a1, out3, rho, rho * 1.7f);
		float tail = t.tail + looseTail * loose;
		Tail(L.buf, knot, a2, tail, 0.45f, rho);
		Tail(L.buf, knot, -a2, tail * 0.8f, 0.35f, rho);
	}

	/// <summary>One way across the crossing. `over` lifts it where it passes over the other turns, on
	/// the outside and underneath. With `tied`, its ends run into the knot on the outside.</summary>
	void LashTurns(Live L, Vector2[] outline, in Limb A, in Limb B, Vector3 m, Vector3 axis, Vector3 u, Vector3 v,
		Vector3 slide, int turns, float pitch, float off, float over, float loose, int seed, int spt, Vector2 outward,
		bool tied, out Vector3 knot, out Vector3 out3)
	{
		float length = turns * pitch, z0 = -length * 0.5f;
		for (int end = 0; end < 2; end++)
		{
			Cut(outline, boxA, cutA, A, m, axis, u, v, z0 + length * end);
			Cut(outline, boxB, cutB, B, m, axis, u, v, z0 + length * end);
			Ring r = end == 0 ? ringLo : ringHi;
			RingAround(r, spt, new Vector2(1f, 0f), 0.35f, off, Vector2.zero, outward);
			if (over > 0f)
				for (int j = 0; j <= spt; j++)
					r.p[j] += r.n[j] * (over * Smooth(Mathf.Clamp01((Mathf.Abs(r.n[j].y) - 0.35f) / 0.5f)));
		}
		KnotAt(m + slide, axis, u, v, 0f, out knot, out out3, out _);
		Coil(L, m + slide, axis, u, v, z0, pitch, turns, loose, seed, spt, tied ? 0.03f : 0f, knot, out3);
	}

	void BuildPair(Live L, Tie t, float loose, int turns, in Limb A, in Limb B, Vector3 fwd)
	{
		float rho = ropeRadius;
		float R = t.limbRadius + rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (1.05f + looseSpread * loose);
		float length = turns * pitch;
		int spt = Mathf.Max(8, samplesPerTurn);

		Vector3 inA = Loop(L, t, loose, turns, A.c, A.d, B.c, R, pitch, length, spt, 0);
		Vector3 inB = Loop(L, t, loose, turns, B.c, B.d, A.c, R, pitch, length, spt, Seeds / 2);

		// The span: two strands across her back, kept clear of it, sagging when loose.
		Vector3 mid = (inA + inB) * 0.5f;
		Transform spine = rig.GetBoneTransform(HumanBodyBones.Spine);
		if (spine != null)
		{
			float ahead = Vector3.Dot(mid - spine.position, fwd) + spanClearance;
			if (ahead > 0f) mid -= fwd * ahead;
		}
		mid += Vector3.down * (looseSag * 2f * loose);
		Vector3 avgDir = Unit(A.d + B.d);
		if (avgDir.sqrMagnitude < 0.5f) avgDir = A.d;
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
		KnotLump(L.buf, knot, avgDir, across, -fwd, rho, rho * 1.7f);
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
			float z = z0 + tau * pitch + Slop(L, sk, frac, loose);
			pts2.Add(Sag(c + o * R + dir * z, o, loose));
		}
		Tube(L.buf, pts2, ropeRadius);
		return c + u * (R + ropeRadius * 0.5f) + dir * (z0 + length * 0.5f);
	}

	/// <summary>A few turns around her chest and both upper arms at `o`, bandHeight up her spine. Her torso
	/// there comes from the tie's own outline; each arm is cut where it crosses the band, so the turns bind
	/// her arms to her sides. Each turn runs level, and climbs to the next one under the cinch at the middle
	/// of her back, where the knot is. The turns hug her chest and her arms. In the crease between the two a
	/// cinch holds them, or with armpitCinches at 0 they ease into it and out again.</summary>
	void BuildBand(Live L, Tie t, float loose, int turns, in Limb A, in Limb B, Vector3 o,
		Vector3 u, Vector3 tUp, Vector3 v, Vector3 knotSide)
	{
		float rho = ropeRadius;
		float off = rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (0.97f + looseSpread * loose);
		float length = turns * pitch;
		float z0 = -length * 0.5f - looseSlide * loose;   // a loose band slips down her
		float zMid = z0 + length * 0.5f;
		Vector2 toKnot = Unit2(new Vector2(Vector3.Dot(knotSide, u), Vector3.Dot(knotSide, v)), new Vector2(0f, -1f));
		float Wide(int cinches) => Mathf.Max(0, cinches - 1) * rho * 1.03f + rho * 0.4f;   // half their width

		// As round as her corners allow: a square one sticks out of its own rounding by 0.414 of the radius.
		round = Mathf.Min(round, cornerPress / 0.414f);
		int spt = Mathf.Max(24, samplesPerTurn * 4);
		bool chest = t.torsoOutline.Length > 2, pits = chest && t.armpitCinches > 0;
		float wide = Wide(t.armpitCinches), pay = 0.02f * loose;   // a loose cinch pays out, and the turns come out of the crease
		Vector2 pitA = Vector2.zero, pitB = Vector2.zero, nA = Vector2.zero, nB = Vector2.zero, back = Vector2.zero, nBack = Vector2.zero;
		for (int end = 0; end < 2; end++)
		{
			float z = z0 + length * end;
			Vector2[] arm = end == 1 && t.limbOutlineTop.Length == t.limbOutline.Length ? t.limbOutlineTop : t.limbOutline;
			Inset(arm, round, limbInset);
			Cut(arm, boxA, cutA, A, o, tUp, u, v, z);
			Cut(arm, boxB, cutB, B, o, tUp, u, v, z);
			Ring r = end == 0 ? ringLo : ringHi;
			if (chest)
			{
				CutTorso(t, z);
				RingHugged(r, spt, off, toKnot, Front(A), Front(B), pits ? wide + pay : 0f, pits ? 0f : t.armpitBend,
					out Vector2 inA, out Vector2 outA, out Vector2 inB, out Vector2 outB);
				if (pits)
				{
					Grip(r, inA, wide);
					Grip(r, inB, wide);
					pitA += inA * 0.5f;
					pitB += inB * 0.5f;
					nA += outA * 0.5f;
					nB += outB * 0.5f;
				}
			}
			else RingAround(r, spt, new Vector2(1f, 0f), 0f, off, Vector2.zero, toKnot);
			if (t.cinches <= 0) continue;
			Vector2 run = r.p[1] - r.p[spt - 1];
			back += r.p[0] * 0.5f;
			nBack += new Vector2(run.y, -run.x);   // the knot sits flat on the rope across her back
			Grip(r, r.p[0], Wide(t.cinches));
		}

		Vector3 knot, out3, tangent;
		float half = (length - pitch) * 0.5f * (1f - cinchSqueeze), bend = rho * Mathf.Lerp(1.5f, 1.75f, loose);
		if (t.cinches <= 0)
		{
			KnotAt(o, tUp, u, v, zMid, out knot, out out3, out tangent);
			Coil(L, o, tUp, u, v, z0, pitch, turns, loose, 0, spt, 0.045f, knot, out3, 0.03f);
		}
		else
		{
			Coil(L, o, tUp, u, v, z0, pitch, turns, loose, 0, spt, 0f, default, default, 0.02f);
			out3 = Cinch(back, nBack, 0f, t.cinches);
			tangent = Vector3.Cross(tUp, out3).normalized;
			knot = Sag(o + u * back.x + v * back.y + tUp * zMid + out3 * (bend + rho), out3, loose);
		}
		if (pits)
		{
			Cinch(pitA, nA, pay, t.armpitCinches);
			Cinch(pitB, nB, pay, t.armpitCinches);
		}
		KnotLump(L.buf, knot, tUp, tangent, out3, rho, rho * 1.7f);
		float tail = t.tail + looseTail * loose;
		Tail(L.buf, knot, tangent, tail, 0.3f, rho);
		Tail(L.buf, knot, -tangent, tail * 0.8f, 0.2f, rho);

		Vector2 Front(in Limb l) => Unit2(new Vector2(Vector3.Dot(l.front, u), Vector3.Dot(l.front, v)), new Vector2(0f, 1f));

		Vector3 Cinch(Vector2 p, Vector2 n, float deep, int count)
		{
			n = Unit2(n, toKnot);
			Vector3 n3 = Unit(u * n.x + v * n.y), mid = o + u * p.x + v * p.y + tUp * zMid;
			Vector3 side = Vector3.Cross(tUp, n3).normalized;
			for (int c = 0; c < count; c++)
				RoundTurns(L.buf, mid + side * ((c - (count - 1) * 0.5f) * rho * 2.06f), n3, tUp, half, bend, deep, loose);
			return n3;
		}
	}

	/// <summary>Her torso where a turn of a chest wrap passes, z up from the wrap's own height: its corners as
	/// modelled (torsoBox) and moved in for rounding (torsoCut).</summary>
	void CutTorso(Tie t, float z)
	{
		Vector2[] c = t.torsoOutline;
		if (torsoBox.Length != c.Length)
		{
			torsoBox = new Vector2[c.Length];
			torsoCut = new Vector2[c.Length];
		}
		float lo = c[0].x, hi = c[0].x;
		foreach (Vector2 p in c)
		{
			lo = Mathf.Min(lo, p.x);
			hi = Mathf.Max(hi, p.x);
		}
		float mid = (lo + hi) * 0.5f, half = Mathf.Max(0.01f, (hi - lo) * 0.5f);
		z = Mathf.Clamp(z, -0.035f, 0.035f);   // she doesn't go on widening for ever
		for (int i = 0; i < c.Length; i++)
			torsoBox[i] = new Vector2(mid + (c[i].x - mid) * (1f + t.torsoGrow.x * z / half),
				c[i].y + (c[i].y >= 0f ? t.torsoGrow.y : -t.torsoGrow.z) * z);
		Inset(torsoBox, round, torsoCut);
	}

	/// <summary>One loop of a cinch around a wrap's turns at `mid`: over the outside of them, and `deep`
	/// behind them. `half` is how far the outer turns are from the middle one.</summary>
	void RoundTurns(Buf B, Vector3 mid, Vector3 out3, Vector3 axis, float half, float bend, float deep, float loose)
	{
		pts.Clear();
		for (int q = 0; q < 4; q++)
		{
			bool outer = q == 0 || q == 3, top = q < 2;
			Vector3 corner = mid + axis * (top ? half : -half) - out3 * (outer ? 0f : deep);
			Vector3 a0 = q == 0 ? out3 : q == 1 ? axis : q == 2 ? -out3 : -axis;
			Vector3 a1 = q == 0 ? axis : q == 1 ? -out3 : q == 2 ? -axis : out3;
			const int steps = 6;
			for (int i = 0; i <= steps; i++)
			{
				float ang = (float)i / steps * Mathf.PI * 0.5f;
				Vector3 d = a0 * Mathf.Cos(ang) + a1 * Mathf.Sin(ang);
				if (i == 0 && pts.Count > 0 && (corner + d * bend - pts[pts.Count - 1]).sqrMagnitude < 1e-8f) continue;
				pts.Add(Sag(corner + d * bend, d, loose));
			}
		}
		pts.Add(pts[0]);
		Tube(B, pts, ropeRadius);
	}

	/// <summary>A cinch holds the turns at `at`: they squeeze together there.</summary>
	static void Grip(Ring r, Vector2 at, float wide)
	{
		for (int j = 0; j < r.p.Length; j++)
			r.grip[j] = Mathf.Max(r.grip[j], 1f - Smooth(Mathf.Clamp01(((r.p[j] - at).magnitude - wide) / 0.032f)));
	}

	// ---------------------------------------------------------------------------------------
	// Around her

	/// <summary>The tie's limb outline, moved in ready to be rounded off by `round`.</summary>
	void RoundOff(Vector2[] outline, float most = float.MaxValue)
	{
		if (limbInset.Length != outline.Length)
		{
			limbInset = new Vector2[outline.Length];
			cutA = new Vector2[outline.Length];
			cutB = new Vector2[outline.Length];
			boxA = new Vector2[outline.Length];
			boxB = new Vector2[outline.Length];
		}
		Vector2 lo = outline[0], hi = outline[0];
		foreach (Vector2 p in outline)
		{
			lo = new Vector2(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.y));
			hi = new Vector2(Mathf.Max(hi.x, p.x), Mathf.Max(hi.y, p.y));
		}
		round = Mathf.Clamp(Mathf.Min(limbRound, most), 0f, Mathf.Min(hi.x - lo.x, hi.y - lo.y) * 0.44f);
		Inset(outline, round, limbInset);
	}

	/// <summary>Where a limb crosses the plane a turn of rope runs in: its corners there, as modelled
	/// (box) and moved in for rounding (corners). Returns where its bone crosses.</summary>
	Vector2 Cut(Vector2[] outline, Vector2[] box, Vector2[] corners, in Limb l, Vector3 m, Vector3 axis,
		Vector3 u, Vector3 v, float z)
	{
		const float Flat = 0.35f;   // a limb lying nearly in the plane: don't stretch it to infinity
		float along = Vector3.Dot(l.d, axis);
		if (Mathf.Abs(along) < Flat) along = along < 0f ? -Flat : Flat;
		Vector3 dir = l.d;
		float end = l.end;
		for (int i = 0; i < corners.Length; i++)
		{
			box[i] = Cross(l.c + l.away * outline[i].x + l.front * outline[i].y);
			corners[i] = Cross(l.c + l.away * limbInset[i].x + l.front * limbInset[i].y);
		}
		return Cross(l.c);

		Vector2 Cross(Vector3 p)
		{
			p -= m;
			p += dir * Mathf.Min((z - Vector3.Dot(p, axis)) / along, end);
			return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));
		}
	}

	/// <summary>An oval, boxier the higher e is (2 = an ellipse).</summary>
	struct Oval
	{
		public Vector2 c, across;         // its middle, and which way its width runs
		public float a, front, back, e;   // half-width, and how far it goes to its front and back
	}

	/// <summary>The point of an oval furthest along n (unit), and how far along n it is.</summary>
	static float Support(in Oval s, Vector2 n, out Vector2 point)
	{
		Vector2 ahead = new Vector2(-s.across.y, s.across.x);
		float nx = Dot2(s.across, n), ny = Dot2(ahead, n);
		float b = ny >= 0f ? s.front : s.back;
		float x = s.a * Mathf.Abs(nx), y = b * Mathf.Abs(ny), k = s.e / (s.e - 1f);
		float h = Mathf.Pow(Mathf.Pow(x, k) + Mathf.Pow(y, k), 1f / k);
		float ih = h > 1e-9f ? 1f / h : 0f;
		x = s.a * Mathf.Pow(x * ih, k - 1f);
		y = b * Mathf.Pow(y * ih, k - 1f);
		point = s.c + s.across * (nx >= 0f ? x : -x) + ahead * (ny >= 0f ? y : -y);
		return Dot2(s.c, n) + h;
	}

	/// <summary>The same for a rope pulled tight around the two limbs cut.</summary>
	float Around(Vector2 n, out Vector2 point)
	{
		float best = SupportPoly(cutA, n, out point), h = SupportPoly(cutB, n, out Vector2 p);
		if (h > best) { best = h; point = p; }
		best += round;
		point += n * round;
		return best;
	}

	/// <summary>How far along n the two limbs' own corners reach.</summary>
	float Corners(Vector2 n) => Mathf.Max(SupportPoly(boxA, n, out _), SupportPoly(boxB, n, out _));

	/// <summary>One turn of rope looking along the tie: evenly spaced points from the knot round to
	/// the knot again, and which way is out at each.</summary>
	class Ring
	{
		public Vector2[] p = new Vector2[0], n = new Vector2[0];
		public float[] grip = new float[0];   // how hard a cinch holds it there, 0 to 1
		public float length;                  // all the way round (m)
	}

	const int Normals = 96;

	/// <summary>The rope's centre line around whatever was cut, `off` out from it. `oval` rounds it from a
	/// rope pulled straight between them (0) to one oval around the lot (1).</summary>
	void RingAround(Ring r, int points, Vector2 across, float oval, float off, Vector2 centre, Vector2 from)
	{
		var all = new Oval { across = across, e = 2.5f };
		if (oval > 0f)
		{
			Vector2 ahead = new Vector2(-across.y, across.x);
			float ap = Around(across, out _), am = Around(across * -1f, out _);
			float bp = Around(ahead, out _), bm = Around(ahead * -1f, out _);
			all.c = across * ((ap - am) * 0.5f) + ahead * ((bp - bm) * 0.5f);
			all.a = (ap + am) * 0.5f;
			all.front = all.back = (bp + bm) * 0.5f;
			// Big enough that no corner of her presses in further than cornerPress.
			float grow = 1f;
			for (int i = 0; i < Normals; i++)
			{
				float phi = (float)i / Normals * Mathf.PI * 2f;
				Vector2 n = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
				float at = Dot2(all.c, n);
				grow = Mathf.Max(grow, (Corners(n) - cornerPress - at) / Mathf.Max(1e-4f, Support(all, n, out _) - at));
			}
			all.a *= grow;
			all.front *= grow;
			all.back *= grow;
		}
		for (int i = 0; i < Normals; i++)
		{
			float phi = (float)i / Normals * Mathf.PI * 2f;
			Vector2 n = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			Around(n, out Vector2 p);
			if (oval > 0f)
			{
				Support(all, n, out Vector2 q);
				p = p * (1f - oval) + q * oval;
			}
			float tight = Corners(n) - cornerPress - Dot2(p, n);
			if (tight > 0f) p += n * tight;
			rawP[i] = p + n * off;
			rawN[i] = n;
		}
		Resample(r, points, centre, from);
	}

	/// <summary>The same with a cinch between the two limbs: the rope hugs each limb, then dives into the gap
	/// between them, front and back, to where the cinch holds it. `wide` is half the cinch's width and `pull`
	/// how far in it draws the rope; it stops where it touches her. Returns how far in front of and behind
	/// `centre` the rope is at the cinch.</summary>
	void RingCinched(Ring r, int points, Vector2 across, float off, Vector2 centre, Vector2 from, float wide,
		float pull, out float front, out float behind)
	{
		Vector2 ahead = new Vector2(-across.y, across.x);
		float skin = round + off, x0 = Dot2(centre, across);
		float yF = Dip(ahead), yB = Dip(ahead * -1f);
		front = yF - Dot2(centre, ahead);
		behind = yB + Dot2(centre, ahead);

		// Round from the front of the cinch: limb A, the back of the cinch, limb B.
		const int Flat = 4, Limb = (Normals - 2 * Flat) / 2;
		int k = 0;
		Held(ahead, yF, 1f);
		Hug(cutA, across * -1f, yF, yB, false);
		Held(ahead * -1f, yB, -1f);
		Hug(cutB, across, yF, yB, true);
		Resample(r, points, centre, from);
		for (int j = 0; j <= points; j++)
			r.grip[j] = 1f - Smooth(Mathf.Clamp01((Mathf.Abs(Dot2(r.p[j], across) - x0) - wide) / 0.032f));

		// How far out along n the rope sits at the cinch: pulled in from the straight line across, but not into her.
		float Dip(Vector2 n)
		{
			float a = SupportPoly(cutA, n, out Vector2 pA), b = SupportPoly(cutB, n, out Vector2 pB);
			float xa = Dot2(pA, across), xb = Dot2(pB, across);
			float line = Mathf.Lerp(a, b, xb - xa > 1e-4f ? Mathf.Clamp01((x0 - xa) / (xb - xa)) : 0.5f) + skin;
			float touch = Mathf.Max(HeightAt(cutA, across, n, x0 - wide, skin), HeightAt(cutB, across, n, x0 + wide, skin));
			return Mathf.Min(line, Mathf.Max(line - pull, touch));
		}

		void Held(Vector2 n, float y, float dir)
		{
			for (int i = 0; i < Flat; i++)
			{
				rawP[k] = across * (x0 + dir * wide * (1f - 2f * i / (Flat - 1f))) + n * y;
				rawN[k++] = n;
			}
		}

		// One limb's outline, from where the rope from the cinch meets it in front to where it leaves it behind.
		void Hug(Vector2[] limb, Vector2 outside, float yFront, float yBack, bool backwards)
		{
			Vector2 held = across * (x0 + (backwards ? wide : -wide));
			float t0 = -Meet(limb, outside, ahead, held + ahead * yFront, skin);
			float t1 = Mathf.PI + Meet(limb, outside, ahead * -1f, held - ahead * yBack, skin);
			for (int i = 0; i < Limb; i++)
			{
				float f = (float)i / (Limb - 1), t = Mathf.Lerp(t0, t1, backwards ? 1f - f : f);
				Vector2 n = ahead * Mathf.Cos(t) + outside * Mathf.Sin(t);
				SupportPoly(limb, n, out Vector2 p);
				rawP[k] = p + n * skin;
				rawN[k++] = n;
			}
		}
	}

	/// <summary>Day 267: with a leg of the chair in it, the rope runs straight from her to that and back, as a taut one
	/// would. The cinch there squeezes the turns together and doesn't draw them in: there's no room between the two.
	/// `all` = the corners of everything inside it.</summary>
	void RingTaut(Ring r, int points, Vector2 across, float off, Vector2 centre, Vector2 from, float wide, Vector2[] all,
		out float front, out float behind)
	{
		Vector2 ahead = new Vector2(-across.y, across.x);
		float skin = round + off, x0 = Dot2(centre, across), y0 = Dot2(centre, ahead);
		front = HeightAt(all, across, ahead, x0, skin) - y0;
		behind = HeightAt(all, across, ahead * -1f, x0, skin) + y0;
		for (int i = 0; i < Normals; i++)
		{
			float phi = (float)i / Normals * Mathf.PI * 2f;
			Vector2 n = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			SupportPoly(all, n, out Vector2 p);
			rawP[i] = p + n * skin;
			rawN[i] = n;
		}
		Resample(r, points, centre, from);
		for (int j = 0; j <= points; j++)
			r.grip[j] = 1f - Smooth(Mathf.Clamp01((Mathf.Abs(Dot2(r.p[j], across) - x0) - wide) / 0.032f));
	}

	/// <summary>One turn around her chest and both arms, hugging both: her chest from one armpit round to the other,
	/// then her arms and across her back. In the crease at each armpit it's either held flat, `wide` either way,
	/// or bends in and out again round a radius of `bend`. Returns where that is, and which way is out of the
	/// crease. `frontA`, `frontB` = the way her arms' own fronts face.</summary>
	void RingHugged(Ring r, int points, float off, Vector2 from, Vector2 frontA, Vector2 frontB, float wide, float bend,
		out Vector2 pitA, out Vector2 nA, out Vector2 pitB, out Vector2 nB)
	{
		const int Pit = 6, Chest = 34, Arms = Normals - Chest - 2 * Pit;
		const float Pi = Mathf.PI;
		float skin = round + off;
		pitA = Crease(cutA, -1f, frontA, skin + bend, wide, out nA, out Vector2 toA);
		pitB = Crease(cutB, 1f, frontB, skin + bend, wide, out nB, out Vector2 toB);

		// Which way is out where it leaves her chest and her arms for the crease (radians, 0 = her right, pi = her left).
		float chestA = Leaves(torsoCut, pitA - toA, Pi, 1f), armA = Leaves(cutA, pitA + toA, Pi * 0.5f, -1f);
		float chestB = Leaves(torsoCut, pitB - toB, 0f, -1f), armB = Leaves(cutB, pitB + toB, Pi * 2.5f, 1f);
		int k = 0;
		Hug(Chest, chestB, chestA, true);     // her chest, from her right armpit round the front to her left
		Dip(pitA, nA, toA, chestA, armA);
		Hug(Arms, armA, armB, false);         // her left arm, her back, her right arm
		Dip(pitB, nB, toB * -1f, armB, chestB + Pi * 2f);
		Resample(r, points, Vector2.zero, from);

		float Leaves(Vector2[] part, Vector2 to, float near, float way) => bend > 0f
			? Facing(part, to, near) - 0.01f * way   // 0.01 back: on a flat side, that's the corner it comes from
			: LetsGo(part, to, skin, near, way);

		void Hug(int count, float t0, float t1, bool chest)
		{
			for (int i = 0; i < count; i++)
			{
				float t = Mathf.Lerp(t0, t1, i / (count - 1f)), corner;
				Vector2 n = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
				float h = SupportPoly(chest ? torsoCut : cutA, n, out Vector2 p);
				if (chest) corner = SupportPoly(torsoBox, n, out _);
				else
				{
					// Behind her, whichever arm is further back. At her sides, the arm on that side.
					float hB = SupportPoly(cutB, n, out Vector2 q);
					bool isB = t > Pi * 1.85f || (t > Pi * 1.15f && hB > h);
					if (isB) { h = hB; p = q; }
					corner = SupportPoly(isB ? boxB : boxA, n, out _);
				}
				rawP[k] = p + n * (skin + Mathf.Max(0f, corner - cornerPress - h - round));
				rawN[k++] = n;
			}
		}

		void Dip(Vector2 pit, Vector2 n, Vector2 to, float t0, float t1)
		{
			for (int i = 0; i < Pit; i++)
			{
				float t = Mathf.Lerp(t0, t1, (i + 0.5f) / Pit);
				if (bend > 0f) n = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
				rawP[k] = bend > 0f ? pit - n * bend : pit + to * (2f * i / (Pit - 1f) - 1f);
				rawN[k++] = n;
			}
		}
	}

	/// <summary>The crease between her chest and one arm (`side` = -1 for her left): the deepest that something flat,
	/// `wide` either way, goes in before it touches both, `skin` out from their corners. n = which way is out of
	/// it, `to` = from its middle to its end at her arm.</summary>
	Vector2 Crease(Vector2[] arm, float side, Vector2 armFront, float skin, float wide, out Vector2 n, out Vector2 to)
	{
		n = Unit2(new Vector2(side, 0f) + armFront, new Vector2(0f, 1f));
		Vector2 along = new Vector2(n.y, -n.x) * side;
		to = along * wide;
		// Somewhere from the middle of her chest (lo) to the middle of her arm (hi) it touches both at once.
		float lo = 0f, hi = 0f, over = 1f, under = -1f, x, chestAt, armAt;
		foreach (Vector2 p in torsoCut) lo += Dot2(p, along) / torsoCut.Length;
		foreach (Vector2 p in arm) hi += Dot2(p, along) / arm.Length;
		for (int i = 0; ; i++)
		{
			x = i < 8 ? (lo + hi) * 0.5f : Mathf.Lerp(lo, hi, over / (over - under));
			chestAt = HeightAt(torsoCut, along, n, x - wide, skin);
			armAt = HeightAt(arm, along, n, x + wide, skin);
			if (i == 8) break;
			if (chestAt > armAt) { lo = x; over = chestAt - armAt; }
			else { hi = x; under = chestAt - armAt; }
		}
		return along * x + n * (Mathf.Max(chestAt, armAt) + 0.0001f);
	}

	/// <summary>Where a rope hugging part of her, `skin` out from its corners, lets go of it to run straight to
	/// `to`: which way is out there (radians), near `near`. `way` = 1 if it goes round anticlockwise seen from
	/// above to get there, -1 if clockwise.</summary>
	static float LetsGo(Vector2[] part, Vector2 to, float skin, float near, float way)
	{
		float best = float.MinValue;
		foreach (Vector2 c in part)
		{
			Vector2 d = to - c;
			float a = Mathf.Atan2(d.y, d.x) - way * Mathf.Acos(Mathf.Clamp01(skin / Mathf.Max(1e-5f, d.magnitude)));
			best = Mathf.Max(best, Near(a, near) * way);
		}
		return near + best * way;
	}

	/// <summary>Which way `to` is from the nearest place on part of her (radians), near `near`.</summary>
	static float Facing(Vector2[] part, Vector2 to, float near)
	{
		float best = float.MaxValue;
		Vector2 d = Vector2.zero;
		for (int i = 0; i < part.Length; i++)
		{
			Vector2 a = to - part[i], e = part[(i + 1) % part.Length] - part[i];
			Vector2 q = a - e * Mathf.Clamp01(Dot2(a, e) / Mathf.Max(1e-12f, Dot2(e, e)));
			if (Dot2(q, q) >= best) continue;
			best = Dot2(q, q);
			d = q;
		}
		return near + Near(Mathf.Atan2(d.y, d.x), near);
	}

	/// <summary>From angle `near` to angle a the short way round (radians).</summary>
	static float Near(float a, float near) => Mathf.Repeat(a - near + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;

	/// <summary>How far past straight ahead (radians, toward the other limb) a limb's outline still holds a rope
	/// that runs from it to `point`.</summary>
	static float Meet(Vector2[] limb, Vector2 outside, Vector2 ahead, Vector2 point, float skin)
	{
		const int steps = 48;
		float best = float.MaxValue, bestT = 0f, last = 0f;
		for (int i = 0; i <= steps; i++)
		{
			float t = ((float)i / steps - 0.5f) * Mathf.PI * 0.98f;
			Vector2 n = ahead * Mathf.Cos(t) - outside * Mathf.Sin(t);
			float g = SupportPoly(limb, n, out _) + skin - Dot2(n, point);
			if (g <= 0f) return i == 0 ? t : t - Mathf.PI * 0.98f / steps * (g / (g - last));
			if (g < best) { best = g; bestT = t; }
			last = g;
		}
		return bestT;
	}

	/// <summary>How far along n a limb's outline reaches at x along `across`, `skin` out from it.</summary>
	static float HeightAt(Vector2[] limb, Vector2 across, Vector2 n, float x, float skin)
	{
		float h = float.MaxValue;
		for (int i = 1; i < 24; i++)
		{
			float a = Mathf.PI * i / 24f, c = Mathf.Cos(a), s = Mathf.Sin(a);
			h = Mathf.Min(h, (SupportPoly(limb, across * c + n * s, out _) + skin - c * x) / s);
		}
		return h;
	}

	/// <summary>Spaces the outline in rawP evenly, starting where the line from `centre` toward `from`
	/// comes out of it. (By direction, not by which way the rope faces: along a straight run every
	/// point faces the same way, and a knot found like that jumps from limb to limb.)</summary>
	void Resample(Ring r, int points, Vector2 centre, Vector2 from)
	{
		if (r.p.Length != points + 1)
		{
			r.p = new Vector2[points + 1];
			r.n = new Vector2[points + 1];
			r.grip = new float[points + 1];
		}
		rawP[Normals] = rawP[0];
		rawN[Normals] = rawN[0];
		rawAt[0] = 0f;
		for (int i = 1; i <= Normals; i++) rawAt[i] = rawAt[i - 1] + (rawP[i] - rawP[i - 1]).magnitude;
		float total = rawAt[Normals], start = 0f;
		r.length = total;
		for (int i = 0; i < Normals; i++)
		{
			Vector2 p0 = rawP[i] - centre, p1 = rawP[i + 1] - centre;
			float c0 = from.x * p0.y - from.y * p0.x, c1 = from.x * p1.y - from.y * p1.x;
			if (c0 > 0f || c1 <= 0f || Dot2(from, p0 + p1) <= 0f) continue;
			start = Mathf.Lerp(rawAt[i], rawAt[i + 1], c0 / (c0 - c1));
			break;
		}
		int k = 0;
		float last = 0f;
		for (int j = 0; j <= points; j++)
		{
			float at = start + total * j / points;
			if (at >= total) at -= total;
			if (at < last) k = 0;
			last = at;
			while (k < Normals - 1 && rawAt[k + 1] < at) k++;
			float len = rawAt[k + 1] - rawAt[k];
			float f = len > 1e-9f ? Mathf.Clamp01((at - rawAt[k]) / len) : 0f;
			r.p[j] = rawP[k] * (1f - f) + rawP[k + 1] * f;
			r.n[j] = Unit2(rawN[k] * (1f - f) + rawN[k + 1] * f, rawN[k]);
			r.grip[j] = 0f;
		}
	}

	/// <summary>Turns of rope up `axis` from z0. Each follows the ring at its height, eased between the
	/// two rings cut at the coil's ends (ringLo, ringHi), climbing one pitch a turn. With `reach`, both
	/// ends leave the coil that far short and run up over the other turns into the knot.</summary>
	void Coil(Live L, Vector3 m, Vector3 axis, Vector3 u, Vector3 v, float z0, float pitch, int turns, float loose,
		int seed, int spt, float reach = 0f, Vector3 knot = default, Vector3 out3 = default, float level = 0f)
	{
		float length = turns * pitch, edge = level > 0f ? Mathf.Min(0.5f, level / Mathf.Max(0.01f, ringLo.length)) : 0.5f;
		pts.Clear();
		for (int i = 0; i <= spt * turns; i++)
		{
			int turn = Mathf.Min(i / spt, turns - 1), j = i - turn * spt;
			float frac = (float)j / spt;
			float climb = level <= 0f ? frac : 0.5f * (Smooth(Mathf.Clamp01(frac / edge)) + Smooth(Mathf.Clamp01((frac - 1f + edge) / edge)));
			float up = (turn + climb) * pitch + Slop(L, Mathf.Min(seed + turn, Seeds - 2), frac, loose);
			float w = up / length, held = ringLo.grip[j] * (1f - w) + ringHi.grip[j] * w;
			float close = 1f - cinchSqueeze * (level > 0f ? 1f : 1f - loose) * held;
			if (level > 0f)   // on a slope (over her bust, under it) turns this far apart would show a gap
				close *= 1f / Mathf.Sqrt(1f + (ringHi.p[j] - ringLo.p[j]).sqrMagnitude / (length * length));
			up = length * 0.5f + (up - length * 0.5f) * close;
			if (level > 0f) w = up / length;
			Vector2 p = ringLo.p[j] * (1f - w) + ringHi.p[j] * w, n = ringLo.n[j] * (1f - w) + ringHi.n[j] * w;
			pts.Add(Sag(m + u * p.x + v * p.y + axis * (z0 + up), Unit(u * n.x + v * n.y), loose));
		}
		if (reach > 0f) IntoKnot(knot, out3, reach);
		Tube(L.buf, pts, ropeRadius);
	}

	/// <summary>How far a loose turn strays along the limb, `frac` of the way round: a tilt that comes back
	/// to where the knot holds it, and a drift that carries on into the next turn.</summary>
	float Slop(Live L, int k, float frac, float loose)
	{
		float tilt = L.amp[k] * (Mathf.Sin(frac * 2f * Mathf.PI + L.phase[k]) - Mathf.Sin(L.phase[k]));
		return loose * (looseTilt * tilt + 0.6f * ropeRadius * Mathf.Lerp(L.jitter[k], L.jitter[k + 1], Smooth(frac)));
	}

	/// <summary>Replaces the last `reach` of the coil in pts, at each end, with a run up over the other
	/// turns into the knot, so it's one rope from the knot round to the knot again.</summary>
	void IntoKnot(Vector3 knot, Vector3 out3, float reach)
	{
		const int steps = 8;
		int last = pts.Count - 1, a = 0, b = last;
		for (float run = 0f; a < last / 2 && run < reach; a++) run += (pts[a + 1] - pts[a]).magnitude;
		for (float run = 0f; b > last / 2 && run < reach; b--) run += (pts[b - 1] - pts[b]).magnitude;
		if (a < 1 || b > last - 1) return;
		pts2.Clear();
		for (int i = 0; i < steps; i++) pts2.Add(Rise(pts[a], pts[a - 1] - pts[a], 1f - (float)i / steps));
		for (int i = a; i <= b; i++) pts2.Add(pts[i]);
		for (int i = 1; i <= steps; i++) pts2.Add(Rise(pts[b], pts[b + 1] - pts[b], (float)i / steps));
		pts.Clear();
		pts.AddRange(pts2);

		// t = 0 in the coil, 1 in the knot.
		Vector3 Rise(Vector3 from, Vector3 along, float t)
		{
			Vector3 p1 = from + Unit(along) * (reach * 0.45f) + out3 * (ropeRadius * 1.6f);
			Vector3 p2 = knot + Unit(Vector3.ProjectOnPlane(from - knot, out3)) * (reach * 0.35f);
			float s = 1f - t;
			return from * (s * s * s) + p1 * (3f * s * s * t) + p2 * (3f * s * t * t) + knot * (t * t * t);
		}
	}

	/// <summary>Where the knot goes: on top of the turns, over the middle of the coil, where the rings
	/// start.</summary>
	void KnotAt(Vector3 m, Vector3 axis, Vector3 u, Vector3 v, float z, out Vector3 knot, out Vector3 out3, out Vector3 tangent)
	{
		Vector2 p = (ringLo.p[0] + ringHi.p[0]) * 0.5f, n = Unit2(ringLo.n[0] + ringHi.n[0], ringLo.n[0]);
		out3 = Unit(u * n.x + v * n.y);
		knot = m + u * p.x + v * p.y + axis * z + out3 * (ropeRadius * 2.2f);
		tangent = Vector3.Cross(axis, out3).normalized;
	}

	/// <summary>An end leaving a knot along the limb and settling onto the turns' outside.</summary>
	void TailAlong(Buf B, Vector3 from, Vector3 dir, Vector3 outward, float len, float drop, float rho, int bond = -1, bool left = false)
	{
		pts2.Clear();
		int n = 8;
		for (int i = 0; i <= n; i++)
		{
			float f = (float)i / n;
			pts2.Add(from + dir * (len * f) - outward * (drop * Smooth(Mathf.Min(1f, f * 2.5f))));
		}
		ToHerHand(bond, left);
		Tube(B, pts2, rho, true, TailKind);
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
	void Tail(Buf B, Vector3 from, Vector3 side, float len, float spread, float rho, int bond = -1, bool left = false)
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
		ToHerHand(bond, left);
		Tube(B, pts2, rho, true, TailKind);
	}

	/// <summary>Day 267: an end she's drawing out of the knot goes to her hand, and through it (CassieHandsDriver).</summary>
	void ToHerHand(int bond, bool left)
	{
		if (bond < 0 || hands == null || !hands.TryStrand(bond, left, out Vector3 at, out Vector3 end, out float held)) return;
		int n = pts2.Count - 1, fist = n - 2;
		for (int i = 1; i <= n; i++)
			pts2[i] = Vector3.Lerp(pts2[i], i <= fist ? Vector3.Lerp(pts2[0], at, (float)i / fist)
				: Vector3.Lerp(at, end, (i - fist) / (float)(n - fist)), held);
	}

	Vector3 Sag(Vector3 p, Vector3 outward, float loose)
	{
		float under = Mathf.Max(0f, -Vector3.Dot(outward, Vector3.up));
		return p + Vector3.down * (looseSag * loose * under);
	}

	// ---------------------------------------------------------------------------------------
	// Gag

	/// <summary>Day 263: set by CassieGagDriver when she hooks her gag down. Asked "how long ago?" (s), it says
	/// how far down the cloth was then: 0 = between her teeth, 1 = hanging round her neck. Null = she's gagged.</summary>
	public System.Func<float, float> GagDown { get; set; }

	void UpdateGag()
	{
		if (gagLive == null) return;
		if (!GagFrames()) { gagLive.mr.enabled = false; return; }
		Buf B = gagLive.buf;
		B.Begin();
		BuildGag(B);
		End(B);
		gagLive.mr.enabled = true;
		if (GagDown == null && gagEdge < 0f) return;
		if (gagEdge < 0f) gagEdge = gagMaterial.HasProperty("_OutlineWidth") ? gagMaterial.GetFloat("_OutlineWidth") : 0f;
		if (gagMaterial.HasProperty("_OutlineWidth"))
			gagMaterial.SetFloat("_OutlineWidth", GagDown == null ? gagEdge
				: Mathf.Lerp(gagEdge, Mathf.Max(gagEdge, gagLimpOutline), Mathf.Clamp01(GagDown(0f))));
	}
	float gagEdge = -1f;   // the line round it when she's gagged: the rope's

	/// <summary>Day 263: the gag at her mouth as it is now, `side` metres round from the middle (+ = to her
	/// left): where it is, the way it faces, and up across the cloth. Her fingers hook it there. Good any
	/// time after CassieRig has posed her.</summary>
	public bool GagFront(float side, out Vector3 at, out Vector3 outward, out Vector3 up)
	{
		at = outward = up = Vector3.zero;
		if (!isActiveAndEnabled || gagLive == null || !GagFrames()) return false;
		float step = GagSteps * (0.5f + side / Mathf.Max(0.01f, gagRing.length));
		int i = Mathf.Clamp(Mathf.FloorToInt(step), 0, GagSteps - 1);
		GagStep(i, out Vector3 a, out outward, out up, out _, out _);
		GagStep(i + 1, out Vector3 b, out _, out _, out _, out _);
		at = Vector3.Lerp(a, b, step - i);
		return true;
	}

	// What the gag is measured from: her head, and once it's coming down, her chest.
	Vector3 gagO, gagX, gagY, gagZ, neckO, neckX, neckY, neckZ;

	bool GagFrames()
	{
		Transform head = gag && rig != null ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
		if (head == null) return false;
		if (!PartFrame(head, out Quaternion frame)) frame = head.rotation * Quaternion.Euler(0f, HeadTurn, 0f);
		frame = frame * Quaternion.Euler(gagPitch, 0f, 0f);
		gagX = frame * Vector3.right; gagY = frame * Vector3.up; gagZ = frame * Vector3.forward;
		gagO = head.position + gagX * gagOffset.x + gagY * gagOffset.y + gagZ * gagOffset.z;
		GagOutline();
		if (GagDown == null) return true;

		Transform neck = rig.GetBoneTransform(HumanBodyBones.Neck), chest = neck != null ? neck.parent : null;
		if (chest == null || !PartFrame(chest, out frame)) frame = rig.transform.rotation;
		neckX = frame * Vector3.right; neckY = frame * Vector3.up; neckZ = frame * Vector3.forward;
		neckO = chest != null ? chest.position : gagO - neckY * 0.3f;
		if (hangAt == null) HangLoop();
		return true;
	}

	/// HeadAtMouth was cut this far above her Head bone (m). Her cheeks widen going up from there and
	/// narrow going down, by this much per metre; the back of her head less so.
	const float HeadCut = 0.034f, CheekSlope = 0.42f, BackSlope = 0.2f;
	/// How far the head outline's corners are rounded off (m).
	const float HeadRound = 0.013f;
	/// The cloth, bunched up between her teeth: how thick it is there (m).
	const float Bunched = 0.013f;

	const int GagSteps = 88;

	/// Where it hangs, half of it: from her nape over her right shoulder to the middle of her chest, measured
	/// from the bone her neck grows out of (x right, y up, z forward, m). D136 in her sweater, with as much cloth
	/// as it takes to go round her head.
	static readonly Vector3[] HangAt =
	{
		new Vector3(0f, 0.205f, -0.040f), new Vector3(0.040f, 0.203f, -0.034f), new Vector3(0.060f, 0.199f, -0.005f),
		new Vector3(0.064f, 0.196f, 0.032f), new Vector3(0.061f, 0.179f, 0.058f), new Vector3(0.048f, 0.139f, 0.088f),
		new Vector3(0.026f, 0.101f, 0.116f), new Vector3(0f, 0.089f, 0.1255f),
	};
	/// The way it faces at each: her sweater's.
	static readonly Vector3[] HangOut =
	{
		new Vector3(0f, 0.5f, -0.86f), new Vector3(0.35f, 0.6f, -0.72f), new Vector3(0.6f, 0.8f, 0f),
		new Vector3(0.4f, 0.9f, 0.2f), new Vector3(0.25f, 0.65f, 0.72f), new Vector3(0.08f, 0.57f, 0.82f),
		new Vector3(0.03f, 0.57f, 0.82f), new Vector3(0f, 0.57f, 0.82f),
	};
	Vector3[] hangAt, hangOut;   // the same all the way round, one for each step of the cloth

	void HangLoop()
	{
		int half = HangAt.Length - 1, keys = half * 2;
		Vector3 Key(Vector3[] from, int i)
		{
			i = ((i % keys) + keys) % keys;
			Vector3 v = from[i <= half ? i : keys - i];
			if (i > half) v.x = -v.x;
			return v;
		}
		const int fine = 16;
		var at = new Vector3[keys * fine + 1];
		var len = new float[at.Length];
		for (int i = 0; i < at.Length; i++)
		{
			int k = i / fine;
			float t = (float)(i % fine) / fine;
			at[i] = Curve(Key(HangAt, k - 1), Key(HangAt, k), Key(HangAt, k + 1), Key(HangAt, k + 2), t);
			if (i > 0) len[i] = len[i - 1] + (at[i] - at[i - 1]).magnitude;
		}
		hangAt = new Vector3[GagSteps + 1];
		hangOut = new Vector3[GagSteps + 1];
		int j = 0;
		for (int i = 0; i <= GagSteps; i++)
		{
			float want = len[len.Length - 1] * i / GagSteps;
			while (j < at.Length - 2 && len[j + 1] < want) j++;
			float t = Mathf.Clamp01((want - len[j]) / Mathf.Max(1e-6f, len[j + 1] - len[j]));
			hangAt[i] = Vector3.Lerp(at[j], at[j + 1], t);
			float key = (j + t) / fine;
			int k = Mathf.FloorToInt(key);
			hangOut[i] = Unit(Vector3.Lerp(Key(HangOut, k), Key(HangOut, k + 1), key - k));
		}
	}

	static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => 0.5f * (b * 2f + (c - a) * t
		+ (a * 2f - b * 5f + c * 4f - d) * (t * t) + (b * 3f - a - c * 3f + d) * (t * t * t));

	/// Her head's outline at her mouth, evenly spaced, from the back round her right cheek, her mouth, her
	/// left cheek, and back.
	void GagOutline()
	{
		Vector2 sc = new Vector2(Mathf.Max(0.1f, gagHeadScale.x), Mathf.Max(0.1f, gagHeadScale.y));
		if (gagScaled == null || gagScaled.Length != gagShape.Length)
		{
			gagScaled = new Vector2[gagShape.Length];
			gagInset = new Vector2[gagShape.Length];
		}
		for (int i = 0; i < gagShape.Length; i++) gagScaled[i] = new Vector2(gagShape[i].x * sc.x, gagShape[i].y * sc.y);
		Inset(gagScaled, HeadRound, gagInset);
		for (int i = 0; i < Normals; i++)
		{
			float phi = (float)i / Normals * Mathf.PI * 2f;
			Vector2 n = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			SupportPoly(gagInset, n, out Vector2 p);
			rawP[i] = p + n * HeadRound;
			rawN[i] = n;
		}
		Resample(gagRing, GagSteps, Vector2.zero, new Vector2(0f, -1f));
	}

	/// <summary>Step i of the cloth: its middle, the way it faces, up across it, and half its width and thickness.</summary>
	void GagStep(int i, out Vector3 at, out Vector3 outward, out Vector3 across, out Vector2 half, out float fold)
	{
		Vector2 p = gagRing.p[i], n = gagRing.n[i];
		float front = p.y / Mathf.Max(1e-4f, p.magnitude);   // 1 at her mouth, 0 at her ears, -1 at the knot
		float open = Smooth(Mathf.Clamp01((Mathf.Abs(p.x) - gagMouthHalfWidth) / Mathf.Max(0.001f, gagFlare)));
		open = Mathf.Lerp(1f, open, Mathf.Clamp01(front * 4f));
		// Gathered in again where it runs into the knot.
		float knotted = Smooth(Mathf.Clamp01((-front - 0.8f) / 0.2f));
		float wide = Mathf.Lerp(Mathf.Lerp(gagPinch, gagWidth, open), gagWidth * 0.6f, knotted) * 0.5f;
		float thick = Mathf.Lerp(Bunched, gagThickness, open) * 0.5f;

		float h = gagHeight + gagRise * (1f - front) * 0.5f;
		float slope = Mathf.Lerp(CheekSlope, BackSlope, Mathf.Clamp01(-front));
		Vector3 n3 = Unit(gagX * n.x + gagZ * n.y);
		outward = Unit(n3 - gagY * slope); across = Unit(gagY + n3 * slope);
		Vector3 skin = gagO + gagX * p.x + gagZ * p.y + n3 * (slope * (h - HeadCut)) + gagY * h;
		at = skin + outward * (thick - 0.001f + gagLift - gagBite * (1f - open));
		half = new Vector2(wide, thick);
		fold = gagFolds * Mathf.Lerp(0.6f, 1f, open);

		if (GagDown == null) return;
		float back = Mathf.Abs(2f * i / GagSteps - 1f);   // 0 in front, 1 at the knot
		float k = GagDown(gagTrail * back);
		if (k <= 0f) return;
		float turn = Smooth(Mathf.Clamp01(k));
		Vector3 to = Neck(hangAt[i]), face = NeckDir(hangOut[i]);
		Vector3 along = NeckDir(hangAt[Mathf.Min(i + 1, GagSteps)] - hangAt[Mathf.Max(i - 1, 0)]);
		// Out past her lips and over her chin on the way, not through them.
		float swing = gagClear * (1f - back) * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(k), 0.6f));
		at = Vector3.Lerp(at, to, k) + Unit(Vector3.Lerp(gagZ, neckZ, k)) * swing;
		outward = Unit(Vector3.Lerp(outward, face, turn));
		across = Unit(Vector3.Lerp(across, Unit(Vector3.Cross(along, face)), turn));
		across = Unit(across - outward * Vector3.Dot(across, outward));
		// Limp now, so it bunches here and there. It keeps the crease where she bit it.
		float bitten = Mathf.Exp(-hangAt[i].x * hangAt[i].x / 0.0004f) * (1f - back);
		float limp = gagLimpWidth * (0.5f + 0.045f * Mathf.Sin(i * 0.23f + 1f) + 0.02f * Mathf.Sin(i * 0.61f));
		half = Vector2.Lerp(half, new Vector2(Mathf.Lerp(limp, 0.011f, Mathf.Max(bitten, back * back * back)), 0.0045f), turn);
	}

	Vector3 Neck(Vector3 p) => neckO + NeckDir(p);
	Vector3 NeckDir(Vector3 d) => neckX * d.x + neckY * d.y + neckZ * d.z;

	/// <summary>A cleave gag: a folded cloth pulled back between her teeth. Narrow and bunched up where
	/// she bites it, opening out flat over her cheeks, climbing a little to the back of her head, and
	/// knotted there with its two ends hanging.</summary>
	void BuildGag(Buf B)
	{
		ClothBegin();
		for (int i = 0; i <= GagSteps; i++)
		{
			GagStep(i, out Vector3 at, out Vector3 outward, out Vector3 across, out Vector2 half, out float fold);
			ClothAdd(at, outward, across, half.x, half.y, fold);
		}
		Cloth(B);

		// The knot at the back of her head: a lump of cloth with a strap of it wrapped over.
		Vector3 hx = gagX, hy = gagY, hz = gagZ;
		Vector2 b2 = gagRing.p[0];
		Vector3 back = Unit(-hz - hy * BackSlope);
		Vector3 up = Unit(hy - hz * BackSlope);
		float kh = gagHeight + gagRise;
		Vector3 knot = gagO + hx * b2.x + hz * b2.y - hz * (BackSlope * (kh - HeadCut)) + hy * kh
			+ back * (gagLift + gagThickness + 0.008f);
		float down = GagDown != null ? Mathf.Clamp01(GagDown(gagTrail)) : 0f;
		if (down > 0f)
		{
			// Down to her nape with the rest of it.
			float turn = Smooth(down);
			Vector3 nape = NeckDir(hangOut[0]);
			knot = Vector3.Lerp(knot, Neck(hangAt[0]) + nape * 0.012f, down);
			hx = Unit(Vector3.Lerp(hx, neckX, turn));
			hz = Unit(Vector3.Lerp(hz, -nape, turn));
			back = Unit(Vector3.Lerp(back, nape, turn));
			back = Unit(back - hx * Vector3.Dot(back, hx));
			up = Vector3.Cross(hx, back);
		}
		const float lumpWide = 0.017f, lumpHigh = 0.0115f, lumpDeep = 0.0105f;
		ClothBegin();
		for (int i = 0; i <= 10; i++)
		{
			float x = -Mathf.Cos((float)i / 10f * Mathf.PI);
			float s = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x * 0.9f));
			ClothAdd(knot + hx * (x * lumpWide), back, up, lumpHigh * s, lumpDeep * s, gagFolds);
		}
		Cloth(B);
		ClothBegin();
		for (int i = 0; i <= 16; i++)
		{
			float a = (float)i / 16f * Mathf.PI * 2f;
			Vector3 around = back * Mathf.Cos(a) + up * Mathf.Sin(a);
			ClothAdd(knot + back * (Mathf.Cos(a) * (lumpDeep + 0.0015f)) + up * (Mathf.Sin(a) * (lumpHigh + 0.0015f)),
				around, hx, 0.0065f, 0.0025f, 0f);
		}
		Cloth(B);

		ClothEnd(B, knot, hx, hz, gagTail);
		ClothEnd(B, knot, -hx, hz, gagTail * 0.85f);
	}

	/// <summary>One loose end of the gag: out of the side of the knot, clear of her ponytail, then
	/// hanging, opening out as it goes.</summary>
	void ClothEnd(Buf B, Vector3 knot, Vector3 side, Vector3 hz, float len)
	{
		// Down, but never through her head when she's lying on it.
		Vector3 down = Vector3.down - hz * Mathf.Max(0f, Vector3.Dot(Vector3.down, hz));
		if (down.sqrMagnitude < 0.05f) down = Vector3.Cross(side, hz);
		down.Normalize();
		Vector3 from = Unit(side + down * 0.45f), to = Unit(side * 0.3f + down);
		const int n = 12;
		Vector3 p = knot + side * 0.008f;
		ClothBegin();
		for (int i = 0; i <= n; i++)
		{
			float f = (float)i / n;
			Vector3 d = Unit(Vector3.Lerp(from, to, Smooth(f)));
			if (i > 0) p += d * (len / n);
			Vector3 outward = Vector3.ProjectOnPlane(-hz, d);
			outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : AnyPerp(d);
			float wide = Mathf.Lerp(0.0045f, gagWidth * 0.4f, Smooth(Mathf.Min(1f, f * 1.5f)));
			ClothAdd(p + outward * (0.003f * Mathf.Sin(f * 5f)), outward, Vector3.Cross(d, outward), wide,
				Mathf.Lerp(0.0035f, 0.0022f, f), gagFolds);
		}
		Cloth(B);
	}

	void ClothBegin()
	{
		pts.Clear(); clothOut.Clear(); clothWide.Clear(); clothHalf.Clear(); clothFold.Clear();
	}

	void ClothAdd(Vector3 centre, Vector3 outward, Vector3 across, float halfWidth, float halfThick, float fold)
	{
		pts.Add(centre);
		clothOut.Add(outward);
		clothWide.Add(across);
		clothHalf.Add(new Vector2(halfWidth, halfThick));
		clothFold.Add(fold);
	}

	const int ClothSides = 22;

	/// <summary>A strip of cloth through the points added: flat, with rounded edges, and shallow folds
	/// running along its outer face. Not recorded for a drop: only the gag is cloth.</summary>
	void Cloth(Buf B)
	{
		int count = pts.Count, ring = ClothSides + 1, first = B.verts.Count;
		if (count < 2) return;
		B.topo.Add(-count);   // minus: a strip has its own number of sides
		float along = 0f;
		for (int i = 0; i < count; i++)
		{
			Vector3 T = pts[Mathf.Min(i + 1, count - 1)] - pts[Mathf.Max(i - 1, 0)];
			if (i > 0) along += (pts[i] - pts[i - 1]).magnitude;
			Vector3 face = clothOut[i], across = clothWide[i];
			if (Vector3.Dot(Vector3.Cross(T, face), across) < 0f) across = -across;
			Vector2 half = clothHalf[i];
			// Round where it's bunched, flat where it's open.
			float e = Mathf.Lerp(1f, 0.7f, Mathf.Clamp01((half.x / Mathf.Max(1e-5f, half.y) - 1f) * 0.5f));
			for (int j = 0; j <= ClothSides; j++)
			{
				float a = (float)(j % ClothSides) / ClothSides * Mathf.PI * 2f;
				float c = Mathf.Cos(a), s = Mathf.Sin(a);
				float x = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e), y = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e);
				float fold = c > 0f ? clothFold[i] * (1f - x * x) * Mathf.Cos(x * 8.5f + 1.2f * Mathf.Sin(along * 35f)) : 0f;
				B.verts.Add(pts[i] + across * (x * half.x) + face * (y * half.y + fold));
				B.norms.Add(face);
				B.uvs.Add(new Vector2(along / 0.06f, (float)j / ClothSides));
			}
		}
		for (int i = 0; i < count; i++)
			for (int j = 0; j <= ClothSides; j++)
			{
				int k = j % ClothSides;
				Vector3 dj = B.verts[first + i * ring + (k + 1) % ClothSides]
					- B.verts[first + i * ring + (k + ClothSides - 1) % ClothSides];
				Vector3 di = B.verts[first + Mathf.Min(i + 1, count - 1) * ring + k]
					- B.verts[first + Mathf.Max(i - 1, 0) * ring + k];
				Vector3 n = Vector3.Cross(dj, di);
				if (n.sqrMagnitude > 1e-20f) B.norms[first + i * ring + j] = n / n.magnitude;
			}
		Skin(B, first, count, ClothSides);
		Cap(B, pts[0], Unit(pts[0] - pts[1]), first, ClothSides, false);
		Cap(B, pts[count - 1], Unit(pts[count - 1] - pts[count - 2]), first + (count - 1) * ring, ClothSides, true);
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

		Skin(B, baseIndex, count, sd);
		Cap(B, line[0], Unit(line[0] - line[1]), baseIndex, sd, false);
		Cap(B, line[count - 1], Unit(line[count - 1] - line[count - 2]), baseIndex + (count - 1) * ring, sd, true);
	}

	/// <summary>Triangles over `count` rings of `sd` sides, the first ring's vertices at `first`.</summary>
	static void Skin(Buf B, int first, int count, int sd)
	{
		int ring = sd + 1;
		for (int i = 0; i < count - 1; i++)
		{
			int r0 = first + i * ring, r1 = r0 + ring;
			for (int j = 0; j < sd; j++)
			{
				int v00 = r0 + j, v01 = r0 + j + 1, v10 = r1 + j, v11 = r1 + j + 1;
				B.tris.Add(v00); B.tris.Add(v11); B.tris.Add(v10);
				B.tris.Add(v00); B.tris.Add(v01); B.tris.Add(v11);
			}
		}
	}

	/// <summary>Closes an end: a centre vertex and a fan, facing out of it.</summary>
	static void Cap(Buf B, Vector3 centre, Vector3 outward, int ring, int sd, bool far)
	{
		int c = B.verts.Count;
		if (outward.sqrMagnitude < 0.5f) outward = Vector3.up;   // no length to it yet
		B.verts.Add(centre); B.norms.Add(outward); B.uvs.Add(Vector2.zero);
		for (int j = 0; j < sd; j++)
		{
			B.tris.Add(c);
			B.tris.Add(far ? ring + j : ring + j + 1);
			B.tris.Add(far ? ring + j + 1 : ring + j);
		}
	}

	static Vector3 Unit(Vector3 v) => v.sqrMagnitude > 1e-14f ? v.normalized : Vector3.zero;

	static Vector2 Unit2(Vector2 v, Vector2 otherwise)
	{
		float m = v.magnitude;
		return m > 1e-6f ? v / m : otherwise;
	}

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
		fromRest.Clear();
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

	Material Fallback()
	{
		if (fallback != null) return fallback;
		Shader sh = Shader.Find("Universal Render Pipeline/Lit");
		if (sh == null) sh = Shader.Find("Standard");
		fallback = new Material(sh) { color = new Color(0.886f, 0.812f, 0.627f) };
		return fallback;
	}
}
