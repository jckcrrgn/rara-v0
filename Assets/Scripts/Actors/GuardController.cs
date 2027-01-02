using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Scripted guard actor for the Vertical Slice ("The Turnaround").
///
/// NOT patrol AI — this is a deterministic state machine keyed to a
/// recurring check-in clock. The guard cycles offstage and returns at
/// fixed intervals; each return follows the same beat sequence. The
/// player's job is to enter the Feign pose before the guard reaches the
/// door sightline.
///
/// STATE MACHINE
/// -------------
/// Offstage → Approaching → AtDoor → LeanIn → Downed (strike lands)
///                                          ↘ Leaving → (back to Offstage)
///                                 ↘ Caught (not feigning at inspection)
///
/// On a PASSED inspection the guard walks straight in to Cassie and gloats in
/// her face (LeanIn). He does this EVERY check-in — it's his habit, the sadist
/// who can't resist getting close. There is no player verb to summon him; the
/// approach is unconditional. On the routine (unarmed) check-ins this is pure
/// threat — she endures him up close, unable to act. The turnaround happens on
/// whichever check-in she is finally armed: the same smug lean-in he's done
/// every time, except this time her hands come around swinging. The escalation
/// lives in HER state, not his — which is the whole engine of the dramatic
/// irony. (This replaces the earlier lure/"Call Out" verb, cut Day 62: in a
/// one-guard scripted slice, a summon-the-guard verb was agency theater. It
/// belongs to the AI levels, parked in ideas.md.)
///
/// Downed is terminal — StrikeableGuard calls OnGuardDowned() which stops all
/// coroutines and sets the state. No further cycle runs after Downed.
///
/// CLOCK
/// -----
/// The offstage phase runs for `offstageDuration` seconds. When it expires
/// the approach phase begins automatically. This is the check-in interval —
/// tune it so the player has enough time to make meaningful escape progress
/// between visits without the rhythm feeling absent.
///
/// FEIGN WINDOW
/// ------------
/// Opens when the guard enters Approaching (approach audio starts).
/// Closes when he reaches AtDoor. The player must press G during this window.
/// At AtDoor, IsFeigning is sampled once — pass → walk in (LeanIn); fail → Caught.
///
/// CLOSE-IN (the gloat)
/// --------------------
/// After passing inspection the guard enters LeanIn and physically walks to
/// Cassie's position, then taunts her up close. This is the strike window. He
/// does it on every passed inspection, armed or not. If she doesn't strike (no
/// weapon, or the player hesitates), he straightens after leanInDuration and
/// leaves — the loop continues and the next check-in is another chance.
///
/// His movement is SPEED-based (guardMoveSpeed, m/s), not duration-based: the
/// distance from the door to wherever Cassie sits varies, so a fixed duration
/// would make him crawl when she's near the door and lunge when she's far. A
/// constant speed reads as the same deliberate walk regardless of distance.
/// (The door APPROACH, by contrast, stays duration-based — that duration IS the
/// feign window, a gameplay clock, not a movement to be normalized.)
///
/// CAUGHT BRANCH
/// -------------
/// Not feigning at inspection → Caught state → re-cinch sequence (spec §10
/// default: re-cinch/escalate). Reuses the FailureLoopController fade pattern
/// conceptually, but lives here as a lighter version — the VS doesn't carry
/// the full failure loop apparatus (no Chair B, no LevelTimer, no lamp).
/// Re-cinch: fade to black → bond escalation → what they say, over the sound of it → fade in.
///
/// MOVEMENT
/// --------
/// The guard's visible body (guardBody) physically lerps between positions:
/// offstage (out of sight) and door (inspection/gloat) are fixed anchors; the
/// lean-in target is computed live from Cassie's position (he leans into
/// wherever she actually is, stopping leanInStandoff short of her). Movement
/// rides the existing phase durations, so timing is unchanged. It is purely
/// presentational — strike validity is the LeanIn STATE, never the body's
/// distance from the player (see StrikeableGuard and PlayerController). If
/// anchors aren't wired, movement is skipped and the slice still runs on the
/// abstract state machine alone.
///
/// HEIGHT (Day 171): with lockBodyHeight on, every move and snap keeps the
/// guard at his authored scene Y (captured at Start). Anchor and waypoint Y
/// is ignored, so a mis-placed anchor can no longer sink or float him.
///
/// SINGLETON
/// ---------
/// Same pattern as LevelTimer and MutterSystem. Wire one instance per VS scene.
/// </summary>
public class GuardController : MonoBehaviour
{
	public static GuardController Instance { get; private set; }

	// -------------------------------------------------------------------------
	// State
	// -------------------------------------------------------------------------

	public enum GuardState
	{
		Offstage,
		Approaching,
		AtDoor,
		Leaving,
		Caught,
		LeanIn,
		Downed,
		Checking,   // Day 211: walked in on suspicion, examining her bonds
		Sweeping,   // Day 263: clearing up the lamp glass, eyes mostly on the floor
		Rushing,    // Day 268: her last rope's off and he's in the room, so he runs at her
	}

	public GuardState CurrentState { get; private set; } = GuardState.Offstage;

	/// <summary>
	/// Fires on every state transition. Argument is the new state.
	/// UI and other systems subscribe to react to guard presence.
	/// </summary>
	public System.Action<GuardState> OnStateChanged;

	// -------------------------------------------------------------------------
	// Inspector — Timing
	// -------------------------------------------------------------------------

	[Header("Timing")]
	[Tooltip("How long the guard stays offstage between check-ins, in seconds. " +
		"This is the player's free-work window — enough to make meaningful escape " +
		"progress, short enough that the rhythm stays present. 45–60s is a " +
		"reasonable starting range; tune via playtesting.")]
	[SerializeField] private float offstageDuration = 50f;

	[Tooltip("How long the approach phase lasts — the time between 'footsteps " +
		"start' and 'guard is at the door.' This is the feign window duration. " +
		"Long enough to react even on first exposure (4–6s), short enough to " +
		"create real tension. The approach audio clip length should match or " +
		"be slightly shorter than this value.")]
	[SerializeField] private float approachDuration = 5f;

	[Tooltip("How long the guard stays at the door during inspection before the " +
		"outcome fires (pass → walk in / LeanIn, fail → Caught). A beat of held " +
		"tension " +
		"before the branch. 1–2s is enough to let the pause land. Day 266: not on BondStruggle levels, see stopsInDoorway.")]
	[SerializeField] private float inspectionHoldDuration = 1.5f;

	[Tooltip("How long the guard stays in LeanIn after he's finished closing the " +
		"distance — the strike window. His close-up gloat plays at the start of it. " +
		"If the player doesn't strike within this window (no weapon, or hesitation), " +
		"he straightens up and leaves; the next check-in is another chance. No hard " +
		"QTE — the window closes naturally when the timer expires. 4–6s gives enough " +
		"time to act without feeling infinite. Note: total time in-close = the " +
		"speed-based walk to Cassie PLUS this window.")]
	[SerializeField] private float leanInDuration = 5f;

	[Tooltip("Fallback duration for the leaving phase, used ONLY when no guardBody " +
		"or offstageAnchor is wired (abstract-testing mode). When anchors are " +
		"present the recede is speed-based (guardMoveSpeed). Keeps the abstract " +
		"state machine paced before the movement anchors are placed.")]
	[SerializeField] private float leavingDuration = 3f;

	// -------------------------------------------------------------------------
	// Inspector — Movement
	// -------------------------------------------------------------------------

	[Header("Movement")]
	[Tooltip("The guard's visible body — the Transform that physically moves " +
		"between anchors (in the graybox, the guard cube; later, the character " +
		"model root). If left unwired, falls back to the StrikeableGuard's " +
		"transform found in the scene. If neither resolves, movement is skipped " +
		"and phases just wait out their durations — the slice still runs.")]
	[SerializeField] private Transform guardBody;

	[Tooltip("Where the guard sits while Offstage — out of the player's sightline, " +
		"down the hallway past the door. He snaps here at the start of each " +
		"Offstage phase and lerps back here when Leaving.")]
	[SerializeField] private Transform offstageAnchor;

	[Tooltip("The doorway / inspection position. The guard lerps here during " +
		"Approaching and holds here through AtDoor; on a pass he walks on from here " +
		"to Cassie for the close-in.")]
	[SerializeField] private Transform doorAnchor;

	[Tooltip("How close the guard stops in FRONT of Cassie when he leans in, in " +
		"metres. He targets her live position (offset back toward the door so he " +
		"doesn't overlap her), not a fixed spot — he leans into wherever she " +
		"actually is. ~0.7–0.9 reads as in-her-face without clipping. Strike " +
		"validity is the LeanIn state, so this is purely how the lean reads.")]
	[SerializeField] private float leanInStandoff = 0.8f;

	[Tooltip("Day 253: turn on the box collider on his body at Start, so her chair can't " +
		"hop through him. It stays off with her while he's on the rope (he stands closer " +
		"than her chair is wide) and once a strike lands.")]
	[SerializeField] private bool solidBody = true;

	[Tooltip("How fast the guard's body moves, in metres per second, for the " +
		"variable-distance walks: the lean-in to Cassie and the recede back " +
		"offstage. Speed-based (not duration-based) so the walk reads the same " +
		"whether she's sitting near the door or across the room. ~1.2–1.8 reads " +
		"as a deliberate, unhurried walk. For a seamless pace, set this near " +
		"(offstage→door distance / approachDuration) so the close-in matches the " +
		"door approach; set it deliberately different if you want the close-in to " +
		"feel like a distinct change of intent. The door approach itself is NOT " +
		"governed by this — its speed is set by approachDuration (the feign window).")]
	[SerializeField] private float guardMoveSpeed = 1.5f;

	[Tooltip("Ordered intermediate waypoints the guard walks THROUGH on his way " +
		"in to Cassie (and in reverse when leaving), routing around walls / " +
		"furniture that a straight door→Cassie lerp would clip through. " +
		"Hand-placed — this is a scripted actor on a fixed floorplan, not a " +
		"NavMesh agent. Leave empty for a clear straight shot (the guard then " +
		"walks door→Cassie directly, as before). The FINAL leg (last waypoint → " +
		"Cassie's live lean-in point) is still computed live, so place the " +
		"waypoint(s) in the OPEN part of the room — south of the bath partition — " +
		"and let that last leg cover wherever she actually hopped to. In this " +
		"room a single waypoint clears it: the partition is the only interior " +
		"obstacle, so one point south of it gives full line-of-sight to the rest.")]
	[SerializeField] private Transform[] leanInWaypoints;

	[Tooltip("How fast the guard turns to face where he's walking, in degrees " +
		"per second. He turns WHILE he walks, so this only shapes how the turn " +
		"reads, never the walk timing. ~360 reads as a deliberate pivot. 0 = snap.")]
	[SerializeField] private float turnSpeed = 360f;

	[Tooltip("Keep the guard at his authored scene height on every move, ignoring " +
		"anchor/waypoint Y. Off = anchors' Y drives his height (old behaviour).")]
	[SerializeField] private bool lockBodyHeight = true;

	// -------------------------------------------------------------------------
	// Inspector — Lean Pose
	// -------------------------------------------------------------------------

	[Header("Lean Pose")]
	[Tooltip("The upright guard model (Guard_D133). Active everywhere except the " +
		"in-her-face gloat.")]
	[SerializeField] private GameObject standingModel;

	[Tooltip("The leaning guard model (Guard_D133_Lean). Swapped in once he has " +
		"closed the distance and turned to face Cassie; swapped back out the " +
		"moment he starts Leaving. Leave unwired to skip the swap entirely.")]
	[SerializeField] private GameObject leanModel;

	// -------------------------------------------------------------------------
	// Inspector — Audio
	// -------------------------------------------------------------------------

	[Header("Audio")]
	[Tooltip("Footsteps approaching — plays at the start of the Approaching state. " +
		"Length should be at or under approachDuration. This is the feign-window " +
		"telegraph: when the player hears this, they know to press G.")]
	[SerializeField] private AudioClip approachFootstepsClip;

	[Tooltip("Footsteps receding — plays at the start of the Leaving state.")]
	[SerializeField] private AudioClip leaveFootstepsClip;

	[Tooltip("Volume for all guard footstep audio. Diegetic — comes from offstage " +
		"so should be audible but not overpowering.")]
	[Range(0f, 1f)]
	[SerializeField] private float footstepsVolume = 0.85f;

	[Tooltip("Day 265, BondStruggle levels: his own steps. He paces outside, stops when he hears her, and you hear " +
		"every step of the way in. Used instead of the two footstep clips above.")]
	[SerializeField] private GuardSteps steps = new GuardSteps();
	[Tooltip("Day 265: the door he comes and goes by. It opens just before he's through it (turnTime), and shuts behind him.")]
	[SerializeField] private GuardDoor hallDoor = new GuardDoor();

	// -------------------------------------------------------------------------
	// Inspector — Mutter Content
	// -------------------------------------------------------------------------

	[Header("Mutter Content — Close Gloat (Guard)")]
	[Tooltip("Guard's taunt lines, spoken up close once he's leaned in. Played in " +
		"order, index 0 = first check-in, clamps to the last entry once exhausted. " +
		"Speaker: Guard. NOTE: he says the same kind of thing every check-in — he " +
		"can't perceive that she's armed, so there is deliberately no special " +
		"'climactic' line. The difference on the turnaround is entirely on her side. " +
		"Author these as in-her-face taunts, not door-distance glances.")]
	[TextArea(2, 4)]
	[SerializeField] private string[] routineGloatLines =
	{
		"Comfortable? Good. Don't go anywhere.",
		"Still with us? Wonderful.",
	};

	[Header("Mutter Content — Close Reaction (Cassie)")]
	[Tooltip("Cassie's reply, queued behind each routine gloat. Day 253 (Jack): picked at " +
		"random from this pool, never the same one twice running, so it isn't tied to his " +
		"line. Speaker: Cassie.")]
	[TextArea(2, 4)]
	[SerializeField] private string[] routineReactionLines =
	{
		"Keep walking.",
		"That's it. Trust the knots.",
	};

	[Header("Mutter Content — Caught")]
	[Tooltip("Guard's line when he catches Cassie not feigning. Plays over the " +
		"cut-to-black. Speaker: Guard.")]
	[TextArea(2, 4)]
	[SerializeField] private string caughtGuardLine =
		"I knew it. Let's try that again — tighter this time.";

	[Tooltip("Cassie's reaction after being caught and re-cinched. Plays as the lights come back, or " +
		"once he's out of the room if he's still in it then (Last Warning Guard Line). Speaker: Cassie.")]
	[TextArea(2, 4)]
	[SerializeField] private string caughtCassieReaction =
		"Back to square one. Think, Cassie.";

	// -------------------------------------------------------------------------
	// Inspector — Caught Re-Cinch
	// -------------------------------------------------------------------------

	[Header("Caught — Re-Cinch")]
	[Tooltip("Full-screen black CanvasGroup. Same pattern as FailureLoopController. " +
		"Alpha 0 = gameplay visible; alpha 1 = fully black. Required for the " +
		"caught sequence to read correctly — without it the state reset is instant " +
		"and jarring.")]
	[SerializeField] private CanvasGroup fadeOverlay;

	[Tooltip("Fade duration for the cut-to-black and fade-in on a caught event.")]
	[SerializeField] private float caughtFadeDuration = 0.5f;

	[Tooltip("Day 265, BondStruggle levels: you hear him tie her up while the picture goes, and under what they say " +
		"once it's gone (Day 268). Her cries are PLACEHOLDERS for Jack's recording (TieUpSounds).")]
	[SerializeField] private TieUpSounds tieUp = new TieUpSounds();

	[Tooltip("Ordered SFX sequence played during the caught blackout — rope cinch, " +
		"Cassie grunt, etc. Same pattern as FailureLoopController.rebindSfxSequence. " +
		"Anything in here plays instead of tieUp.")]
	[SerializeField] private AudioClip[] caughtRebindSfx;

	[Tooltip("Volume for caught rebind SFX.")]
	[Range(0f, 1f)]
	[SerializeField] private float caughtRebindSfxVolume = 1f;

	[Tooltip("The bond added when Cassie is caught. Applied once per catch. " +
		"Spec default: escalate (Ankles first, then Elbows, etc.) — but for " +
		"v1 we apply a single fixed bond rather than a full escalation ladder. " +
		"Set to None (0) to skip bond escalation on catch (soft re-cinch).")]
	[SerializeField] private BoundLimbs caughtBondToAdd = BoundLimbs.None;

	[Tooltip("Respawn transform for Cassie after a caught reset. If null, " +
		"position is not changed — useful during early testing.")]
	[SerializeField] private Transform caughtRespawnPoint;

	[Tooltip("UnityEvent fired during the caught state mutation (same role as " +
		"FailureLoopController.onStateReset). Wire scene-specific resets here.")]
	[SerializeField] private UnityEvent onCaughtReset;

	// -------------------------------------------------------------------------
	// Inspector — LeanIn Scene Hook
	// -------------------------------------------------------------------------

	[Header("LeanIn — Scene Hook")]
	[Tooltip("UnityEvent fired at the start of the close-in (LeanIn) — the moment " +
		"the guard commits to walking in on Cassie. Wire scene-specific responses " +
		"here, e.g. a camera nudge, or showing a contextual 'Strike (H)' hint card " +
		"while she's armed and he's in range.")]
	[SerializeField] private UnityEngine.Events.UnityEvent onLeanInEntered;

	// -------------------------------------------------------------------------
	// Inspector — Listening (Day 202, BondStruggle levels only)
	// -------------------------------------------------------------------------
	// The StruggleProto captor, mapped onto the check-in loop. Ignored entirely when
	// the player has no BondStruggle (legacy evidence-at-the-door inspection runs).
	//
	//   Day 202 rev: noise never catches her. Noise decides how often he looks.
	//   Day 211 rev: three states — not paying attention / watching / checking.
	//   While he's WATCHING: mashing amuses him (taunt, he lingers, no catch). On-beat
	//   pulls are squirming. MISSES are the tell: each one builds suspicion, a tool miss
	//   (sawing the table edge) builds a lot. Full = he walks in and CHECKS her bonds.
	//   Evidence decides: a bond past checkEvidence = light catch; otherwise "Still
	//   tight." and he cinches it. Free hands seen = instant heavy catch, as before.
	//
	//   Offstage            "on his phone". Noise draws him:
	//                         noise >= glanceNoise  -> he CALLS OUT (alert window)
	//                         noise >= inspectNoise, or glanceNoise again while
	//                         alerted               -> he comes NOW (hurried approach)
	//                       The sound that drew him is spent.
	//   Approaching         footsteps = the telegraph. Attention 0 until the door opens,
	//                       turnTime before he's through it. Day 266: from there he can
	//                       hear her (earsOnly), and that's all.
	//   AtDoor              Day 266: he may stop and listen. He can't see her from here.
	//   LeanIn              he sees her once we can see him (InThePicture), attention 1.
	//                       Struggle on the beat all she likes. Misses build suspicion.
	//                       Free hands out = caught.
	//   Checking            walks in, examines (Day 211). Attention 1.
	//   Leaving             attention ramps 1 -> 0 over turnAwayTime, then he's
	//                       listening again on his way out (and can turn back).
	//   Rule carried from the proto: randomise WHEN he looks, never HOW FAST he turns.

	[Header("Listening — BondStruggle (Day 202)")]
	[Tooltip("If y > 0, each offstage wait is random in [x, y] seconds and offstageDuration " +
		"is ignored. Proto ran 3–10 s in-room; offstage plus a walk wants longer. Try 10–22.")]
	[SerializeField] private Vector2 offstageRange = Vector2.zero;
	[Tooltip("Caught: put Cassie back exactly where she started the level (captured at " +
		"Start), ignoring caughtRespawnPoint. On by default for BondStruggle levels.")]
	[SerializeField] private bool respawnAtStartPosition = true;
	[Tooltip("Noise that makes him call out while offstage.")]
	[SerializeField] private float glanceNoise = 0.3f;
	[Tooltip("Noise that brings him straight in. Also: glanceNoise again during the alert window.")]
	[SerializeField] private float inspectNoise = 0.6f;
	[Tooltip("How long a call-out leaves him listening hard. More glance-level noise in this window brings him in.")]
	[SerializeField] private float alertWindow = 1.6f;
	[Tooltip("How long before he's through it the door opens, when he comes on his own. Fixed on purpose. Day 266: it's her " +
		"last chance. From here he can hear her, and he sees her once he's in the picture (seesHerFrom).")]
	[SerializeField] private float turnTime = 1.4f;
	[Tooltip("Approach length when he heard something. Shorter than approachDuration: noise costs you warning time.")]
	[SerializeField] private float heardApproachDuration = 2.5f;
	[Tooltip("The same when he heard something. Shorter: he's reacting, not idly checking.")]
	[SerializeField] private float heardTurnTime = 0.8f;
	[Tooltip("Attention ramp down when he starts leaving.")]
	[SerializeField] private float turnAwayTime = 0.8f;
	[Tooltip("Attention at which he sees free hands that are out (or a bottle she hasn't hidden).")]
	[Range(0f, 1f)]
	[SerializeField] private float seenAttention = 0.75f;
	[Tooltip("Optional SFX for a call-out. The line below plays as a background (non-blocking) mutter.")]
	[SerializeField] private AudioClip calloutClip;
	[SerializeField] private string[] calloutLines = { "Hm?", "You say something?", "Quiet in there." };

	[Header("Coming in — the door is her last chance (Day 266, Jack)")]
	[Tooltip("He sees her once we can see him: this far up him (m) has to be in the picture. 0.9 = his belt. His boots " +
		"come in about 0.8 s before that. Until then he can only hear her.")]
	[SerializeField] private float seesHerFrom = 0.9f;
	[Tooltip("His attention from the door opening until then. A miss counts, and so does the rope squealing. Keep it under " +
		"seenAttention, or he sees her hands from the doorway.")]
	[Range(0f, 1f)]
	[SerializeField] private float earsOnly = 0.5f;
	[Tooltip("How often he stops in the doorway and listens before he walks in. You hear his steps stop. If a noise brought " +
		"him he never does. 0 = always straight in, 1 = he always stops.")]
	[Range(0f, 1f)]
	[SerializeField] private float stopsInDoorway = 0.5f;
	[Tooltip("How long he stands there (s, at least and at most).")]
	[SerializeField] private Vector2 doorwayListens = new Vector2(0.8f, 1.5f);
	[Tooltip("The noise that ends it and brings him straight in. A good pull is 0.05, a fumbled knot 0.1, a miss 0.25.")]
	[SerializeField] private float doorwayHears = 0.08f;

	[Header("Watching — suspicion and bond check (Day 211)")]
	[Tooltip("Suspicion from one missed pull while he's watching. 1 = he checks. Day 254 (Jack): " +
		"0.35 -> 0.5. The miss is her grunt and he hears it, so it counts at any range " +
		"(missNoticeRange no longer applies): one = the tell line, two = he checks.")]
	[SerializeField] private float suspicionPerMiss = 0.5f;
	[Tooltip("Suspicion from a missed pull with a held blade engaged. (The table edge seen = caught, Day 254.)")]
	[SerializeField] private float suspicionPerToolMiss = 0.7f;
	[Tooltip("Day 254 (Jack): on-beat pulls show too, up close (missNoticeRange). By tier: the " +
		"smoother the pull, the less he sees. A Perfect is covert: none, and BondStruggle " +
		"halves its gain (coveredPerfectGain).")]
	[SerializeField] private float suspicionPerGood = 0.15f;
	[SerializeField] private float suspicionPerGreat = 0.12f;
	[SerializeField] private float suspicionPerPerfect = 0f;
	[Tooltip("Day 265, feel for the give: there are no pulls to count, so it's how fast she goes, the same as outside. " +
		"Suspicion a second while she's going faster than she can get away with (the rope squeals): just over the " +
		"line, and flat out. Half that when he's in the room but not close (missNoticeRange). The tell is at " +
		"suspicionTellAt and he checks at 1, as ever.")]
	[SerializeField] private Vector2 suspicionASecond = new Vector2(0.12f, 0.35f);
	[Tooltip("Day 214: how close (metres, flat) he has to be to her to read a pull. From the " +
		"door (~6 m) a pull looks like any other squirm; on the walk in and at the lean-in " +
		"(leanInStandoff 1 m) he can tell. Free hands and mashing still read from the door. " +
		"Day 254: on-beat pulls only; a miss is a grunt and he hears it anywhere.")]
	[SerializeField] private float missNoticeRange = 2.5f;
	[Tooltip("Suspicion at which he says the tell line, once per visit.")]
	[SerializeField] private float suspicionTellAt = 0.5f;
	[SerializeField] private string[] suspicionTellLines = { "...Hm.", "What are you doing back there?" };
	[Tooltip("Day 214: chance he notices something she set down off the table. One roll per " +
		"visit, made when he first comes within strayNoticeRange of it while watching.")]
	[Range(0f, 1f)]
	[SerializeField] private float strayNoticeChance = 0.4f;
	[Tooltip("Day 214: how close (metres, flat) his body has to get to it before he can notice. " +
		"From the door he can't; on the walk in he can. Tune against the lean-in point.")]
	[SerializeField] private float strayNoticeRange = 2f;
	[Tooltip("Suspicion when he notices it. Above the tell line on its own; one miss after it = he checks.")]
	[SerializeField] private float suspicionPerStray = 0.65f;
	[SerializeField] private string[] strayNoticeLines = { "...Was that bottle on the floor before?", "Where'd that come from?" };
	[Tooltip("Bond progress he'll notice when he checks. Any bond at or past this = caught (light).")]
	[Range(0f, 1f)]
	[SerializeField] private float checkEvidence = 0.5f;
	[Tooltip("How long he examines her bonds once he's at her.")]
	[SerializeField] private float checkDuration = 1.2f;
	[Tooltip("Nothing found: he tugs the most loosened bond back by this much.")]
	[SerializeField] private float cinchSetback = 0.15f;
	[SerializeField] private string[] checkClearLines = { "Still tight.", "Not going anywhere." };

	[Header("Found her down (Day 249)")]
	[Tooltip("He sees her chair on its side. Said once per visit, the moment he sees it.")]
	[SerializeField] private string[] foundDownLines = { "Going somewhere?", "Where do you think you're going?" };
	[Tooltip("Day 254 (Jack): he heard the lamp go and comes in to glass on the floor. Said " +
		"once, in place of his routine gloat (or the found-down line). Not if he watched it " +
		"smash. Line by Jack.")]
	[SerializeField] private string crashArrivalLine = "Making a mess, sweetheart?";
	[Tooltip("Fade to black and back while he hauls the chair upright, in seconds each way.")]
	[SerializeField] private float haulFadeDuration = 0.35f;

	[Header("Sweeping up the glass (Day 263, Jack)")]
	[Tooltip("He's seen the glass and goes for a broom. Said walking away: it shrinks to nothing as he " +
		"leaves the screen. Line by Jack. *word* = italics.")]
	[SerializeField] private string fetchBroomLine = "Man, I *liked* that lamp. Now I gotta clean up after some...";
	[Tooltip("How long that line takes to say (s). He slows down to fit it in before he's off screen.")]
	[SerializeField] private float fetchBroomSeconds = 4.2f;
	[Tooltip("Sweeping it up. Line by Jack.")]
	[SerializeField] private string sweepLine = "Just watch the girl, they said...";
	[Tooltip("He sees her take a piece of the glass. Line by Jack.")]
	[SerializeField] private string sawShardLine = "What have you got there?";
	[Tooltip("How much he's watching her while he sweeps. Below seenAttention: he doesn't see her hands " +
		"or read her pulls, but he hears a miss. 1 = he never takes his eyes off her.")]
	[Range(0f, 1f)]
	[SerializeField] private float sweepAttention = 0.5f;
	[Tooltip("Noise at or above glanceNoise makes him look up from it, for this long.")]
	[SerializeField] private float lookUpSeconds = 1.2f;
	[Tooltip("Extra strokes with nothing to sweep, once the glass is in the pan.")]
	[SerializeField] private int tidyStrokes = 1;
	[Tooltip("He saw her take a piece, so he clears up all of it: how much longer the haul-up stays black while he does (s).")]
	[SerializeField] private float glassUnderFade = 1.1f;
	[Tooltip("Day 266 (Jack): how long he's off looking for the broom, somewhere between these two (s). The " +
		"walk out and the walk back come on top.")]
	[SerializeField] private Vector2 broomHunt = new Vector2(10f, 16f);
	[Tooltip("Day 266: on = noise brings him back from the hunt like any other time. Tipping over is loud, so the " +
		"glass is then only hers for the four seconds he takes to get back to her.")]
	[SerializeField] private bool hearsFromTheHunt = false;
	[Tooltip("Guard line when the check finds evidence. Plays over black.")]
	[TextArea(2, 4)]
	[SerializeField] private string caughtCheckGuardLine = "Thought so. Let's tighten these.";
	[Tooltip("Day 254 (Jack): he saw her bump the table (going for the lamp). Reads as an " +
		"escape attempt: a catch. Line by Jack.")]
	[SerializeField] private string caughtBumpGuardLine = "Whoa whoa whoa! What are you doin'? You know what? Come here.";

	[Header("Table edge in his sight (Day 255, Jack)")]
	[Tooltip("Day 255 (Jack): a 1-shot catch felt bad. The first edge struggle he sees gets " +
		"this warning, and he's suspicious (the tell, so one miss after it = a check). Line by Jack.")]
	[SerializeField] private string edgeWarningLine = "What are you up to?";
	[Tooltip("Seconds after the warning before another edge pull counts as the second. Time " +
		"to hear the line and stop (the beat is 0.7 s).")]
	[SerializeField] private float edgeWarnGrace = 1.5f;
	[Tooltip("The second edge struggle he sees: he says this and comes to check her bonds " +
		"(caught if a bond is past checkEvidence, else the cinch duel). Line by Jack.")]
	[SerializeField] private string edgeCheckLine = "Where do you think you're going?";

	[Header("She's loose, and he's in the room (Day 268, Jack)")]
	[Tooltip("Her last rope comes off in front of him. It takes him this long (s) to believe it...")]
	[SerializeField] private float rushAfter = 0.18f;
	[Tooltip("...and then he runs at her: how fast, flat out (m/s).")]
	[SerializeField] private float rushSpeed = 4f;
	[Tooltip("How quickly he gets up to that (m/s, every second).")]
	[SerializeField] private float rushPickUp = 13f;
	[Tooltip("This close (m), he has her. The picture goes, and he's still coming.")]
	[SerializeField] private float rushGrab = 1.5f;
	[Tooltip("What he shouts as he runs at her. Line by Jack. Empty = only his feet.")]
	[SerializeField] private string rushGuardLine = "Oh no you don't!";
	[SerializeField] private GuardRun run = new GuardRun();

	[Header("Cinch duel — he re-ties (Day 240, slice B step 3)")]
	[Tooltip("A clean check hands off to BondStruggle's duel (3 tugs she braces through) instead " +
		"of the flat cinchSetback. Off = the old cinch.")]
	[SerializeField] private bool cinchDuel = true;
	[Tooltip("Said after the clean-check line, as he takes the rope.")]
	[SerializeField] private string[] duelStartLines = { "...Let's make sure." };
	[Tooltip("Seconds between the clean-check line and the duel line.")]
	[SerializeField] private float duelLineGap = 0.8f;
	[Tooltip("Said when the duel ends, before he leaves.")]
	[SerializeField] private string[] duelEndLines = { "There.", "That'll hold." };
	[Tooltip("Safety: if the duel hasn't ended after this many seconds, he leaves anyway.")]
	[SerializeField] private float duelTimeout = 10f;

	[Header("On the rope — his body in the duel (Day 244, slice B)")]
	[Tooltip("Day 244: before the duel he steps from her face to the bond's side, this far out " +
		"sideways from the bond (m), on whichever side he's nearer. 0 = he stays at her face.")]
	[SerializeField] private float ropeSideOffset = 0.8f;
	[Tooltip("Never closer than this to her (m, flat), so he doesn't step into the chair.")]
	[SerializeField] private float ropeMinFromHer = 0.6f;
	[Tooltip("He takes up the slack: leans back this far (deg) over the wind-up and holds. " +
		"Same clock as her take-up (CassieStruggleDriver tugLead / tugSetAt).")]
	[SerializeField] private float ropeWindupLean = 5f;
	[Tooltip("The yank: extra lean back at the peak (deg), on top of the wind-up.")]
	[SerializeField] private float ropeYankLean = 9f;
	[Tooltip("The yank: his body rocks back this far (m) at the peak.")]
	[SerializeField] private float ropeYankStep = 0.1f;
	[Tooltip("Seconds before the peak he starts taking up slack. Match her tugLead (0.8).")]
	[SerializeField] private float ropeLead = 0.8f;
	[Tooltip("Seconds before the peak the take-up is set and the yank starts. Match her tugSetAt (0.25).")]
	[SerializeField] private float ropeSetAt = 0.25f;
	[Tooltip("Seconds to settle back after the peak. Match her tugRecoil (0.3).")]
	[SerializeField] private float ropeRecoil = 0.3f;
	[Tooltip("Day 244b: she's braced, so his haul hits a wall: the yank stops at this fraction " +
		"(0..1) and holds there. 1 = no stop.")]
	[Range(0f, 1f)]
	[SerializeField] private float ropeBracedStop = 0.35f;
	[Tooltip("Day 245: he LEADS. His haul runs this many seconds ahead of her jolt (cause, then " +
		"effect). Her jolt stays on the peak, so brace timing doesn't move. 0 = in lockstep (scissors).")]
	[SerializeField] private float ropeLeadTime = 0.1f;
	[Tooltip("Day 245: his follow-through. He settles this much longer than she does (s), a heave with weight.")]
	[SerializeField] private float ropeFollowThrough = 0.2f;

	[Header("The con lands (Day 242)")]
	[Tooltip("Once he's turned away (attention 0), she exhales and, if it went her way, says so. " +
		"Seconds after he stops looking, so it lands behind his back.")]
	[SerializeField] private float payoffDelay = 0.4f;
	[Tooltip("Duel net at or above this = she conned him (her line). 3 Greats = +0.03.")]
	[SerializeField] private float payoffGoodNet = 0.01f;
	[SerializeField] private string[] payoffGoodLines = { "Thanks for the slack.", "Amateur." };
	[Tooltip("Duel net at or below this = he got her (her line). 3 misses = −0.15.")]
	[SerializeField] private float payoffBadNet = -0.1f;
	[SerializeField] private string[] payoffBadLines = { "...Tight.", "Damn it." };

	[Header("Wariness — farming the duel costs (Day 240)")]
	[Tooltip("Each duel makes him warier, up to this many steps.")]
	[SerializeField] private int warinessMax = 2;
	[Tooltip("Per step: checkEvidence drops this much (0.5 → 0.4 → 0.3). He looks harder.")]
	[SerializeField] private float warinessEvidenceStep = 0.1f;
	[Tooltip("Per step: suspicion from a miss is multiplied by this (×1.25, ×1.56). Misses read faster.")]
	[SerializeField] private float warinessSuspicionMult = 1.25f;
	[Tooltip("Seconds he spends offstage (added up across visits) to drop one step.")]
	[SerializeField] private float warinessDecay = 45f;

	[Header("Watching — mashing amuses him (Day 211)")]
	[SerializeField] private string[] tauntLines =
		{ "Putting on a show? Nobody can hear you.", "Go on. Wear yourself out.", "Nobody's coming." };
	[Tooltip("Min seconds between taunts.")]
	[SerializeField] private float tauntCooldown = 4f;
	[Tooltip("Each taunt keeps him watching this much longer...")]
	[SerializeField] private float tauntLinger = 2f;
	[Tooltip("...up to this much extra per visit.")]
	[SerializeField] private float maxLingerPerVisit = 6f;

	[Header("Listening — Caught lines (Day 202)")]
	[TextArea(2, 4)]
	[SerializeField] private string caughtSeenGuardLine = "Busy hands. Let's fix that.";
	[Tooltip("Cassie's reaction to the catch that ties her elbows (the first). Any other catch, or this " +
		"left empty: caughtCassieReaction.")]
	[TextArea(2, 4)]
	[SerializeField] private string escalationCassieReaction = "My ELBOWS? Really?";
	[Tooltip("Day 218: on the catch before the last one, so the player hears the stakes from him (the HUD no " +
		"longer shows 'caught 2 of 3'). Day 268 (Jack): a line of its own. He's still leaning over her when the " +
		"lights come back, and then he says it. Empty = no warning, and he's gone by then.")]
	[TextArea(2, 4)]
	[SerializeField] private string lastWarningGuardLine = "Sit tight. We'll be leaving soon.";
	[Tooltip("Day 268 (Jack): on that catch her reaction waits until he's left the room. Seconds after the door has " +
		"shut behind him.")]
	[SerializeField] private float answersAfterDoor = 0.3f;
	[Tooltip("The last catch. Plays over black, then the scene reloads.")]
	[TextArea(2, 4)]
	[SerializeField] private string takenGuardLine = "Enough. You're coming with me.";
	[SerializeField] private float takenHoldTime = 1.5f;

	// -------------------------------------------------------------------------
	// Inspector — Debug
	// -------------------------------------------------------------------------

	[Header("Debug")]
	[SerializeField] private bool verboseLogging = true;
	[Tooltip("Day 240: Editor / Development builds: F7 sends him straight in to check her bonds " +
		"(from the door if he's out) and he always finds nothing: the duel, never the catch. " +
		"Tests the handoff without baiting him.")]
	[SerializeField] private bool checkDebugKey = true;

	// -------------------------------------------------------------------------
	// Runtime State
	// -------------------------------------------------------------------------

	// How many check-ins have completed. Used to index the close-gloat mutter
	// lines. Incremented once at the start of LeanInPhase.
	private int checkInCount = 0;

	// Re-entry guard for the caught sequence (same pattern as FailureLoopController).
	private bool caughtSequenceRunning = false;

	// Player reference — resolved once at Start.
	private PlayerController player;

	// The model's facing correction, captured from guardBody's authored LOCAL
	// rotation at Start. Guard_Pivot's forward is the direction he's authored to
	// face (in VS_Demo it points at Cassie's chair, ~14.9° yaw); Guard's local
	// 146.358° is the correction that makes the D133 model's front line up with
	// it. So "face direction d" = LookRotation(d) * facingOffset. Derived from
	// the scene rather than hardcoded, so re-authoring the pivot just works.
	private Quaternion facingOffset = Quaternion.identity;

	// The guard's authored world Y, captured at Start before anything moves him.
	// With lockBodyHeight on, every move/snap target is flattened to this height.
	private float bodyY;

	// Day 202 — listening state. Null struggle = legacy level, none of this runs.
	private BondStruggle struggle;
	private float attention;
	private float alertUntil;
	private float approachStart, approachLen, approachTurn;
	private bool hurrying;   // Day 265: this time he's coming because he heard her
	private float leaveStart;
	private bool pendingSeen;
	private bool pendingCheck;      // Day 211: this catch came from a bond check
	private bool pendingBump;       // Day 254: this catch came from a table bump he saw
	private bool edgeWarned;        // Day 255: he's warned her off the table edge (until his next check)
	private float edgeWarnedAt;
	private TableBump bumpedTable;  // ...and the lamp goes back to the middle (null: it's falling)
	// Day 211: per-visit watch state, reset when he starts an approach.
	private float suspicion;
	private bool tellShown;
	private bool strayRolled;  // Day 214: this visit's notice roll is spent
	private bool checkPending;
	private bool foundDown;   // Day 249: saw her chair on its side this visit
	private float lastTauntAt = -99f;
	private float lingerAdded;
	private float watchExtendUntil;
	private BondStruggle.CatchResult lastCatch;
	// Day 263: the glass.
	private GuardBroom broom;
	private GuardBoxes boxes;   // Day 268: his body, for the sweep and the run
	private readonly System.Collections.Generic.List<LampShard> glass = new System.Collections.Generic.List<LampShard>();
	private bool broomDue;          // he's going for it: it comes with him next time
	private bool hunting;           // Day 266: he's off looking for it
	private bool broomLineSaid;     // once is funny
	private bool sweepLineSaid;     // once a visit...
	private float sweepLineUntil;   // ...unless she cut him off before this
	private bool sawShard;          // he saw her take a piece: he'll have it off her
	private Pickupable lastHeld;
	private float sweepWatch;       // his attention while he sweeps...
	private float sweepEyes;        // ...and where it's heading
	private float sweepLook;        // Day 266: he takes a look at her on his way in, before he minds the floor
	private float lookUpUntil;
	private float strollUntil;      // on his way out, still saying the broom line...
	private float strollPace;       // ...so he walks at the speed that gets him off screen as it ends
	private bool stoodDown;     // slipped-out stub: cycle stopped for good
	private bool frozen;        // strike landed: StrikeableGuard owns the body now
	private Collider bodyCollider;   // Day 253: his own collider, solid to her
	/// <summary>Day 256: his body's collider (null if none). ChairRestraint.Upright ignores it:
	/// he's the one setting her down.</summary>
	public Collider BodyCollider => bodyCollider;
	private bool solidPending;       // off the rope, waiting until he's clear of her
	private string listenStatus = "";
	// Day 240: wariness from duels. 0 = fresh; decays with time spent offstage.
	private int wariness;
	private float warinessOffstage;
	private bool duelOver;

	// Where Cassie sat at Start — the caught respawn on BondStruggle levels.
	private Vector3 playerStartPos;
	private Quaternion playerStartRot;

	/// <summary>0 = not looking, 1 = watching her. HUD reads it.</summary>
	public float Attention => attention;
	public float GlanceNoise => glanceNoise;
	public float InspectNoise => inspectNoise;
	public float SeenAttention => seenAttention;
	/// <summary>Day 254: he's looking right at her, up close (seenAttention, within
	/// missNoticeRange). BondStruggle: a Perfect under this is covert, at reduced gain.</summary>
	public bool WatchingClosely =>
		struggle != null && !stoodDown && !frozen && !caughtSequenceRunning
		&& CurrentState != GuardState.Caught && CurrentState != GuardState.Downed
		&& attention >= seenAttention && WithinNoticeRange(out _);
	public bool IsAlerted => Time.time < alertUntil;
	/// <summary>Day 266: we can see him, so he can see her. His belt has to be in the picture (or he's right in front of her,
	/// wherever the camera is).</summary>
	public bool InThePicture()
	{
		Camera cam = Camera.main;
		if (cam == null || guardBody == null) return true;
		if (player != null && Flat(player.transform.position - guardBody.position).magnitude < leanInStandoff + 0.3f) return true;
		Vector3 at = cam.WorldToViewportPoint(guardBody.position + Vector3.up * seesHerFrom);
		return at.z > 0f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f;
	}
	/// <summary>Day 265: he's outside, he's heard something, and his steps have stopped.</summary>
	public bool StoppedToListen => steps.Listening;
	/// <summary>Day 211: 0..1 this visit. 1 = he checks her bonds. HUD reads it.</summary>
	public float Suspicion => suspicion;
	/// <summary>Day 240: 0..warinessMax. Each duel adds one; time offstage takes them back.</summary>
	public int Wariness => wariness;
	/// <summary>Day 240: the evidence he catches on right now (checkEvidence minus wariness).</summary>
	public float CheckEvidenceNow => Mathf.Max(0.05f, checkEvidence - warinessEvidenceStep * wariness);
	/// <summary>Last thing he did in response to noise. HUD reads it.</summary>
	public string ListenStatus => listenStatus;
	/// <summary>Day 265: the middle of him, on his feet or on the floor. She talks to it after the strike.</summary>
	public Vector3 Middle
	{
		get
		{
			GameObject model = leanModel != null && leanModel.activeInHierarchy ? leanModel : standingModel;
			Renderer drawn = model != null ? model.GetComponentInChildren<Renderer>() : null;
			if (drawn != null) return drawn.bounds.center;
			return (guardBody != null ? guardBody.position : transform.position) + Vector3.up;
		}
	}
	/// <summary>Day 265: the door he went out by, at head height.</summary>
	public Vector3 Doorway => (doorAnchor != null ? doorAnchor.position : transform.position) + Vector3.up * 1.6f;
	/// <summary>Day 268: his face, or the door while he's still out in the hall.</summary>
	public Vector3 Face => guardBody == null || (doorAnchor != null && offstageAnchor != null && OutInTheHall())
		? Doorway : guardBody.position + Vector3.up * 1.65f;
	/// <summary>Day 268: the door's open: he's on his way through it, he's in here, or he hasn't shut it behind him yet.</summary>
	public bool DoorIsOpen => hallDoor.IsOpen;

	// -------------------------------------------------------------------------
	// Unity Lifecycle
	// -------------------------------------------------------------------------

	void Awake()
	{
		if (Instance != null && Instance != this)
		{
			Debug.LogWarning("[GuardController] Duplicate instance — destroying.");
			Destroy(gameObject);
			return;
		}
		Instance = this;

		if (fadeOverlay != null)
		{
			fadeOverlay.alpha = 0f;
			fadeOverlay.blocksRaycasts = false;
		}
	}

	void OnDestroy()
	{
		if (Instance == this) Instance = null;
		boxes?.Clear();
		if (struggle != null)
		{
			struggle.OnPullResolved -= OnPullResolved;
			struggle.OnDuelFlinch -= OnDuelFlinch;
			struggle.OnDuelEnd -= OnDuelEnd;
		}
	}

	void Start()
	{
		player = FindFirstObjectByType<PlayerController>();
		if (player == null)
		{
			Debug.LogWarning("[GuardController] No PlayerController found. " +
				"Inspection outcomes will not fire correctly.");
		}

		// Fall back to the scene's StrikeableGuard transform if no explicit
		// body is wired — the cube/model carrying StrikeableGuard is the thing
		// that should move.
		if (guardBody == null)
		{
			StrikeableGuard sg = FindFirstObjectByType<StrikeableGuard>();
			if (sg != null) guardBody = sg.transform;
		}

		if (guardBody != null) bodyY = guardBody.position.y;

		if (guardBody != null && guardBody.parent != null)
			facingOffset = guardBody.localRotation;

		SetLean(false);

		if (guardBody != null)
		{
			broom = guardBody.GetComponent<GuardBroom>();
			if (broom == null) broom = guardBody.gameObject.AddComponent<GuardBroom>();
			boxes = new GuardBoxes(standingModel, guardBody, facingOffset);
			broom.Setup(boxes, leanModel, facingOffset);
		}

		if (solidBody && guardBody != null)
		{
			bodyCollider = guardBody.GetComponent<Collider>();
			if (bodyCollider != null && !bodyCollider.isTrigger) bodyCollider.enabled = true;
			else bodyCollider = null;
		}

		if (player != null)
		{
			struggle = player.Struggle;
			if (struggle != null)
			{
				struggle.OnPullResolved += OnPullResolved;   // Day 211
				struggle.OnDuelFlinch += OnDuelFlinch;       // Day 240
				struggle.OnDuelEnd += OnDuelEnd;
			}
			playerStartPos = player.transform.position;
			playerStartRot = player.transform.rotation;
		}
		if (struggle != null) Log("BondStruggle found — listening captor ON, door evidence check OFF.");

		StartCoroutine(OffstagePhase());
	}

	// -------------------------------------------------------------------------
	// Day 202 — Listening captor
	// -------------------------------------------------------------------------

	void Update()
	{
		TickDoor();
		TickSteps();
		if (struggle == null || stoodDown || frozen) return;
		WatchForCrash();

		if (caughtSequenceRunning || CurrentState == GuardState.Caught || CurrentState == GuardState.Downed)
		{
			attention = 0f;
			return;
		}

		// Day 268: he's seen all he needs to. Or she's out already, behind his back, and he never will.
		if (CurrentState == GuardState.Rushing || struggle.SlippedOut)
		{
			attention = CurrentState == GuardState.Rushing ? 1f : 0f;
			return;
		}

		AnswerOnceHesOut();

		// Day 240: F7 = he checks now.
		if (checkDebugKey && Debug.isDebugBuild && Input.GetKeyDown(KeyCode.F7)) DebugCheckNow();

		attention = ComputeAttention();
		WatchForShard();
		if (CurrentState == GuardState.Sweeping) WatchTheFloor();

		// Day 214: a bottle left out gets one roll per visit, once he's close to it.
		if (!strayRolled && attention >= seenAttention) CheckStray();

		// Day 249: her chair on its side. He comes in, hauls her up and checks her bonds.
		if (!foundDown && attention >= seenAttention && HerChairDown()) FoundHerDown();

		// Mid-swing, her hands are out by definition. The strike resolves the beat.
		if (player != null && player.IsStriking) return;

		if (attention > 0f)
		{
			// The only catch: he sees her getting free. Noise in front of him is fine.
			if (struggle.HandsOut && attention >= seenAttention) TriggerCaught(true);
			else WatchHerWork();
			return;
		}

		Listen();
	}

	// Day 265: the door. Shut while he's out, open from just before he's through it (turnTime) until he's back out.
	private void TickDoor()
	{
		if (struggle == null || guardBody == null || offstageAnchor == null || doorAnchor == null) return;
		if (stoodDown || frozen || CurrentState == GuardState.Downed) return;
		bool open = hallDoor.IsOpen;
		switch (CurrentState)
		{
			case GuardState.Offstage:
				open = false;
				break;
			case GuardState.Approaching:
				// He may have turned round before he was out of the room. Then it's still open.
				open |= Time.time - approachStart >= approachLen - approachTurn;
				break;
			case GuardState.Leaving:
			case GuardState.Caught:
				open &= !OutInTheHall();
				break;
			default:
				open = true;
				break;
		}
		hallDoor.Set(open, hurrying, doorAnchor.position, Time.time);
	}

	/// <summary>He's through the door and past it: on the line he walks from there to where he waits.</summary>
	private bool OutInTheHall()
	{
		Vector3 hall = Flat(offstageAnchor.position - doorAnchor.position).normalized;
		Vector3 at = Flat(guardBody.position - doorAnchor.position);
		float along = Vector3.Dot(at, hall);
		return along > 0.1f && (at - hall * along).magnitude < 0.3f;
	}

	// Day 265: every sound his feet make. The older levels (no BondStruggle) keep their approach clip.
	private void TickSteps()
	{
		if (struggle == null || player == null || guardBody == null || offstageAnchor == null || doorAnchor == null || !steps.Ready) return;
		if (stoodDown || frozen || caughtSequenceRunning || CurrentState == GuardState.Caught || CurrentState == GuardState.Downed)
		{
			steps.Still();
			return;
		}
		bool was = steps.Listening;
		Vector3 her = player.transform.position, door = doorAnchor.position, far = offstageAnchor.position;
		if (CurrentState == GuardState.Offstage && OutOfEarshot)
			steps.Away(far, her, Time.time);
		else if (CurrentState == GuardState.Offstage)
			steps.Outside(Vector3.Lerp(door, far, 0.25f), far, her, struggle.Noise, IsAlerted, Time.time);
		else
			steps.Walk(guardBody.position, her, hallDoor.Between(Time.time),
				CurrentState == GuardState.Rushing ? steps.runningVolume
				: CurrentState == GuardState.Approaching ? steps.comingVolume : steps.insideVolume, Time.time, Time.deltaTime);
		if (steps.Listening != was) listenStatus = steps.Listening ? "stopped to listen" : "walks on";
	}

	// Day 265: feel for the give has no beat to miss. Looking at her, he goes by the same thing he goes by outside, and
	// the thing she can hear herself: she's going too fast, and the rope squeals (BondStruggle.TooFast). It builds for
	// as long as that lasts. She stops it by easing off.
	// Day 266: on his way in, before he can see her, the squeal is enough.
	private void WatchHerWork()
	{
		bool comingIn = CurrentState == GuardState.AtDoor || (CurrentState == GuardState.LeanIn && !InThePicture());
		if ((attention < seenAttention && !comingIn) || !struggle.TooFast) return;
		if (CurrentState == GuardState.Checking || SaysSitTight) return;
		float over = Mathf.InverseLerp(struggle.TooFastPast, 1f, struggle.feel.Pace);
		float add = Mathf.Lerp(suspicionASecond.x, suspicionASecond.y, over);
		if (!WithinNoticeRange(out _)) add *= 0.5f;
		AddSuspicion(add * Time.deltaTime, null);
	}

	// Day 266 (Jack): "Let's run it when he gets close enough that WE can see HIM. That way the door sound functions as a
	// 'last chance' indicator to the player." So from the door until he's in the picture, he's only listening.
	private float ComputeAttention()
	{
		float looking = Looking();
		return looking > earsOnly && !InThePicture() ? earsOnly : looking;
	}

	private float Looking()
	{
		switch (CurrentState)
		{
			case GuardState.Approaching:
				float el = Time.time - approachStart;
				float rampStart = approachLen - approachTurn;
				if (el <= rampStart) return 0f;
				return Mathf.Clamp01((el - rampStart) / Mathf.Max(0.01f, approachTurn));
			case GuardState.AtDoor:
			case GuardState.LeanIn:
			case GuardState.Checking:
				return 1f;
			case GuardState.Leaving:
				return Mathf.Clamp01(1f - (Time.time - leaveStart) / Mathf.Max(0.01f, turnAwayTime));
			case GuardState.Sweeping:
				return sweepWatch;
			default:
				return 0f;
		}
	}

	// -------------------------------------------------------------------------
	// Day 211 — Watching: misses build suspicion, mashing amuses him
	// -------------------------------------------------------------------------

	private void OnPullResolved(BondStruggle.PullKind kind, bool tool)
	{
		if (struggle == null || stoodDown || frozen || caughtSequenceRunning || SaysSitTight) return;
		if (CurrentState == GuardState.Checking || CurrentState == GuardState.Caught
			|| CurrentState == GuardState.Downed) return;
		if (attention <= 0f) return;   // not looking: noise is all he gets (Listen)

		// Day 254 (Jack): working the table edge in front of him is no squirm.
		// Day 255 (Jack): but a 1-shot catch felt bad. The first one he sees is a warning;
		// the next, once she's had edgeWarnGrace to stop, sends him in to check her bonds.
		if (struggle.LastPullAtEdge && attention >= seenAttention)
		{
			if (!edgeWarned)
			{
				edgeWarned = true;
				edgeWarnedAt = Time.time;
				suspicion = Mathf.Max(suspicion, suspicionTellAt);
				tellShown = true;
				listenStatus = "warned you off the edge";
				Log($"Saw her working the table edge — warning. Suspicion {suspicion:F2}.");
				SayGuard(edgeWarningLine);
				return;
			}
			if (Time.time - edgeWarnedAt < edgeWarnGrace)
			{
				Log("Edge pull inside the warning's grace — not the second yet.");
				return;
			}
			Log("Saw her working the table edge again — coming to check her bonds.");
			SayGuard(edgeCheckLine);
			suspicion = 1f;
			BeginCheck();
			return;
		}

		switch (kind)
		{
			case BondStruggle.PullKind.Spam:
				Taunt();
				break;
			case BondStruggle.PullKind.Miss:
				// Day 254 (Jack): a miss is her frustrated grunt. He hears it at any range.
				// Day 265: feel for the give, it's the rope biting. He's already on to the scrubbing that led to it.
				AddSuspicion((tool ? suspicionPerToolMiss : suspicionPerMiss) * (struggle.feelForTheGive ? 0.6f : 1f),
					$"Miss (her grunt){(tool ? " (tool)" : "")}");
				break;
			case BondStruggle.PullKind.Hit:
				// Day 254 (Jack): on-beat pulls show too, up close, by tier.
				if (struggle.HandsOut) break;   // a snip: hands out, and the seen-hands catch has it
				if (struggle.feelForTheGive) break;   // Day 265: how fast, not how many (WatchHerWork)
				if (attention < seenAttention) break;
				if (!WithinNoticeRange(out float dist))
				{
					Log($"{struggle.LastTier} pull at {dist:F1} m — a squirm from there.");
					break;
				}
				float add = struggle.LastTier == BondStruggle.PullTier.Perfect ? suspicionPerPerfect
					: struggle.LastTier == BondStruggle.PullTier.Great ? suspicionPerGreat
					: suspicionPerGood;
				if (add <= 0f) { Log($"Covert Perfect at {dist:F1} m — he doesn't see it."); break; }
				AddSuspicion(add, $"{struggle.LastTier} pull in his sight at {dist:F1} m");
				break;
		}
	}

	// Day 254: is he close enough to read her pulls (missNoticeRange)? No body = yes.
	private bool WithinNoticeRange(out float dist)
	{
		dist = 0f;
		if (guardBody == null || player == null) return true;
		Vector3 d = player.transform.position - guardBody.position;
		d.y = 0f;
		dist = d.magnitude;
		return dist <= missNoticeRange;
	}

	// Day 211 (factored out Day 254): suspicion builds; the tell line at suspicionTellAt,
	// a bond check at 1. Wariness (Day 240) makes everything read faster.
	private void AddSuspicion(float amount, string what)
	{
		float add = amount * Mathf.Pow(warinessSuspicionMult, wariness);
		suspicion = Mathf.Min(1f, suspicion + add);
		if (what != null) Log($"{what} — suspicion {suspicion:F2}{(wariness > 0 ? $" (wary {wariness})" : "")}.");   // null: every frame, Day 265
		if (suspicion >= 1f) { BeginCheck(); return; }
		if (!tellShown && suspicion >= suspicionTellAt)
		{
			tellShown = true;
			listenStatus = "suspicious";
			SayGuard(suspicionTellLines);
		}
	}

	/// <summary>
	/// Day 214: if she left something off the table and he's watching from within
	/// strayNoticeRange of it, he gets one roll this visit (strayNoticeChance). Noticing
	/// raises suspicion past the tell; a miss after that sends him in to check (and he puts
	/// it back while he's there).
	/// </summary>
	private void CheckStray()
	{
		if (CurrentState == GuardState.Checking || player == null || guardBody == null) return;
		Pickupable stray = player.StrayItem;
		if (stray == null) return;
		Vector3 d = stray.transform.position - guardBody.position;
		d.y = 0f;
		if (d.magnitude > strayNoticeRange) return;

		strayRolled = true;
		if (Random.value >= strayNoticeChance)
		{
			Log($"{stray.ItemName} on the floor, {d.magnitude:F1} m — didn't notice.");
			return;
		}
		suspicion = Mathf.Min(1f, suspicion + suspicionPerStray);
		Log($"Noticed {stray.ItemName} on the floor, {d.magnitude:F1} m — suspicion {suspicion:F2}.");
		tellShown = true;
		listenStatus = "noticed the bottle";
		SayGuard(strayNoticeLines);
		if (suspicion >= 1f) BeginCheck();
	}

	private void Taunt()
	{
		if (Time.time - lastTauntAt < tauntCooldown) return;
		lastTauntAt = Time.time;
		float add = Mathf.Min(tauntLinger, maxLingerPerVisit - lingerAdded);
		if (add > 0f)
		{
			lingerAdded += add;
			watchExtendUntil = Mathf.Max(watchExtendUntil, Time.time) + add;
		}
		listenStatus = "amused";
		Log($"Mashing in his sight — taunt. Lingering +{add:F1}s.");
		SayGuard(tauntLines);
	}

	private LampSmashTrigger lampSmash;   // Day 254: the crash line
	private bool lampWasSmashed;          // last frame's state, to catch the moment it goes
	private bool messRemarked;            // he's said his piece about the glass (or saw it happen)

	// Day 254: the moment the lamp smashes. If he was looking, he saw it happen: no "what's
	// all this" when he gets to her. If not, the next time he's in front of her he remarks on it.
	private void WatchForCrash()
	{
		if (lampSmash == null) lampSmash = FindAnyObjectByType<LampSmashTrigger>();
		if (lampSmash == null) return;
		bool smashed = lampSmash.HasSmashed;
		if (smashed && !lampWasSmashed)
		{
			// Looking, or mid-catch (the bump he saw toppled it): he knows.
			messRemarked = attention >= seenAttention || caughtSequenceRunning;
			Log(messRemarked ? "Saw the lamp go." : "Heard the lamp go.");
		}
		lampWasSmashed = smashed;
	}

	private bool FreshMess() =>
		!messRemarked && lampSmash != null && lampSmash.HasSmashed && !string.IsNullOrEmpty(crashArrivalLine);

	// Says the crash line in place of an ambient line. True if it did.
	private bool SayCrashLine()
	{
		if (!FreshMess() || MutterSystem.Instance == null) return false;
		messRemarked = true;
		Log("Glass on the floor — the crash line.");
		MutterSystem.Instance.PlayAmbient(crashArrivalLine, MutterSystem.Speaker.Guard);
		return true;
	}

	// -------------------------------------------------------------------------
	// Day 263 (Jack) — the glass: he says so, fetches a broom, and sweeps it up
	// -------------------------------------------------------------------------
	//
	//   He's seen the mess      on his way out he looks at it and grumbles off for a broom. That
	//                           line is her warning: the glass goes next time he's in.
	//   Off looking for it      once the door's shut behind him he's out of earshot, however much noise
	//                           she makes (Day 266). His steps fade to nothing down the hall, and don't
	//                           stop to listen. When she hears them again, that's over.
	//   Next visit              broom and pan. He sweeps it all up (SweepPhase), then the usual
	//                           lean-in, so there's still a strike window every visit.
	//   Finds her down in it    hauls her up and leaves the glass where it is (Day 266, Jack: clearing it
	//                           under the fade was "bypassing the sweep"). The usual check and duel. Then
	//                           he sweeps, if he has the broom with him, or goes for it.
	//   Sees her take a piece   he knows what she's up to. He comes over, hauls her up and takes that one
	//                           and all the rest. Then the usual check and duel, not a catch.
	//   Swept glass is gone for good. A piece she took while he wasn't looking, she keeps.

	private bool GlassOnFloor()
	{
		glass.Clear();
		if (broom != null) broom.OnFloor(glass);
		return glass.Count > 0;
	}

	private Vector3 MiddleOfGlass()
	{
		Vector3 sum = Vector3.zero;
		foreach (LampShard g in glass) sum += g.transform.position;
		return glass.Count > 0 ? sum / glass.Count : guardBody.position + guardBody.forward;
	}

	/// <summary>Day 266: off looking for the broom, and the door's shut behind him. He can't hear her from there.</summary>
	private bool OutOfEarshot => hunting && !hearsFromTheHunt && !hallDoor.IsOpen
		&& (CurrentState == GuardState.Offstage || CurrentState == GuardState.Leaving);

	// He only minds if he sees her take it. Every frame, so it's caught as it happens.
	private void WatchForShard()
	{
		Pickupable held = player != null ? player.GetHeldItem() : null;
		bool took = held != null && held != lastHeld && held is LampShard;
		lastHeld = held;
		if (!took || sawShard || attention < seenAttention) return;
		sawShard = true;
		Log("Saw her take a piece of the glass — coming to have it off her.");
		SayGuard(sawShardLine);
		if (CurrentState != GuardState.Checking) BeginCheck();
		listenStatus = "SAW YOU TAKE THE GLASS";
	}

	private bool LookingUp => Time.time < lookUpUntil;

	// Sweeping, his eyes are on the floor. Something loud brings them up, at the speed they always
	// come round to her (turnTime): randomise when he looks, never how fast.
	private void WatchTheFloor()
	{
		if (!LookingUp && struggle.Noise >= glanceNoise)
		{
			Log($"Heard noise {struggle.Noise:F2} while sweeping — looks up.");
			struggle.SpendNoise();
			lookUpUntil = Time.time + turnTime + lookUpSeconds;
			if (Time.time < sweepLineUntil) sweepLineSaid = false;
			listenStatus = "looks up from the glass";
		}
		if (sweepLook > 0f && InThePicture()) sweepLook -= Time.deltaTime;
		float want = LookingUp || sweepLook > 0f ? 1f : sweepEyes;
		float over = want > sweepWatch ? turnTime : turnAwayTime;
		sweepWatch = Mathf.MoveTowards(sweepWatch, want, (1f - sweepAttention) * Time.deltaTime / Mathf.Max(0.01f, over));
	}

	/// <summary>
	/// He's back with the broom. In by the usual way, then piece by piece: stand where he can reach it
	/// (GuardBroom.StandFor), drag it into the pan. When he straightens up his eyes come back to her,
	/// and he walks over for the usual lean-in.
	/// </summary>
	/// <param name="inside">Day 266: he's in the room already, done with checking her. No lean-in after: he leaves.</param>
	private IEnumerator SweepPhase(bool inside = false)
	{
		SetLean(false);
		SetState(GuardState.Sweeping);
		Log($"Back with a broom: {glass.Count} pieces of glass to clear.");
		listenStatus = "sweeping up the glass";
		struggle.SpendNoise();   // what she did before he came in is over
		sweepWatch = 1f;
		sweepEyes = sweepAttention;
		sweepLook = inside ? 0f : 0.6f;
		lookUpUntil = 0f;

		if (!inside && leanInWaypoints != null)
			foreach (Transform wp in leanInWaypoints)
				if (wp != null) yield return MoveBodyAtSpeed(wp.position, guardMoveSpeed);
		yield return FetchBroom();

		Vector3 view = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
		var cantReach = new System.Collections.Generic.HashSet<LampShard>();
		LampShard walkedTo = null;
		int strokes = 0, tidy = 0;
		for (int goes = 0; goes < 40; goes++)
		{
			if (LookingUp) { yield return LookAtHer(); walkedTo = null; continue; }

			GlassOnFloor();
			LampShard next = broom.Next(glass, cantReach);
			if (next == null && (tidy >= tidyStrokes || strokes == 0)) break;   // nothing he can get at: he doesn't sweep air
			if (next != null && next != walkedTo && !broom.Reaches(next.transform.position))
			{
				if (broom.StandFor(next, glass, player.transform, bodyCollider, view, out Vector3 stand, out Vector3 look)
					&& broom.Route(guardBody.position, OnFloor(stand), player.transform, bodyCollider, route))
				{
					walkedTo = next;
					yield return StepTo(stand, look);
				}
				else cantReach.Add(next);   // behind her, or under something. It's there next time.
				continue;
			}

			broom.Plant(true);
			while (!broom.Planted && !LookingUp) yield return null;
			if (LookingUp) continue;
			if (!sweepLineSaid) SaySweepLine();
			if (next != null) { broom.BeginStroke(next, glass); strokes++; }
			else broom.BeginTidy(tidy++ % 2 == 0 ? 0.22f : -0.12f);
			while (!LookingUp && broom.Step(Time.deltaTime)) yield return null;
		}

		// Straightening up is her warning: his eyes are coming back.
		Log("Glass swept up. Eyes back on her.");
		listenStatus = "done sweeping";
		broomDue = cantReach.Count > 0;
		broom.Plant(false);
		sweepEyes = 1f;
		while (!broom.Upright) yield return null;
		yield return TurnToFace(player.transform.position);
		while (sweepWatch < 1f) yield return null;
		if (inside) StartCoroutine(LeavingPhase());   // he's had his say already
		else StartCoroutine(LeanInPhase(inside: true));
	}

	/// <summary>Returns how long it takes him (s).</summary>
	private float SaySweepLine()
	{
		sweepLineSaid = true;
		SayGuard(sweepLine);
		float takes = MutterSystem.Instance != null ? MutterSystem.Instance.SpokenSeconds(sweepLine) : 0f;
		sweepLineUntil = Time.time + takes;
		return takes;
	}

	private IEnumerator LookAtHer()
	{
		broom.Drop();
		yield return TurnToFace(player.transform.position);
		while (LookingUp) yield return null;
	}

	// Between pieces: a shuffle if it's close, pan still down. Further, or round something, he
	// picks it up and walks. `route` is already the way there.
	private IEnumerator StepTo(Vector3 stand, Vector3 look)
	{
		stand = OnFloor(stand);
		if (route.Count > 1 || Flat(stand - guardBody.position).magnitude > 0.8f)
		{
			broom.Plant(false);
			yield return FollowRoute();
			yield return TurnToFace(guardBody.position + look);
			yield break;
		}
		Quaternion face = FacingFor(look);
		while ((guardBody.position - stand).sqrMagnitude > 0.0001f || Quaternion.Angle(guardBody.rotation, face) > 0.5f)
		{
			guardBody.position = Vector3.MoveTowards(guardBody.position, stand, guardMoveSpeed * 0.7f * Time.deltaTime);
			guardBody.rotation = Quaternion.RotateTowards(guardBody.rotation, face, 200f * Time.deltaTime);
			yield return null;
		}
	}

	private readonly System.Collections.Generic.List<Vector3> route = new System.Collections.Generic.List<Vector3>();

	private IEnumerator FollowRoute()
	{
		foreach (Vector3 corner in route.ToArray()) yield return MoveBodyAtSpeed(corner, guardMoveSpeed);
	}

	/// <summary>A walk inside the room, round her and the furniture. Straight there if there's no way round.</summary>
	private IEnumerator WalkAround(Vector3 to)
	{
		to = OnFloor(to);
		if (broom == null || player == null || !broom.Route(guardBody.position, to, player.transform, bodyCollider, route))
		{
			route.Clear();
			route.Add(to);
		}
		yield return FollowRoute();
	}

	// He stood the broom on the floor to have his hands free. Back for it.
	private IEnumerator FetchBroom()
	{
		if (broom == null || !broom.StandingAt(out Vector3 at)) yield break;
		Vector3 from = Flat(guardBody.position - at);
		if (from.magnitude > 0.75f)
		{
			yield return WalkAround(at + from.normalized * 0.6f);
			yield return TurnToFace(at);
		}
		broom.PickUp();
		while (!broom.InHand) yield return null;
	}

	/// <summary>
	/// He saw her take a piece, so he knows what she's up to: that one, and every piece on the floor. Call it under black.
	/// Finding her chair down isn't enough for this (Day 266): what's on the floor then waits for the broom.
	/// </summary>
	private IEnumerator TakeAllTheGlass()
	{
		sawShard = false;
		if (player.GetHeldItem() is LampShard) player.ConfiscateHeldItem();
		GlassOnFloor();
		Log($"Took all the glass: {glass.Count} pieces off the floor.");
		broom.TakeAll(glass);
		broomDue = false;
		messRemarked = true;
		float beat = Mathf.Max(0f, glassUnderFade) / 3f;
		broom.PlaySweep();
		yield return new WaitForSeconds(beat);
		broom.PlaySweep();
		yield return new WaitForSeconds(beat);
		broom.PlayGlass();
		yield return new WaitForSeconds(beat);
	}

	/// <summary>
	/// On his way out with glass still on the floor. He looks at what's left of the lamp and goes for a
	/// broom, talking to himself: the line shrinks to nothing as he walks off screen (Jack), so he takes
	/// that walk at the speed the line needs.
	/// </summary>
	private IEnumerator GoForBroom()
	{
		broomDue = true;
		messRemarked = true;
		if (broomLineSaid || string.IsNullOrEmpty(fetchBroomLine) || guardBody == null) yield break;
		broomLineSaid = true;
		strollUntil = Time.time + 5f;   // near enough until the real time's known: it holds her line back (ConPayoff)
		strollPace = guardMoveSpeed;
		yield return TurnToFace(MiddleOfGlass());
		yield return new WaitForSeconds(0.35f);
		// Whatever's still being said gets finished first.
		for (float until = Time.time + 2f; MutterSystem.Instance != null && MutterSystem.Instance.IsActive && Time.time < until;)
			yield return null;

		float far = WalkOffScreen();
		float seconds = Mathf.Max(fetchBroomSeconds, far / Mathf.Max(0.1f, guardMoveSpeed));
		strollPace = Mathf.Max(0.1f, far / Mathf.Max(0.1f, seconds));
		strollUntil = Time.time + seconds;
		Log($"Going for a broom: {far:F1} m to off screen in {seconds:F1} s.");
		if (MutterSystem.Instance != null)
			MutterSystem.Instance.PlayTrailing(fetchBroomLine, MutterSystem.Speaker.Guard, seconds);
	}

	// Something cut his walk short: he stops talking, and walks normally.
	private void StopStrolling()
	{
		strollUntil = 0f;
		if (MutterSystem.Instance != null) MutterSystem.Instance.CutTrailing();
	}

	/// <summary>How far he walks on his way out before the camera loses him, head and feet (m).</summary>
	private float WalkOffScreen()
	{
		Camera cam = Camera.main;
		float walked = 0f;
		Vector3 at = guardBody.position;
		foreach (Vector3 stop in WayOut())
		{
			float leg = Flat(stop - at).magnitude;
			for (float d = 0f; cam != null && d < leg; d += 0.05f)
			{
				Vector3 feet = OnFloor(Vector3.Lerp(at, stop, d / leg));
				Vector3 a = cam.WorldToViewportPoint(feet), b = cam.WorldToViewportPoint(feet + Vector3.up * 1.8f);
				if ((a.y > 1f && b.y > 1f) || (a.y < 0f && b.y < 0f) || (a.x > 1f && b.x > 1f) || (a.x < 0f && b.x < 0f))
					return walked + d;
			}
			walked += leg;
			at = stop;
		}
		return walked;
	}

	private System.Collections.Generic.IEnumerable<Vector3> WayOut()
	{
		if (leanInWaypoints != null)
			for (int i = leanInWaypoints.Length - 1; i >= 0; i--)
				if (leanInWaypoints[i] != null) yield return leanInWaypoints[i].position;
		if (doorAnchor != null) yield return doorAnchor.position;
		if (offstageAnchor != null) yield return offstageAnchor.position;
	}

	// Day 218: his reactions (taunt, tell, notice, "still tight") are ambient. They used to
	// queue as narrative lines, stack up behind each other, and hold up the caught / taken
	// lines that came after.
	private void SayGuard(string[] lines)
	{
		if (MutterSystem.Instance == null || lines == null || lines.Length == 0) return;
		MutterSystem.Instance.PlayAmbient(lines[Random.Range(0, lines.Length)], MutterSystem.Speaker.Guard);
	}

	private void SayGuard(string line)
	{
		if (MutterSystem.Instance == null || string.IsNullOrEmpty(line)) return;
		MutterSystem.Instance.PlayAmbient(line, MutterSystem.Speaker.Guard);
	}

	// Taunts keep him watching. Waited on at the end of LeanIn.
	private IEnumerator HoldWhileLingering()
	{
		while (Time.time < watchExtendUntil) yield return null;
	}

	// Day 249: tied to a chair that's gone over (ChairRestraint, breakOnTip off).
	private bool HerChairDown() =>
		player != null && player.CurrentRestraint is ChairRestraint chair && chair.IsTipped;

	private void FoundHerDown()
	{
		foundDown = true;
		Log("Saw her chair on its side — coming in to haul her up and check.");
		if (!sawShard && !SayCrashLine()) SayGuard(foundDownLines);   // Day 263: the glass in her hand is the bigger news
		if (CurrentState == GuardState.Checking) return;   // already on his way to her
		BeginCheck();
	}

	/// <summary>
	/// Day 249: he's beside her and her chair is down. Under a short fade he sets it back on
	/// its feet where she lies (ChairRestraint.Upright), then the check carries on as usual.
	/// Input is locked for the fade so she can't rock or pull mid-haul.
	/// Day 263: `andTheGlass` = he saw her take a piece, and clears it all up while it's black.
	/// </summary>
	private IEnumerator HaulUp(bool andTheGlass)
	{
		ChairRestraint chair = HerChairDown() ? (ChairRestraint)player.CurrentRestraint : null;
		if (chair == null && !andTheGlass) yield break;
		if (chair != null) Log("Hauling her chair upright.");
		player.enabled = false;
		yield return FadeOverlay(0f, 1f, haulFadeDuration);
		if (chair != null) chair.Upright(player);
		if (andTheGlass) yield return TakeAllTheGlass();
		yield return new WaitForSeconds(0.15f);
		yield return FadeOverlay(1f, 0f, haulFadeDuration);
		player.enabled = true;
		yield return TurnToFace(player.transform.position);
	}

	private void BeginCheck()
	{
		listenStatus = "CHECKING YOUR BONDS";
		// Still walking up: finish the approach, AtDoor turns it into the check.
		if (CurrentState == GuardState.Approaching)
		{
			checkPending = true;
			Log("Suspicion full on the approach — will check on arrival.");
			return;
		}
		if (checkPending) return;
		bool fromDoor = CurrentState == GuardState.AtDoor;
		Log("Suspicion full — checking her bonds.");
		StopAllCoroutines();
		SetLean(false);
		StartCoroutine(CheckBondsPhase(fromDoor));
	}

	/// <summary>
	/// Day 211: he walks in (same route as the lean-in) and examines her bonds. Evidence
	/// decides. Free hands out on the way in are caught by Update, as always.
	/// </summary>
	/// <param name="fromDoor">Route in through the lean-in waypoints. From inside the room
	/// (lean-in, the start of leaving) he goes straight to her.</param>
	private IEnumerator CheckBondsPhase(bool fromDoor, bool debugClean = false)
	{
		checkPending = false;
		herAnswer = null;     // Day 268: he's at her ropes again. Whatever she says next is about that
		edgeWarned = false;   // Day 255: a check spends the edge warning
		if (broom != null) broom.Drop();   // Day 263: whatever he was sweeping can wait
		SetState(GuardState.Checking);

		if (fromDoor && leanInWaypoints != null)
		{
			foreach (Transform wp in leanInWaypoints)
			{
				if (wp == null) continue;
				yield return MoveBodyAtSpeed(wp.position, guardMoveSpeed);
			}
		}
		yield return MoveBodyAtSpeed(ComputeLeanInPoint(), guardMoveSpeed);
		if (player != null) yield return TurnToFace(player.transform.position);
		if (broom != null) broom.SetDown();   // Day 263: he needs both hands

		// Day 249: she's down (tipped before he came, or on his way over). Up first.
		bool allTheGlass = broom != null && sawShard;
		yield return HaulUp(allTheGlass);
		SetLean(true);

		float examine = checkDuration;
		if (allTheGlass && !sweepLineSaid) examine = Mathf.Max(examine, SaySweepLine() - 0.3f);
		yield return new WaitForSeconds(examine);

		// Day 214: whatever she left on the floor goes back on the table.
		if (player != null) player.ReturnStrayItemHome();

		int i = struggle.MostLoosened(out float found);
		float evidence = CheckEvidenceNow;
		if (i >= 0 && found >= evidence && !debugClean)
		{
			Log($"Check: {struggle.bonds[i].name} {found:P0} loose (catches at {evidence:P0} loose) — caught.");
			TriggerCaught(false, byCheck: true);
			yield break;
		}

		listenStatus = "still tight";
		SayGuard(checkClearLines);
		suspicion = 0f;

		// Day 251: nothing loosened at all (she went over before working a knot). He
		// re-ties anyway: wrists first, else the first rope still on her.
		if (i < 0 && struggle != null)
		{
			int w = struggle.WristsIndex;
			if (w >= 0 && struggle.bonds[w].Bound) i = w;
			else for (int k = 0; k < struggle.bonds.Length && i < 0; k++)
				if (struggle.bonds[k].Bound) i = k;
		}

		// Day 240 (slice B step 3): he doesn't just cinch it, he re-ties it. She braces.
		if (cinchDuel && i >= 0)
		{
			yield return new WaitForSeconds(duelLineGap);
			SayGuard(duelStartLines);
			duelOver = false;
			// Day 244: he takes the rope where it is, not at her face.
			yield return StepToRope(i);
			if (struggle.StartDuel(i))
			{
				BeginRope(i);
				Log($"Check: nothing{(debugClean ? " (F7: evidence ignored)" : "")} ({struggle.bonds[i].name} {found:P0} loose, " +
					$"catches at {evidence:P0} loose). Re-tying — duel.");
				listenStatus = "re-tying";
				float until = Time.time + duelTimeout;
				while (!duelOver && Time.time < until) yield return null;
				if (!duelOver) Log("Duel timed out — leaving anyway.");
				SayGuard(duelEndLines);
				StartCoroutine(ConPayoff(lastDuelNet));
				wariness = Mathf.Min(warinessMax, wariness + 1);
				warinessOffstage = 0f;
				Log($"Wariness {wariness}: next check catches at {CheckEvidenceNow:P0}, misses ×{Mathf.Pow(warinessSuspicionMult, wariness):F2}.");
				yield return new WaitForSeconds(0.6f);
				DoneWithHer();
				yield break;
			}
		}

		// Old path (cinchDuel off, or the duel couldn't start).
		if (i >= 0) struggle.Cinch(i, cinchSetback);
		Log($"Check: nothing ({(i >= 0 ? $"{struggle.bonds[i].name} {found:P0} loose" : "clean")}). Cinched.");

		yield return new WaitForSeconds(1f);
		DoneWithHer();
	}

	// Day 266: he has the broom with him and there's glass. That's next. If he hasn't, he goes for it on his way out.
	private void DoneWithHer()
	{
		if (broom != null && broom.Out && GlassOnFloor()) StartCoroutine(SweepPhase(inside: true));
		else StartCoroutine(LeavingPhase());
	}

	private void DebugCheckNow()
	{
		if (CurrentState == GuardState.Checking || CurrentState == GuardState.Caught
			|| CurrentState == GuardState.Downed || struggle == null) return;
		Log("F7 — checking her bonds now (debug). Evidence ignored: always the duel.");
		listenStatus = "CHECKING YOUR BONDS";
		StopAllCoroutines();
		SetLean(false);
		bool inside = CurrentState == GuardState.LeanIn;
		if (!inside && guardBody != null && doorAnchor != null) guardBody.position = OnFloor(doorAnchor.position);
		StartCoroutine(CheckBondsPhase(!inside, debugClean: true));
	}

	// Day 240: the duel tells him things. A flinch is a tell, not a catch (suspicion is spent).
	private void OnDuelFlinch()
	{
		if (struggle == null) return;
		SayGuard(struggle.flinchLines);
	}

	// He stopped tying (caught, downed, stood down): the duel stops with him, no result.
	private void CancelDuel()
	{
		if (struggle != null && struggle.InDuel) struggle.CancelDuel();
		duelOver = true;
		EndRope();
	}

	// Day 242: behind his back, the con lands. Waits until he's stopped looking (or gone).
	// Killed with everything else if he's caught / downed (StopAllCoroutines): no payoff then.
	private IEnumerator ConPayoff(float net)
	{
		float until = Time.time + 6f;
		while (attention > 0f && Time.time < until) yield return null;
		while (Time.time < strollUntil) yield return null;   // Day 263: he's still grumbling about the lamp. Hers lands after.
		yield return new WaitForSeconds(payoffDelay);
		if (struggle == null || caughtSequenceRunning) yield break;
		struggle.NotifyConPayoff(net);
		string[] lines = net >= payoffGoodNet ? payoffGoodLines : net <= payoffBadNet ? payoffBadLines : null;
		if (lines != null && lines.Length > 0 && MutterSystem.Instance != null)
			MutterSystem.Instance.PlayAmbient(lines[Random.Range(0, lines.Length)], MutterSystem.Speaker.Cassie);
		Log($"Con payoff: net {(net >= 0f ? "+" : "")}{net:P0} — {(lines == payoffGoodLines ? "conned him" : lines == payoffBadLines ? "he got her" : "even")}.");
	}

	private float lastDuelNet;

	private void OnDuelEnd(float net)
	{
		duelOver = true;
		lastDuelNet = net;
		EndRope();
		Log($"Duel over: {(net >= 0f ? "+" : "")}{net:P0} on the bond.");
	}

	// Noise while he's NOT looking draws him in. While he IS looking, misses and
	// mashing are read in OnPullResolved (Day 211).
	private void Listen()
	{
		if (CurrentState != GuardState.Offstage && CurrentState != GuardState.Leaving) return;
		if (OutOfEarshot) { listenStatus = "off after a broom, can't hear her"; return; }

		float n = struggle.Noise;
		bool alerted = IsAlerted;
		// Day 265: feel for the give makes one long sound, not a row of misses. Once he's called out he goes on listening
		// for as long as it lasts, and it takes less to bring him.
		float brings = struggle.feelForTheGive ? steps.comesAt : glanceNoise;
		if (alerted && struggle.feelForTheGive && n > steps.goesOnAt) alertUntil = Mathf.Max(alertUntil, Time.time + 0.4f);

		if (n >= inspectNoise || (alerted && n >= brings))
		{
			struggle.SpendNoise();
			StopStrolling();   // Day 263: he breaks off mid-grumble
			alertUntil = 0f;
			listenStatus = "HE HEARD THAT — coming";
			Log($"Heard noise {n:F2} — hurried approach.");
			StopAllCoroutines();
			SetLean(false);
			StartCoroutine(ApproachPhase(true));
		}
		else if (!alerted && n >= glanceNoise)
		{
			struggle.SpendNoise();
			StopStrolling();
			alertUntil = Time.time + alertWindow;
			listenStatus = "he calls out";
			Log($"Heard noise {n:F2} — calls out. Alert {alertWindow}s.");
			if (AudioManager.Instance != null && calloutClip != null)
				AudioManager.Instance.PlaySFX(calloutClip, footstepsVolume, 1f);
			if (MutterSystem.Instance != null && calloutLines != null && calloutLines.Length > 0)
				MutterSystem.Instance.PlayAsGuardBackground(calloutLines[Random.Range(0, calloutLines.Length)]);
		}
	}

	private void TriggerCaught(bool seen, bool byCheck = false)
	{
		if (caughtSequenceRunning) return;
		CancelDuel();
		if (broom != null) broom.Drop();
		sawShard = false;
		herAnswer = null;

		pendingSeen = seen;
		pendingCheck = byCheck && !seen;
		edgeWarned = false;   // Day 255: re-tied, a clean slate on the edge
		bool taken = struggle.Catches + 1 >= struggle.maxCatches;
		listenStatus = seen ? "SAW YOUR HANDS" : byCheck ? "FOUND LOOSE BONDS" : "CAUGHT";
		Log($"CAUGHT ({(seen ? "seen free hands" : byCheck ? "bond check" : "other")}) " +
			$"at attention {attention:F2}, state {CurrentState}.{(taken ? " TAKEN." : "")}");

		StopAllCoroutines();
		SetLean(false);
		StartCoroutine(taken ? TakenPhase() : CaughtPhase());
	}

	/// <summary>
	/// Day 254 (Jack): she bumped the table. If he's looking, that's no squirm: she's going
	/// for the lamp, an escape attempt. Caught: he puts her back and ties her tighter (the
	/// usual catch), and sets the lamp back in the middle. Hops in front of him stay fine.
	/// Returns true if he saw it.
	/// </summary>
	public bool OnTableBump(TableBump table, bool toppled)
	{
		if (struggle == null || stoodDown || frozen || caughtSequenceRunning) return false;
		if (CurrentState == GuardState.Caught || CurrentState == GuardState.Downed) return false;
		if (attention < seenAttention) return false;

		Log($"Saw her bump the table{(toppled ? " (the lamp's going over)" : "")} — escape attempt.");
		pendingBump = true;
		bumpedTable = toppled ? null : table;
		TriggerCaught(false);
		return true;
	}

	// -------------------------------------------------------------------------
	// Day 268 — She gets loose while he's in the room
	// -------------------------------------------------------------------------

	/// <summary>
	/// Her last rope's off. Jack: "if she escapes while he's in the room and facing her (i.e. after he enters but before he
	/// reaches her) he should rush over and she should get caught. Right now he just vanishes." If that's how it is he runs at
	/// her, it ends the way being seen always does, and this is true: she isn't out.
	/// Outside with the door shut, or on his way out with his back to her, he doesn't know, and she is.
	/// </summary>
	public bool RushesHer()
	{
		if (struggle == null || player == null || guardBody == null || stoodDown || frozen || caughtSequenceRunning) return false;
		if (!BetweenHerAndTheDoor()) return false;
		Log($"Her last rope's off in front of him (state {CurrentState}) — he rushes her.");
		listenStatus = "SHE'S LOOSE — RUNNING AT YOU";
		CancelDuel();
		StopAllCoroutines();
		StopStrolling();
		StartCoroutine(RushPhase());
		return true;
	}

	/// <summary>The door's open and he's in it, or he's in here with his eyes her way. Sweeping counts: she'd have to get past him.</summary>
	private bool BetweenHerAndTheDoor()
	{
		switch (CurrentState)
		{
			case GuardState.AtDoor:
			case GuardState.LeanIn:
			case GuardState.Checking:
			case GuardState.Sweeping: return true;
			case GuardState.Approaching: return hallDoor.IsOpen;
			case GuardState.Leaving: return attention >= seenAttention;   // he hasn't looked away yet
			default: return false;
		}
	}

	private IEnumerator RushPhase()
	{
		SetState(GuardState.Rushing);
		player.enabled = false;   // too late to do anything about it. The catch gives it back
		// Cuts in over anything, his own gloat as well: leaning over her he may be halfway through it.
		shouting = MutterSystem.Instance != null && !string.IsNullOrEmpty(rushGuardLine)
			&& MutterSystem.Instance.PlayNow(rushGuardLine, MutterSystem.Speaker.Guard);
		if (broom != null) { broom.Drop(); broom.SetDown(); }   // he needs both hands

		// The way to her: in by the door if he's still outside it, past the waypoints he hasn't got to, round the furniture.
		Vector3 her = player.transform.position, from = guardBody.position;
		var way = new System.Collections.Generic.List<Vector3>();
		if (Flat(her - from).magnitude > rushGrab)
		{
			if (doorAnchor != null && offstageAnchor != null && OutInTheHall()) way.Add(doorAnchor.position);
			if (leanInWaypoints != null)
				foreach (Transform wp in leanInWaypoints)
					if (wp != null && Flat(wp.position - her).magnitude < Flat(from - her).magnitude) way.Add(wp.position);
			if (way.Count > 0) from = way[way.Count - 1];
			Vector3 stand = her + Flat(from - her).normalized * Mathf.Min(leanInStandoff, rushGrab);
			if (broom != null && broom.Route(OnFloor(from), OnFloor(stand), player.transform, bodyCollider, route)) way.AddRange(route);
			else way.Add(stand);
		}

		// He can't believe it. Then he can.
		run.Begin();
		for (float t = 0f; t < rushAfter || (broom != null && !broom.Upright); t += Time.deltaTime)
		{
			StepTurn(FacingFor((way.Count > 0 ? way[0] : her) - guardBody.position));
			if (broom == null || broom.Upright) run.Draw(boxes, steps.Taken, steps.StrideAt(0f), 0f, -0.35f, false, Time.deltaTime);
			yield return null;
		}
		SetLean(false);

		float speed = 0f;
		for (int i = 0; i < way.Count && Flat(her - guardBody.position).magnitude > rushGrab;)
		{
			speed = Mathf.MoveTowards(speed, rushSpeed, rushPickUp * Time.deltaTime);
			StepTurn(FacingFor(way[i] - guardBody.position));
			for (float go = speed * Time.deltaTime; go > 0f && i < way.Count;)
			{
				Vector3 to = OnFloor(way[i]);
				float left = (to - guardBody.position).magnitude;
				guardBody.position = Vector3.MoveTowards(guardBody.position, to, go);
				go -= left;
				if (go >= 0f) i++;   // round the corner without breaking stride
			}
			run.Draw(boxes, steps.Taken, steps.StrideAt(speed), speed, 1f, false, Time.deltaTime);
			yield return null;
		}
		TriggerCaught(true);   // (this stops everything else he was doing, and us)
		StartCoroutine(TakeHoldOfHer(way.Count > 0 ? way[way.Count - 1] : guardBody.position, speed));
	}

	// The picture's going. He takes the last step, both hands out.
	private IEnumerator TakeHoldOfHer(Vector3 stand, float speed)
	{
		float taken = steps.Taken;
		stand = OnFloor(stand);
		for (float t = 0f; t < caughtFadeDuration + 0.1f; t += Time.deltaTime)
		{
			speed = Mathf.Min(speed, Mathf.Sqrt(32f * (stand - guardBody.position).magnitude));
			taken += speed * Time.deltaTime / steps.StrideAt(speed);
			StepTurn(FacingFor(player.transform.position - guardBody.position));
			guardBody.position = Vector3.MoveTowards(guardBody.position, stand, speed * Time.deltaTime);
			run.Draw(boxes, taken, steps.StrideAt(speed), speed, 1f, true, Time.deltaTime);
			yield return null;
		}
		run.Stop(boxes);
	}

	/// <summary>Day 268: he's going, and the door hasn't shut behind him yet.</summary>
	public bool OnHisWayOut => CurrentState == GuardState.Leaving && !stoodDown && !hallDoor.Between(Time.time);

	/// <summary>
	/// Day 202 slipped-out stub: every bond is free and she's leaving. Stop the cycle for
	/// good and put him out of sight. Not Downed — that's the strike's ending, and
	/// SliceCoordinator would play the strike's victory line.
	/// </summary>
	public void StandDown()
	{
		stoodDown = true;
		CancelDuel();
		attention = 0f;
		StopAllCoroutines();
		StopStrolling();
		if (broom != null) broom.PutAway();
		SetLean(false);
		if (guardBody != null && offstageAnchor != null)
			guardBody.position = OnFloor(offstageAnchor.position);
		Log("Stood down — she slipped out.");
	}

	private IEnumerator TakenPhase()
	{
		pendingBump = false;   // Day 254: the last catch has its own lines
		caughtSequenceRunning = true;
		SetState(GuardState.Caught);
		Log("=== TAKEN — last catch ===");

		if (player != null) player.enabled = false;
		yield return FadeAndTieHer();

		if (struggle != null) lastCatch = struggle.RegisterCatch(pendingSeen);

		yield return TalkInTheDark(takenGuardLine, false);

		yield return new WaitForSeconds(takenHoldTime);

		// Day 215: the end card, over the black. Start / R plays again (LevelManager).
		if (EndCard.Instance != null)
		{
			EndCard.Instance.Show(EndCard.Outcome.Taken);
			yield break;
		}

		// Loss. Somewhere worse is a later build; for now, from the top.
		var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
		UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
	}

	// -------------------------------------------------------------------------
	// Public API
	// -------------------------------------------------------------------------

	/// <summary>
	/// Hard-stop the guard cycle and move to Downed. Called by StrikeableGuard
	/// when the strike lands. StopAllCoroutines prevents any pending LeanIn /
	/// Leaving logic from running after the guard is KO'd.
	/// </summary>
	public void OnGuardDowned()
	{
		StopAllCoroutines();
		CancelDuel();
		SetState(GuardState.Downed);
		Log("Guard DOWNED. Cycle stopped.");
	}

	/// <summary>
	/// Stop all guard movement and turning WITHOUT changing state. Called by
	/// StrikeableGuard the instant the strike lands, so the procedural crumple
	/// owns the body transform from frame one — otherwise a mid-walk strike
	/// leaves MoveBodyAtSpeed / StepTurn fighting the crumple until Downed.
	/// State stays LeanIn until OnGuardDowned(); Downed timing is unchanged.
	/// (Day 169)
	/// </summary>
	public void FreezeMovement()
	{
		frozen = true;
		CancelDuel();
		StopAllCoroutines();
		SolidWithHer(false);   // Day 253: his crumple doesn't shove her
		Log("Guard movement frozen (strike landed).");
	}

	// -------------------------------------------------------------------------
	// State Machine Phases
	// -------------------------------------------------------------------------

	private IEnumerator OffstagePhase()
	{
		SetState(GuardState.Offstage);

		// Day 202: randomise WHEN he comes back, never how fast he turns.
		float wait = (struggle != null && offstageRange.y > 0f)
			? Random.Range(offstageRange.x, offstageRange.y)
			: offstageDuration;

		// Snap the body to its offstage anchor — he's out of sight between
		// check-ins. No-op if no body/anchor wired.
		if (guardBody != null && offstageAnchor != null)
		{
			guardBody.position = OnFloor(offstageAnchor.position);
			if (doorAnchor != null)
				guardBody.rotation = FacingFor(doorAnchor.position - offstageAnchor.position);
		}
		SetLean(false);

		// Day 263: out of sight. Whatever's in the pan is gone, and if he went for the broom he has it.
		if (broom != null)
		{
			bool hadIt = broom.Out;
			broom.PutAway();
			broomDue = broomDue && GlassOnFloor();
			hunting = broomDue && !hadIt;
			if (hunting) wait = Random.Range(broomHunt.x, broomHunt.y);
			if (broomDue) broom.Take();
		}
		Log($"Offstage phase — {(hunting ? "looking for a broom" : "waiting")} {wait:F1}s.");

		// Auto-release feign at the start of the offstage window. The guard
		// has left; there's no reason to hold the pose. Covers the case where
		// the player forgets to toggle off manually.
		// Day 202: not on BondStruggle levels — hidden hands are her choice, and
		// cancelling the feign there would put them OUT (CancelFeign routes to
		// BondStruggle.BringHandsOut).
		if (struggle == null && player != null && player.IsFeigning)
			player.CancelFeign();

		yield return new WaitForSeconds(wait);

		// Day 240: time offstage cools him off, one wariness step per warinessDecay seconds.
		if (wariness > 0)
		{
			warinessOffstage += wait;
			while (wariness > 0 && warinessOffstage >= warinessDecay)
			{
				warinessOffstage -= warinessDecay;
				wariness--;
				Log($"Wariness cooled to {wariness}.");
			}
		}
		StartCoroutine(ApproachPhase());
	}

	/// <param name="heard">Day 202: he heard something. Shorter approach, faster turn.</param>
	private IEnumerator ApproachPhase(bool heard = false)
	{
		float duration = heard ? heardApproachDuration : approachDuration;
		hunting = false;
		approachStart = Time.time;
		approachLen = duration;
		approachTurn = Mathf.Min(heard ? heardTurnTime : turnTime, duration);
		hurrying = heard;

		// Day 211: a new visit. Watch state starts clean.
		suspicion = 0f;
		foundDown = false;
		sawShard = false;
		sweepLineSaid = false;
		tellShown = false;
		strayRolled = false;
		checkPending = false;
		lingerAdded = 0f;
		watchExtendUntil = 0f;

		SetState(GuardState.Approaching);
		Log(heard ? "Guard HEARD something — hurried approach." : "Guard approaching — feign window OPEN.");
		if (!heard) listenStatus = "footsteps";

		// Day 265: with BondStruggle he has his own steps (TickSteps). This clip was too quiet to hear over her.
		if (AudioManager.Instance != null && approachFootstepsClip != null && (struggle == null || !steps.Ready))
			AudioManager.Instance.PlaySFX(approachFootstepsClip, footstepsVolume, heard ? 1.25f : 1f);

		// Walk to the door over the approach window — this IS the telegraph the
		// player reacts to. Move duration == approachDuration, so the feign
		// window timing is unchanged from the audio-only version.
		yield return MoveBody(doorAnchor, duration);
		StartCoroutine(AtDoorPhase());
	}

	private IEnumerator AtDoorPhase()
	{
		SetState(GuardState.AtDoor);

		// Day 202: on BondStruggle levels the inspection is continuous. Update judges her hands and
		// what he hears. Day 266: he can't see her from here, so he doesn't stand and inspect either.
		if (struggle != null)
		{
			yield return ListenInDoorway();
			if (checkPending) { StartCoroutine(CheckBondsPhase(true)); yield break; }
			if (broom != null && broom.Out && GlassOnFloor()) { StartCoroutine(SweepPhase()); yield break; }
			Log("Walking in.");
			StartCoroutine(LeanInPhase());
			yield break;
		}

		Log("Guard at door — feign window CLOSED. Inspecting...");

		// Hold beat before sampling — lets the tension land. He turns to look at
		// her inside the hold, so the total hold time is unchanged.
		float holdStart = Time.time;
		if (player != null)
			yield return TurnToFace(player.transform.position);
		float remaining = inspectionHoldDuration - (Time.time - holdStart);
		if (remaining > 0f)
			yield return new WaitForSeconds(remaining);

		// Inspection outcome. Feign is only load-bearing once Cassie has visible
		// escape evidence to hide. No evidence + not feigning = a bound prisoner
		// sitting there — nothing to catch — so it routes to the same lean-in/gloat
		// as a pass. Caught requires BOTH: evidence AND not feigning.
		bool feigning = player != null && player.IsFeigning;
		bool evidence = HasEscapeEvidence();
		bool caught = evidence && !feigning;
		Log($"Inspection: feigning={feigning}, evidence={evidence} -> {(caught ? "CAUGHT" : "SAFE (lean-in)")}");

		if (caught)
			StartCoroutine(CaughtPhase());
		else
			StartCoroutine(LeanInPhase());
	}

	/// <summary>
	/// Day 266: he's come on his own, and some of the time he stops in the doorway and listens. His steps stop, and
	/// nobody knows for how long: randomise WHEN he looks. Anything he hears brings him straight in, and if a noise
	/// brought him here in the first place he doesn't stop at all.
	/// </summary>
	private IEnumerator ListenInDoorway()
	{
		if (hurrying || checkPending || Random.value >= stopsInDoorway) yield break;
		float until = Time.time + Random.Range(doorwayListens.x, doorwayListens.y);
		float before = suspicion;
		listenStatus = "stands in the doorway, listening";
		Log($"Stops in the doorway to listen, {until - Time.time:F1} s.");
		while (Time.time < until)
		{
			if (struggle.Noise >= doorwayHears || suspicion > before || checkPending)
			{
				listenStatus = "heard that from the doorway";
				Log($"Heard her from the doorway (noise {struggle.Noise:F2}, suspicion {suspicion:F2}) — straight in.");
				yield break;
			}
			if (player != null) StepTurn(FacingFor(player.transform.position - guardBody.position));
			yield return null;
		}
	}

	/// <summary>
	/// The close-in: on a passed inspection the guard walks in to Cassie and
	/// gloats in her face. This is the strike window. He does it every check-in,
	/// armed or not — it's his habit. The player has the duration of the walk
	/// plus leanInDuration to press H (Strike); a strike only succeeds if Cassie
	/// is armed (PlayerController.CanStrikeNow gates on the held weapon), so the
	/// unarmed early check-ins are pure threat — he leans in, taunts, leaves.
	///
	/// GuardController does NOT poll for the strike here — PlayerController calls
	/// StrikeableGuard.OnStruck(), which calls OnGuardDowned(), which calls
	/// StopAllCoroutines() on this component. That stops this coroutine
	/// mid-execution: once the guard is down, none of the remaining LeanIn /
	/// Leaving logic should run.
	/// </summary>
	/// <param name="inside">Day 263: he's already in the room (he's been sweeping): straight to her.</param>
	private IEnumerator LeanInPhase(bool inside = false)
	{
		SetState(GuardState.LeanIn);

		// Index the close-gloat line, then increment. Index 0 = first check-in;
		// clamps to the last line once exhausted.
		int idx = Mathf.Min(checkInCount, routineGloatLines.Length - 1);
		checkInCount++;

		Log($"Guard CLOSE-IN (check-in #{checkInCount}) — strike window open.");

		// Scene hook — fire anything wired to the close-in moment (camera nudge,
		// strike-verb hint prompt, etc.).
		onLeanInEntered?.Invoke();

		// Walk the routing waypoints first (door → mid-point(s)), THEN the live
		// final leg to Cassie. The waypoints route him around the bath partition
		// (and anything else) that a naive straight door→Cassie lerp would clip
		// through. He's already in LeanIn for all of it, but CanStrikeNow's
		// proximity gate keeps the strike — and the Strike (H) prompt — closed
		// until the final leg brings him within strikeRange, so being in-state
		// during the far waypoint legs is harmless.
		if (!inside && leanInWaypoints != null)
		{
			foreach (Transform wp in leanInWaypoints)
			{
				if (wp == null) continue;
				yield return MoveBodyAtSpeed(wp.position, guardMoveSpeed);
			}
		}

		// Final leg: close on wherever Cassie actually is — computed from her live
		// position (she's feigning, so frozen for the duration of the walk). State
		// is already LeanIn, so a strike landing mid-walk is valid (she swings as
		// he closes); if it lands, OnGuardDowned's StopAllCoroutines freezes him here.
		if (inside) yield return WalkAround(ComputeLeanInPoint());
		else yield return MoveBodyAtSpeed(ComputeLeanInPoint(), guardMoveSpeed);

		// Square up to her, THEN lean. The last leg ends pointed along the walk
		// (waypoint → standoff point), which is close to her but not at her.
		if (player != null)
			yield return TurnToFace(player.transform.position);
		SetLean(true);

		// In her face now — the taunt. He says the same kind of thing every time;
		// he can't tell this one's different. The player can cut him off by
		// striking (H dismisses the mutter and swings — handled in PlayerController).
		if (MutterSystem.Instance != null)
		{
			// Day 218: he's in her face, he talks now. The gloat cuts in over anything still
			// showing; her reaction queues behind it.
			if (FreshMess())
			{
				messRemarked = true;
				Log("Glass on the floor — the crash line instead of the gloat.");
				MutterSystem.Instance.PlayNow(crashArrivalLine, MutterSystem.Speaker.Guard);
			}
			else if (routineGloatLines.Length > 0)
				MutterSystem.Instance.PlayNow(routineGloatLines[idx], MutterSystem.Speaker.Guard);
			string reply = PickReaction();
			if (!string.IsNullOrEmpty(reply))
				MutterSystem.Instance.Play(reply, MutterSystem.Speaker.Cassie);
		}

		// Hold the strike window. If a strike lands, OnGuardDowned fires
		// StopAllCoroutines — this yield never returns.
		yield return new WaitForSeconds(leanInDuration);
		if (struggle != null) yield return HoldWhileLingering();

		// Window lapsed (no weapon, or the player held off). Guard straightens
		// and leaves; the next check-in is another chance.
		Log("Strike window lapsed. Guard leaving without incident.");
		StartCoroutine(LeavingPhase());
	}

	// Day 253: her reply to the gloat, at random, skipping the one she used last time.
	private int lastReaction = -1;
	private string PickReaction()
	{
		int n = routineReactionLines != null ? routineReactionLines.Length : 0;
		if (n == 0) return null;
		int i = Random.Range(0, n);
		if (n > 1 && i == lastReaction) i = (i + 1 + Random.Range(0, n - 1)) % n;
		lastReaction = i;
		return routineReactionLines[i];
	}

	private IEnumerator LeavingPhase()
	{
		leaveStart = Time.time;
		SetState(GuardState.Leaving);
		Log("Guard leaving — receding to offstage.");

		// Straighten up before he turns away.
		SetLean(false);
		strollUntil = 0f;
		yield return FetchBroom();   // Day 263: no-op unless he stood it down to check her

		if (AudioManager.Instance != null && leaveFootstepsClip != null)
			AudioManager.Instance.PlaySFX(leaveFootstepsClip, footstepsVolume, 1f);

		// Recede to the offstage anchor at walking speed. Speed-based for the
		// same reason as the lean-in: he now leaves from wherever he leaned in
		// (next to Cassie), so the distance varies — a fixed duration would make
		// his exit pace lurch. If no offstage anchor is wired, fall back to a
		// fixed beat so the abstract state machine still paces.
		// Leave by reversing the approach exactly: Cassie → waypoint(s) → door →
		// offstage. The approach ran offstage → door → waypoint(s) → Cassie, so
		// the recede retraces it. The door leg is NOT optional polish: waypoint0 →
		// offstage is not a clear straight line (it clips the partition and the
		// north wall), but routing back out through the doorway the same way he
		// came in is. All legs are speed-based — the door here is just a routing
		// point on the way out, not the feign-window telegraph it is on approach.
		// Body-gated; the abstract fallback below still paces the state machine
		// before any anchors/waypoints are placed.
		// Day 263: glass on the floor, and he hasn't been for the broom.
		if (struggle != null && broom != null && !broomDue && GlassOnFloor()) yield return GoForBroom();
		hunting = broomDue && broom != null && !broom.Out;

		if (guardBody != null)
			foreach (Vector3 stop in WayOut())
				yield return WalkOut(stop);
		if (guardBody == null || offstageAnchor == null)
			yield return new WaitForSeconds(leavingDuration);

		StartCoroutine(OffstagePhase());
	}

	// -------------------------------------------------------------------------
	// Caught Sequence
	// -------------------------------------------------------------------------

	private IEnumerator CaughtPhase()
	{
		if (caughtSequenceRunning)
		{
			Debug.LogWarning("[GuardController] CaughtPhase called while already running. Ignoring.");
			yield break;
		}
		caughtSequenceRunning = true;
		SetState(GuardState.Caught);
		Log("=== CAUGHT sequence START ===");

		// Step 1: Lock player input.
		if (player != null) player.enabled = false;

		// Steps 2 and 3: Fade to black. The sound of him tying her up starts with it and goes on in the dark.
		yield return FadeAndTieHer();

		// Step 4: State mutation — bond escalation + position reset.
		MutateCaughtState();

		// Step 5: What he says (over black, and over the rope), and what she says back (as the lights come on).
		// Day 202: seen-free-hands and escalation catches get their own lines.
		string guardLine = caughtGuardLine;
		string cassieLine = caughtCassieReaction;
		if (struggle != null)
		{
			if (lastCatch.seen && !string.IsNullOrEmpty(caughtSeenGuardLine))
				guardLine = caughtSeenGuardLine;
			else if (pendingCheck && !string.IsNullOrEmpty(caughtCheckGuardLine))
				guardLine = caughtCheckGuardLine;
			else if (pendingBump && !string.IsNullOrEmpty(caughtBumpGuardLine))
				guardLine = caughtBumpGuardLine;
			if ((lastCatch.addedLimbs & BoundLimbs.Elbows) != 0 && !string.IsNullOrEmpty(escalationCassieReaction))
				cassieLine = escalationCassieReaction;   // Day 267: "My ELBOWS?" Only the catch that ties them
		}

		pendingBump = false;   // Day 254: read above for the line; MutateCaughtState already used it

		// Step 6: His, in the dark, then fade in.
		yield return TalkInTheDark(guardLine, true);

		// Snap the guard back offstage while the screen is still black, so he isn't
		// seen popping from the door after fade-in. After his line (Day 216), so the
		// line reads from where he caught her, not from the hall. Day 265: the door shuts
		// behind him here (TickDoor), as the lights come back.
		// Day 268: not on the catch before the last. Then he has one more thing to say, and he says it to her face.
		bool warns = struggle != null && lastCatch.catches == struggle.maxCatches - 1
			&& !string.IsNullOrEmpty(lastWarningGuardLine) && MutterSystem.Instance != null && guardBody != null;
		if (warns) LeanOverHer();
		else if (guardBody != null && offstageAnchor != null)
			guardBody.position = OnFloor(offstageAnchor.position);

		// Step 7: Fade in. Day 265: and what he's added to her shines (BondRopes).
		// Day 268 (Jack): her line comes with the picture. Unless he's still there: then it's his, and hers waits till he's out.
		if (struggle != null) struggle.NotifyLightsBack();
		if (warns)
		{
			MutterSystem.Instance.PlayNow(lastWarningGuardLine, MutterSystem.Speaker.Guard);
			herAnswer = string.IsNullOrEmpty(cassieLine) ? null : cassieLine;
			outFor = 0f;
		}
		else if (MutterSystem.Instance != null && !string.IsNullOrEmpty(cassieLine))
			MutterSystem.Instance.PlayNow(cassieLine, MutterSystem.Speaker.Cassie);
		yield return FadeOverlay(1f, 0f, caughtFadeDuration);

		// Step 8: Release input and restart cycle.
		if (player != null) player.enabled = true;

		caughtSequenceRunning = false;
		Log("=== CAUGHT sequence END. Restarting cycle. ===");

		if (!warns)
		{
			StartCoroutine(OffstagePhase());
			yield break;
		}
		// From here it's a lean-in like any other, and it ends like one: he straightens up and goes.
		while (SaysSitTight) yield return null;
		StartCoroutine(LeavingPhase());
	}

	/// <summary>
	/// Day 268: the lights are back and he's telling her to sit tight. He's just tied every rope on her himself, so until he's
	/// said it nothing she does counts against her. The next catch is the last one, and the player's keys have only just come
	/// back: still tapping from before it went dark mustn't bring him down on her.
	/// </summary>
	private bool SaysSitTight => CurrentState == GuardState.LeanIn && MutterSystem.Instance != null
		&& MutterSystem.Instance.Saying(MutterSystem.Speaker.Guard, out string line, out _) && line == lastWarningGuardLine;

	private string herAnswer;   // Day 268: what she'd say to him, if he weren't standing over her
	private float outFor;       // how long he's been on the other side of a shut door

	/// <summary>
	/// Day 268, Jack: "her "pretty sharp for a henchman" plays after he leaves the room". So the door has shut behind him
	/// and nobody else is talking. It isn't in the sequence, because a noise that turns him round stops all of those. Then
	/// she says it when he does leave. If he checks her ropes first, or her hands come loose, the moment has gone.
	/// </summary>
	private void AnswerOnceHesOut()
	{
		if (herAnswer == null) return;
		if (struggle.HandsFree) { herAnswer = null; return; }
		bool gone = (CurrentState == GuardState.Leaving || CurrentState == GuardState.Offstage) && hallDoor.Between(Time.time);
		outFor = gone ? outFor + Time.deltaTime : 0f;
		MutterSystem m = MutterSystem.Instance;
		if (!gone || outFor < answersAfterDoor || m == null || m.IsActive
			|| m.AmbientFrom(MutterSystem.Speaker.Guard) || m.AmbientFrom(MutterSystem.Speaker.Cassie)) return;
		m.Play(herAnswer, MutterSystem.Speaker.Cassie);
		herAnswer = null;
	}

	/// <summary>
	/// Day 268, Jack, on the catch before the last: "Right now they combine, which feels rushed. Let's play the first one over
	/// the black, and then fire the 2nd one ("sit tight") on the fade back in." So that's where he is when the picture comes
	/// back: where he leans in on any visit, his face in hers. Call it under black.
	/// </summary>
	private void LeanOverHer()
	{
		// Nothing she did before this counts any more: she's been tied again.
		suspicion = 0f;
		lingerAdded = 0f;
		watchExtendUntil = 0f;
		foundDown = tellShown = checkPending = false;
		strayRolled = true;

		Vector3 her = player.transform.position, from = guardBody.position;
		if (leanInWaypoints != null)
			foreach (Transform wp in leanInWaypoints)
				if (wp != null) from = wp.position;
		guardBody.position = OnFloor(her + Flat(from - her).normalized * leanInStandoff);
		guardBody.rotation = FacingFor(her - guardBody.position);
		SetState(GuardState.LeanIn);
		SetLean(true);
	}

	private void MutateCaughtState()
	{
		if (player == null) return;

		// Day 249: caught while her chair was down. Right it before the reset moves her.
		if (player.CurrentRestraint is ChairRestraint downChair && downChair.IsTipped)
			downChair.Upright(player);

		if (struggle != null)
		{
			// Day 202: proto catch rules, applied under the fade. Setback + tighten on
			// every bond, wrists from scratch if he saw her hands, reserve bonds tied
			// on (elbows, first catch). BondStruggle re-syncs BoundLimbs + WristsFree.
			lastCatch = struggle.RegisterCatch(pendingSeen);
			Log($"Caught {lastCatch.catches}/{struggle.maxCatches}" +
				$"{(lastCatch.seen ? " (seen free hands)" : "")}" +
				$"{(lastCatch.addedBond != null ? $", tied on {lastCatch.addedBond}" : "")}.");
		}
		else
		{
			// Bond escalation — add the configured bond (if any).
			if (caughtBondToAdd != 0 && player.CurrentRestraint != null)
			{
				player.CurrentRestraint.AddBondState(caughtBondToAdd);
				Log($"Caught bond escalation: added {caughtBondToAdd}. " +
					$"New BoundLimbs = {player.CurrentRestraint.BoundLimbs}");
			}

			// Reset bond cut progress — the guard re-ties her. ResetBondProgress
			// also clears PlayerController.wristsFree so phase 1 restarts correctly
			// if she was caught after having freed her wrists.
			player.ResetBondProgress();
		}

		// Disarm on re-bind: the guard takes what's in her hands. Whether it comes
		// back is the item's policy (Pickupable.returnedOnDisarm) — the bottle is
		// returned to the table because it's the only weapon and the only win path,
		// and it reads as his hubris: he keeps leaving it within her reach.
		player.DisarmHeldItem();

		// Position reset. Day 202: BondStruggle levels go back to where she started.
		if (struggle != null && respawnAtStartPosition)
		{
			player.transform.SetPositionAndRotation(playerStartPos, playerStartRot);
			if (player.Rb != null)
			{
				player.Rb.position = playerStartPos;
				player.Rb.rotation = playerStartRot;
				player.Rb.linearVelocity = Vector3.zero;
				player.Rb.angularVelocity = Vector3.zero;
			}
			Log($"Position reset to level start {playerStartPos}.");
		}
		else if (caughtRespawnPoint != null)
		{
			player.transform.position = caughtRespawnPoint.position;
			player.transform.rotation = caughtRespawnPoint.rotation;
			Log($"Position reset to {caughtRespawnPoint.position}.");
		}

		// Day 254: caught at the table. He sets the lamp back in the middle (her bumps start
		// over). If the bump he saw toppled it, it's already falling: nothing to put back.
		if (pendingBump && bumpedTable != null) bumpedTable.ResetLamp();
		bumpedTable = null;

		// Scene-specific resets.
		onCaughtReset?.Invoke();

		// Day 216: the snap offstage moved to CaughtPhase, after his line. His floating
		// text hangs over his head, so snapping here sent the caught line to the hall.
	}

	// -------------------------------------------------------------------------
	// Helpers
	// -------------------------------------------------------------------------

	private Coroutine tying;   // the sound of him at it. It goes on once the picture's gone
	private bool shouting;     // Day 268: he shouted as he ran at her, and he gets to the end of it

	// Day 265: the two go together, so the first haul on the rope lands while the picture is still going.
	// Day 268: done as soon as it's black. TalkInTheDark waits for the rest of it.
	private IEnumerator FadeAndTieHer()
	{
		tying = null;
		if (struggle != null && tieUp.Ready && (caughtRebindSfx == null || caughtRebindSfx.Length == 0))
		{
			// Whatever he was in the middle of saying doesn't hang there in the dark. Except the shout: from right beside
			// her he has her in a fifth of a second, and it would be gone before it's read.
			if (!shouting && MutterSystem.Instance != null) MutterSystem.Instance.ForceDismissAndClear();
			tying = StartCoroutine(tieUp.Play(struggle.Catches));
		}
		yield return FadeOverlay(0f, 1f, caughtFadeDuration);
		if (tying == null) yield return PlayCaughtSfxSequence();
	}

	/// <summary>
	/// Day 268, Jack: "the timing on the line deliveries when she gets caught feels off. They fire on the fade back in. Let's
	/// fire them over the black screen... alongside the caught sounds (the rope, the "ow hey")." And when he'd played that:
	/// "let's have HER line play on the fade-in, but HIS line plays over the black."
	/// So his comes as it goes black, over the rope. Once he's said it there's one more haul and one more tug, and it's that
	/// one she's complaining about when the picture comes back. This is done when he is.
	/// </summary>
	private IEnumerator TalkInTheDark(string his, bool oneMoreTug)
	{
		MutterSystem m = MutterSystem.Instance;
		if (m != null)
		{
			while (shouting && m.Saying(MutterSystem.Speaker.Guard, out _, out _)) yield return null;

			// Day 218: his cuts in (PlayNow).
			if (!string.IsNullOrEmpty(his)) m.PlayNow(his, MutterSystem.Speaker.Guard);
			else m.ForceDismissAndClear();
			while (m.Saying(MutterSystem.Speaker.Guard, out _, out _)) yield return null;
		}
		shouting = false;
		if (tying != null)
		{
			yield return tying;
			if (oneMoreTug) yield return tieUp.PlayOn();
		}
		tying = null;
		while (m != null && m.IsActive) yield return null;
	}

	private IEnumerator PlayCaughtSfxSequence()
	{
		if (caughtRebindSfx == null || caughtRebindSfx.Length == 0) yield break;

		foreach (AudioClip clip in caughtRebindSfx)
		{
			if (clip == null) continue;
			if (AudioManager.Instance != null)
				AudioManager.Instance.PlaySFX(clip, caughtRebindSfxVolume, 1f);
			yield return new WaitForSeconds(clip.length);
		}
	}

	/// <summary>
	/// Lerp the guard body to a target anchor over `duration` seconds. Used ONLY
	/// for the door approach, where the duration IS the feign window — a gameplay
	/// clock, deliberately fixed regardless of distance. (Distance-varying walks —
	/// lean-in, leaving — use MoveBodyAtSpeed instead.) Degrades gracefully: if no
	/// body or target is wired it just waits out the duration so the feign-window
	/// timing is preserved even before the movement anchors are placed.
	/// </summary>
	private IEnumerator MoveBody(Transform target, float duration)
	{
		if (guardBody == null || target == null)
		{
			yield return new WaitForSeconds(duration);
			yield break;
		}

		Vector3 start = guardBody.position;
		Vector3 end = OnFloor(target.position);
		Quaternion face = FacingFor(end - start);
		float t = 0f;
		while (t < duration)
		{
			t += Time.deltaTime;
			guardBody.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / duration));
			StepTurn(face);
			yield return null;
		}
		guardBody.position = end;
	}

	/// <summary>
	/// Move the guard body to an explicit world point at a constant `speed`
	/// (metres/second), so a longer walk simply takes longer rather than moving
	/// faster. Used for the variable-distance walks — the lean-in to Cassie and
	/// the recede offstage. Falls back to an immediate return if there's no body
	/// (the strike window / offstage wait provides pacing in abstract mode).
	/// </summary>
	private IEnumerator MoveBodyAtSpeed(Vector3 end, float speed)
	{
		if (guardBody == null) yield break;

		end = OnFloor(end);

		Vector3 start = guardBody.position;
		float distance = Vector3.Distance(start, end);

		// Degenerate cases: zero distance, or a non-positive speed that would
		// divide-by-zero / never arrive. Snap and bail.
		if (distance < 0.0001f || speed <= 0f)
		{
			guardBody.position = end;
			yield break;
		}

		float duration = distance / speed;
		Quaternion face = FacingFor(end - start);
		float t = 0f;
		while (t < duration)
		{
			t += Time.deltaTime;
			guardBody.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / duration));
			StepTurn(face);
			yield return null;
		}
		guardBody.position = end;
	}

	/// <summary>
	/// One leg of the way out. The usual walk, except while he's saying the broom line (Day 263):
	/// then he goes at strollPace, and picks up again once he's off screen and it's over.
	/// </summary>
	private IEnumerator WalkOut(Vector3 end)
	{
		if (Time.time >= strollUntil) { yield return MoveBodyAtSpeed(end, guardMoveSpeed); yield break; }
		end = OnFloor(end);
		Quaternion face = FacingFor(end - guardBody.position);
		while ((guardBody.position - end).sqrMagnitude > 0.000001f)
		{
			float pace = Time.time < strollUntil ? strollPace : guardMoveSpeed;
			guardBody.position = Vector3.MoveTowards(guardBody.position, end, pace * Time.deltaTime);
			StepTurn(face);
			yield return null;
		}
	}

	/// <summary>
	/// Body rotation that points the MODEL's front along a world direction
	/// (yaw only). Zero-length direction keeps the current rotation.
	/// </summary>
	private Quaternion FacingFor(Vector3 direction)
	{
		if (guardBody == null) return Quaternion.identity;
		direction.y = 0f;
		if (direction.sqrMagnitude < 0.0001f) return guardBody.rotation;
		return Quaternion.LookRotation(direction.normalized, Vector3.up) * facingOffset;
	}

	/// <summary>
	/// Flatten a move/snap target to the guard's authored height when
	/// lockBodyHeight is on. Anchor/waypoint Y is ignored. (Day 171)
	/// </summary>
	private Vector3 OnFloor(Vector3 p)
	{
		if (lockBodyHeight && guardBody != null) p.y = bodyY;
		return p;
	}

	/// <summary>One frame of turning toward `target` at turnSpeed. 0 = snap.</summary>
	private void StepTurn(Quaternion target)
	{
		if (guardBody == null) return;
		guardBody.rotation = turnSpeed <= 0f
			? target
			: Quaternion.RotateTowards(guardBody.rotation, target, turnSpeed * Time.deltaTime);
	}

	/// <summary>Turn in place until facing a world point. Used at the door and
	/// at the end of the lean-in walk.</summary>
	private IEnumerator TurnToFace(Vector3 worldPoint)
	{
		if (guardBody == null) yield break;
		Quaternion target = FacingFor(worldPoint - guardBody.position);
		while (Quaternion.Angle(guardBody.rotation, target) > 0.5f)
		{
			StepTurn(target);
			yield return null;
		}
		guardBody.rotation = target;
	}

	// -------------------------------------------------------------------------
	// Day 244 — On the rope: he stands at the bond and his body does the yank
	// -------------------------------------------------------------------------

	private bool onRope;
	private Vector3 ropeBasePos;
	private Quaternion ropeBaseRot;
	private Vector3 ropeAway;   // flat, from the bond toward him: the way he leans

	/// <summary>Where he stands to tie bond i: beside the bond, on the side he's nearer. Day 266: if that's in the
	/// furniture he takes the other side (`round`). She goes down right by the table now.</summary>
	private Vector3 ComputeRopePoint(int i, out bool round)
	{
		round = false;
		if (guardBody == null || player == null) return guardBody != null ? guardBody.position : Vector3.zero;
		Vector3 her = player.transform.position;
		Vector3 bond = struggle != null && struggle.TryAnchorWorld(i, out Vector3 a) ? a : her;
		Vector3 side = player.transform.right;
		side.y = 0f;
		if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
		side.Normalize();
		Vector3 me = guardBody.position;
		if (Flat(bond - side * ropeSideOffset - me).sqrMagnitude < Flat(bond + side * ropeSideOffset - me).sqrMagnitude) side = -side;
		Vector3 Beside(Vector3 way)
		{
			Vector3 p = bond + way * ropeSideOffset;
			Vector3 fromHer = Flat(p - her);
			if (fromHer.sqrMagnitude < ropeMinFromHer * ropeMinFromHer)
				p = her + (fromHer.sqrMagnitude > 0.0001f ? fromHer.normalized : way) * ropeMinFromHer;
			p.y = me.y;
			return p;
		}
		Vector3 near = Beside(side), far = Beside(-side);
		round = GuardBroom.InFurniture(near, player.transform, bodyCollider)
			&& !GuardBroom.InFurniture(far, player.transform, bodyCollider);
		return round ? far : near;
	}

	private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

	/// <summary>Straighten, step to the bond's side, face the bond, bend to it.</summary>
	private IEnumerator StepToRope(int i)
	{
		if (guardBody == null || ropeSideOffset <= 0f) yield break;
		SetLean(false);
		Vector3 spot = ComputeRopePoint(i, out bool round);
		if (round) yield return WalkAround(spot);
		else yield return MoveBodyAtSpeed(spot, guardMoveSpeed);
		Vector3 bond = struggle.TryAnchorWorld(i, out Vector3 a) ? a
			: player != null ? player.transform.position : guardBody.position;
		yield return TurnToFace(bond);
		SetLean(true);
	}

	private void BeginRope(int i)
	{
		if (guardBody == null) return;
		ropeBasePos = guardBody.position;
		ropeBaseRot = guardBody.rotation;
		Vector3 bond = struggle.TryAnchorWorld(i, out Vector3 a) ? a
			: player != null ? player.transform.position : guardBody.position + guardBody.forward;
		ropeAway = Flat(guardBody.position - bond);
		ropeAway = ropeAway.sqrMagnitude > 0.0001f ? ropeAway.normalized : -Flat(guardBody.forward).normalized;
		onRope = true;
		struggle.RopeFrom = ropeBasePos;   // she's pulled toward where he hauls from
		SolidWithHer(false);
	}

	private void EndRope()
	{
		if (!onRope) return;
		onRope = false;
		if (struggle != null) struggle.RopeFrom = null;
		if (guardBody != null)
		{
			guardBody.position = ropeBasePos;
			guardBody.rotation = ropeBaseRot;
		}
		solidPending = !frozen;   // solid again once he's clear of her, not inside her
	}

	/// <summary>Day 253: collisions between his body and her (her and the chair) on or off.
	/// Only that pair: nothing else about his collider changes.</summary>
	private void SolidWithHer(bool solid)
	{
		if (!solid) solidPending = false;
		if (bodyCollider == null || player == null) return;
		foreach (Collider hers in player.GetComponentsInChildren<Collider>())
			Physics.IgnoreCollision(bodyCollider, hers, !solid);
	}

	// Turning him solid while he overlaps her chair would shove it, so wait until the boxes part.
	private bool OverlapsHer()
	{
		if (bodyCollider == null || player == null) return false;
		foreach (Collider hers in player.GetComponentsInChildren<Collider>())
			if (!hers.isTrigger && bodyCollider.bounds.Intersects(hers.bounds)) return true;
		return false;
	}

	// After the coroutines move him: the take-up and the yank, on her clock (NextTugTime /
	// LastTugPeak), so his lean back and her jolt are the same event.
	void LateUpdate()
	{
		if (solidPending && !OverlapsHer()) { solidPending = false; SolidWithHer(true); }
		if (!onRope || guardBody == null || struggle == null) return;
		if (!struggle.InDuel) { EndRope(); return; }

		// Day 245: his clock runs ropeLeadTime ahead of hers. If he's already past the coming
		// peak, that peak is his "last" (her body hasn't been jerked yet).
		float now = Time.time + ropeLeadTime;
		float wind = 0f, tug = 0f;
		float next = struggle.NextTugTime;
		float nextScale = struggle.NextTugScale;
		float last = struggle.LastTugPeak;
		float lastScale = struggle.LastTugScale;
		if (next > 0f && now >= next) { last = next; lastScale = nextScale; next = -1f; }
		if (next > 0f)
		{
			float lead = next - now;
			if (lead >= 0f && lead < ropeLead)
			{
				float set = Mathf.Clamp(ropeSetAt, 0.01f, ropeLead - 0.01f);
				wind = lead > set ? Mathf.SmoothStep(0f, 1f, (ropeLead - lead) / (ropeLead - set)) : 1f;
				if (lead <= set) tug = Mathf.Pow(1f - lead / set, 2f);
				wind *= nextScale;
				tug *= nextScale;
			}
		}
		float since = now - last;
		float settle = ropeRecoil + Mathf.Max(0f, ropeFollowThrough);
		if (since >= 0f && since < settle)
		{
			float r = Mathf.SmoothStep(1f, 0f, since / Mathf.Max(0.001f, settle)) * lastScale;
			tug = Mathf.Max(tug, r);
			wind = Mathf.Max(wind, r);
		}

		// Day 244b: braced, she doesn't come, so his haul stops dead short.
		if (struggle.Braced) tug = Mathf.Min(tug, ropeBracedStop);

		float lean = ropeWindupLean * wind + ropeYankLean * tug;
		Vector3 axis = Vector3.Cross(Vector3.up, ropeAway);   // tips his top toward ropeAway
		guardBody.rotation = Quaternion.AngleAxis(lean, axis) * ropeBaseRot;
		guardBody.position = ropeBasePos + ropeAway * (ropeYankStep * tug);
	}

	/// <summary>
	/// Swap between the upright and leaning guard models. No-op if the lean
	/// model isn't wired, so an unwired scene keeps the upright guard.
	/// </summary>
	private void SetLean(bool lean)
	{
		if (leanModel == null) return;
		if (standingModel != null) standingModel.SetActive(!lean);
		leanModel.SetActive(lean);
	}

	/// <summary>
	/// The world point the guard steps to when he leans in: leanInStandoff
	/// metres in front of Cassie, on the side he's approaching from (his
	/// current position, i.e. the door), so he stops at her face without
	/// overlapping her. Computed at the moment of lean-in — she's feigning and
	/// therefore stationary, so a one-shot snapshot is accurate. Keeps his own
	/// height so he doesn't sink into the floor.
	/// </summary>
	private Vector3 ComputeLeanInPoint()
	{
		if (guardBody == null) return Vector3.zero;
		if (player == null) return guardBody.position;

		Vector3 cassie = player.transform.position;
		Vector3 fromCassieToGuard = guardBody.position - cassie;
		fromCassieToGuard.y = 0f;

		// Degenerate case (guard already on top of her): just hold position.
		if (fromCassieToGuard.sqrMagnitude < 0.0001f) return guardBody.position;

		Vector3 point = cassie + fromCassieToGuard.normalized * leanInStandoff;
		point.y = guardBody.position.y;
		return point;
	}

	private IEnumerator FadeOverlay(float from, float to, float duration)
	{
		if (fadeOverlay == null) yield break;

		if (to > from) fadeOverlay.blocksRaycasts = true;

		float t = 0f;
		while (t < duration)
		{
			t += Time.deltaTime;
			fadeOverlay.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
			yield return null;
		}
		fadeOverlay.alpha = to;

		if (to <= 0f) fadeOverlay.blocksRaycasts = false;
	}

	private void SetState(GuardState newState)
	{
		CurrentState = newState;
		OnStateChanged?.Invoke(newState);
		Log($"State → {newState}");
	}

	private void Log(string msg)
	{
		if (verboseLogging) Debug.Log($"[Guard] {msg}");
	}

	/// <summary>
	/// True when Cassie is visibly mid-escape — the state a feign conceals.
	/// Wrists already free, any bond-cut progress, or a tool in hand. All three
	/// read from existing PlayerController surface. Moved-from-spawn intentionally
	/// excluded: noisy under struggle jitter, redundant in the VS.
	/// </summary>
	private bool HasEscapeEvidence()
	{
		if (player == null) return false;
		return player.WristsFree
			|| player.StruggleProgress > 0
			|| player.GetHeldItem() != null;
	}
}
