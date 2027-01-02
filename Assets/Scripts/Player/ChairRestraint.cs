using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chair restraint: player is tied to a chair. Can rotate in place (via
/// physical hop-turns) and hop forward. Default restraint for L1-L3.
///
/// ROTATION DESIGN
/// ---------------
/// Each A/D press fires a TURN-HOP: a single physics impulse with three
/// components applied simultaneously --
///   - Vertical (up): lifts the chair off the floor
///   - Lateral (body-relative right * direction): scoots toward the side pressed
///   - Angular torque (Y-axis * direction): twists the chair
///
/// Position AND yaw are both genuinely physics-driven. Yaw is NOT clamped to
/// a target -- the angular velocity decays via Rigidbody angular drag.
/// Heading drifts hop-to-hop, exactly like a real bound person on a chair
/// who can never quite pivot to a clean angle.
///
/// TAP-ONLY: one impulse per key DOWN. No hold-to-repeat. The cycle ends as
/// soon as the impulse is applied -- there's no busy window. The next press
/// can fire as soon as the player chooses, gated only on IsGrounded so a
/// chair mid-air doesn't gain free torque.
///
/// This relies on the player Rigidbody having FreezeRotation X set (or
/// equivalent constraint). Y rotation is needed for turn-hop torque, and
/// Z rotation is needed for the rocking verb (Shift+A/D) to tip the chair.
/// Only X rotation should be frozen — without that, torque could tumble
/// the chair forward/backward in ways that don't model a bound person on
/// a chair. If you start to see chair-wobble in playtest (especially
/// pitching forward/backward), that's the symptom — check the Rigidbody
/// Constraints in the inspector and confirm only X is frozen.
///
/// TUNING NOTES
/// ------------
/// Three knobs are coupled and should be tuned in this order:
///   1. turnVerticalImpulse: dial up until the chair clearly leaves the floor
///      on a press. This is what makes it read as a hop, not a torque-pivot.
///   2. turnAngularImpulse: dial until a tap rotates ~20-30° before angular
///      drag settles it. Direction-of-impulse and degrees-actually-traveled
///      are decoupled now; you tune for "feels right" not "exact angle."
///   3. turnLateralImpulse: subtle. Tap and watch -- if the chair scoots
///      sideways too obviously, lower it. If it only spins in place with
///      no body translation, raise it. Small values (0.3-0.8).
///
/// Rigidbody.angularDrag is the secret fourth knob. If turns over-rotate
/// (chair keeps spinning past intent), increase angularDrag on the Player
/// Rigidbody. If turns feel sluggish/locked, decrease it. Try the inspector
/// value 5-15 range. (Linear drag on the Rigidbody is independent and
/// affects how fast the chair stops sliding.)
///
/// ROCKING DESIGN (Shift+A/D)
/// --------------------------
/// Rocking is a SECOND lateral verb, deliberately distinct from turn-hop:
///   - PURE lateral impulse, NO vertical. Chair stays on the floor and
///     pivots on its edge. Differentiates audibly and visually from a hop.
///   - PURE angular impulse around Z-axis (body-relative forward). Rotates
///     the chair toward the side pressed — that's what "rocking" is:
///     leaning the chair toward one set of legs.
///   - No A/D direction-of-input drift on the heading: rocking is a
///     side-to-side commitment, not a steering tool.
///
/// Rocking is GATED via the rockingEnabled flag, default OFF. Per the
/// v0 design (Day 37), chair-tipping is L6's canonical debut mechanic —
/// it does not appear on L1-L3. The gate also keeps L1-L3 from
/// softlocking on a tip the level has no recovery path for (the
/// stand-up verb is parked for L7 per ideas.md). When rockingEnabled
/// is false, Shift+A/D falls through to the regular turn-hop (same as
/// bare A/D) and the "Rock" hint is omitted from ControlHints.
///
/// Amplitude is RHYTHM-BASED, not magnitude-based. Each rock adds to the
/// Rigidbody's existing angularVelocity rather than overwriting it. If the
/// player times Shift+A → Shift+D → Shift+A in rhythm with the chair's
/// natural rock-back cadence, the angular velocity accumulates and the
/// chair tips further on each successive rock. Off-rhythm input fights
/// the existing velocity and damps the amplitude. The Rigidbody's
/// angularDrag is what creates the natural cadence — high drag = fast
/// settle, requires fast rhythm; low drag = slow settle, more forgiving.
///
/// Tip detection: a side-marker child GameObject on the chair has a
/// ChairTipMarker component. When that marker collides with the ground
/// (or any tip-surface layer), it calls back into ChairRestraint, which
/// triggers the chair-break sequence: zero velocity, hand off bonds to
/// FloorRestraint, SetRestraint to the floor instance.
///
/// BOND-STATE
/// ----------
/// Default ChairRestraint instances should be configured with
/// BoundLimbs = Wrists | Ankles | AnkledToChair — Cassie's wrists are
/// tied behind the chair back, her ankles are bound to each other, AND
/// her ankles are anchored to the chair legs. This is canon for L1-L3.
///
/// The Ankles / AnkledToChair distinction matters: Ankles alone means
/// her legs are bound together (mermaid-kick — reduced force, not zero),
/// while AnkledToChair means her legs are also anchored to the chair
/// (kick is fully suppressed because the legs are furniture). The L6
/// design uses the gap between these states: she clears AnkledToChair
/// first, regains mermaid-kick, kicks the wall to tip backward.
///
/// Knees and hogtie are ADDITIVE runtime escalations, not part of the
/// chair default. The L6 failure-loop pattern is the model: a base
/// restraint state plus runtime AddBondState calls to escalate within
/// a level. Knees specifically is the leading candidate for "mermaid
/// kick disabler" — see BoundLimbs.cs and ideas.md.
///
/// Bond effects:
///   - Elbows: GetMovementModifier 0.65 (hops, scoots; the rock uses elbowsRockModifier), GetStruggleModifier 0.5
///     (L6 failure-loop adds this to model tighter re-binding)
///   - AnkledToChair: GetKickModifier 0 (legs are furniture)
///   - Ankles without AnkledToChair: GetKickModifier 0.7 (mermaid-kick;
///     reduced force, used to topple the L6 lamp off the nightstand.
///     Was 0.4 through Day 43; bumped Day 44 — 0.4 was too weak to
///     reliably clear the topple threshold)
///   - Ankles + Knees: GetKickModifier 0.6 (knees-bound reduces hip
///     leverage, mermaid-kick is weaker but still viable). L6 failure-
///     loop escalation — separate from "untie time" which is a
///     struggle-modifier concern, not a kick concern.
/// </summary>
public class ChairRestraint : RestraintBase
{
	[Header("Forward Hop (W)")]
	[Tooltip("Impulse applied along (forward + up) when the player presses W. " +
		"Existing forward-hop verb, unchanged.")]
	[SerializeField] private float hopForce = 3f;

	[Header("Back Scoot (S, hold)")]
	[Tooltip("How far the chair travels per back-scoot cycle. Smaller than the " +
		"forward hop's effective distance: backing up with bound legs is a " +
		"foot-push shimmy, not a lunge. The chair-back prevents the lunge " +
		"motion that drives the forward hop, so backward motion is patient " +
		"and small-magnitude. 0.15 is a starting point — tune for feel.")]
	[SerializeField] private float backScootDistance = 0.15f;

	[Tooltip("Duration of the push phase. Foot pushes off the floor, chair " +
		"shimmies back.")]
	[SerializeField] private float backScootLungeDuration = 0.25f;

	[Tooltip("Duration of the settle phase between scoots. Chair re-centers " +
		"under Cassie's weight before the next push.")]
	[SerializeField] private float backScootSettleDuration = 0.35f;

	[Tooltip("Pause between back-to-back cycles when S is held. Preserves the " +
		"discrete-rep cadence — without it, hold-S reads as smooth gliding " +
		"instead of shimmying.")]
	[SerializeField] private float backScootInterCycleDelay = 0.08f;

	[Tooltip("Day 267 (Jack): before the chair moves she sets her feet on the floor in front of her and " +
		"braces, for this long (s). It comes out of the settle, so a scoot still takes as long as it did.")]
	[SerializeField] private float backScootBrace = 0.22f;

	[Tooltip("Day 267 (Jack): once he's caught her, her ankles are tied to the chair's leg as well, and all " +
		"she can do is push against the floor little by little. How far one of those pushes gets her (m, " +
		"before her elbows slow her down). Day 268: one push takes her as long as a whole free scoot. At two " +
		"in that time it ran together (\"about 2x too fast\"), and at 0.04 it was \"barely anything\". 0.06 was too " +
		"slow overall, so it's 2.1 times as far as it was (Jack): a touch faster than the first version.")]
	[SerializeField] private float tiedPushDistance = 0.084f;

	[Tooltip("Plays on each back-scoot push, one picked at random (never the " +
		"same one twice in a row). Wooden scuff/creak, chair legs against the " +
		"floor. Optional — safe to leave empty.")]
	[SerializeField] private AudioClip[] backScootClips;
	private int lastBackScootClip = -1;

	[Header("Turn-Hop (A / D)")]
	[Tooltip("Vertical impulse component. Lifts the chair off the floor on " +
		"each tap so the rotation doesn't read as a slide. Tune this first.")]
	[SerializeField] private float turnVerticalImpulse = 2.0f;

	[Tooltip("Lateral impulse component, body-relative. Scoots toward the " +
		"side pressed (A = -right, D = +right). Subtle. 0.3-0.8 range.")]
	[SerializeField] private float turnLateralImpulse = 0.5f;

	[Tooltip("Angular impulse around Y-axis, scaled by direction. Higher = " +
		"more rotation per tap. Final angle traveled depends on this AND on " +
		"the Rigidbody's angularDrag. Tune by feel.")]
	[SerializeField] private float turnAngularImpulse = 0.2f;

	[Header("Rocking (Shift + A / D)")]
	[Tooltip("Master gate for the rocking verb. Default OFF — rocking is the " +
		"canonical L6 debut mechanic, and tipping has no recovery path in v0 " +
		"(no stand-up verb yet, parked for L7). On levels where the chair " +
		"shouldn't break (L1-L3), leave this false: Shift+A/D becomes a no-op " +
		"and the verb doesn't appear in ControlHints. Flip true on L6's " +
		"ChairRestraint instance, where floorRestraintOnBreak is also wired. " +
		"Disabling here also keeps L1-L3 from softlocking on a tip the level " +
		"has no solve path for.")]
	[SerializeField] private bool rockingEnabled = false;

	[Tooltip("Lateral impulse component, body-relative. Pure horizontal — NO " +
		"vertical lift, which is what differentiates rocking from turn-hop. " +
		"The chair pivots on its edge rather than hopping off the floor.")]
	[SerializeField] private float rockLateralImpulse = 1.5f;

	[Tooltip("Angular impulse around the body-relative FORWARD axis (Z), " +
		"scaled by direction. This is what tilts the chair side-to-side — " +
		"leaning toward the set of legs on the input side. Accumulates with " +
		"existing angular velocity (rhythm-based amplitude), so timing the " +
		"rocks in sync with the chair's natural rock-back cadence builds " +
		"toward a tip. Off-rhythm input damps the amplitude.")]
	[SerializeField] private float rockAngularImpulse = 0.6f;
	[Tooltip("Day 258: rock impulses are multiplied by this when her elbows are tied. Jack's rule: the more " +
		"she's tied, the more restricted she is, but a tip must stay possible. 0.65 (the hop modifier) made " +
		"tipping impossible; 1 felt no harder than untied. Lower = harder. Tune by feel. Day 261: 0.8 was " +
		"tuned while the stuck-leaning net was finishing near-tips for her; without it 0.8 was too hard, " +
		"and Jack set 0.9.")]
	[SerializeField] private float elbowsRockModifier = 0.9f;

	[Tooltip("Day 252: a push the SAME way she's already leaning only lands within this many " +
		"degrees of upright. Past it her weight is on those two legs and there's nothing to " +
		"push from, so mashing one direction can't stack torque. Pushes back toward centre " +
		"always land. Tipping takes pumping with the sway: push as she swings through upright.")]
	[SerializeField] private float rockPushWindow = 10f;

	[Tooltip("Day 256 (Jack): how high her centre of mass sits above the floor, in metres. " +
		"0 = the middle of her box (0.5 m on the 1 m box), the honest weight of a woman tied " +
		"to a chair. Higher = more top-heavy: she goes over at a smaller lean and lands harder. " +
		"Lower = steadier and softer. Day 255 lowered it to 0.25 to keep the old cube's 45° " +
		"lean, and she read as bottom-heavy and eased over instead of crashing.")]
	[SerializeField] private float centreOfMassHeight = 0f;

	[Tooltip("Day 255: give her the old 1 m cube's resistance to spinning (inertia), whatever " +
		"size the collider is fitted to. Same mass either way, but physics treats a narrow box " +
		"as about 3x easier to turn, so turn-hops spun ~90° and pushes flung her. The turn, hop " +
		"and rock impulses were all tuned on the cube.")]
	[SerializeField] private bool keepCubeInertia = true;

	[Tooltip("Plays on each rock tap. Wooden creak under load, chair-legs " +
		"scuffing the floor. Optional — safe to leave empty.")]
	[SerializeField] private AudioClip rockClip;

	[Header("Chair Tip Detection")]
	[Tooltip("Reference to the FloorRestraint component pre-placed on the " +
		"player GameObject. On chair-break, this component's BoundLimbs is " +
		"configured with the carried bond state (current BoundLimbs minus " +
		"AnkledToChair) and SetRestraint hands control over. Inspector " +
		"tuning on the FloorRestraint instance is preserved. Leave empty " +
		"for levels where the chair shouldn't break (L1-L3 default). " +
		"Should be wired together with rockingEnabled=true (L6); leaving " +
		"one set and not the other is a misconfiguration. " +
		"The actual collision detection lives on ChairTipMarker components " +
		"on child GameObjects of the chair; they call back into this " +
		"restraint via OnSideMarkerHitGround.")]
	[SerializeField] private FloorRestraint floorRestraintOnBreak;

	[Tooltip("Plays once on chair-break. Wood snapping, rope-creak-release. " +
		"Optional but recommended — this is a big narrative beat.")]
	[SerializeField] private AudioClip chairBreakClip;

	[Header("Tip Without Breaking (Day 249, L7)")]
	[Tooltip("True = the L6 tip: the chair breaks, shards spawn, her ankles come free of " +
		"it and she crawls (FloorRestraint). False = the L7 tip: the chair stays whole and " +
		"she lands on her side still tied to it. She can't move or right herself (only " +
		"the guard can, via Upright), but her hands reach tools on the floor beside her. " +
		"Where she tips is the skill. VS_Demo sets this false.")]
	[SerializeField] private bool breakOnTip = true;

	[Tooltip("Noise added on each rock (0..1). Creaking chair legs. 0.06 matches a scoot.")]
	[SerializeField] private float rockNoise = 0.06f;

	[Tooltip("Noise added when the chair goes over (0..1). 1 = he hears it from anywhere " +
		"and comes, hurried. Except while he's off looking for a broom (Day 266).")]
	[SerializeField] private float tipNoise = 1f;

	[Tooltip("Plays once when the chair goes over without breaking: the crash of a chair " +
		"and a body hitting the floor. Optional. Not chairBreakClip, which is wood snapping.")]
	[SerializeField] private AudioClip tipClip;

	[Tooltip("Volume for tipClip.")]
	[SerializeField] private float tipVolume = 1f;

	[Tooltip("Day 249: leaned past this many degrees and stuck there (e.g. against a wall), " +
		"she counts as down after leanStuckSeconds. Stops the half-tipped limbo where she " +
		"can neither rock back nor reach the floor.")]
	[SerializeField] private float leanStuckAngle = 15f;

	[Tooltip("Day 249: seconds held past leanStuckAngle before she counts as down, while something " +
		"props her up (a wall, a table leg, the tabletop's edge).")]
	[SerializeField] private float leanStuckSeconds = 0.75f;

	[Tooltip("Day 261: in open floor, with nothing propping her, she only counts as stuck after this many " +
		"seconds still past leanStuckAngle. At the balance point she's nearly still for a moment, and " +
		"physics decides whether she goes over or rocks back. This is only for true limbo.")]
	[SerializeField] private float leanBalanceSeconds = 2f;

	[Tooltip("Day 261: when the stuck check puts her down, she falls over the way she was leaning in this " +
		"many seconds, slow off the brink and fast at the floor, instead of snapping flat in one frame. " +
		"The crash plays as she lands.")]
	[SerializeField] private float fallOverSeconds = 0.4f;

	[Tooltip("Day 251: she only counts as stuck while she's this still (rad/s). Propped on " +
		"the table or a wall she can stop at a shallow angle; mid-rock she's always moving, " +
		"so the lower angle can't fire on an ordinary rock.")]
	[SerializeField] private float leanStuckStill = 0.3f;

	[Tooltip("On her side, how far behind the chair her tied hands are, in metres. The " +
		"hand anchor sits on the chair's centre line, which stays well off the floor however " +
		"the chair lands, so a tipped grab measures along the floor from this point instead.")]
	[SerializeField] private float tippedHandsBehind = 0.45f;

	[Header("Tipped Wiggle (Day 254)")]
	[Tooltip("Day 254 (Jack): on her side she can heave her weight to shuffle a few cm, so " +
		"the last inches to a shard aren't a lottery. One heave per tap of the move layer " +
		"(LT + left stick / Shift + WASD), in that direction on screen. Metres per heave.")]
	[SerializeField] private float wiggleStep = 0.07f;
	[Tooltip("Seconds between heaves, so she can't skate.")]
	[SerializeField] private float wiggleCooldown = 0.6f;
	[Tooltip("How long one heave takes (s).")]
	[SerializeField] private float wiggleSeconds = 0.15f;
	[Tooltip("How far the chair rolls toward the heave and back (degrees). Her weight thrown.")]
	[SerializeField] private float wiggleRollDegrees = 6f;

	[Tooltip("Prefab spawned when the chair breaks. Should be a GameObject " +
		"with a ChairShard component (PointTool subclass), a collider, and " +
		"a Rigidbody. Spawned into the active scene at the chair's world " +
		"position with small random offsets and a brief upward impulse. " +
		"Per L6 §7 the guard does NOT clean these on failure — they persist " +
		"across attempts, which is why they're spawned into the scene root " +
		"rather than parented to the chair (which resets) or the player " +
		"(which moves). Leave empty on levels where the chair shouldn't " +
		"break (L1-L3 default); the spawn step is a guarded no-op without it.")]
	[SerializeField] private GameObject chairShardPrefab;

	[Tooltip("Number of shards to spawn on chair-break. 2-3 is the sweet spot: " +
		"enough that one is reliably reachable from any post-tip position, " +
		"few enough that they don't visually clutter the room across multiple " +
		"failed attempts (shards persist per §7). Default 3.")]
	[SerializeField] private int shardCount = 3;

	[Tooltip("Horizontal scatter radius for spawned shards, in world units. " +
		"Each shard's XZ position is offset by a random vector within this " +
		"radius from the chair's world position. Keeps the shards from " +
		"stacking on a single point and gives the player a small spread to " +
		"approach from any angle. 0.4 is a starting point — tune for feel.")]
	[SerializeField] private float shardScatterRadius = 0.4f;

	[Tooltip("Small upward impulse applied to each shard at spawn. Gives a " +
		"brief tumble (visual interest) and lets physics resolve any " +
		"collider overlap with the still-falling chair before the shards " +
		"settle. Too high and the shards fling across the room; 1.0-2.0 " +
		"feels right.")]
	[SerializeField] private float shardSpawnImpulse = 1.5f;

	[Tooltip("Vertical offset from the chair's world position when spawning " +
		"shards. Negative values spawn LOW (near the floor, next to the " +
		"player); zero or positive spawns at or above the chair's pivot, " +
		"which on a center-pivoted player cube reads as 'shards rain down " +
		"from where Cassie is sitting' — wrong fiction. Tune to put the " +
		"shards visibly on the floor next to her, not on top of her. " +
		"-0.4 is a starting point for a ~1-unit-tall player cube with " +
		"center pivot; adjust per scene.")]
	[SerializeField] private float shardSpawnYOffset = -0.4f;

	[Tooltip("Scale randomization range applied to each spawned shard. Each " +
		"axis is independently scaled by a value in this range, so shards " +
		"end up at visibly different sizes and proportions. Identical " +
		"rectangles read as 'three of the same object spawned'; varied " +
		"sizes read as 'pieces of something that broke.' Min should be " +
		"<1, max should be >1. Range 0.6-1.4 is a reasonable spread.")]
	[SerializeField] private Vector2 shardScaleRange = new Vector2(0.6f, 1.4f);

	[Header("Her body in it (Day 267)")]
	[Tooltip("Forward hop: she folds down and gathers herself for this long (s), then heaves. The chair leaves " +
		"the floor when she does, not when the key goes down. 0 = at once, as it was.")]
	[SerializeField] private float hopGather = 0.16f;
	[Tooltip("The same for a turn hop. Shorter: it's a smaller hop, and turning should stay quick.")]
	[SerializeField] private float turnGather = 0.1f;
	[Tooltip("How long a landing takes to go out of her (s). She can hop again before it has.")]
	[SerializeField] private float hopSettle = 0.45f;
	[Tooltip("On her side: she gathers herself for this long (s) before she heaves. Part of the Wiggle Cooldown.")]
	[SerializeField] private float wiggleGather = 0.14f;

	[Header("SFX (optional)")]
	[Tooltip("Plays on each turn-hop tap. Wooden creak, chair scuff, floor " +
		"thud. Optional -- safe to leave empty until SFX wiring pass.")]
	[SerializeField] private AudioClip turnHopClip;

	[Tooltip("Plays on each forward hop (W), at takeoff. Optional -- safe to leave empty.")]
	[SerializeField] private AudioClip forwardHopClip;

	[Tooltip("Plays when the chair touches down after a hop (turn or forward), one " +
		"picked at random, never the same twice in a row. If a hop never leaves " +
		"the floor it plays right away, so no hop is silent.")]
	[SerializeField] private AudioClip[] hopLandClips;
	[Tooltip("Landing volume for a turn hop (small hop). Forward hops land at 1.")]
	[SerializeField] private float turnHopLandVolume = 0.75f;
	[Tooltip("Seconds before touchdown that the landing sound starts. Covers the " +
		"delay between asking for a sound and hearing it. Thud late: raise it. " +
		"Thud early: lower it. Steps of 0.02. 0 = play on contact.")]
	[SerializeField] private float hopLandLead = 0.05f;
	private int lastHopLandClip = -1;
	private Coroutine hopLandRoutine;
	private bool hopAwaitingLanding;   // a hop is in the air and its thud has not played
	private bool hopLeftFloor;         // ...and it has actually left the floor
	private float hopLandVolume = 1f;


	[Header("Vertical Slice")]
	[Tooltip("VS_Demo: show Strike (H) in place of Kick (F) in the control hints.")]
	[SerializeField] private bool strikeReplacesKickHint = false;

	// Rotation, forward hop are impulse-fired and grounded-gated; no busy
	// window. Back-scoot is coroutine-based with a real lunge+settle cycle,
	// so it DOES set IsBusy true while active — other verbs (turn-hop, forward
	// hop, kick, rock) shouldn't fire mid-scoot, and a second scoot can't
	// start until the current one finishes (or its inter-cycle window opens).
	// Day 267: so does the moment she gathers herself before a hop.
	public override bool IsBusy => isBackScooting || gathering;

	private bool isBackScooting = false;
	private bool gathering = false;
	private Coroutine move;            // the scoot or hop she's in the middle of. A new one takes over from it
	private CassieChairDriver driver;  // null on the older levels, where she's a box and has nothing to act out

	// ---- What she's in the middle of (Day 267), for CassieChairDriver to act out ----

	/// <summary>Scoot = feet braced in front of her. Nudge = a scoot with her ankles tied to the chair's leg. Heave = on her side.</summary>
	public enum Act { None, Scoot, Nudge, Hop, Turn, Heave }
	/// <summary>She sets herself, the chair moves, she gets over it.</summary>
	public enum Part { Gather, Go, Settle }

	public Act Doing { get; private set; }
	public Part At { get; private set; }
	/// <summary>How far through this part she is, 0..1.</summary>
	public float Through => partTakes > 0f ? Mathf.Clamp01((Time.time - partFrom) / partTakes) : 1f;
	/// <summary>Seconds since this part began.</summary>
	public float Since => Time.time - partFrom;
	/// <summary>Which way she wants to go, along the floor (world).</summary>
	public Vector3 Way { get; private set; }
	/// <summary>Counts every part she's begun: a new number = something's just started.</summary>
	public int Begun { get; private set; }
	/// <summary>Her last push to rock the chair: when, and which way (-1 her left, 1 her right).</summary>
	public float RockedAt { get; private set; } = -99f;
	public float RockedTo { get; private set; }
	/// <summary>Her ankles are tied to the chair's leg, not only to each other.</summary>
	public bool TiedToLeg => (BoundLimbs & BoundLimbs.AnkledToChair) != 0;

	private float partFrom, partTakes;

	private void Begin(Act act, Part part, float takes, Vector3 way)
	{
		Doing = act;
		At = part;
		partFrom = Time.time;
		partTakes = takes;
		Way = way;
		Begun++;
	}

	private void StartMove(PlayerController player, IEnumerator next)
	{
		StopMove(player);
		move = player.StartCoroutine(next);
	}

	// Whatever she was doing on the floor, she's stopped doing it. Not for a move to call on itself.
	private void StopMove(PlayerController player)
	{
		if (move != null) player.StopCoroutine(move);
		move = null;
		isBackScooting = gathering = wiggling = false;
		if (Doing != Act.None) Begin(Act.None, Part.Settle, 0f, Vector3.zero);
	}

	// Set true once the tip event has fired and the handoff has begun. Prevents
	// double-fire from a second side-marker collision in the same frame (the
	// chair can land on a marker on either side; we only want to break once).
	private bool isBroken = false;

	// Day 249: on her side, still tied to the chair (breakOnTip false). No movement until
	// the guard rights her. uprightY / constraintsBeforeTip are what Upright restores.
	private bool isTipped = false;
	private float uprightY = float.NaN;
	private RigidbodyConstraints constraintsBeforeTip;
	private float lastWiggle = -10f;
	private bool wiggling;
	private float leanStuckSince = -1f;
	private bool fallingOver;   // Day 261: mid-FallOver; no input, and Tip waits for the landing
	private readonly HashSet<Collider> propping = new HashSet<Collider>();

	/// <summary>Day 249: down on her side, still tied to the chair.</summary>
	public bool IsTipped => isTipped;

	/// <summary>Day 249: where her tied hands meet the floor while she's on her side: behind
	/// the chair back, at floor level (Y is ignored by the reach check).</summary>
	public Vector3 TippedHandsPoint(PlayerController player) =>
		player.transform.position - player.transform.forward * tippedHandsBehind;

	public override void HandleMovementInput(PlayerController player)
	{
		if (isBroken) return;
		if (isTipped) { HandleTippedWiggle(player); return; }
		if (fallingOver) return;

		// Remember the seated height while she's sitting level, so Upright can put the
		// chair back on its feet wherever she went over.
		if (player.IsGrounded && Vector3.Dot(player.transform.up, Vector3.up) > 0.995f)
			uprightY = player.transform.position.y;

		// Day 249: propped against a wall, part-way over. Past the angle for long enough,
		// she's down: no limbo where she can't rock back and can't reach the floor.
		// Day 261: only quickly when something is propping her. At the balance point in open
		// floor she's nearly still too (the top of the swing), and this used to catch her
		// there and snap her flat (Jack, Dec 23: "a borderline comedy smash cut"). In the
		// open, physics decides; leanBalanceSeconds only covers true limbo.
		if (rockingEnabled && !breakOnTip)
		{
			float tilt = Vector3.Angle(player.transform.up, Vector3.up);
			if (tilt > leanStuckAngle && player.Rb.angularVelocity.magnitude < leanStuckStill)
			{
				if (leanStuckSince < 0f) leanStuckSince = Time.time;
				else
				{
					bool propped = IsPropped();
					if (Time.time - leanStuckSince >= (propped ? leanStuckSeconds : leanBalanceSeconds))
					{
						leanStuckSince = -1f;
						Debug.Log($"[ChairRestraint] Stuck leaning {tilt:F0}° " +
							$"({(propped ? "propped up" : "balanced in the open")}): she goes over.");
						player.StartCoroutine(FallOver(player));
						return;
					}
				}
			}
			else leanStuckSince = -1f;
		}

		// Day 202: with BondStruggle, the stick / WASD select bonds. The chair only
		// moves while the move layer is held (LT on pad, Shift on keyboard). Rocking
		// is not on the layer — Shift is taken — so rockingEnabled levels (L6) stay on
		// the legacy path until they opt in and rocking gets a new binding.
		BondStruggle bs = player.Struggle;
		if (bs != null)
		{
			HandleLayeredMovement(player, bs);
			return;
		}

		bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

		// Rocking takes priority over turn-hop on Shift+A/D. Check it first so
		// Shift+A doesn't also trigger a turn-hop in the same frame.
		// Gated on rockingEnabled — when disabled (L1-L3 default), Shift+A/D
		// falls through to the turn-hop block below, same as a bare A/D press.
		if (shiftHeld && rockingEnabled)
		{
			if (Input.GetKeyDown(KeyCode.A) && player.IsGrounded)
			{
				ApplyRock(player, -1f);
				return;
			}
			if (Input.GetKeyDown(KeyCode.D) && player.IsGrounded)
			{
				ApplyRock(player, +1f);
				return;
			}
		}

		// Turn taps: A or D, single press, gated on grounded.
		if (Input.GetKeyDown(KeyCode.A) && player.IsGrounded)
		{
			ApplyTurnHop(player, -1f);
		}
		else if (Input.GetKeyDown(KeyCode.D) && player.IsGrounded)
		{
			ApplyTurnHop(player, +1f);
		}

		// Forward hop: W, single press, gated on grounded.
		if (Input.GetKeyDown(KeyCode.W) && player.IsGrounded)
		{
			ForwardHop(player);
		}

		// Back scoot: S, hold-to-repeat with discrete-cycle cadence (mirrors
		// FloorRestraint's Inch pattern). Gated on grounded and not-already-
		// scooting. Hold-S chains cycles automatically at the end of each
		// MoveCycle iteration; this block only kicks off the first one.
		//
		// Shift-gated: if Shift is held we're in rocking-mode input space, so
		// S should NOT fire scoot. Rocking is an instant impulse (no busy
		// window), so checking player.IsBusy isn't sufficient — between rocks
		// IsBusy is false but the player is still committed to rocking input.
		// Explicit shift check matches the asymmetry the turn-hop block has
		// with rocking (shift+A/D is rocking; bare A/D is turn-hop).
		if (!shiftHeld && Input.GetKey(KeyCode.S) && player.IsGrounded && !player.IsBusy)
		{
			StartMove(player, BackScootCycle(player));
		}
	}

	/// <summary>
	/// Day 202 move layer. Same verbs, same physics, different trigger: taps come
	/// from BondStruggle (stick zone entered while LT / Shift held). Every hop is
	/// noise — two quick hops draw a call-out, any hop while he's watching is a catch.
	/// </summary>
	private void HandleLayeredMovement(PlayerController player, BondStruggle bs)
	{
		// Day 253 (Jack): once every bond is off she's out of the chair in the fiction,
		// so the chair stops hopping, scooting and rocking.
		if (bs.Ending) return;

		// Day 249: rocking is its own gesture (right stick / arrows), not on the move layer.
		if (gathering) return;   // Day 267: she's about to heave
		if (rockingEnabled && bs.RockTap != 0 && player.IsGrounded && !bs.InDuel)
		{
			StopMove(player);
			if (ApplyRock(player, bs.RockTap)) bs.AddNoise(rockNoise);
			return;
		}

		if (!bs.MoveLayerHeld || !player.IsGrounded) return;

		if (bs.MoveLeftTap) StartMove(player, HopCycle(player, Act.Turn, -1f));
		else if (bs.MoveRightTap) StartMove(player, HopCycle(player, Act.Turn, +1f));
		else if (bs.MoveForwardTap) StartMove(player, HopCycle(player, Act.Hop, 0f));
		else if (bs.MoveBackHeld && !player.IsBusy) StartMove(player, BackScootCycle(player));
	}

	/// <summary>
	/// Day 267 (Jack): "she wants to hop the chair forwards, but she's tied to it. She gathers herself and heaves her
	/// weight up and forwards." So the gather comes first, and the impulse (the same one as before) comes with the heave.
	/// </summary>
	private IEnumerator HopCycle(PlayerController player, Act act, float side)
	{
		Vector3 way = act == Act.Hop ? player.transform.forward : player.transform.right * side;
		float gather = driver == null ? 0f : act == Act.Hop ? hopGather : turnGather;
		if (gather > 0f)
		{
			gathering = true;
			Begin(act, Part.Gather, gather, way);
			yield return new WaitForSeconds(gather);
			gathering = false;
			if (Over(player) || isTipped || fallingOver || !player.IsGrounded) { Begin(Act.None, Part.Settle, 0f, way); yield break; }
		}

		Begin(act, Part.Go, 0f, way);
		Grunt(player, act == Act.Hop);
		if (act == Act.Hop) ForwardHop(player); else ApplyTurnHop(player, side);
		if (player.Struggle != null) player.Struggle.AddNoise(player.Struggle.noisePerHop);

		// Until she's down again. The first step or two she's still on the floor, on her way up.
		WaitForFixedUpdate step = new WaitForFixedUpdate();
		bool up = false;
		for (float t = 0f; t < 1.5f; t += Time.fixedDeltaTime)
		{
			yield return step;
			if (!player.IsGrounded) up = true;
			else if (up || t > 0.15f) break;
		}

		Begin(act, Part.Settle, hopSettle, way);
		yield return new WaitForSeconds(hopSettle);
		Begin(Act.None, Part.Settle, 0f, way);
	}

	// Day 268 (Jack): you hear what every one of these costs her.
	private static void Grunt(PlayerController player, bool big)
	{
		if (player.Struggle != null) player.Struggle.Effort(big);
	}

	// He's got her, or she's out. What she was gathering herself for doesn't happen, and what's held down goes stale.
	private static bool Over(PlayerController player) =>
		!player.isActiveAndEnabled || (player.Struggle != null && player.Struggle.Ending);

	// Hold-to-repeat check for the back-scoot chain, on whichever input path is live.
	private bool BackScootStillHeld(PlayerController player)
	{
		if (Over(player)) return false;
		BondStruggle bs = player.Struggle;
		if (bs != null) return !bs.Ending && bs.MoveLayerHeld && bs.MoveBackHeld;
		bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
		return !shiftHeld && Input.GetKey(KeyCode.S);
	}

	/// <summary>
	/// Apply a single turn-hop impulse. All three components fire on the
	/// same frame -- the chair lifts, scoots laterally, and spins angularly
	/// as one event. No coroutine, no busy window: physics owns the rest of
	/// the cycle (gravity lands the chair, angular drag settles the spin,
	/// linear drag settles the lateral slide).
	/// </summary>
	private void ApplyTurnHop(PlayerController player, float direction)
	{
		// Linear: vertical lift + body-relative lateral kick.
		// transform.right rotates with the chair so "left" and "right" follow
		// the chair's facing, which is what you want -- A always kicks toward
		// her left shoulder regardless of which way she's facing the world.
		float mod = GetMovementModifier();
		Vector3 lateral = player.transform.right * direction * turnLateralImpulse * mod;
		Vector3 vertical = Vector3.up * turnVerticalImpulse * mod;
		player.Rb.AddForce(lateral + vertical, ForceMode.Impulse);

		// Angular: Y-axis torque, signed by input direction. Rigidbody's
		// angularDrag setting decays the angular velocity over time -- that's
		// the natural-feeling settle. We apply this as ForceMode.Impulse on
		// AddTorque so the units match AddForce above (instantaneous kick,
		// not continuous force).
		Vector3 torque = Vector3.up * direction * turnAngularImpulse * mod;
		player.Rb.AddTorque(torque, ForceMode.Impulse);

		if (AudioManager.Instance != null && turnHopClip != null)
		{
			AudioManager.Instance.PlaySFX(turnHopClip, 1f, Random.Range(0.95f, 1.05f));
		}

		StartHopLanding(player, turnHopLandVolume);
	}

	/// <summary>
	/// Apply a single rocking impulse. Pure lateral + pure Z-axis angular,
	/// no vertical lift. The chair stays on the floor and pivots toward the
	/// side pressed. Angular impulse ADDS to existing angularVelocity rather
	/// than overwriting it — that's the rhythm-based amplitude mechanic. Time
	/// rocks with the chair's natural rock-back cadence (governed by the
	/// Rigidbody's angularDrag), and amplitude builds toward a tip.
	///
	/// Z-axis as the rock axis: in player-local space, +Z is forward and the
	/// chair "leans toward the legs on the input side" is a rotation around
	/// that axis. Using transform.forward keeps the rock direction body-relative,
	/// so a rotated chair still rocks in a way that feels right (left-shoulder
	/// dip on Shift+A regardless of which direction the chair is facing).
	/// </summary>
	private bool ApplyRock(PlayerController player, float direction)
	{
		// Day 252: no push off legs that are already in the air. Signed lean: + = toward her right.
		Transform t = player.transform;
		Vector3 flatFwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
		Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);
		float lean = Vector3.Dot(Vector3.ProjectOnPlane(t.up, Vector3.up), flatRight);   // sin(tilt), signed
		float tilt = Vector3.Angle(t.up, Vector3.up);
		if (tilt > rockPushWindow && Mathf.Sign(lean) == Mathf.Sign(direction))
		{
			Debug.Log($"[ChairRestraint] Rock {(direction > 0 ? "right" : "left")} ignored: already leaning that way ({tilt:F0}°).");
			return false;
		}

		// Day 258: tied elbows make the rock harder but not impossible. It has its own modifier:
		// the hops' 0.65 put a tip out of reach once her elbows were tied.
		float mod = (BoundLimbs & BoundLimbs.Elbows) != 0 ? elbowsRockModifier : 1f;

		// Pure lateral, no vertical. Body-relative right * direction so Shift+A
		// pushes toward her left, Shift+D toward her right.
		Vector3 lateral = player.transform.right * direction * rockLateralImpulse * mod;
		player.Rb.AddForce(lateral, ForceMode.Impulse);

		// Angular: rotate around body-relative forward (Z), signed by direction.
		// AddTorque with ForceMode.Impulse ADDS to existing angular velocity, which
		// is what gives rocking its rhythm-based amplitude. We do NOT clamp or
		// overwrite — natural angular drag handles decay.
		Vector3 torque = player.transform.forward * -direction * rockAngularImpulse * mod;
		player.Rb.AddTorque(torque, ForceMode.Impulse);

		if (AudioManager.Instance != null && rockClip != null)
		{
			AudioManager.Instance.PlaySFX(rockClip, 1f, Random.Range(0.92f, 1.05f));
		}
		Grunt(player, Time.time - RockedAt < 1.5f);   // once it's going she puts her back into it
		RockedAt = Time.time;
		RockedTo = direction;
		return true;
	}

	/// <summary>
	/// Called by a ChairTipMarker child when it collides with the ground. This
	/// is the trigger that fires the chair-break sequence. Idempotent — second
	/// call (from the other side-marker landing in the same frame) is a no-op.
	///
	/// Sequence:
	///   1. Mark broken so HandleMovementInput stops accepting input.
	///   2. Zero linear and angular velocity so the player doesn't inherit
	///      the chair's tumbling momentum.
	///   3. Capture current yaw — FloorRestraint.OnEnter reads
	///      player.transform.eulerAngles.y, so the captured heading transfers
	///      automatically. We don't need to do anything special.
	///   4. Compute carried bonds: current BoundLimbs with AnkledToChair
	///      cleared. Everything else her body has on it (Wrists, Ankles,
	///      Elbows from a failure escalation, Knees from a future hogtie
	///      escalation) is preserved. This is the fix from today's design
	///      review — see BoundLimbs.cs invariant comment.
	///   5. Push the carried bonds into the pre-placed FloorRestraint
	///      instance, then SetRestraint to hand control over.
	/// </summary>
	public void OnSideMarkerHitGround(PlayerController player)
	{
		if (isBroken) return;

		// Defense in depth: rockingEnabled is the master gate for the entire
		// tip-and-break feature. The input path is already gated in
		// HandleMovementInput; gating the collision path here too means a
		// misconfigured scene (floorRestraintOnBreak wired but rockingEnabled
		// left false) can't accidentally break the chair via collision. The
		// LogWarning is loud on purpose: this branch firing means the scene
		// is misconfigured in a way the bug will eventually be blamed on
		// something else (see Day 37 NailProximityTrigger bug for the
		// motivating case).
		if (!rockingEnabled)
		{
			Debug.LogWarning("[ChairRestraint] Side marker hit ground but " +
				"rockingEnabled is false. Ignoring. If this fires, the scene " +
				"likely has floorRestraintOnBreak wired on a level that " +
				"shouldn't tip — clear that override or flip rockingEnabled.");
			return;
		}

		// Day 249: the L7 tip. The chair stays whole; she's down on her side.
		if (!breakOnTip)
		{
			Tip(player);
			return;
		}

		if (floorRestraintOnBreak == null)
		{
			Debug.LogWarning("[ChairRestraint] Side marker hit ground but no " +
				"floorRestraintOnBreak is configured. Tip-and-break disabled " +
				"on this restraint instance.");
			return;
		}

		isBroken = true;

		// Soft timer trigger (§6). Chair-tip crash is one of the two events that
		// can start the L6 timer; LampSmashTrigger is the other. StartTimer is
		// idempotent — if the lamp already smashed, this is a silent no-op (first-
		// occurrence-wins). Null-check guards L1–L3 where no LevelTimer exists.
		if (LevelTimer.Instance != null)
		{
			LevelTimer.Instance.StartTimer();
		}

		// Zero velocity so the floor-restraint starts from rest. The chair was
		// mid-tumble; we don't want that momentum carrying into the inch crawl.
		player.Rb.linearVelocity = Vector3.zero;
		player.Rb.angularVelocity = Vector3.zero;

		// Bond handoff: drop AnkledToChair, preserve everything else.
		BoundLimbs carriedBonds = this.BoundLimbs & ~BoundLimbs.AnkledToChair;
		floorRestraintOnBreak.SetBoundLimbs(carriedBonds);

		// Spawn chair shards (§7 persistence: scene-rooted, not parented to chair).
		// Each shard gets a small random XZ offset + slight +Y lift + upward impulse
		// for a brief tumble. Guarded on prefab presence so misconfigured scenes
		// (e.g. an early ChairRestraint instance whose shard wiring hasn't been done
		// yet) fail loudly without blocking the rest of the break sequence.
		if (chairShardPrefab != null)
		{
			SpawnChairShards(player.transform.position);
		}
		else
		{
			Debug.LogWarning("[ChairRestraint] Chair broke but no chairShardPrefab " +
				"is configured. Skipping shard spawn. The fast/chair-shard solve " +
				"path requires shards — if this level needs that path, wire the " +
				"prefab; if not (debug/test chair), this warning is expected.");
		}

		if (AudioManager.Instance != null && chairBreakClip != null)
		{
			AudioManager.Instance.PlaySFX(chairBreakClip, 1f, 1f);
		}

		Debug.Log($"[ChairRestraint] Chair broke. Handing off to FloorRestraint " +
			$"with BoundLimbs = {carriedBonds}");

		player.SetRestraint(floorRestraintOnBreak);
	}

	/// <summary>
	/// Reset the broken flag, allowing the chair to function as a restraint
	/// again. Called by FailureLoopController during the Chair-B swap path:
	/// when Cassie's chair broke this attempt but Chair B is available, we
	/// "un-break" the ChairRestraint and re-attach the player to it, with
	/// Chair B (the scene object) hidden to read as "the guard dragged it
	/// to center."
	///
	/// Does NOT respawn shards or reverse other side effects of Break() —
	/// per spec §7, chair shards persist across attempts (the guard doesn't
	/// clean furniture damage). This method only flips the internal flag
	/// so the restraint accepts new struggle/movement input.
	/// </summary>
	public void ResetBrokenState()
	{
		isBroken = false;
		Debug.Log("[ChairRestraint] Broken state reset. Restraint is active again.");
	}

	/// <summary>
	/// Spawn shardCount shards around the given world position. Each shard
	/// is positioned with a small random XZ offset within shardScatterRadius,
	/// lifted slightly above the floor, and given a small upward impulse for
	/// a brief tumble.
	///
	/// Shards are spawned UNPARENTED (scene root). This is deliberate:
	///   - Parented to chair: chair resets on failure, shards would vanish.
	///   - Parented to player: player moves, shards would follow.
	///   - Scene root: shards stay exactly where they landed across attempts,
	///     which is what §7 calls for ("guard does not clean chair shards").
	///
	/// Rigidbody is required on the prefab so the upward impulse + gravity
	/// settle pass works. If the prefab lacks one, the impulse silently
	/// fails and the shards spawn-and-rest at their initial Y — still
	/// functional, just less satisfying visually.
	/// </summary>
	private void SpawnChairShards(Vector3 originWorldPos)
	{
		for (int i = 0; i < shardCount; i++)
		{
			// Radial-outward placement on the unit circle (not insideUnitCircle):
			// guarantees each shard lands AT shardScatterRadius from the player,
			// not somewhere between 0 and shardScatterRadius. Stops shards from
			// spawning under the player cube, which read as "the chair smashed
			// onto Cassie's head" rather than "the chair broke apart next to her."
			Vector2 offset2D = Random.insideUnitCircle.normalized * shardScatterRadius;
			Vector3 spawnPos = originWorldPos
				+ new Vector3(offset2D.x, shardSpawnYOffset, offset2D.y);

			// Random Y rotation only — shards look more natural lying flat in
			// varied orientations than tumbling with random pitch/roll baked in.
			Quaternion spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

			GameObject shard = Instantiate(chairShardPrefab, spawnPos, spawnRot);

			// Per-axis scale randomization: three identical rectangles read as
			// "three copies of the same object spawned"; visibly different sizes
			// read as "pieces of something that broke." Each axis varies
			// independently so shards differ in proportion (thin/fat) as well
			// as overall size. Multiplies the prefab's base scale, so changes
			// to the prefab's authored proportions are preserved.
			float scaleX = Random.Range(shardScaleRange.x, shardScaleRange.y);
			float scaleY = Random.Range(shardScaleRange.x, shardScaleRange.y);
			float scaleZ = Random.Range(shardScaleRange.x, shardScaleRange.y);
			shard.transform.localScale = Vector3.Scale(
				shard.transform.localScale,
				new Vector3(scaleX, scaleY, scaleZ));

			// Brief upward impulse for tumble + collider-overlap resolution.
			// Mostly vertical with a tiny horizontal component so they spread
			// a bit rather than landing perfectly atop their spawn point.
			Rigidbody shardRb = shard.GetComponent<Rigidbody>();
			if (shardRb != null)
			{
				Vector3 impulseDir = (Vector3.up + Random.insideUnitSphere * 0.3f).normalized;
				shardRb.AddForce(impulseDir * shardSpawnImpulse, ForceMode.Impulse);
			}
		}

		Debug.Log($"[ChairRestraint] Spawned {shardCount} chair shards at " +
			$"{originWorldPos} (scatter {shardScatterRadius}, impulse {shardSpawnImpulse}).");
	}

	[ContextMenu("Debug: Force Tip (test handoff)")]
	private void DebugForceTip()
	{
		PlayerController player = GetComponent<PlayerController>();
		if (player == null)
		{
			Debug.LogWarning("[ChairRestraint] Debug force-tip needs a " +
				"PlayerController on the same GameObject.");
			return;
		}
		OnSideMarkerHitGround(player);
	}

	private void ForwardHop(PlayerController player)
	{
		float mod = GetMovementModifier();
		Vector3 hopDirection = player.transform.forward + Vector3.up;
		player.Rb.AddForce(hopDirection * hopForce * mod, ForceMode.Impulse);

		if (AudioManager.Instance != null && forwardHopClip != null)
		{
			AudioManager.Instance.PlaySFX(forwardHopClip, 1f, Random.Range(0.95f, 1.05f));
		}

		StartHopLanding(player, 1f);
	}

	/// <summary>
	/// Back-scoots, for as long as back is held. Cassie pushes off the floor with her feet, and
	/// the chair shimmies backward a small distance. Mirror of FloorRestraint's
	/// Inch in cadence (lunge + settle + inter-cycle delay), but:
	///   - smaller per-cycle distance (foot-push, not full-body lunge)
	///   - no shoulder lead (foot-push is symmetric; both feet push together)
	///   - travels along -transform.forward (backward in body-local space)
	///
	/// Travel uses MovePosition rather than AddForce — the existing forward
	/// hop uses physics impulse because it's a single committed lunge with
	/// natural arc and landing. Back-scoot is a controlled small slide; kinematic
	/// movement reads cleaner and the grounded gate at cycle start keeps
	/// physics from fighting the motion.
	///
	/// Day 267 (Jack): "her ankles are bound together. She braces them on the ground in front of her and pushes the
	/// chair backwards, then replants her feet near the base of the chair." Once he's caught her they're tied to the
	/// chair's leg too, "so she's only able to push against the ground little by little": a much shorter push
	/// (tiedPushDistance), and she has to get her breath back after each one. The chair goes back in steps of physics,
	/// so a push gets her as far on a fast screen as on a slow one.
	/// </summary>
	private IEnumerator BackScootCycle(PlayerController player)
	{
		isBackScooting = true;
		WaitForFixedUpdate step = new WaitForFixedUpdate();
		do
		{
			bool nudge = TiedToLeg && driver != null;
			Act act = nudge ? Act.Nudge : Act.Scoot;
			Vector3 back = -player.transform.forward;
			float distance = (nudge ? tiedPushDistance : backScootDistance) * GetMovementModifier();

			// She sets her feet. Out of the settle, so the whole of it takes as long as it always did.
			float brace = driver != null ? Mathf.Min(backScootBrace, backScootSettleDuration) : 0f;
			float push = backScootLungeDuration, settle = backScootSettleDuration - brace + Mathf.Max(0f, backScootInterCycleDelay);
			if (nudge)
			{
				// The same length, but most of it is before and after: what she has is one short shove.
				float whole = brace + push + settle;
				brace = whole * 0.32f; push = whole * 0.2f; settle = whole * 0.48f;
			}
			if (brace > 0f)
			{
				Begin(act, Part.Gather, brace, back);
				yield return new WaitForSeconds(brace);
				if (Over(player) || !player.IsGrounded) break;
			}

			Begin(act, Part.Go, push, back);
			Grunt(player, false);
			AudioClip scootClip = PickBackScootClip();
			if (AudioManager.Instance != null && scootClip != null)
				AudioManager.Instance.PlaySFX(scootClip, nudge ? 0.6f : 1f, Random.Range(0.95f, 1.05f));
			// Day 202: each shimmy is a (quieter) noise event.
			if (player.Struggle != null) player.Struggle.AddNoise(player.Struggle.noisePerScoot * (nudge ? 0.5f : 1f));
			if (nudge && player.Struggle != null) player.Struggle.Creak(true, 0.9f);   // the rope round the chair's leg stops her: that's why it's so short

			// The floor grips the chair's legs, then lets go; her legs run out at the end of it.
			for (float t = 0f, done = 0f; t < push;)
			{
				t = Mathf.Min(push, t + Time.fixedDeltaTime);
				float far = distance * Mathf.Pow(Mathf.Sin(t / push * Mathf.PI * 0.5f), 1.5f);
				player.Rb.MovePosition(player.Rb.position - player.transform.forward * (far - done));
				done = far;
				yield return step;
			}

			// Her feet go back under her, and a beat of dead time, so each push reads as its own.
			Begin(act, Part.Settle, settle, back);
			yield return new WaitForSeconds(settle);
		}
		while (BackScootStillHeld(player) && player.IsGrounded);

		isBackScooting = false;
		Begin(Act.None, Part.Settle, 0f, Vector3.zero);
	}

	/// <summary>
	/// Random back-scoot clip, never the same one twice in a row. Null when the
	/// array is empty.
	/// </summary>
	private AudioClip PickBackScootClip() => PickClip(backScootClips, ref lastBackScootClip);

	/// <summary>Random clip from the array, never the same index twice in a row.</summary>
	private static AudioClip PickClip(AudioClip[] clips, ref int last)
	{
		if (clips == null || clips.Length == 0) return null;
		int i = Random.Range(0, clips.Length);
		if (clips.Length > 1 && i == last)
			i = (i + Random.Range(1, clips.Length)) % clips.Length;
		last = i;
		return clips[i];
	}

	/// <summary>
	/// Day 217: the hop thud belongs on touchdown, not on the key press. Each
	/// physics step while the chair is in the air, works out how long until it is
	/// back at the height it took off from and starts the landing clip hopLandLead
	/// seconds ahead of that (sound takes a moment to come out of the speakers).
	/// Fallbacks: a floor contact before the prediction fires (OnCollisionEnter), a
	/// hop that never lifts (plays on the first step), a hop that never comes down
	/// (timeout).
	/// </summary>
	private void StartHopLanding(PlayerController player, float volume)
	{
		if (hopLandClips == null || hopLandClips.Length == 0) return;
		if (hopLandRoutine != null) player.StopCoroutine(hopLandRoutine);
		hopLandVolume = volume;
		hopAwaitingLanding = true;
		hopLeftFloor = false;
		hopLandRoutine = player.StartCoroutine(HopLanding(player));
	}

	private IEnumerator HopLanding(PlayerController player)
	{
		const float airTimeout = 1.5f;    // give up waiting for touchdown

		float takeoffY = player.Rb.position.y;
		WaitForFixedUpdate step = new WaitForFixedUpdate();
		float t = 0f;
		bool lostFloor = false;

		while (hopAwaitingLanding && t < airTimeout)
		{
			// Resumes after the physics step, so the hop impulse is already in.
			yield return step;
			t += Time.fixedDeltaTime;
			if (!hopAwaitingLanding) break;   // OnCollisionEnter got there first

			float height = player.Rb.position.y - takeoffY;
			if (height > 0.02f || !player.IsGrounded) hopLeftFloor = true;

			if (TimeToHeight(height, player.Rb.linearVelocity.y) <= hopLandLead) break;

			// Grounded again after losing the floor: landed on something higher.
			if (!player.IsGrounded) lostFloor = true;
			else if (lostFloor) break;
		}

		PlayHopLanding();
		hopLandRoutine = null;
	}

	/// <summary>
	/// Seconds until a body at this height above the target, moving at this vertical
	/// speed, falls back to the target under gravity. 0 when it is already there.
	/// </summary>
	private static float TimeToHeight(float height, float verticalSpeed)
	{
		float g = Physics.gravity.y;
		if (g >= 0f) return float.MaxValue;
		if (height <= 0f && verticalSpeed <= 0f) return 0f;
		float disc = verticalSpeed * verticalSpeed - 2f * g * height;
		if (disc < 0f) return 0f;
		return (-verticalSpeed - Mathf.Sqrt(disc)) / g;
	}

	private void PlayHopLanding()
	{
		if (!hopAwaitingLanding) return;
		hopAwaitingLanding = false;

		AudioClip clip = PickClip(hopLandClips, ref lastHopLandClip);
		if (AudioManager.Instance != null && clip != null)
			AudioManager.Instance.PlaySFX(clip, hopLandVolume, Random.Range(0.95f, 1.05f));
	}

	/// <summary>
	/// Touchdown the prediction missed (floor higher than takeoff, or hopLandLead
	/// at 0): play on the contact itself. Only floor-like contacts count.
	/// </summary>
	private void OnCollisionEnter(Collision collision)
	{
		if (!hopAwaitingLanding || !hopLeftFloor) return;

		for (int i = 0; i < collision.contactCount; i++)
		{
			if (collision.GetContact(i).normal.y > 0.5f)
			{
				PlayHopLanding();
				return;
			}
		}
	}

	// Day 261: what's propping her up right now: anything she touches that isn't under her
	// (a wall, a table leg, the tabletop's edge). The floor (contact normal pointing up) and
	// pickups (glass, the bottle: she lies on them) don't count.
	private void OnCollisionStay(Collision collision)
	{
		Collider other = collision.collider;
		if (other == null) return;
		if (other.GetComponentInParent<Pickupable>() == null)
		{
			for (int i = 0; i < collision.contactCount; i++)
			{
				if (collision.GetContact(i).normal.y < 0.5f) { propping.Add(other); return; }
			}
		}
		propping.Remove(other);
	}

	private void OnCollisionExit(Collision collision)
	{
		if (collision.collider != null) propping.Remove(collision.collider);
	}

	private bool IsPropped()
	{
		propping.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
		return propping.Count > 0;
	}

	public override float GetKickModifier()
	{
		// AnkledToChair: legs are furniture. Kick fully suppressed regardless
		// of what else is going on with the ankles/knees. Default L1-L3 state.
		// This is the ONLY state that fully disables the kick.
		// Day 267: with BondStruggle he only ties them to the chair once he's caught her. The kick isn't part of
		// that game, so there, tied ankles are enough to stop it, as they always were.
		if ((BoundLimbs & BoundLimbs.AnkledToChair) != 0
			|| ((BoundLimbs & BoundLimbs.Ankles) != 0 && GetComponent<BondStruggle>() != null))
		{
			return 0f;
		}

		// Ankles + Knees: legs bound together with knees also bound, reducing
		// hip leverage. Mermaid-kick still works but is weaker than ankles-alone.
		// L6 failure-loop escalation state: kick remains viable, just harder.
		if ((BoundLimbs & BoundLimbs.Ankles) != 0 && (BoundLimbs & BoundLimbs.Knees) != 0)
		{
			return 0.6f;
		}

		// Ankles alone: legs bound together but free of the chair. Mermaid-
		// kick — reduced force from the single-unit constraint, but real.
		// This is the post-chair-break, pre-Ankles-cut state, and the
		// "kick the wall to tip" state if she clears AnkledToChair while
		// still in chair.
		// Day 45: 0.7 → 0.8. At 0.7 with nightstand mass 4 / lamp mass 2,
		// mermaid-kick took 4 well-timed kicks to dislodge the lamp — edged
		// toward tedium. 0.8 should land closer to 2-3 kicks. Free-vs-mermaid
		// gap is now 1.25× — verify the two states still read as distinct.
		if ((BoundLimbs & BoundLimbs.Ankles) != 0)
		{
			return 0.8f;
		}

		// Free legs.
		return 1f;
	}

	public override List<ControlHint> GetControlHints()
	{
		// Drive the disabled-kick hint off the actual modifier rather than
		// a specific flag, so the hint stays correct as the kick logic
		// evolves (AnkledToChair = 0, Ankles+Knees = 0.6, mermaid-kick = 0.8,
		// free = 1.0). Only the modifier=0 case reads as "can't kick" to
		// the player; mermaid-kick produces real force and shouldn't be
		// marked disabled.
		bool kickSuppressed = GetKickModifier() <= 0f;

		// Day 202: BondStruggle bindings. Pad first — that's how it's played now.
		if (GetComponent<BondStruggle>() != null)
		{
			return new List<ControlHint>
			{
				new ControlHint("Choose bond", "L-stick / WASD"),
				new ControlHint("Struggle (on the pulse)", "RT / Space"),
				new ControlHint("Untie (hands free)", "D-pad / IJKL"),
				new ControlHint("Hide hands", "LB / G"),
				new ControlHint("Move chair", "hold LT / Shift"),
				new ControlHint("Pick Up", "A / E"),
				new ControlHint("Strike", "X / H"),
			};
		}

		List<ControlHint> hints = new List<ControlHint>
	{
		new ControlHint("Hop", "W"),
		new ControlHint("Back Up", "S (hold)"),
		new ControlHint("Turn", "A / D"),
	};

		// Rock is L6-debut; omit the hint entirely on levels where rocking
		// is gated off. Advertising a verb that does nothing is exactly the
		// Day 30 legibility failure pattern.
		if (rockingEnabled)
		{
			hints.Add(new ControlHint("Rock", "Shift + A / D"));
		}

		hints.Add(new ControlHint("Struggle", "Space"));
		if (strikeReplacesKickHint)
			hints.Add(new ControlHint("Strike", "H"));
		else
			hints.Add(new ControlHint("Kick", "F", kickSuppressed, kickSuppressed ? "(legs tied)" : null));
		hints.Add(new ControlHint("Pick Up", "E"));
		hints.Add(new ControlHint("Feign", "G"));

		return hints;
	}

	public override void OnEnter(PlayerController player)
	{
		ApplyChairBody(player);

		// Day 267: her body's part in moving the chair goes on here, so no scene has to change.
		CassieRig rig = player.GetComponentInChildren<CassieRig>();
		if (rig == null || rig.GetComponent<CassieLegsDriver>() == null) return;
		driver = rig.GetComponent<CassieChairDriver>();
		if (driver == null) driver = rig.gameObject.AddComponent<CassieChairDriver>();
		if (rig.GetComponent<CassieLookDriver>() == null) rig.gameObject.AddComponent<CassieLookDriver>();   // Day 268
	}

	public override void OnExit(PlayerController player)
	{
		// The Rigidbody's angular velocity will decay naturally; if a level
		// transition needs an instant reset, that's the new restraint's
		// OnEnter responsibility. Day 255: the centre of mass goes back to the
		// collider's own, since centreOfMassHeight only means something on the chair.
		if (player == null || player.Rb == null) return;
		player.Rb.ResetCenterOfMass();
		if (keepCubeInertia) player.Rb.ResetInertiaTensor();
	}

	// Day 255: her body is the BoxCollider on the player root, now chair-sized (it was a
	// 1 m cube, and these checks used to assume one). Half-size and centre, in world units.
	private static bool BodyBox(PlayerController player, out Vector3 half, out Vector3 center)
	{
		BoxCollider box = player.GetComponent<BoxCollider>();
		Vector3 scale = player.transform.lossyScale;
		half = box != null ? Vector3.Scale(box.size, scale) * 0.5f : Vector3.one * 0.5f;
		center = box != null ? Vector3.Scale(box.center, scale) : Vector3.zero;
		return box != null;
	}

	// Day 255: the chair-sized box should move like the cube everything was tuned on.
	// Centre of mass first (setting it can recompute the inertia), then the inertia.
	private void ApplyChairBody(PlayerController player)
	{
		if (player == null || player.Rb == null) return;
		ApplyCentreOfMass(player);
		if (keepCubeInertia)
		{
			// A solid 1 m cube: mass × (1² + 1²) / 12 on every axis.
			player.Rb.inertiaTensor = Vector3.one * (player.Rb.mass / 6f);
			player.Rb.inertiaTensorRotation = Quaternion.identity;
		}
	}

	// Day 256: her centre of mass at centreOfMassHeight above the floor (0 = the box's own
	// middle). Logs the lean she goes over at: tan(angle) = half-width / height.
	private void ApplyCentreOfMass(PlayerController player)
	{
		BoxCollider box = player.GetComponent<BoxCollider>();
		if (box == null) return;
		float halfW = box.size.x * 0.5f;
		float halfH = box.size.y * 0.5f;
		float height = centreOfMassHeight > 0f ? Mathf.Clamp(centreOfMassHeight, 0.05f, box.size.y) : halfH;
		player.Rb.centerOfMass = box.center + Vector3.up * (height - halfH);
		float brink = Mathf.Atan2(halfW, height) * Mathf.Rad2Deg;
		Debug.Log($"[ChairRestraint] Chair body {box.size.x:F2} × {box.size.y:F2} × {box.size.z:F2} m; " +
			$"centre of mass {height:F2} m off the floor, so she goes over at {brink:F0}°.");
	}

	// Day 255: the height for her origin that puts the bottom of her box on the floor at
	// this rotation. On her side that's half her width, not the old cube's 0.5 m (the float).
	private float RestingY(PlayerController player, Quaternion rot, float fallback)
	{
		if (float.IsNaN(uprightY)) return fallback;
		BodyBox(player, out Vector3 h, out Vector3 c);
		float floorY = uprightY + c.y - h.y;   // upright, the box sits on the floor
		float below = Mathf.Abs((rot * Vector3.right).y) * h.x
			+ Mathf.Abs((rot * Vector3.up).y) * h.y
			+ Mathf.Abs((rot * Vector3.forward).y) * h.z;
		return floorY - (rot * c).y + below;
	}

	public override float GetMovementModifier()
	{
		// Elbow binding tightens the shoulders to the torso, reducing
		// the leverage available to drive turn-hops and forward hops.
		// Wrists alone (default) = no degradation, since chair mechanics
		// don't recruit the wrists for hopping anyway.
		if ((BoundLimbs & BoundLimbs.Elbows) != 0)
		{
			return 0.65f;
		}
		return 1f;
	}

	public override float GetStruggleModifier()
	{
		// Elbow binding = more rope, tighter posture, less range of
		// motion to work the wrist bond. Struggle gets meaningfully
		// harder, not easier, despite there being "more to fray."
		// This is a player-experience call: tighter reads as worse.
		if ((BoundLimbs & BoundLimbs.Elbows) != 0)
		{
			return 0.5f;
		}
		return 1f;
	}

	/// <summary>
	/// ChairRestraint supports Feign — Cassie can hold the bound-and-helpless
	/// pose while seated in the chair. This is the VS's headline mechanic;
	/// other restraints default false.
	/// </summary>
	public override bool CanFeign() => true;

	// Day 249: on her side, her bound hands are down at the floor, and the tabletop is out
	// of reach.
	public override bool CanReachFloorTools() => isTipped;
	public override bool CanReachUprightTools() => !isTipped;

	/// <summary>
	/// Day 249: the chair went over and stayed whole. Hold it where it landed (all
	/// constraints on, so it can't slide or roll), make the crash noise, and stop movement.
	/// Struggle, pick up and hide still work. Only Upright (the guard) ends this.
	/// </summary>
	private void Tip(PlayerController player)
	{
		if (isTipped || fallingOver) return;   // Day 261: FallOver calls this as she lands
		StopMove(player);
		isTipped = true;

		player.Rb.linearVelocity = Vector3.zero;
		player.Rb.angularVelocity = Vector3.zero;
		constraintsBeforeTip = player.Rb.constraints;
		player.Rb.constraints = RigidbodyConstraints.FreezeAll;

		if (player.Struggle != null) player.Struggle.AddNoise(tipNoise);
		if (AudioManager.Instance != null && tipClip != null)
			AudioManager.Instance.PlaySFX(tipClip, tipVolume, 1f);

		Debug.Log($"[ChairRestraint] Tipped over (chair whole). On her side at " +
			$"{player.transform.position}. Floor tools in reach; only Upright gets her up.");
	}

	/// <summary>
	/// Day 254 (Jack): on her side, a tap of the move layer heaves her weight and shuffles
	/// her wiggleStep in that direction on screen. No distance cap (Jack): how far she gets
	/// is time and noise. Each heave is as loud as a hop and covers a fraction of one, so
	/// it's never a better way to travel than hopping.
	/// </summary>
	private void HandleTippedWiggle(PlayerController player)
	{
		BondStruggle bs = player.Struggle;
		if (bs == null || bs.Ending || bs.InDuel || wiggling) return;
		if (Time.time - lastWiggle < wiggleCooldown) return;

		Transform cam = Camera.main != null ? Camera.main.transform : null;
		Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
		Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized : Vector3.right;
		Vector3 dir;
		if (bs.MoveForwardTap) dir = fwd;
		else if (bs.MoveBackTap) dir = -fwd;
		else if (bs.MoveRightTap) dir = right;
		else if (bs.MoveLeftTap) dir = -right;
		else return;

		lastWiggle = Time.time;

		Vector3 from = player.transform.position;
		Vector3 to = from + dir * wiggleStep;
		bool blocked = WiggleBlocked(player, to, dir);
		if (blocked) to = from;   // she heaves, the chair only rocks in place
		Debug.Log($"[ChairRestraint] Wiggle {(blocked ? "blocked" : "moved")}.");
		StartMove(player, WiggleTo(player, from, to, dir));
	}

	// Would the chair at `pos` push into something solid in the heave's direction?
	// Overlaps that push her away from the move (already against a wall) don't block.
	private bool WiggleBlocked(PlayerController player, Vector3 pos, Vector3 dir)
	{
		Collider body = player.GetComponent<Collider>();
		if (body == null) return false;
		Quaternion rot = player.transform.rotation;
		Collider[] hers = player.GetComponentsInChildren<Collider>();
		BodyBox(player, out Vector3 half, out Vector3 center);
		foreach (Collider other in Physics.OverlapBox(pos + rot * center, half, rot, ~0, QueryTriggerInteraction.Ignore))
		{
			if (System.Array.IndexOf(hers, other) >= 0) continue;
			if (other.GetComponentInParent<Pickupable>() != null) continue;   // glass: she lies on it
			if (!Physics.ComputePenetration(body, pos, rot, other, other.transform.position,
				other.transform.rotation, out Vector3 pushDir, out float dist)) continue;
			Vector3 push = Vector3.ProjectOnPlane(pushDir * dist, Vector3.up);
			if (Vector3.Dot(push, dir) < -1e-3f) return true;
		}
		return false;
	}

	// One heave: slide from → to while the chair rolls toward the heave and back.
	// Day 267 (Jack): "she wants to move along the ground, but she's still tied to the chair. She heaves to inch along the
	// ground." She gathers herself first, and the chair goes when she does.
	private IEnumerator WiggleTo(PlayerController player, Vector3 from, Vector3 to, Vector3 dir)
	{
		wiggling = true;
		if (driver != null && wiggleGather > 0f)
		{
			Begin(Act.Heave, Part.Gather, wiggleGather, dir);
			yield return new WaitForSeconds(wiggleGather);
			if (Over(player)) { wiggling = false; Begin(Act.None, Part.Settle, 0f, dir); yield break; }
		}
		to += player.transform.position - from;   // from where she is by now
		from = player.transform.position;
		Begin(Act.Heave, Part.Go, wiggleSeconds, dir);
		Grunt(player, true);
		if (player.Struggle != null) player.Struggle.AddNoise(player.Struggle.noisePerHop);
		AudioClip drag = PickBackScootClip();
		if (AudioManager.Instance != null && drag != null)
			AudioManager.Instance.PlaySFX(drag, 0.7f, Random.Range(0.85f, 0.95f));

		Transform t = player.transform;
		Quaternion baseRot = t.rotation;
		Vector3 axis = Vector3.Cross(Vector3.up, dir);
		float k = 0f;
		while (k < 1f && isTipped)
		{
			k = wiggleSeconds > 0f ? Mathf.Min(1f, k + Time.deltaTime / wiggleSeconds) : 1f;
			float roll = Mathf.Sin(k * Mathf.PI) * wiggleRollDegrees;
			t.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.AngleAxis(roll, axis) * baseRot);
			Physics.SyncTransforms();
			yield return null;
		}
		if (isTipped)
		{
			t.SetPositionAndRotation(to, baseRot);
			Physics.SyncTransforms();
		}
		wiggling = false;

		float rest = Mathf.Max(0.1f, wiggleCooldown - wiggleGather - wiggleSeconds);
		Begin(Act.Heave, Part.Settle, rest, dir);
		yield return new WaitForSeconds(rest);
		Begin(Act.None, Part.Settle, 0f, dir);
	}

	/// <summary>
	/// Day 251: stuck part-way over (propped on a wall). Finish the fall: put her on her
	/// side, the way she was leaning, at floor height, then slide her out of whatever she
	/// was propped on. Day 261: as a visible fall, not a one-frame snap. She pivots on the
	/// chair's bottom edge, slow off the brink and fast at the floor, and the crash (Tip)
	/// plays as she lands.
	/// </summary>
	private IEnumerator FallOver(PlayerController player)
	{
		Transform t = player.transform;
		Vector3 side = Vector3.ProjectOnPlane(t.up, Vector3.up);
		if (side.sqrMagnitude < 1e-4f) { Tip(player); yield break; }
		side.Normalize();

		fallingOver = true;
		RigidbodyConstraints before = player.Rb.constraints;
		player.Rb.linearVelocity = Vector3.zero;
		player.Rb.angularVelocity = Vector3.zero;
		player.Rb.constraints = RigidbodyConstraints.FreezeAll;

		Quaternion startRot = t.rotation;
		Vector3 startPos = t.position;
		Quaternion turn = Quaternion.FromToRotation(t.up, side);
		Quaternion endRot = turn * startRot;
		Vector3 endPos = startPos;
		endPos.y = RestingY(player, endRot, startPos.y);
		PushClear(player, ref endPos, endRot, null);

		// The edge she goes over on: the bottom of her box, on the side she leans to. The
		// arc around it ends a little off the resting spot (or inside a wall she was propped
		// on), so that difference is folded in along the way.
		BodyBox(player, out Vector3 half, out Vector3 center);
		float sx = Vector3.Dot(t.right, side) >= 0f ? 1f : -1f;
		Vector3 pivot = startPos + startRot * (center + new Vector3(sx * half.x, -half.y, 0f));
		Vector3 arcEnd = pivot + turn * (startPos - pivot);

		float k = 0f;
		while (k < 1f)
		{
			k = fallOverSeconds > 0f ? Mathf.Min(1f, k + Time.deltaTime / fallOverSeconds) : 1f;
			float e = k * k;   // slow off the brink, fast at the floor, like a real fall
			Quaternion r = Quaternion.Slerp(Quaternion.identity, turn, e);
			t.SetPositionAndRotation(pivot + r * (startPos - pivot) + (endPos - arcEnd) * e, r * startRot);
			Physics.SyncTransforms();
			if (k < 1f) yield return null;
		}

		player.Rb.constraints = before;
		fallingOver = false;
		Debug.Log($"[ChairRestraint] Fell over onto her side at {endPos} in {fallOverSeconds:F2} s.");
		Tip(player);
	}

	// Day 251 (factored out Day 256): slide her box at pos/rot out of anything solid it
	// overlaps, along the floor only (height is the caller's). Glass and props don't count:
	// she lies on them. `skip` = a collider to ignore (the guard hauling her up).
	private void PushClear(PlayerController player, ref Vector3 pos, Quaternion rot, Collider skip)
	{
		Collider body = player.GetComponent<Collider>();
		if (body == null) return;
		BodyBox(player, out Vector3 half, out Vector3 center);
		Collider[] hers = player.GetComponentsInChildren<Collider>();
		for (int pass = 0; pass < 4; pass++)
		{
			bool moved = false;
			Collider[] near = Physics.OverlapBox(pos + rot * center, half * 0.96f, rot,
				~0, QueryTriggerInteraction.Ignore);
			foreach (Collider other in near)
			{
				if (other == skip || System.Array.IndexOf(hers, other) >= 0) continue;
				if (other.GetComponentInParent<Pickupable>() != null) continue;   // glass, props: lie on them
				if (!Physics.ComputePenetration(body, pos, rot,
					other, other.transform.position, other.transform.rotation,
					out Vector3 dir, out float dist)) continue;
				Vector3 push;
				if (dir.y < -0.5f && other is BoxCollider over)
				{
					// Day 256: something over her (the tabletop): the shortest way out is
					// straight down, so slide her out past its nearest edge instead.
					if (!SideEscape(over, pos + rot * center, rot, half, out push)) continue;
				}
				else
				{
					push = Vector3.ProjectOnPlane(dir * dist, Vector3.up);
					if (push.sqrMagnitude < 1e-6f) continue;   // the floor: height is set already
				}
				pos += push * 1.02f;
				moved = true;
			}
			if (!moved) break;
		}
	}

	// Day 256: the flat move that takes a box (centre p, rotation rot, half-size h) clear of
	// a yaw-only box collider overhead, past whichever of its four sides is nearest.
	private static bool SideEscape(BoxCollider over, Vector3 p, Quaternion rot, Vector3 h, out Vector3 push)
	{
		push = Vector3.zero;
		Transform o = over.transform;
		Vector3 c = o.TransformPoint(over.center);
		Vector3 s = Vector3.Scale(over.size, o.lossyScale) * 0.5f;
		Vector3[] axes = { Vector3.ProjectOnPlane(o.right, Vector3.up), Vector3.ProjectOnPlane(o.forward, Vector3.up) };
		float[] ext = { s.x, s.z };
		float best = float.MaxValue;
		for (int i = 0; i < 2; i++)
		{
			if (axes[i].sqrMagnitude < 0.25f) continue;
			Vector3 a = axes[i].normalized;
			float r = Mathf.Abs(Vector3.Dot(rot * Vector3.right, a)) * h.x
				+ Mathf.Abs(Vector3.Dot(rot * Vector3.up, a)) * h.y
				+ Mathf.Abs(Vector3.Dot(rot * Vector3.forward, a)) * h.z;
			float d = Vector3.Dot(p - c, a);
			float plus = ext[i] + r - d;     // along +a until her side clears its far side
			float minus = ext[i] + r + d;    // along -a
			if (plus < best) { best = plus; push = a * plus; }
			if (minus < best) { best = minus; push = -a * minus; }
		}
		return best < float.MaxValue;
	}

	/// <summary>
	/// Day 249: set the chair back on its feet where she lies, facing the way she was
	/// facing. For the guard (step 2: he hauls her up). Safe to call when not tipped.
	/// Day 256: the table has legs, so she can go down half under it. Upright she's
	/// taller than the gap, so he drags her clear of the tabletop first.
	/// </summary>
	public void Upright(PlayerController player)
	{
		if (!isTipped || player == null) return;
		StopMove(player);   // Day 267: a heave she was in the middle of

		Transform t = player.transform;
		float yaw = t.eulerAngles.y;
		Vector3 pos = t.position;
		if (!float.IsNaN(uprightY)) pos.y = uprightY;
		Quaternion up = Quaternion.Euler(0f, yaw, 0f);
		Vector3 before = pos;
		PushClear(player, ref pos, up,
			GuardController.Instance != null ? GuardController.Instance.BodyCollider : null);
		if ((pos - before).sqrMagnitude > 1e-6f)
			Debug.Log($"[ChairRestraint] Dragged clear {(pos - before).magnitude:F2} m before righting her.");
		t.SetPositionAndRotation(pos, up);

		player.Rb.constraints = constraintsBeforeTip;
		// Day 256 fix: Unity freezes rotation by zeroing the inertia, and with a custom
		// inertia (keepCubeInertia) lifting FreezeAll doesn't give it back, so she stayed
		// unable to turn or lean: rocks only slid her. Set her body again, constraints first.
		if (!keepCubeInertia) player.Rb.ResetInertiaTensor();
		ApplyChairBody(player);
		player.Rb.linearVelocity = Vector3.zero;
		player.Rb.angularVelocity = Vector3.zero;
		player.Rb.WakeUp();
		isTipped = false;

		Debug.Log($"[ChairRestraint] Righted at {pos}, facing {yaw:F0}°. " +
			$"Inertia {player.Rb.inertiaTensor.ToString("F3")}, constraints {player.Rb.constraints}.");
	}

	[ContextMenu("Debug: Upright")]
	private void DebugUpright()
	{
		Upright(GetComponentInParent<PlayerController>());
	}

	[ContextMenu("Debug: Add Elbow Bond")]
	private void DebugAddElbowBond()
	{
		AddBondState(BoundLimbs.Elbows);
		Debug.Log($"[ChairRestraint] Elbow bond added. BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Remove Elbow Bond")]
	private void DebugRemoveElbowBond()
	{
		RemoveBondState(BoundLimbs.Elbows);
		Debug.Log($"[ChairRestraint] Elbow bond removed. BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Add Knee Bond")]
	private void DebugAddKneeBond()
	{
		AddBondState(BoundLimbs.Knees);
		Debug.Log($"[ChairRestraint] Knee bond added. BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Remove Knee Bond")]
	private void DebugRemoveKneeBond()
	{
		RemoveBondState(BoundLimbs.Knees);
		Debug.Log($"[ChairRestraint] Knee bond removed. BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Break Chair Anchor (clear AnkledToChair, keep Ankles)")]
	private void DebugBreakChairAnchor()
	{
		RemoveBondState(BoundLimbs.AnkledToChair);
		Debug.Log($"[ChairRestraint] Chair anchor cleared (mermaid-kick state). BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Free Legs Fully (clear Ankles + AnkledToChair)")]
	private void DebugFreeLegs()
	{
		RemoveBondState(BoundLimbs.Ankles | BoundLimbs.AnkledToChair);
		Debug.Log($"[ChairRestraint] Legs fully freed. BoundLimbs = {BoundLimbs}");
	}

	[ContextMenu("Debug: Restore Chair Canon (add Ankles + AnkledToChair)")]
	private void DebugRestoreChairCanon()
	{
		AddBondState(BoundLimbs.Ankles | BoundLimbs.AnkledToChair);
		Debug.Log($"[ChairRestraint] Chair canon restored. BoundLimbs = {BoundLimbs}");
	}
}
