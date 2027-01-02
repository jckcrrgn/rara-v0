// BondStruggle.cs — Day 202. The StruggleProto loop, moved onto Cassie.
//
// Ports the Day 197–201 prototype (Prototype/StruggleProto.cs) into the real player:
// one bond at a time, pull on the pulse, noise, untie once the wrists are free, hide
// your hands. Values are the proto's, including the Day 200 locked set. The CAPTOR half
// of the proto does NOT live here — it lives in GuardController, which reads Noise and
// HandsOut from this component and calls RegisterCatch when he catches her.
//
// OPT-IN. Add this next to PlayerController and PlayerController routes Struggle through
// it. Without it, the legacy single-Bond path (Act 1, tool-gated, barehand = 0) runs
// exactly as before. L1–L6 are untouched.
//
// OWNS
//   - Bond list (progress 0..1, tightness, knot), selection, rhythm, untie, hide.
//   - Noise (0..1), decaying. Guard listens; chair hops add to it.
//   - Hands state. Out after untying or taking an item with free hands. Stay out until
//     the player hides them (Day 201: hiding is a conscious choice to feign). Hidden =
//     PlayerController.IsFeigning, so CassieSitDriver's feign pose follows for free.
//   - BoundLimbs on the active restraint, recomputed from the bonds, so ChairRestraint's
//     kick / movement modifiers keep working.
//   - Wrists free -> PlayerController.WristsFree -> OnWristsFreed (bottle / strike path).
//   - Every bond free -> slipped out (Day 202 stub for the free state): second win.
//
// EVERY ROPE COSTS HER (Day 267, Jack): "Bonds are the literal and mechanical constraints on Cass, and each one
// must matter. The cost of each bond is that she must expend time and energy escaping each one." A rope you can
// see round a limb is a bond here, with its own knot, and comes off on its own.
//
// BARE HANDS MAKE PROGRESS (GDD Day 201 supersedes Bond.cs's Day 31 rule). Tools are
// multipliers: a reachable EnvironmentalTool (the TableEdge) on the wrists, or a held
// tool. A bond with barehandGain 0 (cuffs) needs one.
//
// Controls                keyboard          pad
//   select bond           arrows            right stick (flick) — only with chooseBond (Day 265)
//   struggle (on pulse)   Space             RT
//   untie (follow knot)   IJKL              D-pad     (hands free only; not elbows)
//   hide hands / feign    G                 LB
//   move the chair        Shift + WASD      LT + left stick
//   pick up / set down    E                 A         (Day 214: A again sets it down)
//   strike                H                 X
//   Feel for the give     mouse (click      both sticks. LT held: left stick moves the chair,
//     (Day 265, no RT)    to take hold)     right stick rocks it
//   restart               R                 Start     (LevelManager)
// Pad setup: see RaraInput.cs.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerController))]
public class BondStruggle : MonoBehaviour
{
	[System.Serializable]
	public class StruggleBond
	{
		public string name;
		[Tooltip("Day 208: FALLBACK only. Selection is relative, in screen space, from the anchors " +
			"below. This is used as a stand-in screen position when there's no camera or rig.")]
		public Vector2 dir;
		[Tooltip("Day 208: bones whose midpoint is where this bond sits on her body, for relative " +
			"selection. Empty = derived from limb (Elbows: forearms, Wrists: hands, Ankles: feet, " +
			"Knees: shins). Set it for a one-sided bond, e.g. LeftFoot for an ankle tied to its own " +
			"chair leg.")]
		public HumanBodyBones[] anchors;
		[Tooltip("BoundLimbs flag this bond holds on the restraint. Both ankle bonds map to " +
			"Ankles; Ankles + AnkledToChair clear only when both are free.")]
		public BoundLimbs limb;
		[Tooltip("Bound at level start. Off = held in reserve until addedOnCatch.")]
		public bool startsBound = true;
		[Tooltip("Catch number that ties this bond on (1 = first catch). 0 = never.")]
		public int addedOnCatch;
		[Tooltip("Can be untied once her hands are free. Off for elbows (can't reach) and " +
			"wrists (they ARE the hands).")]
		public bool untieable = true;
		[Tooltip("Environmental tools (table edge, nail) reach this bond. Wrists and elbows " +
			"(Day 220): both are behind her back, so backing up to the edge saws either.")]
		public bool envToolsReach;
		[Tooltip("Barehand pull effectiveness. 1 = rope. 0 = needs a tool or key (cuffs).")]
		public float barehandGain = 1f;

		[Tooltip("Day 213: rope objects shown while this bond is bound. Hidden when it's freed, " +
			"back on when a catch re-ties it. Empty = no rope. Wrists stay on HideWhenBondBroken.")]
		public GameObject[] ropes;
		[Tooltip("Day 213: where the knot sits on the rope (an empty, child of the rope). Set = the " +
			"hands reach here and the bight cue pins here, instead of anchor midpoint + knotOffset. " +
			"Empty = computed knot, as before.")]
		public Transform knotPoint;

		[System.NonSerialized] public bool active;
		[System.NonSerialized] public float progress;
		[System.NonSerialized] public float tightness = 1f;
		[System.NonSerialized] public List<int> knot = new List<int>();

		public bool Bound => active && progress < 1f;
	}

	public struct CatchResult
	{
		public bool taken;
		public bool seen;
		public string addedBond;        // everything new he tied on, by name. null if nothing was
		public BoundLimbs addedLimbs;   // and where
		public int catches;
	}

	[Header("Bonds")]
	public StruggleBond[] bonds =
	{
		new StruggleBond { name = "Elbows",  dir = Vector2.up,    limb = BoundLimbs.Elbows,
			startsBound = false, addedOnCatch = 1, untieable = false, envToolsReach = true },
		new StruggleBond { name = "Wrists",  dir = Vector2.down,  limb = BoundLimbs.Wrists,
			untieable = false, envToolsReach = true, barehandGain = 0.4f },
		// Day 208: her ankles are tied TOGETHER — one rope, one bond. Separate L/R ankle bonds
		// come back when a level ties each ankle to its own chair leg (set their anchors).
		new StruggleBond { name = "Ankles",  dir = new Vector2(0f, -2f), limb = BoundLimbs.Ankles },
	};
	// Day 267. Before, he tied these on and they fell off with her ankle rope. Kept out of the list above so that a
	// scene saved with the old list gets them too.
	[Tooltip("The ropes round her knees: above them from the first catch, below them from the second. They go in the " +
		"list above, just before her ankles, when the level starts, so she works her way down her legs. BondRopes draws " +
		"them, by name. A level that lists its own knee ropes above keeps those.")]
	public StruggleBond[] kneeRopes =
	{
		new StruggleBond { name = "Knees", dir = new Vector2(0f, -1.5f), limb = BoundLimbs.Knees,
			startsBound = false, addedOnCatch = 1 },
		new StruggleBond { name = "Shins", dir = new Vector2(0f, -1.75f), limb = BoundLimbs.Knees,
			startsBound = false, addedOnCatch = 2, anchors = new[] { HumanBodyBones.LeftLowerLeg,
				HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot } },
	};

	[Tooltip("Day 267 (Jack): \"If she gets caught once, her ankles are bound together TO the chair leg.\" From this catch on " +
		"he ties them to it as well as to each other, and she can only back the chair up little by little " +
		"(ChairRestraint, Tied Scoot Distance). BondRopes draws that rope. 0 = from the start.")]
	public int chairLegFromCatch = 1;

	[Header("Rhythm")]
	public float beatInterval = 0.7f;
	[Range(0, 1)] public float goodWindow = 0.6f;
	public float gainPerPull = 0.08f;
	public float spamGap = 0.25f;
	[Tooltip("Day 237: where scoring centres, in seconds from the beat (− = early). The cue doesn't " +
		"move; only the judge does. Bout-cue runs (beatShape 3) landed −5 / −48 / −58 ms, R 0.94–0.97, " +
		"pooled ~−38. The timing log stays raw so this can be re-checked against testers.")]
	public float judgeOffset = -0.035f;

	[Header("Perfect pulls + streak (Day 237, slice A)")]
	[Tooltip("Accuracy at or above this is Great. Below it (and ≥ goodWindow) is Good.")]
	[Range(0, 1)] public float greatThreshold = 0.85f;
	[Tooltip("Accuracy at or above this is Perfect. 0.93 ≈ ±25 ms at beatInterval 0.7.")]
	[Range(0, 1)] public float perfectThreshold = 0.93f;
	[Tooltip("Gain per tier, replacing the old straight-line accuracy factor (0.6–1.0). " +
		"Perfect is 2× Good so it reads as a different event, not a slightly bigger number.")]
	public float goodGain = 0.6f;
	public float greatGain = 0.8f;
	public float perfectGain = 1.2f;
	[Tooltip("Each consecutive Perfect after the first adds this to its multiplier. Any Good, " +
		"Great, miss or spam breaks the run. A new bout starts a new run.")]
	public float streakStep = 0.25f;
	public float streakCap = 2f;
	[Tooltip("Day 254 (Jack): a Perfect is control, not force. Under his eye, up close " +
		"(GuardController.WatchingClosely), she can't put her back into it: a Perfect does this " +
		"fraction of its gain, and he doesn't see it. The streak still climbs.")]
	[Range(0f, 1f)] public float coveredPerfectGain = 0.5f;

	[Header("Cinch duel (Day 238, slice B)")]
	[Tooltip("Tugs per duel. He re-ties at HIS tempo, not her beat.")]
	public int duelTugs = 3;
	[Tooltip("Seconds from the duel starting to his first tug peak (he takes the rope).")]
	public float duelFirstTug = 1.2f;
	[Tooltip("Seconds between his tug peaks, ± duelTugJitter, so you read him instead of counting.")]
	public float duelTugInterval = 1.0f;
	public float duelTugJitter = 0.15f;
	[Tooltip("Day 245: each tug's size varies ± this (0.2 = 80–120%), on his body AND hers, so a " +
		"bigger haul jerks her harder. No two tugs alike. Scoring doesn't change.")]
	[Range(0f, 0.5f)] public float duelTugVariation = 0.2f;
	[Tooltip("His wind-up: the rope takes up slack this long before each peak. The read.")]
	public float duelWindup = 0.25f;
	[Tooltip("Braced (RT held) longer than this before a peak = she went rigid too soon: flinch.")]
	public float braceEarly = 0.4f;
	[Tooltip("Hold the brace this long past the peak, until the rope settles. Let go sooner = his full tug.")]
	public float holdThrough = 0.3f;
	[Tooltip("Day 246: a brace isn't a beat hit. It works if she's rigid when the rope bites (the peak) " +
		"and stays rigid till it settles; the skill is how SHORT she's rigid, so he doesn't feel it. " +
		"Tier by how long before the peak she tensed: within this = Perfect.")]
	public float bracePerfectLead = 0.12f;
	[Tooltip("Tensed within this before the peak = Great. Earlier (up to braceEarly) = Good; past braceEarly = flinch.")]
	public float braceGreatLead = 0.25f;
	[Tooltip("Tensed this late after the peak still catches the bite: Good. Later = miss.")]
	public float braceLateGrace = 0.06f;
	[Tooltip("Bond progress per tug. Miss / no brace / released early / flinch:")]
	public float tugMiss = -0.05f;
	public float tugGood = -0.01f;
	public float tugGreat = 0.01f;
	public float tugPerfect = 0.03f;
	[Tooltip("Day 247: an unbraced tug takes back 1/duelTugs of the progress she had when he took the " +
		"rope (never less than tugMiss), so ignoring all of his tugs ties the bond fully tight again. " +
		"Off = the flat tugMiss per tug (the old −15% for three).")]
	public bool missRetiesFully = true;
	[Tooltip("A flinch adds this many tugs (once per duel) and he says the line.")]
	public int flinchExtraTugs = 1;
	public string[] flinchLines = { "Relax.", "Quit squirming." };
	[Tooltip("Rope creak ON each tug peak (confirm, never a pre-cue). Empty = silent.")]
	public AudioClip tugClip;
	[Range(0, 1)] public float tugVolume = 0.7f;
	[Tooltip("Day 242: plays at the peak instead of tugClip when she ISN'T braced: he cinches it " +
		"in full (a sharp zip / rope drawing tight). Empty = tugClip.")]
	public AudioClip tugCinchClip;
	[Tooltip("Day 242: plays at the peak instead of tugClip when she IS braced: the rope closes on " +
		"set muscle and holds (a dull, muffled creak). Empty = tugClip.")]
	public AudioClip tugHeldClip;
	[Tooltip("Day 240: his effort breath on the wind-up, windupBreathLead seconds before each " +
		"peak. The one sound that cues (Jack, Dec 5): it's his body's tell, like a pitcher's " +
		"windup. Empty = silent.")]
	public AudioClip windupBreathClip;
	[Tooltip("Day 248: Jack's own takes (guard-effort-01..08), picked at random, never the same one " +
		"twice in a row. Each is cut so his push starts 0.45 s in (intake before it). Empty = windupBreathClip.")]
	public AudioClip[] windupBreathVariants;
	[Range(0, 1)] public float windupBreathVolume = 0.6f;
	[Tooltip("Seconds before the peak the breath starts. Day 248 takes: push at 0.45 s into the clip, so " +
		"0.65 puts his push ~0.2 s before the peak, on his haul (he leads by ropeLeadTime).")]
	public float windupBreathLead = 0.65f;
	[Tooltip("Editor / Development: F6 starts a duel on the selected bond, no guard needed.")]
	public bool duelDebugKey = true;

	[Header("Struggle on demand (Day 211)")]
	[Tooltip("She sits still until a pull starts a bout. The first press is beat 0 (no progress); " +
		"the player keeps the tempo from there. Off = Day 202 always-on beat clock.")]
	public bool boutMode = true;
	[Tooltip("Beats without a press before the bout ends and she settles.")]
	public float boutTimeoutBeats = 2f;

	[Header("Which bond (Day 265)")]
	[Tooltip("Off (Jack): she works through them in order, elbows, wrists, knees, ankles. Choosing didn't matter yet: " +
		"'oh yeah, I can choose the bond', then 'but why would I?' On = the right stick or the arrow keys choose, " +
		"as before. For when a freed limb changes what she can do: kick, walk, get up.")]
	public bool chooseBond;

	[Header("Feel for the give (Day 263, PROTOTYPE, judged Jan 2)")]
	[Tooltip("Off = the beat, as it was. On = feel for the spot on each stick where the rope gives, then rub " +
		"back and forth across it (keys: click, and it's the mouse). F5 flips it while playing, in the editor " +
		"and Development builds. See BondFeel.")]
	public bool feelForTheGive;
	public BondFeel feel = new BondFeel();

	[Header("Noise")]
	[Tooltip("Even a clean pull makes some sound. Steady on-beat pulling never reaches the glance line.")]
	public float noisePerPull = 0.05f;
	[Tooltip("Day 206: 0.15 -> 0.08 (honest misses didn't call him). Day 254 (Jack): 0.25. " +
		"A miss is her frustrated grunt, and he hears it: one on top of steady pulling crosses " +
		"glanceNoise (he calls out); a second inside his alert window brings him in.")]
	public float noisePerMiss = 0.25f;
	public float noisePerSpam = 0.25f;
	public float noiseDecay = 0.1f;
	[Tooltip("Chair hop / turn-hop. Noise only calls him (Day 202 rev). Two quick hops peak ~0.21, " +
		"three ~0.30 — right on the glance line. Not retuned Day 206; see GDD Open.")]
	public float noisePerHop = 0.12f;
	[Tooltip("One back-scoot shimmy.")]
	public float noisePerScoot = 0.06f;

	[Header("Free hands")]
	public float freeHandsStruggleMult = 1.5f;
	[Tooltip("Progress per correct knot input, tightness 1. 0.1 = ~10 inputs per bond.")]
	public float untieGain = 0.1f;
	public float noisePerUntie = 0.01f;
	public float noisePerFumble = 0.1f;
	[Tooltip("Day 214: setting it down (table or floor). Same as a clean pull — it never calls him on " +
		"its own. Setting it down brings her hands out, and that's the real cost.")]
	public float noisePerSetDown = 0.05f;
	[Tooltip("Time to get hands back behind her. Must finish before the guard's seenAttention.")]
	public float handsBackTime = 0.4f;

	[Header("Tools (multipliers on a good pull)")]
	[Tooltip("Day 220: the table edge (any EnvironmentalTool) on the wrists. Its own number so " +
		"tuning the room doesn't move held blades. 1.75 with wrist barehandGain 0.4 and gainPerPull " +
		"0.05 = ~10 s on the edge vs ~44 s barehand at a typical 0.8 accuracy. Barehand costs time; " +
		"the edge costs noisy hops. See GDD, Table edge (Day 220).")]
	public float envToolMult = 1.75f;
	public float bladeMult = 2.5f;
	public float pointMult = 1.6f;
	public float keyMult = 4f;

	[Header("Snip (Day 220): free hands + scissors on a bond she could untie")]
	[Tooltip("Seconds between snips. Presses faster than this do nothing (no spam noise). " +
		"Snipping has no beat: rhythm is the struggle verb, scissors are a tool.")]
	public float snipInterval = 0.5f;
	[Tooltip("Progress per snip at tightness 1. 0.2 = 5 snips; a tighter bond takes more.")]
	public float snipGain = 0.2f;
	[Tooltip("Same as a clean pull. Her hands are out while she cuts — that's the real cost.")]
	public float noisePerSnip = 0.05f;
	[Tooltip("Empty = edgeHitClip, then hitClip.")]
	public AudioClip snipClip;
	[Range(0, 1)] public float snipVolume = 0.8f;

	[Header("Caught")]
	public float setback = 0.3f;
	public float tightenPerCatch = 0.3f;
	[Tooltip("Extra tightness on the wrists, on top of tightenPerCatch, when caught with free hands.")]
	public float freeHandsExtraTighten = 0.3f;
	[Tooltip("Hit this and she's taken. Loss.")]
	public int maxCatches = 3;

	[Header("Slipped out (Day 202 stub for the free state)")]
	[TextArea(1, 3)] public string slippedOutLine = "Rookie knots.";

	[Header("Telemetry (Day 203)")]
	[Tooltip("Logs signed error to the nearest beat on every pull (+ = late) and a summary " +
		"when the scene unloads or play stops. Right-click the component > Dump timing for " +
		"a mid-run summary.")]
	public bool logTiming = true;

	[Header("Pull SFX (Day 204) — audio = hit confirm")]
	[Tooltip("Plays on a good pull. Confirms the hit after the press; never cues the beat. " +
		"Leave empty for timing runs that need no audio feedback.")]
	public AudioClip hitClip;
	[Tooltip("Day 220: plays instead of hitClip on a good pull at the table edge. Its own sound " +
		"(rasp / saw, not the barehand creak) so the edge reads as better on the first hit. " +
		"Empty = hitClip.")]
	public AudioClip edgeHitClip;
	[Range(0, 1)] public float edgeHitVolume = 0.8f;
	[Tooltip("Day 237: plays instead of the hit on a Perfect. Must read as its own event. " +
		"Day 241 (Jack): the ROPE gives here (a sharp creak, a snap, a knot slipping), not her " +
		"voice. Her voice is for misses: the noise he hears. Empty = the normal hit.")]
	public AudioClip perfectClip;
	[Range(0, 1)] public float perfectVolume = 0.9f;
	[Tooltip("Day 237: each Perfect in a row after the first pitches perfectClip up this many " +
		"semitones. Day 241: on the rope it reads as tension rising as she works it loose.")]
	[Range(0, 2)] public float perfectPitchStep = 0.5f;
	[Tooltip("Steps before the ladder stops climbing. 4 × 0.5 = +2 semitones, at the streak cap.")]
	public int perfectPitchMaxSteps = 4;
	[Tooltip("Plays on an off-beat pull. Must read as different from hitClip at a glance. " +
		"Day 215: the anchor miss — the one that reads for sure (frustrated grunt).")]
	public AudioClip missClip;
	[Tooltip("Day 215: other misses mixed in with missClip. Empty = missClip every time.")]
	public AudioClip[] missVariants;
	[Tooltip("Chance a miss plays missClip rather than a variant. Variants never repeat back-to-back.")]
	[Range(0, 1)] public float missAnchorChance = 0.5f;
	[Tooltip("Plays on a spam pull. Empty = uses the miss pick.")]
	public AudioClip spamClip;
	[Range(0, 1)] public float hitVolume = 0.8f;
	[Range(0, 1)] public float missVolume = 0.7f;
	[Tooltip("± random pitch, so repeated pulls don't machine-gun.")]
	[Range(0, 0.2f)] public float pitchJitter = 0.05f;

	[Header("Her voice (Day 241) — one mouth, misses only")]
	[Tooltip("Day 241: other Perfect rope sounds mixed in with perfectClip, picked at random, never " +
		"the same one twice in a row. The streak ladder still pitches whichever plays. Empty = perfectClip every time.")]
	public AudioClip[] perfectVariants;
	[Tooltip("Day 241: her miss grunts share one voice. A new one cuts the last with a fade this " +
		"long (s), so a quick run of misses never stacks two of her at once.")]
	[Range(0.01f, 0.2f)] public float voiceCutFade = 0.05f;

	[Header("Her effort (Day 268) — a grunt with every push on the chair")]
	[Tooltip("Turning, scooting, the short pushes with her ankles on the chair's leg, and the first push to rock it. " +
		"Empty = the small... ones in Resources/Effort. Those are PLACEHOLDERS: Jack's own recordings go in the same " +
		"folder, named small... and big..., and the stand-ins stop playing.")]
	public AudioClip[] smallEffortClips;
	[Tooltip("Hopping, rocking it over, heaving along the floor. Empty = the big... ones in Resources/Effort.")]
	public AudioClip[] bigEffortClips;
	[Range(0, 1)] public float effortVolume = 0.8f;

	// ---------------------------------------------------------------------------------

	public System.Action<StruggleBond> OnBondFreed;

	/// <summary>Day 211: how a pull resolved. The guard reads misses (suspicion) and spam (taunts).</summary>
	public enum PullKind { Start, Hit, Miss, Spam }
	/// <summary>Day 237: how good a Hit was.</summary>
	public enum PullTier { None, Good, Great, Perfect }
	/// <summary>Day 237: fired on a Perfect, before OnPullResolved. int = consecutive Perfects
	/// (1 = the first). Hook for her reaction (breath, smirk) and the perfect flash.</summary>
	public System.Action<int> OnPerfectPull;
	public PullTier LastTier { get; private set; }
	/// <summary>Day 254: the last press was against the table edge (it reaches this bond and
	/// she's at it). GuardController: seen = caught, any press.</summary>
	public bool LastPullAtEdge { get; private set; }
	/// <summary>Day 255: the last Perfect was covert (under his eye, up close). Set before
	/// OnPerfectPull fires; CassieStruggleDriver shimmies instead of heaving.</summary>
	public bool LastPerfectCovert { get; private set; }
	/// <summary>Day 237: consecutive Perfects in this bout. 0 after anything else.</summary>
	public int PerfectStreak { get; private set; }
	public float StreakMult => Mathf.Min(streakCap, 1f + streakStep * Mathf.Max(0, PerfectStreak - 1));
	/// <summary>Day 211: fired at the end of every pull. bool = a tool was engaged (table edge,
	/// held blade) — a missed saw is a lot more suspicious than a missed squirm.</summary>
	public System.Action<PullKind, bool> OnPullResolved;
	/// <summary>Day 263 prototype: bond i just slipped a notch (feelForTheGive only). She looks round at it.</summary>
	public System.Action<int> OnBondSlip;
	/// <summary>Day 265 prototype: a Perfect, and you can hear it: the rope gives and she goes further into the
	/// swing. Not every one of them, they come too fast (BondFeel.givesEvery).</summary>
	public System.Action OnRopeGives;
	/// <summary>Day 265 prototype: she's going faster than she can get away with. Outside, it's adding up and he'll
	/// hear it. Close and looking, he sees it. She squeals (the rope does), and the guard goes by this too: what
	/// you hear is what he knows.</summary>
	public bool TooFast => feelForTheGive && feelFrame >= Time.frameCount - 1 && feel.Pace > TooFastPast;
	/// <summary>How hard that is, 0 to 1 (BondFeel.Pace). Outside: where the noise she makes stops fading as fast as she makes it.</summary>
	public float TooFastPast => GuardController.Instance != null && GuardController.Instance.WatchingClosely
		? feel.seenPast : Mathf.Clamp01(Mathf.InverseLerp(feel.noiseASecond.x, feel.noiseASecond.y, noiseDecay));

	/// <summary>Day 238: how one of his tugs went.</summary>
	public enum TugResult { Miss, Good, Great, Perfect, Flinch }
	/// <summary>Day 238: fired when a tug resolves (at peak + holdThrough). int = tug index.</summary>
	public System.Action<int, TugResult> OnDuelTug;
	/// <summary>Day 238: a flinch. The guard says a flinchLine (or BondStruggle does, with no guard).</summary>
	public System.Action OnDuelFlinch;
	/// <summary>Day 238: duel over. float = net progress change on the bond.</summary>
	public System.Action<float> OnDuelEnd;
	/// <summary>Day 242: he's turned away after a duel. float = the duel's net on the bond.
	/// The con lands here: her exhale (CassieStruggleDriver), her line (GuardController).</summary>
	public System.Action<float> OnConPayoff;
	/// <summary>Day 244: where he's hauling from during the duel (his feet), or null (F6: no guard).
	/// CassieStruggleDriver pulls her toward it, opposite his lean.</summary>
	public Vector3? RopeFrom { get; set; }
	public void NotifyConPayoff(float net) => OnConPayoff?.Invoke(net);
	/// <summary>Day 265: the screen starts to come back after a catch. BondRopes: the rope he's added shines.</summary>
	public System.Action OnLightsBack;
	public void NotifyLightsBack() => OnLightsBack?.Invoke();

	public bool InDuel => duelBond >= 0;
	public int DuelBond => duelBond;
	/// <summary>RT held during a duel. CassieStruggleDriver poses the brace off this.</summary>
	public bool Braced { get; private set; }
	/// <summary>Time of the next tug peak (Time.time), or -1.</summary>
	public float NextTugTime => InDuel && duelTugIndex < duelPeaks.Count ? duelPeaks[duelTugIndex] : -1f;
	/// <summary>Day 245: size of the next tug (1 = normal), and of the last one that peaked.</summary>
	public float NextTugScale => InDuel && duelTugIndex < duelScales.Count ? duelScales[duelTugIndex] : 1f;
	public float LastTugScale { get; private set; } = 1f;
	/// <summary>0..1 through his wind-up, 1 at the peak; 0 outside it. The driver yanks off this.</summary>
	public float TugWindup01
	{
		get
		{
			float t = NextTugTime;
			if (t < 0f) return 0f;
			float lead = t - Time.time;
			return lead > duelWindup || lead < 0f ? 0f : 1f - lead / Mathf.Max(0.001f, duelWindup);
		}
	}
	/// <summary>Time of the last tug peak that has passed, or -99. The driver plays the yank off this.</summary>
	public float LastTugPeak { get; private set; } = -99f;
	public TugResult LastTug { get; private set; }
	/// <summary>Day 208: every untie input on a reachable knot. (direction 0 up / 1 right /
	/// 2 down / 3 left in screen space, correct). CassieHandsDriver works the knot on it.</summary>
	public System.Action<int, bool> OnUntieInput;
	public System.Action OnAllFree;

	public float Noise { get; private set; }
	public int Selected { get; private set; } = -1;
	public int Catches { get; private set; }
	/// <summary>Day 267: when her ankles are tied, they're tied to the chair's leg too.</summary>
	public bool AnklesToChair => Catches >= chairLegFromCatch;
	public string LastResult { get; private set; } = "";
	public bool SlippedOut { get; private set; }

	/// <summary>Day 263: an ending is playing: she's slipped every rope, or he's down. The ropes and the chair
	/// stop answering, so nothing starts the other ending over the top of it.</summary>
	public bool Ending => SlippedOut || (GuardController.Instance != null
		&& GuardController.Instance.CurrentState == GuardController.GuardState.Downed);

	public bool MoveLayerHeld { get; private set; }
	public bool MoveForwardTap { get; private set; }
	public bool MoveLeftTap { get; private set; }
	public bool MoveRightTap { get; private set; }
	public bool MoveBackHeld { get; private set; }
	public bool MoveBackTap { get; private set; }   // Day 254: the tipped wiggle heaves back on a tap
	/// <summary>Day 249: rock the chair this frame. -1 left, +1 right, 0 none. Right stick flick
	/// on the pad, ← / → on keys. Not on the move layer: rocking is its own gesture.</summary>
	public int RockTap { get; private set; }

	public int WristsIndex { get; private set; } = -1;
	public bool HandsFree => WristsIndex >= 0 && !bonds[WristsIndex].Bound;
	/// <summary>Free hands visibly out — what the guard can see. True while still hiding.</summary>
	// Day 223: never while her elbows are tied. They keep her arms behind her back.
	public bool HandsOut => HandsFree && handsOut && !ElbowsBound;
	public bool IsHidingHands => hidingUntil > 0f;
	/// <summary>Day 208: elbows tied behind her = her hands can't reach the knots in front.</summary>
	public bool ElbowsBound
	{
		get { foreach (var b in bonds) if ((b.limb & BoundLimbs.Elbows) != 0 && b.Bound) return true; return false; }
	}
	/// <summary>Day 212: holding an item (the bottle). Untie takes both hands, so the knot cue
	/// goes away while she holds it. Day 214: A again sets it down (PlayerController.TrySetDown),
	/// and the knot cue comes back. Struggle still works.</summary>
	public bool HandsFull => player != null && player.GetHeldItem() != null;
	public bool CanUntie(int i) => HandsFree && !ElbowsBound && !HandsFull && i >= 0 && i < bonds.Length && bonds[i].untieable && bonds[i].Bound;
	/// <summary>Day 220: free hands holding something that cuts (the scissors). A pull on a
	/// bond she could otherwise untie is her cutting it, at the knot. CassieHandsDriver
	/// reaches there, same as untying.</summary>
	public bool CanCut(int i) => HandsFree && !ElbowsBound && HandsFull && i >= 0 && i < bonds.Length
		&& bonds[i].untieable && bonds[i].Bound && MultFor(player.GetHeldItem().ToolType) > 0f;
	/// <summary>0..1, 1 exactly on the beat.</summary>
	public float Pulse01 { get { float bp = BeatPhase(Time.time); return 1f - Mathf.Min(bp, 1f - bp) * 2f; } }
	/// <summary>Beats elapsed since the bout started (Day 211; Time.time when boutMode is off).
	/// Integers are the beats. CassieStruggleDriver locks to this.</summary>
	public float Beats => (Time.time - beatOrigin) / Mathf.Max(0.01f, beatInterval);
	/// <summary>Day 211: she's mid-struggle. Always true when boutMode is off.</summary>
	public bool InBout => !boutMode || Time.time < boutUntil;
	/// <summary>Any bond still holding her. The beat-locked sway runs while true.</summary>
	public bool AnyBound => NextBound(-1) >= 0;
	/// <summary>Tool that boosted the last good pull ("TableEdge ×2.5"), or "" if none.</summary>
	public string LastBoost { get; private set; } = "";

	static readonly string[] Arrow = { "^", ">", "v", "<" };
	public static string ArrowFor(int d) => d >= 0 && d < 4 ? Arrow[d] : "?";
	const int KnotPreview = 3;

	PlayerController player;
	bool handsOut;
	float hidingUntil;
	float lastPull = -99f;
	float beatOrigin;         // Day 211: beat 0 = the press that started the bout
	float boutUntil;
	int prevStickZone = -1;   // -1 neutral, 0 up, 1 right, 2 down, 3 left
	int feelFrame = -9;       // Day 263: the last frame her hands were on the rope
	float feelHold;           // ...and they stay on this long after the sticks last moved
	float feelAfter;          // hands off until then (a bond came off, he's just been at it)
	bool feelLetGo;           // the sticks were the chair's: back to the middle before they're her hands again
	bool feelByMouse;         // which of the two it is
	bool feelMouse;           // the mouse has been clicked: it's her hands, and the pointer is locked
	bool feelEdge, feelTool;  // what's sharp and in reach
	bool feelOn;              // the switch, as of last frame
	float feelLookAt;
	float feelGivesAt;        // the next Perfect you hear
	AudioClip[] creaks;       // the ones in Resources/BondFeel, loaded once
	readonly AudioClip[] lastCreak = new AudioClip[3];   // rope, chair, squeal

	// Day 238: cinch duel state.
	int duelBond = -1;
	int duelTugIndex;
	int duelExtraLeft;
	float duelNet;
	float duelStartProgress;   // Day 247: what she had when he took the rope
	readonly List<float> duelPeaks = new List<float>();
	readonly List<float> duelScales = new List<float>();
	float RollTugScale() => 1f + Random.Range(-duelTugVariation, duelTugVariation);
	float braceStart = -99f;  // press edge of the current brace
	float lastBracePress = -99f;
	float breathPeak = -99f;  // Day 240: the peak whose wind-up breath has played
	bool duelMashed;          // a press within spamGap of the last one, since the last tug
	bool bracedAtPeak;        // sampled as the peak passes

	[Header("Bond selection (Day 208)")]
	[Tooltip("Cassie's Humanoid Animator, for bond anchors. Empty = found under the player, " +
		"then via CassieRig.")]
	[SerializeField] Animator anchorRig;
	[Tooltip("Half-angle of the flick cone, degrees. A bond counts as 'that way' if its " +
		"direction from the selected bond is within this of the flick.")]
	[Range(10f, 89f)] [SerializeField] float selectCone = 45f;
	bool selectHeld;   // stick has been flicked and not yet returned to neutral

	// ---------------------------------------------------------------------------------

	void Awake()
	{
		player = GetComponent<PlayerController>();
		BuildVoice();
		AddKneeRopes();
		for (int i = 0; i < bonds.Length; i++)
			if (bonds[i].limb == BoundLimbs.Wrists) { WristsIndex = i; break; }
		if (WristsIndex < 0)
			Debug.LogWarning("[BondStruggle] No bond with limb = Wrists. Hands can never be free.");

		foreach (var b in bonds)
		{
			b.active = b.startsBound;
			b.progress = 0f;
			b.tightness = 1f;
			b.knot = new List<int>();
			FillKnot(b);
		}
		Selected = NextBound(-1);
	}

	void AddKneeRopes()
	{
		int ankles = System.Array.FindIndex(bonds, b => (b.limb & BoundLimbs.Ankles) != 0);
		if (ankles < 0 || kneeRopes == null || System.Array.Exists(bonds, b => (b.limb & BoundLimbs.Knees) != 0)) return;
		var all = new List<StruggleBond>(bonds);
		all.InsertRange(ankles, kneeRopes);
		bonds = all.ToArray();
	}

	// One frame late: PlayerController.Start resolves currentRestraint, and script order
	// between the two isn't guaranteed.
	IEnumerator Start()
	{
		yield return null;
		SyncLimbs();
	}

	// Timers run even while PlayerController is disabled (caught sequence) or a mutter
	// holds the world. Input does not — that comes through Tick.
	void Update()
	{
		Noise = Mathf.Max(0f, Noise - noiseDecay * Time.deltaTime);
		SyncRopes();
		TickVoiceFade();
		if (InDuel) TickDuel();

		if (hidingUntil > 0f && Time.time >= hidingUntil)
		{
			hidingUntil = 0f;
			handsOut = false;
			LastResult = "hands hidden";
			player.SetFeignState(true);
		}
	}

	/// <summary>
	/// Called by PlayerController.Update in place of the legacy struggle input, after the
	/// mutter gate. Reads select / pull / untie / hide and samples the move layer for the
	/// restraint. `justDismissed` suppresses Space on the frame a mutter closes.
	/// </summary>
	public void Tick(bool justDismissed)
	{
		var pad = RaraInput.Read();
		bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

		// --- direction: WASD and the left stick are one input (the chair's) ---
		// Day 252 (Jack): keys match the pad. A / D rock (the left-stick flick), Shift + WASD
		// moves (LT + left stick), the arrow keys choose the bond (the right stick, her eyes).
		Vector2 kb = Vector2.zero;
		if (Input.GetKey(KeyCode.W)) kb.y += 1f;
		if (Input.GetKey(KeyCode.S)) kb.y -= 1f;
		if (Input.GetKey(KeyCode.D)) kb.x += 1f;
		if (Input.GetKey(KeyCode.A)) kb.x -= 1f;
		Vector2 dirInput = pad.stick.sqrMagnitude > kb.sqrMagnitude ? pad.stick : kb;

		// --- move layer (LT / Shift): the stick drives the chair, selection freezes ---
		MoveLayerHeld = pad.moveLayer || shift;
		SampleMoveTaps(dirInput, shift);
		// Day 265: feeling for the give, both sticks are her hands. LT gives the chair both of them: the left
		// one moves it and the right one rocks it.
		RockTap = !feelForTheGive ? pad.rock : MoveLayerHeld ? pad.flick : 0;
		if (!shift && Input.GetKeyDown(KeyCode.A)) RockTap = -1;
		else if (!shift && Input.GetKeyDown(KeyCode.D)) RockTap = 1;
		if (Ending) return;
		if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.F4) && !InDuel) { FreeAll(); return; }   // Day 263: to see the ending

		if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.F5)) FlipFeel();

		// --- select (Day 208: relative, screen space) ---
		// A flick moves the selection from the current bond to the nearest bound bond that
		// way on screen: down from wrists is ankles, up is elbows. One flick, one step —
		// holding doesn't repeat. Hysteresis: fires past 0.5, re-arms below 0.3. Flicks made
		// while the move layer is held don't select, and still have to return to neutral.
		// Day 251: on the pad the RIGHT stick chooses (she looks at the bond); the left stick
		// is the chair's. Day 252: on keys the arrows choose; WASD is the chair's.
		// Day 265 (Jack): only with chooseBond. Otherwise she takes them in order.
		Vector2 kbSelect = Vector2.zero;
		if (Input.GetKey(KeyCode.UpArrow)) kbSelect.y += 1f;
		if (Input.GetKey(KeyCode.DownArrow)) kbSelect.y -= 1f;
		if (Input.GetKey(KeyCode.RightArrow)) kbSelect.x += 1f;
		if (Input.GetKey(KeyCode.LeftArrow)) kbSelect.x -= 1f;
		Vector2 selectInput = pad.look.sqrMagnitude > kbSelect.sqrMagnitude && !feelForTheGive ? pad.look : kbSelect;
		float mag2 = selectInput.sqrMagnitude;
		if (!chooseBond) Selected = NextBound(-1);
		else if (!selectHeld && mag2 > 0.25f)
		{
			selectHeld = true;
			SelectToward(selectInput.normalized);
		}
		else if (selectHeld && mag2 < 0.09f) selectHeld = false;

		// --- Day 238: cinch duel. RT / Space is the brace, not a pull. ---
		if (duelDebugKey && Debug.isDebugBuild && Input.GetKeyDown(KeyCode.F6) && !InDuel)
			StartDuel(Selected);
		if (InDuel)
		{
			bool pressed = (Input.GetKeyDown(KeyCode.Space) && !justDismissed) || pad.pull;
			bool held = Input.GetKey(KeyCode.Space) || pad.pullHeld || pressed;
			if (pressed)
			{
				if (Time.time - lastBracePress < spamGap) duelMashed = true;
				lastBracePress = Time.time;
				braceStart = Time.time;
			}
			Braced = held;
			return;   // no select / untie / hide while he has the rope
		}

		// --- struggle ---
		if (feelForTheGive && !CanCut(Selected)) TickFeel(pad);   // Day 263 prototype
		else if ((Input.GetKeyDown(KeyCode.Space) && !justDismissed) || pad.pull) Pull();

		// --- untie ---
		int untieDir = pad.dpad;
		if (Input.GetKeyDown(KeyCode.I)) untieDir = 0;
		else if (Input.GetKeyDown(KeyCode.L)) untieDir = 1;
		else if (Input.GetKeyDown(KeyCode.K)) untieDir = 2;
		else if (Input.GetKeyDown(KeyCode.J)) untieDir = 3;
		if (untieDir >= 0) Untie(untieDir);

		// --- hide hands (= feign) ---
		if (Input.GetKeyDown(KeyCode.G) || pad.hide) HideHands();
	}

	// Edge-detected taps for ChairRestraint: entering a direction zone from neutral.
	void SampleMoveTaps(Vector2 v, bool shift)
	{
		MoveForwardTap = MoveLeftTap = MoveRightTap = MoveBackTap = false;
		int zone = -1;
		if (v.sqrMagnitude > 0.36f)
		{
			if (Mathf.Abs(v.y) >= Mathf.Abs(v.x)) zone = v.y > 0f ? 0 : 2;
			else zone = v.x > 0f ? 1 : 3;
		}
		bool entered = zone != prevStickZone;
		prevStickZone = zone;

		MoveBackHeld = MoveLayerHeld && zone == 2;
		if (!MoveLayerHeld || !entered) return;
		MoveForwardTap = zone == 0;
		MoveRightTap = zone == 1;
		MoveLeftTap = zone == 3;
		MoveBackTap = zone == 2;
	}

	// ---------------------------------------------------------------------------------
	// Verbs
	// ---------------------------------------------------------------------------------

	void Pull()
	{
		float now = Time.time;
		bool spam = now - lastPull < spamGap;
		lastPull = now;

		if (Selected < 0 || !bonds[Selected].Bound) return;

		// Day 220: scissors in free hands on a bond she could untie. Not a struggle: no beat.
		if (CanCut(Selected)) { LastPullAtEdge = false; Snip(now); return; }
		LastPullAtEdge = EdgeEngaged(Selected);

		// Presentation: she commits to a struggle, pass or fail.
		player.NotifyStruggleAttempt();

		// Day 211: struggle on demand. A press while she's still starts a bout: it IS
		// beat 0, so it isn't scored and makes no progress. Every press, hit or not,
		// keeps the bout alive.
		bool starting = !InBout;
		boutUntil = now + boutTimeoutBeats * beatInterval;
		if (starting)
		{
			beatOrigin = now;
			PerfectStreak = 0;
			LastTier = PullTier.None;
			AddNoise(noisePerPull);
			LastResult = "starts struggling";
			OnPullResolved?.Invoke(PullKind.Start, false);
			return;
		}

		// Day 237: log the raw phase (true error vs her beat); score on the judged phase,
		// centred judgeOffset from the beat.
		float rawPhase = BeatPhase(now);
		float beatPhase = BeatPhase(now - judgeOffset);
		float accuracy = 1f - Mathf.Min(beatPhase, 1f - beatPhase) * 2f;
		LogTiming(rawPhase, accuracy, spam);

		if (spam || accuracy < goodWindow) { PerfectStreak = 0; LastTier = PullTier.None; }

		if (spam)
		{
			AddNoise(noisePerSpam);
			if (spamClip != null) PlaySfx(spamClip, missVolume);
			else PlayVoice(PickMiss(), missVolume);
			LastResult = "SPAM";
			OnPullResolved?.Invoke(PullKind.Spam, ToolEngaged(Selected));
			return;
		}

		if (accuracy < goodWindow)
		{
			AddNoise(noisePerMiss);
			PlayVoice(PickMiss(), missVolume);
			LastResult = $"off-beat {accuracy:P0}";
			OnPullResolved?.Invoke(PullKind.Miss, ToolEngaged(Selected));
			return;
		}

		Land(accuracy >= perfectThreshold ? PullTier.Perfect
			: accuracy >= greatThreshold ? PullTier.Great : PullTier.Good,
			1f, noisePerPull, 1f, $" {accuracy:P0}");
	}

	/// <summary>A pull that got somewhere: gain, noise, sound, him. Day 263: split out of Pull so the
	/// prototype's pulls land the same way. share = how much of a whole pull it was, loud scales the sound.</summary>
	void Land(PullTier tier, float share, float noise, float loud, string note)
	{
		var b = bonds[Selected];
		float toolMult = ToolMultFor(Selected, out string tool);
		LastBoost = tool != null ? $"{tool} ×{toolMult:0.#}" : "";
		float mult = (HandsFree ? freeHandsStruggleMult : 1f) * toolMult;
		// Day 237: tiers replace the straight accuracy line. Perfect = 2× Good, and a run of
		// Perfects steps the multiplier (+streakStep each, cap streakCap).
		LastTier = tier;
		PerfectStreak = LastTier == PullTier.Perfect ? PerfectStreak + 1 : 0;
		float tierGain = LastTier == PullTier.Perfect ? perfectGain * StreakMult
			: LastTier == PullTier.Great ? greatGain : goodGain;
		float gain = gainPerPull * mult * tierGain * share / b.tightness;
		// Day 254 (Jack): under his eye, up close, a Perfect is a shimmy, not a heave. Same
		// timing, a fraction of the gain, and he doesn't see it (GuardController adds nothing).
		bool covered = LastTier == PullTier.Perfect && GuardController.Instance != null
			&& GuardController.Instance.WatchingClosely;
		if (covered) gain *= coveredPerfectGain;
		LastPerfectCovert = covered;
		AddNoise(noise);
		// On the beat = hit, even when the bond won't give (cuffs). The sound grades the
		// timing; "needs a tool" is the mutter's job. Day 220: the edge has its own hit.
		// Day 237: a Perfect has its own sound, edge or not.
		// Day 265: feel for the give has no hits. There it's her you hear (Creak), the edge sawing, and a Perfect.
		if (feelFrame == Time.frameCount)
		{
			if (envToolWon && edgeHitClip != null) PlaySfx(edgeHitClip, edgeHitVolume * loud);
			else if (LastTier == PullTier.Perfect && !covered) RopeGives();
		}
		else if (LastTier == PullTier.Perfect && HasPerfect)
		{
			// Day 237: the streak climbs in her voice. Half the usual jitter, so the ladder reads.
			int steps = Mathf.Min(PerfectStreak - 1, perfectPitchMaxSteps);
			float pitch = Mathf.Pow(2f, steps * perfectPitchStep / 12f);
			PlaySfx(PickPerfect(), perfectVolume * loud, pitch, 0.5f);   // Day 241: the rope, not her voice
		}
		else if (envToolWon && edgeHitClip != null) PlaySfx(edgeHitClip, edgeHitVolume * loud);
		else PlaySfx(hitClip, hitVolume * loud);
		if (LastTier == PullTier.Perfect) OnPerfectPull?.Invoke(PerfectStreak);

		if (gain <= 0f)
		{
			LastResult = $"won't give — needs a tool";
			return;
		}

		b.progress = Mathf.Clamp01(b.progress + gain);
		string tierText = LastTier == PullTier.Perfect
			? (PerfectStreak > 1 ? $"PERFECT ×{StreakMult:0.##}" : "PERFECT")
			: LastTier == PullTier.Great ? "great" : "good";
		if (covered) tierText += " (covert)";
		LastResult = tool != null ? $"{tierText}{note} · {LastBoost}" : $"{tierText}{note}";
		if (Selected == WristsIndex) player.NotifyStruggleProgress();
		OnPullResolved?.Invoke(PullKind.Hit, tool != null);
		if (b.progress >= 1f) Freed(b);
	}

	// Day 254: is she working bond i against the table edge? Same reach rule as ToolMultFor.
	bool EdgeEngaged(int i)
	{
		if (i < 0 || i >= bonds.Length) return false;
		return bonds[i].envToolsReach && player.FindUsableEnvTool() != null;
	}

	// Day 211: would a pull on bond i be using a tool? Same reach rules as ToolMultFor, no
	// side effects (ToolMultFor pings the env tool).
	bool ToolEngaged(int i)
	{
		if (i < 0 || i >= bonds.Length) return false;
		var b = bonds[i];
		if (b.envToolsReach && player.FindUsableEnvTool() != null) return true;
		Pickupable held = player.GetHeldItem();
		bool heldReaches = i == WristsIndex ? !HandsFree : b.untieable;
		return held != null && heldReaches && MultFor(held.ToolType) > 0f;
	}

	// Day 211: 0..1 within the beat, measured from the bout's beat 0.
	float BeatPhase(float t) => Mathf.Repeat(t - beatOrigin, beatInterval) / beatInterval;

	// Day 220: true when the last ToolMultFor picked an EnvironmentalTool (the table edge).
	bool envToolWon;
	/// <summary>Day 266: the pull that has just landed was against the table edge (not a blade in her hand).</summary>
	public bool LastPullOnEdge => envToolWon;

	// Barehand gain x best available tool. Env tools reach only envToolsReach bonds (wrists,
	// hands behind her back). A held tool works the wrists while bound, and anything she
	// can untie once her hands are free. Never the elbows.
	float ToolMultFor(int i, out string toolName)
	{
		toolName = null;
		envToolWon = false;
		var b = bonds[i];
		float best = 0f;

		if (b.envToolsReach)
		{
			EnvironmentalTool env = player.FindUsableEnvTool();
			if (env != null)
			{
				float m = MultFor(env.ToolType) > 0f ? envToolMult : 0f;
				if (m > best) { best = m; toolName = env.name; envToolWon = true; }
				env.OnStruggle(player);
			}
		}

		Pickupable held = player.GetHeldItem();
		bool heldReaches = i == WristsIndex ? !HandsFree : b.untieable;
		if (held != null && heldReaches)
		{
			float m = MultFor(held.ToolType);
			if (m > best) { best = m; toolName = held.ItemName; envToolWon = false; }
		}

		if (best > 0f) return Mathf.Max(best, b.barehandGain);
		return b.barehandGain;
	}

	// ---------------------------------------------------------------------------------
	// Feel for the give (Day 263, PROTOTYPE) — the rules are in BondFeel
	// ---------------------------------------------------------------------------------

	// Day 265 (Jack): "Holding RT in addition to moving the sticks is too much of a strain." So there's nothing to
	// hold. A stick pushed out is a hand on the rope. On keys the mouse is both her hands once it's been clicked,
	// and Esc gives it back.
	bool HandsOnRope(in RaraInput.Pad pad)
	{
		float now = Time.time, out01 = Mathf.Max(pad.stick.magnitude, pad.look.magnitude);
		if (!feelMouse && Input.GetMouseButtonDown(0)) { feelMouse = true; Cursor.lockState = CursorLockMode.Locked; }   // or it wanders off the window

		if (MoveLayerHeld) { feelLetGo = true; feelHold = 0f; return false; }
		if (out01 < feel.takeHold * 0.7f) feelLetGo = false;
		bool sticks = !feelLetGo && out01 > feel.takeHold;
		if (sticks || (feelMouse && RaraInput.MouseMove().sqrMagnitude > 0.2f))
		{
			feelByMouse = !sticks;
			feelHold = now + (sticks ? 0.15f : 0.3f);   // a stick can cross the middle, and a mouse stops when she turns it round
		}
		return now < feelHold && now >= feelAfter && Selected >= 0 && bonds[Selected].Bound;
	}

	void FlipFeel()
	{
		feelForTheGive = !feelForTheGive;
		boutUntil = 0f;
		PerfectStreak = 0;
		LastResult = feelForTheGive ? "FEEL FOR THE GIVE" : "THE BEAT";
		Debug.Log($"[BondStruggle] F5: {LastResult}");
	}

	static BondFeel.Pair PairOf(StruggleBond b) => (b.limb & BoundLimbs.Wrists) != 0 ? BondFeel.Pair.Free
		: (b.limb & BoundLimbs.Elbows) != 0 ? BondFeel.Pair.Mirrored : BondFeel.Pair.Opposite;

	void TickFeel(in RaraInput.Pad pad)
	{
		if (!HandsOnRope(pad)) return;   // LateUpdate rests her hands
		float now = Time.time, dt = Time.deltaTime;
		feelFrame = Time.frameCount;

		int i = Selected;
		var b = bonds[i];
		if (now >= feelLookAt || !feel.Working)   // a physics query, and the chair can't move while she's at it
		{
			feelLookAt = now + 1f;
			feelEdge = EdgeEngaged(i);
			feelTool = ToolEngaged(i);
		}
		LastPullAtEdge = feelEdge;

		if (!InBout)
		{
			PerfectStreak = 0;
			LastTier = PullTier.None;
			LastResult = "feeling for the give";
			player.NotifyStruggleAttempt();
			OnPullResolved?.Invoke(PullKind.Start, false);
		}
		boutUntil = now + 0.4f;
		// Something sharp does the finding for her, and the spot stays where it is. The table edge: the top
		// of both sticks, so she saws side to side. A blade in her hands: their outer sides, up and down.
		Vector2? saw = feelEdge ? new Vector2(90f, 90f) : feelTool ? new Vector2(180f, 0f) : (Vector2?)null;
		Vector2 left = feelByMouse ? feel.Mouse(RaraInput.MouseMove()) : pad.stick;
		feel.Tick(i, PairOf(b), saw, feelByMouse, left, pad.look, now, dt);

		// Speed is noise, and nothing else is: every second of it, on the spot or off it.
		if (feel.Rubbing) AddNoise(Mathf.Lerp(feel.noiseASecond.x, feel.noiseASecond.y, feel.Pace) * dt);

		if (feel.Hauled)
		{
			// Scrubbing hard at dead rope: it bites, she grunts, and it draws tighter.
			PerfectStreak = 0;
			LastTier = PullTier.None;
			b.progress = Mathf.Max(0f, b.progress - feel.haulTightens);
			if (i == WristsIndex) player.NotifyStruggleProgress();
			AddNoise(feel.biteNoise);
			PlayVoice(PickMiss(), missVolume);
			LastResult = "scrubbing at dead rope: it bites";
			OnPullResolved?.Invoke(PullKind.Miss, feelTool);
		}
		if (!feel.Pulled) return;

		// Under his eye it isn't how neatly, it's how slowly. Slow, he sees nothing (a covert
		// Perfect, at half the gain). Faster, he does (GuardController.WatchHerWork).
		PullTier tier = feel.Tier;
		if (GuardController.Instance != null && GuardController.Instance.WatchingClosely)
			tier = !TooFast ? PullTier.Perfect : tier == PullTier.Perfect ? PullTier.Great : tier;
		float was = b.progress;
		Land(tier, feel.Share * feel.wear, 0f, Mathf.Lerp(0.35f, 1f, feel.Pace), "");

		if (b.Bound && !saw.HasValue && Notch(b.progress) > Notch(was))
		{
			if (logTiming) Debug.Log($"[BondFeel] {b.name} slips to {b.progress:P0}: {feel.Tally()}");
			feel.Slip(i, PairOf(b), now);
			PlaySfx(PickPerfect(), perfectVolume, 0.66f, 0.5f);   // the rope jumping: deeper and longer than a Perfect
			feelGivesAt = now + feel.givesEvery;
			LastResult = "IT SLIPS A NOTCH";
			OnBondSlip?.Invoke(i);
		}
	}

	// Day 265 (Jack): "I don't think I ever got a perfect struggle." He did, one pull in three, and nothing said so.
	// The rope gives with the sound a Perfect has on the beat, climbing with the streak. Both hands feel it, and
	// she goes further into the swing (CassieStruggleDriver).
	void RopeGives()
	{
		if (Time.time < feelGivesAt) return;
		feelGivesAt = Time.time + feel.givesEvery;
		int steps = Mathf.Min(PerfectStreak - 1, perfectPitchMaxSteps);
		if (HasPerfect) PlaySfx(PickPerfect(), feel.givesVolume, Mathf.Pow(2f, steps * perfectPitchStep / 12f), 0.5f);
		feel.Gave(Time.time);
		OnRopeGives?.Invoke();
	}

	int Notch(float progress) => Mathf.FloorToInt(progress / Mathf.Max(0.01f, feel.notch) + 0.0001f);

	// Whatever else is going on (a catch, a mutter, a duel), her hands come to rest and the pad goes
	// quiet the moment she isn't on the rope.
	void LateUpdate()
	{
		if (!feelForTheGive && !feelOn) return;   // the beat: none of this runs
		feelOn = feelForTheGive;
		if (!feelOn || feelFrame != Time.frameCount) feel.Rest(Time.deltaTime);
		if (feelMouse && (!feelOn || Ending || Input.GetKeyDown(KeyCode.Escape))) GiveMouseBack();
		float l = feel.Purr(0), r = feel.Purr(1);
		RaraInput.Rumble(l * feel.rumble, r * feel.rumble);
	}

	void GiveMouseBack()
	{
		feelMouse = false;
		Cursor.lockState = CursorLockMode.None;
	}

	/// <summary>Day 265, feel for the give: the rope creaks as it stops her, or the chair as her weight goes over.
	/// CassieStruggleDriver says when, and how hard, 0 to 1. The sound is hers, not the thumbs'. Going faster than
	/// she can get away with, the rope squeals instead.</summary>
	public void Creak(bool rope, float hard)
	{
		if (hard < 0.05f) return;
		bool squeal = rope && TooFast;
		int kind = squeal ? 2 : rope ? 0 : 1;
		string name = squeal ? "squeal" : rope ? "rope" : "chair";
		AudioClip[] from = squeal ? feel.squeals : rope ? feel.ropeCreaks : feel.chairCreaks;
		if (from == null || from.Length == 0) from = creaks ??= Resources.LoadAll<AudioClip>("BondFeel");
		// Any of its kind but the last one: the same creak twice in a row sounds like a machine.
		AudioClip pick = null;
		int seen = 0;
		foreach (AudioClip c in from)
			if (c != null && c != lastCreak[kind] && (from != creaks || c.name.StartsWith(name)) && Random.Range(0, ++seen) == 0) pick = c;
		if (pick == null) pick = lastCreak[kind];
		lastCreak[kind] = pick;
		// Just over the line it's already plain to hear. That's the point of it.
		PlaySfx(pick, squeal ? feel.squealVolume * Mathf.Lerp(0.75f, 1f, feel.Pace) : (rope ? feel.ropeVolume : feel.chairVolume) * hard);
	}

	void OnDisable()
	{
		RaraInput.Rumble(0f, 0f);
		if (feelMouse) GiveMouseBack();
	}
	void OnApplicationFocus(bool focus) { if (!focus) RaraInput.Rumble(0f, 0f); }

	// ---------------------------------------------------------------------------------
	// Cinch duel (Day 238, slice B) — see Design/day238-cinch-duel.md
	// ---------------------------------------------------------------------------------
	// He re-ties bond i over duelTugs tugs at his own tempo. Per tug: brace (press) on the
	// yank, scored like a pull; hold through the settle; let go before his next wind-up.
	// Braced too early (incl. still braced from the last tug) or mashing = flinch.

	/// <summary>Day 238: he takes the rope on bond i. Returns false if there's nothing to tie.</summary>
	public bool StartDuel(int i)
	{
		if (InDuel || i < 0 || i >= bonds.Length || !bonds[i].Bound) return false;
		duelBond = i;
		duelTugIndex = 0;
		duelExtraLeft = Mathf.Max(0, flinchExtraTugs);
		duelNet = 0f;
		duelStartProgress = bonds[i].progress;
		duelMashed = false;
		duelPeaks.Clear();
		duelScales.Clear();
		float t = Time.time + duelFirstTug;
		for (int k = 0; k < Mathf.Max(1, duelTugs); k++)
		{
			duelPeaks.Add(t);
			duelScales.Add(RollTugScale());
			t += NextTugGap();
		}
		boutUntil = 0f;   // her bout stops: she's bracing, not struggling
		LastResult = $"he's re-tying your {bonds[i].name.ToLower()}";
		return true;
	}

	float NextTugGap() => duelTugInterval + Random.Range(-duelTugJitter, duelTugJitter);

	void TickDuel()
	{
		float now = Time.time;
		if (duelTugIndex >= duelPeaks.Count) { EndDuel(); return; }
		float peak = duelPeaks[duelTugIndex];
		// Day 240: his breath on the wind-up, once per tug.
		if (now >= peak - windupBreathLead && breathPeak < peak)
		{
			breathPeak = peak;
			PlaySfx(PickBreath(), windupBreathVolume, 1f, 0.5f);
		}
		if (now >= peak && LastTugPeak < peak)
		{
			LastTugPeak = peak;
			LastTugScale = duelTugIndex < duelScales.Count ? duelScales[duelTugIndex] : 1f;
			bracedAtPeak = Braced;
			// Day 242: the rope tells you how this one went, on the peak (confirm, never a cue).
			AudioClip c = Braced ? (tugHeldClip != null ? tugHeldClip : tugClip)
				: (tugCinchClip != null ? tugCinchClip : tugClip);
			PlaySfx(c, tugVolume);
		}
		if (now < peak + holdThrough) return;

		// Resolve this tug.
		TugResult r = ResolveTug(peak);
		float delta = r switch
		{
			TugResult.Perfect => tugPerfect,
			TugResult.Great => tugGreat,
			TugResult.Good => tugGood,
			_ => missRetiesFully
				? -Mathf.Max(-tugMiss, duelStartProgress / Mathf.Max(1, duelTugs))
				: tugMiss,
		};
		var b = bonds[duelBond];
		float before = b.progress;
		b.progress = Mathf.Clamp(b.progress + delta, 0f, 0.99f);   // he's tying: it can't come free here
		duelNet += b.progress - before;
		if (duelBond == WristsIndex) player.NotifyStruggleProgress();
		LastTug = r;
		LastResult = $"tug {duelTugIndex + 1}: {r}";
		if (r == TugResult.Perfect && HasPerfect) PlaySfx(PickPerfect(), perfectVolume, 1f, 0.5f);
		if (r == TugResult.Flinch)
		{
			if (OnDuelFlinch != null) OnDuelFlinch();
			else if (flinchLines != null && flinchLines.Length > 0)
				LastResult = $"\"{flinchLines[Random.Range(0, flinchLines.Length)]}\"";
			if (duelExtraLeft > 0)
			{
				duelExtraLeft--;
				duelPeaks.Add(duelPeaks[duelPeaks.Count - 1] + NextTugGap());
				duelScales.Add(RollTugScale());
			}
		}
		OnDuelTug?.Invoke(duelTugIndex, r);
		duelMashed = false;
		duelTugIndex++;
	}

	TugResult ResolveTug(float peak)
	{
		bool pressedForThis = braceStart > peak - braceEarly - duelTugInterval * 0.5f;
		// Rigid too soon: braced before the window and still held at the peak (this covers
		// "still braced from the last tug" too), or mashing.
		if (duelMashed) { LogDuel(peak, 0f, "FLINCH (mash)"); return TugResult.Flinch; }
		if (bracedAtPeak && braceStart < peak - braceEarly) { LogDuel(peak, braceStart - peak, "FLINCH (early)"); return TugResult.Flinch; }
		if (!pressedForThis || braceStart > peak + holdThrough) { LogDuel(peak, 0f, "MISS (no brace)"); return TugResult.Miss; }

		// Day 246: scored on covering the bite, not on hitting an instant. Early is a sliding
		// cost (rigid longer = less covert), not a miss; braceEarly is still the flinch edge.
		float err = braceStart - peak;   // + = late
		if (err > braceLateGrace) { LogDuel(peak, err, "MISS (late)"); return TugResult.Miss; }
		if (!Braced) { LogDuel(peak, err, "MISS (let go early)"); return TugResult.Miss; }
		float lead = -err;
		TugResult r = lead < 0f ? TugResult.Good
			: lead <= bracePerfectLead ? TugResult.Perfect
			: lead <= braceGreatLead ? TugResult.Great : TugResult.Good;
		LogDuel(peak, err, r.ToString().ToUpper());
		return r;
	}

	void EndDuel()
	{
		int i = duelBond;
		duelBond = -1;
		Braced = false;
		feel.Retie(i);   // Day 263: the give isn't where it was
		feelAfter = Time.time + 0.3f;
		LastResult = $"re-tied: {bonds[i].name.ToLower()} {(duelNet >= 0f ? "+" : "")}{duelNet:P0}";
		SyncLimbs();
		OnDuelEnd?.Invoke(duelNet);
	}

	/// <summary>Day 240: the guard stopped tying (caught, downed). Ends the duel where it
	/// stands, no OnDuelEnd. Progress already banked or lost stays.</summary>
	public void CancelDuel()
	{
		if (!InDuel) return;
		feel.Retie(duelBond);
		duelBond = -1;
		Braced = false;
		SyncLimbs();
	}

	void LogDuel(float peak, float err, string tag)
	{
		if (!logTiming) return;
		Debug.Log($"[BondStruggle] DUEL tug {duelTugIndex + 1}  brace {err * 1000f:+0;-0;0} ms  {tag}");
	}

	// ---------------------------------------------------------------------------------
	// Telemetry (Day 203)
	// ---------------------------------------------------------------------------------
	// Signed error = distance to the nearest beat, + = late. Max |error| is half a beat
	// (0.35 s at 0.7). Locked onto the half-beat snap shows as errors piling up near
	// ±0.35, which a plain mean hides (+0.33 and −0.33 average to 0 but are the SAME
	// point on the circle). So the summary uses circular stats on the phase:
	//   offset = circular mean, the true average error, signed
	//   R      = 0..1, how consistent. High R + offset near ±half-beat = locked wrong.

	readonly List<float> timingPhases = new List<float>();

	void LogTiming(float beatPhase, float accuracy, bool spam)
	{
		if (!logTiming) return;
		float err = (beatPhase < 0.5f ? beatPhase : beatPhase - 1f) * beatInterval;
		if (!spam) timingPhases.Add(beatPhase);   // spam is mashing, not an attempt at the beat
		string tag = spam ? "  SPAM" : accuracy < goodWindow ? "  MISS"
			: accuracy >= perfectThreshold ? "  PERFECT" : "";
		Debug.Log($"[BondStruggle] pull {err * 1000f:+0;-0;0} ms  acc {accuracy:P0}{tag}");
	}

	void OnDestroy() => DumpTiming();

	[ContextMenu("Dump timing")]
	void DumpTiming()
	{
		int n = timingPhases.Count;
		if (!logTiming || n == 0) return;

		float half = beatInterval * 0.5f;
		float window = (1f - goodWindow) * 0.5f * beatInterval;   // ±0.14 s at 0.7 / 0.6
		float nearHalfLine = half - 0.1f;                         // ≥ 0.25 s off
		float sx = 0f, sy = 0f;
		float perfect = (1f - perfectThreshold) * 0.5f * beatInterval;   // ±24.5 ms at 0.93 / 0.7
		int inWindow = 0, nearHalf = 0, perfectJudged = 0;
		foreach (float p in timingPhases)
		{
			float a = p * Mathf.PI * 2f;
			sx += Mathf.Cos(a); sy += Mathf.Sin(a);
			float e = Mathf.Abs((p < 0.5f ? p : p - 1f) * beatInterval);
			if (e <= window) inWindow++;
			if (e >= nearHalfLine) nearHalf++;
			// Day 237: share inside the Perfect band once judgeOffset re-centres it.
			float jp = Mathf.Repeat(p - judgeOffset / beatInterval, 1f);
			float je = Mathf.Abs((jp < 0.5f ? jp : jp - 1f) * beatInterval);
			if (je <= perfect) perfectJudged++;
		}
		float offset = Mathf.Atan2(sy, sx) / (Mathf.PI * 2f) * beatInterval;   // −half..+half
		float r = Mathf.Sqrt(sx * sx + sy * sy) / n;

		Debug.Log($"[BondStruggle] TIMING n={n}  offset {offset * 1000f:+0;-0;0} ms  R {r:0.00}  " +
			$"in window (±{window * 1000f:0} ms) {inWindow / (float)n:P0}  " +
			$"near half-beat (≥{nearHalfLine * 1000f:0} ms) {nearHalf / (float)n:P0}  " +
			$"judged ({judgeOffset * 1000f:+0;-0;0} ms) perfect band {perfectJudged / (float)n:P0}");
	}

	AudioClip lastMiss;

	/// <summary>Day 215: anchor (missClip) at missAnchorChance, else a random variant; no repeats in a row.</summary>
	AudioClip PickMiss()
	{
		AudioClip pick = missClip;
		int n = missVariants != null ? missVariants.Length : 0;
		if (n > 0 && (missClip == null || Random.value >= missAnchorChance))
		{
			for (int tries = 0; tries < 4; tries++)
			{
				pick = missVariants[Random.Range(0, n)];
				if (pick != null && pick != lastMiss) break;
			}
			if (pick == null) pick = missClip;
		}
		if (pick == lastMiss && missClip != null && pick != missClip) pick = missClip;
		lastMiss = pick;
		return pick;
	}

	// ---------------------------------------------------------------------------------
	// Her voice (Day 241): one mouth, and it's for misses. A grunt on a Perfect AND on a miss
	// read as the same event (Jack, Dec 6), so the Perfect went back to the rope. Misses are
	// the noise he hears, so her voice is the stealth tell. Two sources here, alternating:
	// the new grunt starts on one while the other fades out fast. Day 268: the chair gets one
	// too (Effort), and he hears those as well.
	// ---------------------------------------------------------------------------------

	AudioSource[] voice;
	int voiceNext;
	float[] voiceFadeFrom = new float[2];
	float[] voiceFadeT = { -1f, -1f };
	AudioClip lastPerfect;

	bool HasPerfect => perfectClip != null || (perfectVariants != null && perfectVariants.Length > 0);

	void BuildVoice()
	{
		voice = new AudioSource[2];
		for (int i = 0; i < 2; i++)
		{
			var go = new GameObject($"CassieVoice_{i}");
			go.transform.SetParent(transform, false);
			var src = go.AddComponent<AudioSource>();
			src.playOnAwake = false;
			src.spatialBlend = 0f;   // 2D, same as the SFX pool
			voice[i] = src;
		}
		if (smallEffortClips == null || smallEffortClips.Length == 0) smallEffortClips = StandIn.Clips("Effort", "small");
		if (bigEffortClips == null || bigEffortClips.Length == 0) bigEffortClips = StandIn.Clips("Effort", "big");
	}

	void PlayVoice(AudioClip clip, float volume, float pitch = 1f, float jitterScale = 1f)
	{
		if (clip == null || voice == null) return;
		int prev = 1 - voiceNext;
		if (voice[prev].isPlaying) { voiceFadeFrom[prev] = voice[prev].volume; voiceFadeT[prev] = 0f; }
		var src = voice[voiceNext];
		voiceFadeT[voiceNext] = -1f;
		float j = pitchJitter * jitterScale;
		src.clip = clip;
		src.volume = volume;
		src.pitch = pitch * (1f + Random.Range(-j, j));
		src.Play();
		voiceNext = prev;
	}

	AudioClip lastEffort;

	/// <summary>
	/// Day 268 (Jack): "attach grunt sfx to each chair movement to help sell her effort." ChairRestraint calls this
	/// as she throws her weight at it. The same mouth as her misses, but shut: a push of breath against the gag.
	/// What he hears of it is counted already, with the move (noisePerHop and so on).
	/// </summary>
	public void Effort(bool big)
	{
		AudioClip[] clips = big ? bigEffortClips : smallEffortClips;
		if (clips == null || clips.Length == 0) return;
		int k = Random.Range(0, Mathf.Max(1, clips.Length - 1));
		if (clips[k] == lastEffort) k = clips.Length - 1;   // never the same one twice running
		lastEffort = clips[k];
		PlayVoice(lastEffort, effortVolume * Random.Range(0.85f, 1f));
	}

	void TickVoiceFade()
	{
		if (voice == null) return;
		for (int i = 0; i < 2; i++)
		{
			if (voiceFadeT[i] < 0f) continue;
			voiceFadeT[i] += Time.unscaledDeltaTime;
			float u = voiceFadeT[i] / Mathf.Max(0.001f, voiceCutFade);
			if (u >= 1f) { voice[i].Stop(); voiceFadeT[i] = -1f; }
			else voice[i].volume = voiceFadeFrom[i] * (1f - u);
		}
	}

	/// <summary>Day 248: windupBreathClip or a variant, at random, no repeats in a row.</summary>
	AudioClip PickBreath()
	{
		int n = windupBreathVariants != null ? windupBreathVariants.Length : 0;
		int pool = n + (windupBreathClip != null ? 1 : 0);
		AudioClip pick = windupBreathClip;
		for (int tries = 0; tries < 4 && pool > 0; tries++)
		{
			int k = Random.Range(0, pool);
			pick = k < n ? windupBreathVariants[k] : windupBreathClip;
			if (pick != null && (pick != lastBreath || pool == 1)) break;
		}
		if (pick == null) pick = windupBreathClip;
		lastBreath = pick;
		return pick;
	}
	AudioClip lastBreath;

	/// <summary>Day 241: perfectClip or a variant, at random, no repeats in a row.</summary>
	AudioClip PickPerfect()
	{
		int n = perfectVariants != null ? perfectVariants.Length : 0;
		int pool = n + (perfectClip != null ? 1 : 0);
		AudioClip pick = perfectClip;
		for (int tries = 0; tries < 4 && pool > 0; tries++)
		{
			int k = Random.Range(0, pool);
			pick = k < n ? perfectVariants[k] : perfectClip;
			if (pick != null && (pick != lastPerfect || pool == 1)) break;
		}
		if (pick == null) pick = perfectClip;
		lastPerfect = pick;
		return pick;
	}

	void PlaySfx(AudioClip clip, float volume, float pitch = 1f, float jitterScale = 1f)
	{
		if (clip == null || AudioManager.Instance == null) return;
		float j = pitchJitter * jitterScale;
		AudioManager.Instance.PlaySFX(clip, volume, pitch * (1f + Random.Range(-j, j)));
	}

	float MultFor(ToolType t) => t switch
	{
		ToolType.Blade => bladeMult,
		ToolType.Point => pointMult,
		ToolType.Key => keyMult,
		_ => 0f,
	};

	void Untie(int dir)
	{
		if (!HandsFree) { LastResult = "hands are bound — struggle"; return; }
		if (ElbowsBound) { LastResult = "elbows tied — can't reach. Struggle them free"; return; }
		// Day 225: scissors in hand = the untie input cuts, same as a pull. Before this it was
		// a dead end ("hands full"): wrists cut free, scissors still held, nothing worked.
		if (CanCut(Selected)) { Snip(Time.time); return; }
		if (HandsFull) { LastResult = "hands full — A to set it down"; return; }
		if (!CanUntie(Selected)) { LastResult = "can't reach that one — struggle"; return; }
		if (hidingUntil > 0f) return;   // busy hiding

		BringHandsOut();
		var b = bonds[Selected];

		if (dir == b.knot[0])
		{
			b.knot.RemoveAt(0);
			FillKnot(b);
			b.progress = Mathf.Clamp01(b.progress + untieGain / b.tightness);
			AddNoise(noisePerUntie);
			LastResult = "untying";
			OnUntieInput?.Invoke(dir, true);
			if (b.progress >= 1f) Freed(b);
		}
		else
		{
			AddNoise(noisePerFumble);
			LastResult = "fumble";
			OnUntieInput?.Invoke(dir, false);
		}
	}

	void HideHands()
	{
		if (!HandsFree || !handsOut || hidingUntil > 0f) return;
		hidingUntil = Time.time + handsBackTime;
		LastResult = "hiding hands...";
	}

	/// <summary>
	/// Free hands come out: untie, pick-up, strike, or a cancelled feign. No-op while her
	/// wrists are bound. Ends the feign pose.
	/// </summary>
	public void BringHandsOut()
	{
		// Day 223: elbows tied = arms stay behind her, wrists free or not. Picking up the
		// bottle (or setting it down, or ending a feign) doesn't bring them out front.
		if (!HandsFree || ElbowsBound) { player.SetFeignState(false); return; }
		handsOut = true;
		hidingUntil = 0f;
		player.SetFeignState(false);
	}

	/// <summary>PlayerController.HoldItem: grabbing something with free hands puts them out.</summary>
	public void OnItemTaken() => BringHandsOut();

	/// <summary>Day 214: PlayerController.TrySetDown. Setting it down is a visible move: hands
	/// out (hide them after), a little noise. Off the table, he might notice it.</summary>
	public void OnItemSetDown(bool whereItWas)
	{
		BringHandsOut();
		AddNoise(noisePerSetDown);
		LastResult = whereItWas ? "put it back" : "set it down — he might notice it";
	}

	public void AddNoise(float amount) => Noise = Mathf.Clamp01(Noise + amount);

	/// <summary>
	/// Day 211: the guard checks her bonds. Returns the most loosened bond she's been tied
	/// with (a freed one counts — it's the loudest evidence), or -1. found = its progress.
	/// </summary>
	public int MostLoosened(out float found)
	{
		int best = -1; found = 0f;
		for (int i = 0; i < bonds.Length; i++)
		{
			var b = bonds[i];
			if (!b.active || b.progress <= found) continue;
			best = i; found = b.progress;
		}
		return best;
	}

	/// <summary>Day 211: "Still tight." He gives bond i a tug. Progress only, no new knot.</summary>
	public void Cinch(int i, float amount)
	{
		if (i < 0 || i >= bonds.Length || !bonds[i].Bound) return;
		bonds[i].progress = Mathf.Max(0f, bonds[i].progress - amount);
		feel.Retie(i);
		LastResult = $"he cinched your {bonds[i].name.ToLower()}";
		if (i == WristsIndex) player.NotifyStruggleProgress();
		SyncLimbs();
	}

	/// <summary>The guard reacted to this sound. It's spent — what catches her is the NEXT one.</summary>
	public void SpendNoise() => Noise = 0f;

	float nextSnipAt;

	// Day 220: one snip. Hands out at the knot (CassieHandsDriver reaches it via CanCut),
	// a fixed chunk off the bond, no timing grade.
	void Snip(float now)
	{
		if (now < nextSnipAt) return;
		nextSnipAt = now + snipInterval;
		var b = bonds[Selected];
		BringHandsOut();
		AddNoise(noisePerSnip);
		PlaySfx(snipClip != null ? snipClip : edgeHitClip != null ? edgeHitClip : hitClip, snipVolume);
		b.progress = Mathf.Clamp01(b.progress + snipGain / b.tightness);
		LastResult = "snip";
		OnPullResolved?.Invoke(PullKind.Hit, true);
		if (b.progress >= 1f) Freed(b);
	}

	void Freed(StruggleBond b)
	{
		LastResult = b == bonds[WristsIndex] ? "WRISTS FREE — untie the rest, keep them hidden" : $"{b.name} FREE";
		Selected = chooseBond ? NearestBound(Selected) : NextBound(-1);   // Day 208: nearest on screen. Day 265: in order
		feelAfter = Time.time + 0.8f;        // Day 263: it's off. She stops a moment, then goes on to the next
		SyncLimbs();
		OnBondFreed?.Invoke(b);

		if (NextBound(-1) >= 0 || SlippedOut) return;
		// Day 268 (Jack): not with him in the room. He runs at her, and it's a catch.
		if (GuardController.Instance != null && GuardController.Instance.RushesHer()) return;
		SlippedOut = true;
		OnAllFree?.Invoke();
		StartCoroutine(SlippedOutSequence());
	}

	// Dev builds only (F4): every rope off at once.
	void FreeAll()
	{
		foreach (var b in bonds)
			if (b.Bound) { b.progress = 1f; Freed(b); }
	}

	// ---------------------------------------------------------------------------------
	// Caught
	// ---------------------------------------------------------------------------------

	/// <summary>
	/// The guard caught her. Called by GuardController under the fade, before the respawn.
	/// Proto rules: every active bond loses `setback` and tightens; caught with free hands =
	/// wrists from scratch and extra tight. Reserve bonds whose addedOnCatch is reached get
	/// tied on (elbows and knees on the first catch, shins on the second). New knots. Returns taken = loss.
	/// </summary>
	public CatchResult RegisterCatch(bool seenFreeHands)
	{
		Catches++;
		var r = new CatchResult { seen = seenFreeHands, catches = Catches };
		Noise = 0f;
		boutUntil = 0f;   // Day 211: she's re-tied and still; the next press starts fresh
		feel.Retie(-1);
		feelAfter = Time.time + 0.5f;
		handsOut = false;
		hidingUntil = 0f;
		player.SetFeignState(false);

		if (Catches >= maxCatches)
		{
			r.taken = true;
			LastResult = "TAKEN";
			return r;
		}

		foreach (var b in bonds)
		{
			if (!b.active) continue;
			b.progress = Mathf.Max(0f, b.progress - setback);
			b.tightness += tightenPerCatch;
		}

		foreach (var b in bonds)
		{
			if (b.active || b.addedOnCatch <= 0 || Catches < b.addedOnCatch) continue;
			b.active = true;
			b.progress = 0f;
			b.tightness = 1f + tightenPerCatch;
			r.addedBond = r.addedBond == null ? b.name : r.addedBond + ", " + b.name;
			r.addedLimbs |= b.limb;
		}

		if (seenFreeHands && WristsIndex >= 0)
		{
			var w = bonds[WristsIndex];
			w.progress = 0f;
			w.tightness += freeHandsExtraTighten;
			Selected = WristsIndex;
		}

		foreach (var b in bonds) { b.knot.Clear(); FillKnot(b); }
		if (!chooseBond || Selected < 0 || !bonds[Selected].Bound) Selected = NextBound(-1);

		SyncLimbs();
		player.NotifyStruggleProgress();
		LastResult = seenFreeHands
			? $"CAUGHT WITH FREE HANDS ({Catches}/{maxCatches}) — wrists from scratch, tighter"
			: $"CAUGHT ({Catches}/{maxCatches}) — re-tied, tighter";
		return r;
	}

	// ---------------------------------------------------------------------------------
	// Sync
	// ---------------------------------------------------------------------------------

	/// <summary>
	/// Push bond state out: BoundLimbs on the restraint (kick / movement modifiers, hints)
	/// and WristsFree on the player (strike gate, OnWristsFreed).
	/// </summary>
	void SyncLimbs()
	{
		BoundLimbs want = BoundLimbs.None;
		foreach (var b in bonds)
		{
			if (!b.Bound) continue;
			want |= b.limb;
			if (b.limb == BoundLimbs.Ankles && AnklesToChair) want |= BoundLimbs.AnkledToChair;
		}

		RestraintBase r = player.CurrentRestraint;
		if (r != null && r.BoundLimbs != want) r.SetBoundLimbs(want);

		player.SetWristsFreeFromStruggle(HandsFree);
	}

	void FillKnot(StruggleBond b)
	{
		while (b.knot.Count < KnotPreview)
		{
			int prev = b.knot.Count > 0 ? b.knot[b.knot.Count - 1] : -1;
			int d;
			do d = Random.Range(0, 4); while (d == prev);   // no repeats: reads as a path
			b.knot.Add(d);
		}
	}

	// ---- Day 208: relative bond selection, screen space ------------------------------

	void SelectToward(Vector2 flick)
	{
		if (Selected < 0 || !bonds[Selected].Bound) { Selected = NextBound(-1); return; }
		Vector2 from = ScreenPos(Selected);
		float cosCone = Mathf.Cos(selectCone * Mathf.Deg2Rad);
		int best = -1;
		float bestScore = float.MaxValue;
		for (int i = 0; i < bonds.Length; i++)
		{
			if (i == Selected || !bonds[i].Bound) continue;
			Vector2 d = ScreenPos(i) - from;
			float len = d.magnitude;
			if (len < 0.001f) continue;
			float cos = Vector2.Dot(d / len, flick);
			if (cos < cosCone) continue;
			float score = len * (2f - cos);   // closer wins; better aligned breaks near-ties
			if (score < bestScore) { bestScore = score; best = i; }
		}
		if (best >= 0) Selected = best;   // nothing that way: stay put
	}

	/// <summary>Nearest still-bound bond to bond `from` on screen. Falls back to list order.</summary>
	int NearestBound(int from)
	{
		if (from < 0) return NextBound(-1);
		Vector2 p = ScreenPos(from);
		int best = -1;
		float bestD = float.MaxValue;
		for (int i = 0; i < bonds.Length; i++)
		{
			if (i == from || !bonds[i].Bound) continue;
			float d = (ScreenPos(i) - p).sqrMagnitude;
			if (d < bestD) { bestD = d; best = i; }
		}
		return best >= 0 ? best : NextBound(from);
	}

	/// <summary>
	/// Where a bond sits on screen: the midpoint of its anchor bones through the main camera.
	/// Screen y is up, same as the stick. No camera or no rig → the bond's `dir` as a stand-in.
	/// </summary>
	Vector2 ScreenPos(int i)
	{
		Camera cam = Camera.main;
		if (cam == null || !TryAnchorWorld(i, out Vector3 w)) return bonds[i].dir;
		Vector3 sp = cam.WorldToScreenPoint(w);
		return new Vector2(sp.x, sp.y);
	}

	/// <summary>Day 213: rope shown exactly while its bond is bound. Covers free (untied or
	/// struggled off), re-tied on a catch, and elbows tied on at the first catch.</summary>
	void SyncRopes()
	{
		foreach (var b in bonds)
		{
			if (b.ropes == null) continue;
			bool show = b.Bound;
			foreach (var r in b.ropes)
				if (r != null && r.activeSelf != show) r.SetActive(show);
		}
	}

	/// <summary>Day 213: the authored knot on the rope, if the bond has one and it's showing.</summary>
	public bool TryKnotPoint(int i, out Vector3 world)
	{
		world = Vector3.zero;
		if (i < 0 || i >= bonds.Length) return false;
		Transform k = bonds[i].knotPoint;
		if (k == null || !k.gameObject.activeInHierarchy) return false;
		world = k.position;
		return true;
	}

	/// <summary>World position of bond i on her body: the midpoint of its anchor bones.
	/// Day 208: also CassieHandsDriver's knot, for a bond with no drawn one.</summary>
	public bool TryAnchorWorld(int i, out Vector3 world)
	{
		world = Vector3.zero;
		if (i < 0 || i >= bonds.Length) return false;
		Animator a = ResolveAnchorRig();
		if (a == null) return false;
		var b = bonds[i];
		HumanBodyBones[] bones = b.anchors != null && b.anchors.Length > 0 ? b.anchors : DefaultAnchors(b.limb);
		int n = 0;
		foreach (var hb in bones)
		{
			Transform t = a.GetBoneTransform(hb);
			if (t != null) { world += t.position; n++; }
		}
		if (n == 0) return false;
		world /= n;
		return true;
	}

	static readonly HumanBodyBones[] ElbowAnchors = { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm };
	static readonly HumanBodyBones[] WristAnchors = { HumanBodyBones.LeftHand, HumanBodyBones.RightHand };
	static readonly HumanBodyBones[] AnkleAnchors = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
	static readonly HumanBodyBones[] KneeAnchors  = { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
	static readonly HumanBodyBones[] NoAnchors    = { };

	static HumanBodyBones[] DefaultAnchors(BoundLimbs limb)
	{
		if ((limb & BoundLimbs.Elbows) != 0) return ElbowAnchors;
		if ((limb & BoundLimbs.Wrists) != 0) return WristAnchors;
		if ((limb & BoundLimbs.Knees) != 0)  return KneeAnchors;
		if ((limb & BoundLimbs.Ankles) != 0) return AnkleAnchors;
		return NoAnchors;
	}

	Animator ResolveAnchorRig()
	{
		if (anchorRig != null && anchorRig.isHuman) return anchorRig;
		anchorRig = GetComponentInChildren<Animator>();
		if (anchorRig == null || !anchorRig.isHuman)
		{
			var rig = FindFirstObjectByType<CassieRig>();
			if (rig != null)
			{
				anchorRig = rig.GetComponent<Animator>();
				if (anchorRig == null) anchorRig = rig.GetComponentInParent<Animator>();
				if (anchorRig == null) anchorRig = rig.GetComponentInChildren<Animator>();
			}
		}
		return anchorRig != null && anchorRig.isHuman ? anchorRig : null;
	}

	int NextBound(int from)
	{
		for (int k = 1; k <= bonds.Length; k++)
		{
			int i = (from + k + bonds.Length) % bonds.Length;
			if (bonds[i].Bound) return i;
		}
		return -1;
	}

	// Day 202 stub. The walk-around free state (pillar 2) replaces this. For now: the
	// guard stands down, Cassie gets her line, the level completes through the same
	// OnPlayerFreed signal the strike path uses (SliceCoordinator) — second way out.
	IEnumerator SlippedOutSequence()
	{
		GuardController him = GuardController.Instance;
		if (him != null)
		{
			// Day 268: got loose behind his back. She sits tight until the door has shut behind him.
			while (him.OnHisWayOut) yield return null;
			him.StandDown();
		}
		BringHandsOut();   // Day 263: nothing to hide them for now, and she needs one
		yield return new WaitForSeconds(0.6f);
		// Day 263: she pulls her gag down first. Day 265: she says it to the rope at her feet, then to the
		// door he went out by.
		int feet = System.Array.FindIndex(bonds, b => (b.limb & BoundLimbs.Ankles) != 0);
		System.Func<Vector3> door = null;
		if (him != null) door = () => him.Doorway;
		yield return CassieGagDriver.BeforeHerLine(
			() => TryAnchorWorld(feet, out Vector3 rope) ? rope : transform.position, door);

		if (MutterSystem.Instance != null && !string.IsNullOrEmpty(slippedOutLine))
		{
			MutterSystem.Instance.PlayNow(slippedOutLine, MutterSystem.Speaker.Cassie);   // Day 218: cuts in
			yield return null;
			yield return new WaitWhile(() => MutterSystem.Instance != null && MutterSystem.Instance.IsActive);
		}

		Debug.Log("[BondStruggle] Every bond free — slipped out. Firing OnPlayerFreed.");
		player.OnPlayerFreed?.Invoke();
	}
}
