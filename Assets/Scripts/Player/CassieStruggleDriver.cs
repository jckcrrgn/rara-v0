using UnityEngine;

/// <summary>
/// Struggle layer (spec §13, added Day 77; envelope revised Day 77 after mash test).
/// A continuous effort beat driven by PlayerController.OnStruggleAttempt — one press
/// gives a short burst of struggling; mashing sustains it into continuous work.
///
/// The motion: she leans forward and twists, searching for purchase, head turning
/// against the torso — and her WRISTS TWIST AGAINST EACH OTHER (a roll about the
/// forearm axis, counter-rotating). The twist is rotation, not translation, so the
/// bound hands stay together while she grinds them against the rope.
///
/// ENVELOPE (why it's built this way)
/// ----------------------------------
/// The first version restarted a one-shot beat on every press and flipped a discrete
/// side each time. Mashing then snapped the offsets to zero mid-motion (she popped
/// back to the Sit pose) and instantly reversed direction — visible glitching, and
/// pressing faster than the beat meant the motion never developed at all.
///
/// So: the oscillation PHASE advances continuously and is never restarted, and each
/// press only tops up an INTENSITY value that decays when she stops. Intensity
/// follows its target through a short smoothing ramp, so it can't step. Nothing is
/// ever discontinuous, at any mash rate. The alternating search direction falls out
/// of the sine oscillating either side of neutral — no discrete flip to pop.
///
/// Only fires on real struggles: the event can't fire while feigning (Struggle input
/// is suppressed there), so it's naturally silent during inspections.
///
/// DAY 156
/// -------
/// Two changes, both found while testing the wrist lashing against this layer.
///
/// 1. `wristTwistAxis` had never been tuned off its placeholder (0,0,1), which is a
///    TRANSVERSE axis on this rig. Every struggle since Day 77 has been swinging the
///    forearms, not rolling them — the hands came apart instead of grinding together,
///    which is the opposite of the motion this file's header describes. Long axis is
///    local Y. See the note on the field.
///
/// 2. Added a debug scrub, mirroring CassieStrikeDriver's. Unlike the strike this
///    layer has no timeline to scrub — the pose exists only while a press is decaying,
///    so there was no way to hold a frame, judge it, or shoot it.
///
/// DAY 202
/// -------
/// The beat lives in her body. With a BondStruggle on the player the
/// oscillation is locked to its beat (an extreme exactly on every pulse, alternating
/// sides) and an idle floor keeps her swaying while she's tied, so the player reads the
/// rhythm off Cassie and pulls with her. The HUD pulse bar is gone. Legacy levels keep
/// the free-running press envelope below, unchanged.
///
/// DAY 203
/// -------
/// Playtest: pulled "with her" and was consistently off. Same clock, no drift — the
/// Day 202 shape put the beat on her SLOWEST point (the extreme, held by beatSharpness
/// 0.6) and her fastest motion, the snap through neutral, on the half-beat. Players
/// lock onto the motion event, not the pose. Added SwayShape.YankOnBeat: still at
/// neutral, sharp peak on the beat. CosineHold kept for the before/after timing runs.
///
/// DAY 204
/// -------
/// Runs 1–5. Yank: 54 / 71–76% in window, R 0.61–0.87, offset −93 to −123 ms. Cosine:
/// 19–25%, locked near the half-beat (+325, −252 ms). Yank is the default. The early
/// offset is steady at high R, so it's where players hear the beat, not noise.
///
/// DAY 208
/// -------
/// Bond look (GDD Diegetic feedback, "which bond" row). The head and eyes go to the
/// selected bond and the torso leans toward it. The head shows the selection and the
/// torso shows the beat, so the beat yaw on the head drops to headBeatWhileLooking.
/// The bias is a constant offset and the sway stays centred on it, so the beat event
/// doesn't move. With her hands out and an ankle selected she looks all the way down
/// at the knot. Hiding the hands brings her head back up. Values are set by eye in the
/// scene: the signs on this rig are unverified, so flip any that look wrong.
/// Day 208 playtest: her ankles are tied together: one Ankles bond, one look.
///
/// DAY 263
/// -------
/// Jack, on the yank: "too violent. It's too much of a jerk, each peak. She should look like she's
/// struggling against ropes that are giving oh-so-gradually, dipping her head in concentration or
/// craning her neck to look back at her progress when she finds purchase. She wants to wiggle whatever
/// bound limbs she's focused on out of the bonds, but said bonds are stopping her, so she's wiggling
/// them back and forth until the bonds give way." (The yank had been throwing her head at 11 g.)
///
/// SwayShape.Wriggle: one slow swing a beat, side to side, no cusp anywhere. The beat is where she
/// crosses the middle, because that's her fastest moment and Day 203 showed players press on that. At
/// the end of each swing the rope stops her and she strains on, gaining a little. Which limb she's
/// working decides how her body moves; it grows as that bond comes loose. The arms and legs layers
/// read Swing / Working / Effort from here so the whole of her moves on one clock.
/// Day 265: the beat moved from the middle of the swing to the end of it (SwayShape.RopeCatches). See Caught.
/// Feel for the give (the prototype) has no beat, so there she keeps the plain wriggle, on her own clock (OwnTime):
/// Jack thought it looked best. While the player's still looking for the spot she only tries the rope and looks
/// round at it; as they find it and work it she settles into the wriggle.
/// Her ribcage bone isn't mapped on her avatar, so CassieRig can't drive it: this layer turns it
/// itself, in PostApply, before the arms are solved. That's what bends her in the middle.
/// </summary>
public class CassieStruggleDriver : CassieRigLayer
{
	[Header("Struggle source")]
	[Tooltip("Cassie's PlayerController. If unassigned, resolves via FindFirstObjectByType. " +
		"Only OnStruggleAttempt is read — no gameplay is touched.")]
	[SerializeField] private PlayerController player;

	[Header("Effort envelope")]
	[Tooltip("How long a single press keeps her struggling, in seconds. Each press " +
		"refunds this in full, so holding a mash going sustains the motion indefinitely; " +
		"stop pressing and she eases back to the idle over this long.")]
	[SerializeField] private float sustain = 0.45f;

	[Tooltip("Ramp time (seconds) for effort to rise/fall toward its target. This is " +
		"what makes mashing smooth instead of steppy — keep it small but non-zero. " +
		"0.06–0.12 feels responsive without popping.")]
	[SerializeField] private float attack = 0.08f;

	[Tooltip("Seconds per grind cycle — one full twist out and back. Faster reads as " +
		"more frantic. 0.35–0.5 reads as urgent effort.")]
	[SerializeField] private float cyclePeriod = 0.42f;

	[Header("Torso + head (searching for purchase)")]
	[Tooltip("Forward lean of the spine while struggling, in degrees. Unipolar — she " +
		"leans in and HOLDS it while working, rather than rocking backward on the " +
		"off-beat. Surges slightly at the peak of each twist.")]
	[SerializeField] private float leanPitch = 10f;
	[Tooltip("Peak torso yaw twist, in degrees. Oscillates side to side — working " +
		"different angles against the rope.")]
	[SerializeField] private float torsoTwist = 6f;
	[Tooltip("Peak head yaw, in degrees. Turns opposite the torso, straining to look " +
		"back at the knot.")]
	[SerializeField] private float headTwist = 10f;

	[Header("Wrists (twist against each other)")]
	[Tooltip("Local axis of the FOREARM to roll about — the wrist-twist axis. This MUST " +
		"be the bone's LONG axis (the one pointing at the hand), or AngleAxis becomes a " +
		"swing instead of a roll and the wrists translate apart instead of grinding " +
		"together. On Cassie_D136 the long axis is local Y — verified Day 156 against " +
		"LowerArm.R in the scene view. Normalised at runtime.")]
	// Day 156: was (0,0,1) — the untuned initializer, which is TRANSVERSE on this rig.
	// A 20 deg swing about it walks the wrist ~0.238 * sin(20) = 0.081 m, roughly nine
	// cord widths, which is what made the left wrist slide out of the lashing. The
	// scene instances serialize their own copy of this value: fixing it here does NOT
	// fix them. Set it on each Cassie instance by hand.
	[SerializeField] private Vector3 wristTwistAxis = new Vector3(0f, 1f, 0f);
	[Tooltip("Peak wrist roll in degrees. L and R roll in OPPOSITE directions so they " +
		"grind against each other — if they twist the SAME way on your rig, negate this " +
		"amplitude for one side or flip the axis.")]
	[SerializeField] private float wristTwistAmplitude = 20f;

	[Header("Beat lock (Day 202 — BondStruggle levels)")]
	[Tooltip("Auto-found on the player. When present, the oscillation is locked to " +
		"BondStruggle's beat instead of free-running at cyclePeriod: she sways side to " +
		"side and hits each extreme exactly ON the pulse. The beat lives in her body, " +
		"not the HUD — the player reads her and pulls with her.")]
	[SerializeField] private BondStruggle struggle;

	[Tooltip("Sway she keeps up between pulls while anything is still tied, so the beat " +
		"is always readable. A pull tops it up to 1. 0 = only moves when you pull (old feel).")]
	[Range(0f, 1f)]
	[SerializeField] private float idleIntensity = 0.4f;

	public enum SwayShape { CosineHold, YankOnBeat, Wriggle, RopeCatches }

	[Tooltip("CosineHold = the Day 202 sway: extreme on the beat, but it ARRIVES there at " +
		"zero speed and the fastest motion is the snap through neutral on the half-beat — " +
		"the eye locks onto the snap (Day 203 playtest). YankOnBeat = lingers at neutral, " +
		"accelerates into a sharp peak exactly on the beat and recoils. The reversal is the " +
		"event, and it's on the pulse. Wriggle (Day 263) = a slow swing that crosses the middle on the " +
		"beat, with its own settings below. RopeCatches (Day 265) = the wriggle, but the rope stops her on the " +
		"beat: she speeds up into it, it catches her, she strains on.")]
	[SerializeField] private SwayShape swayShape = SwayShape.YankOnBeat;   // Day 204: won the runs

	[Tooltip("CosineHold only. 1 = pure sine. Lower = dwells at the extreme, crosses fast.")]
	[Range(0.3f, 1f)]
	[SerializeField] private float beatSharpness = 0.6f;

	[Tooltip("YankOnBeat only. Magnitude = (1 − 2d)^beatShape, d = distance to the nearest " +
		"beat in beats. 1 = triangle (constant speed, cusp at the peak). 2 = still at " +
		"neutral, fastest at the peak. Higher = shorter, sharper yank. The peak is a cusp " +
		"at every value.")]
	[Range(1f, 3f)]
	[SerializeField] private float beatShape = 2f;

	[Tooltip("Day 215: share of the forward lean that comes and goes with each beat — she " +
		"heaves into every pulse. 0.25 = the old subtle surge; 1 = the lean is all beat.")]
	[Range(0f, 1f)]
	[SerializeField] private float beatSurge = 0.25f;

	[Header("Cinch duel body (Day 238, slice B)")]
	[Tooltip("Day 240: when he starts taking up the slack, seconds before the yank. The wind-up " +
		"is THE read: she's drawn back and held there, then the yank. (Day 238 had one curve " +
		"from 0.6 s that stayed near zero until the last instant: unreadable from behind her.)")]
	[SerializeField] private float tugLead = 0.8f;
	[Tooltip("Day 240: seconds before the yank the take-up is fully set. From here to the peak " +
		"is the yank itself. Matches BondStruggle.duelWindup and the breath (0.25).")]
	[SerializeField] private float tugSetAt = 0.25f;
	[Tooltip("Day 240: how far the take-up draws her back and holds (deg, spine). Big enough " +
		"to read from the camera behind her.")]
	[SerializeField] private float windupPitch = 6f;
	[Tooltip("Day 240: her shoulders rise against the rope on the take-up (deg, chest, − = back).")]
	[SerializeField] private float windupChest = 4f;
	[Tooltip("Day 240: her head comes up as the rope draws (deg, − = up).")]
	[SerializeField] private float windupHead = 4f;
	[Tooltip("Shape of the yank from the set point to the peak. Higher = sharper into the peak.")]
	[Range(1f, 4f)]
	[SerializeField] private float tugShape = 2f;
	[Tooltip("Yank at the peak, degrees on top of the wind-up: torso pulled back (− pitch).")]
	[SerializeField] private float tugPitch = 9f;
	[Tooltip("Head whip with the yank, degrees (− = up/back).")]
	[SerializeField] private float tugHead = 6f;
	[Tooltip("Seconds for the yank to recoil after the peak.")]
	[SerializeField] private float tugRecoil = 0.3f;
	[Tooltip("Braced at the peak, the yank lands this much smaller: she's resisting him. Your read that it held.")]
	[Range(0f, 1f)]
	[SerializeField] private float tugBracedScale = 0.5f;
	[Tooltip("Day 244b: when he's on the rope beside her, braced at the peak the yank is this " +
		"small: she holds and doesn't come. (tugBracedScale is for F6, no guard.)")]
	[Range(0f, 1f)]
	[SerializeField] private float ropeBracedScale = 0.15f;
	[Tooltip("Day 244b: side-bend direction toward him. Flip to −1 if she leans AWAY from him on the yank.")]
	[SerializeField] private float ropeRollSign = 1f;
	[Tooltip("Brace: chest lifts (− pitch, deg) and head comes up, arms lock. Held while RT is.")]
	[SerializeField] private float braceChest = 4f;
	[SerializeField] private float braceHead = 3f;
	[Tooltip("Brace tremor: small fast shake that reads as tension (deg, Hz).")]
	[SerializeField] private float braceTremor = 0.6f;
	[SerializeField] private float braceTremorHz = 9f;
	[Tooltip("Seconds into / out of the brace pose.")]
	[SerializeField] private float braceIn = 0.06f;
	[SerializeField] private float braceOut = 0.12f;
	[Header("Covert brace (Day 245, slice C)")]
	[Tooltip("Day 245: the brace is a con, not a fight. On = small and square (these values); " +
		"off = the Day 238 brace above (chest heave, head up, tremor). Toggle to compare.")]
	[SerializeField] private bool covertBrace = true;
	[Tooltip("Shoulders set: chest draws back this little (deg). The old brace was 4.")]
	[SerializeField] private float covertChest = 1.5f;
	[Tooltip("Head: still. 0 = face stays where it was (the old brace lifted it 3).")]
	[SerializeField] private float covertHead = 0f;
	[Tooltip("Tremor: barely there (deg). The old brace was 0.6: it read as straining.")]
	[SerializeField] private float covertTremor = 0.15f;
	[Tooltip("Wrists pushed apart against the rope (deg per forearm, opposite ways): the slack " +
		"trick. Hands bound only. Keep it small: ~20 deg walked a wrist out of the lashing (Day 156).")]
	[SerializeField] private float covertWristSpread = 4f;
	[Tooltip("Forearm axis for the spread: a TRANSVERSE axis (not the long one). On Cassie_D136 " +
		"local Z is transverse (Day 156). If the wrists move together instead of apart, negate covertWristSpread.")]
	[SerializeField] private Vector3 covertSpreadAxis = new Vector3(0f, 0f, 1f);

	[Tooltip("Letting go: a small forward sag (deg) over this long (s).")]
	[SerializeField] private float releaseSag = 3f;
	[SerializeField] private float releaseSagTime = 0.35f;

	[Header("The con lands — her exhale (Day 242, slice B)")]
	[Tooltip("He's turned away after the duel: she lets the held set go. Torso settles forward (deg).")]
	[SerializeField] private float exhaleLean = 4f;
	[Tooltip("Shoulders drop with it (deg, chest).")]
	[SerializeField] private float exhaleChest = 3f;
	[Tooltip("Head dips (deg, + = down).")]
	[SerializeField] private float exhaleHead = 3f;
	[Tooltip("Seconds in / out. Slow: it's relief, not a flinch.")]
	[SerializeField] private float exhaleIn = 0.35f;
	[SerializeField] private float exhaleOut = 0.9f;
	[Tooltip("Scale when the duel went against her: a smaller, deflated breath.")]
	[Range(0f, 1f)] [SerializeField] private float exhaleBadScale = 0.6f;

	[Header("Perfect heave + streak posture (Day 237, slice A)")]
	[Tooltip("Extra forward lean (deg) on a Perfect: she puts her back into it. Rides the slow " +
		"torso, not the twist, so it reads as effort, not a twitch. (Day 237 first pass " +
		"multiplied the yank itself and read as inhuman.)")]
	[Range(0f, 15f)]
	[SerializeField] private float heaveLean = 6f;
	[Tooltip("Head dip (deg, + = down) with the heave.")]
	[Range(0f, 15f)]
	[SerializeField] private float heaveHeadDip = 5f;
	[Tooltip("Seconds into the heave (eased).")]
	[SerializeField] private float heaveIn = 0.1f;
	[Tooltip("Seconds out of the heave (eased).")]
	[SerializeField] private float heaveOut = 0.4f;
	[Tooltip("Streak posture: her held lean deepens this much (deg) per Perfect in a row, " +
		"so you read the streak from how committed she looks. Eases back when it breaks.")]
	[Range(0f, 6f)]
	[SerializeField] private float streakLeanPerPerfect = 2.5f;
	[Tooltip("Cap on the streak posture (deg).")]
	[Range(0f, 20f)]
	[SerializeField] private float streakLeanMax = 10f;
	[Tooltip("Seconds to settle into a deeper posture / back out of it.")]
	[SerializeField] private float streakLeanRise = 0.25f;
	[SerializeField] private float streakLeanFall = 0.6f;

	[Header("Covert Perfect — shoulder drop (Day 255, Jack)")]
	[Tooltip("Under his eye, up close, a Perfect is control, not force (BondStruggle." +
		"LastPerfectCovert): no heave. One shoulder drops with a bit of a torso twist, on the " +
		"side her sway is on, so a streak alternates shoulders. Drop = chest roll (deg); the " +
		"spine adds half.")]
	[Range(0f, 20f)]
	[SerializeField] private float shoulderDrop = 10f;
	[Tooltip("Torso twist (deg, spine yaw) with the drop; the chest adds half.")]
	[Range(0f, 15f)]
	[SerializeField] private float shoulderTwist = 6f;
	[Tooltip("Flip if the shoulder drops on the wrong side for the twist.")]
	[SerializeField] private float shoulderDropSign = 1f;
	[Tooltip("Seconds into the drop, held at the bottom (the strain), and back out (eased).")]
	[SerializeField] private float shoulderIn = 0.08f;
	[SerializeField] private float shoulderHold = 0.12f;
	[SerializeField] private float shoulderOut = 0.3f;
	[Tooltip("How much of the drop and twist her head cancels, so her face stays on him while " +
		"her shoulders work. 1 = dead still.")]
	[Range(0f, 1f)]
	[SerializeField] private float shoulderHeadHold = 0.7f;
	[Tooltip("While he's watching up close she straightens up: the streak lean eases out and her " +
		"struggle lean is cut by sitUpPitch. Back in when he goes. The streak itself still counts.")]
	[SerializeField] private bool sitUpWhenWatched = true;
	[Tooltip("Degrees of forward lean she takes back while he's watching (spine; chest adds half). " +
		"Her struggle lean is leanPitch, so 6 of 10 leaves a little effort showing.")]
	[Range(0f, 15f)]
	[SerializeField] private float sitUpPitch = 6f;
	[SerializeField] private float sitUpRise = 0.35f;
	[SerializeField] private float sitUpFall = 0.6f;

	[Header("Wriggle (Day 263, Jack): Sway Shape = Wriggle")]
	[Tooltip("Her shoulders, side to side at full effort (deg): one goes down as she works that arm, then the other.")]
	[Range(0f, 25f)] [SerializeField] private float shoulderRoll = 13f;
	[Tooltip("How far they turn with it (deg).")]
	[Range(0f, 25f)] [SerializeField] private float shoulderTurn = 9f;
	[Tooltip("Her waist bends the other way by this share. This is what makes it a wriggle and not a rock.")]
	[Range(0f, 1f)] [SerializeField] private float waistCounter = 0.6f;
	[Tooltip("How far she hunches over the work (deg).")]
	[Range(0f, 20f)] [SerializeField] private float hunch = 12f;
	[Tooltip("Her head dips this far in concentration (deg). It lifts a little now and then.")]
	[Range(0f, 40f)] [SerializeField] private float headDip = 24f;
	[Tooltip("At the end of a swing the rope stops her and she strains on: how much of the swing she " +
		"gains in that time. 0 = she stops dead.")]
	[Range(0f, 0.4f)] [SerializeField] private float strainOn = 0.22f;
	[Tooltip("The swing grows as the bond she's on comes loose: this big when it's tight, this big when it's nearly off.")]
	[SerializeField] private Vector2 swingTightToLoose = new Vector2(0.8f, 1.25f);
	[Tooltip("How much of the wriggle shows while he's watching up close.")]
	[Range(0f, 1f)] [SerializeField] private float watchedShare = 0.7f;

	[Header("The rope catches her on the beat (Day 265): Sway Shape = RopeCatches")]
	[Tooltip("How long she strains against the rope before she swings back, as a share of a beat.")]
	[Range(0.1f, 0.6f)] [SerializeField] private float catchHold = 0.3f;
	[Tooltip("How late she picks up speed on the way across. 2 = steadily, like something falling. Higher = a " +
		"slower start and a quicker finish.")]
	[Range(1.5f, 4f)] [SerializeField] private float catchRush = 2.2f;
	[Tooltip("How far she gains on the rope while she strains against it, as a share of the swing. Much of it " +
		"blurs the stop.")]
	[Range(0f, 0.4f)] [SerializeField] private float catchGain = 0.08f;
	[Tooltip("How quickly it stops her (s). Shorter = a crisper beat and a harder stop.")]
	[Range(0.03f, 0.2f)] [SerializeField] private float catchStop = 0.07f;
	[Tooltip("How much it gives and springs back as it takes her weight. 0 = a dead stop.")]
	[Range(0f, 0.8f)] [SerializeField] private float catchSpring = 0.35f;
	[Tooltip("The size of the swing, against the plain wriggle's.")]
	[Range(0.3f, 1.5f)] [SerializeField] private float catchSwing = 1.2f;
	[Tooltip("She bows into it as it stops her (deg).")]
	[Range(0f, 15f)] [SerializeField] private float catchBow = 5f;
	[Tooltip("The rope stops her this long before the beat (s), so what you see lands on it.")]
	[Range(0f, 0.08f)] [SerializeField] private float catchLead = 0.02f;

	[Header("Feel for the give (Day 263 PROTOTYPE, BondStruggle.feelForTheGive): she settles into the wriggle")]
	[Tooltip("Seconds a swing takes once she's in it: rubbing gently, and rubbing hard. Her own time, not the thumbs'.")]
	[SerializeField] private Vector2 grooveSwing = new Vector2(0.82f, 0.58f);
	[Tooltip("And how much of herself she puts into it, gently and hard. On the beat it's about 0.8.")]
	[SerializeField] private Vector2 grooveEffort = new Vector2(0.75f, 0.95f);
	[Tooltip("While she's only feeling for it: about this many seconds to try one side. She holds it there before " +
		"she tries the other.")]
	[SerializeField] private float trySwing = 1.15f;
	[Tooltip("And this much of the full swing: where nothing gives, and right on the spot.")]
	[SerializeField] private Vector2 trySize = new Vector2(0.5f, 0.75f);
	[Tooltip("Seconds behind the thumbs she is, going into it and coming out.")]
	[Range(0.05f, 1f)] [SerializeField] private float settleTime = 0.3f;
	[Tooltip("A Perfect: the rope gives, and for a moment she goes this much further than it let her before.")]
	[Range(0f, 1f)] [SerializeField] private float perfectSwing = 0.4f;

	[Header("Wriggle: she cranes round to look (a Perfect, a good bit of rope won, a new bond)")]
	[SerializeField] private LookPose craneWrists =
		new LookPose { head = new Vector3(24f, 54f, -8f), spine = new Vector3(-3f, 15f, 0f) };
	[SerializeField] private LookPose craneElbows =
		new LookPose { head = new Vector3(15f, 54f, -8f), spine = new Vector3(-3f, 15f, 0f) };
	[Tooltip("Her ankles are in front of her: she leans down for a closer look.")]
	[SerializeField] private LookPose craneAnkles =
		new LookPose { head = new Vector3(26f, 0f, 10f), spine = new Vector3(12f, 0f, 0f) };
	[Tooltip("Seconds to turn, to look, and to turn back.")]
	[SerializeField] private Vector3 craneTime = new Vector3(0.85f, 0.9f, 0.9f);
	[Tooltip("At least this long between looks (s), so a run of Perfects doesn't spin her head.")]
	[SerializeField] private float craneGap = 3.5f;
	[Tooltip("She also looks each time she's won this much of the rope.")]
	[Range(0.05f, 1f)] [SerializeField] private float craneProgress = 0.2f;
	[Tooltip("Share of a head turn her neck takes.")]
	[Range(0f, 1f)] [SerializeField] private float neckShare = 0.4f;

	[System.Serializable]
	public struct LookPose
	{
		[Tooltip("Head local Euler offset (x = pitch, + is down like the spine lean; y = yaw).")]
		public Vector3 head;
		[Tooltip("Spine local Euler offset, the constant torso bias. Chest takes half.")]
		public Vector3 spine;
	}

	[Header("Bond look (Day 208 — BondStruggle levels)")]
	[Tooltip("Head and eyes go to the selected bond, torso leans toward it. Off = Day 204 behaviour.")]
	[SerializeField] private bool bondLook = true;

	[Tooltip("Wrists, behind her back: over the shoulder, down and back.")]
	[SerializeField] private LookPose lookWrists =
		new LookPose { head = new Vector3(15f, 35f, 0f), spine = new Vector3(-3f, 6f, 0f) };
	[Tooltip("Elbows: same shoulder as the wrists, higher.")]
	[SerializeField] private LookPose lookElbows =
		new LookPose { head = new Vector3(-5f, 45f, 0f), spine = new Vector3(-5f, 8f, 0f) };
	[Tooltip("The ropes on her legs, knees to ankles. They're tied TOGETHER: down, centred on the one knot.")]
	[SerializeField] private LookPose lookAnkles =
		new LookPose { head = new Vector3(30f, 0f, 0f), spine = new Vector3(6f, 0f, 0f) };

	[Tooltip("Extra pitch (head, spine) when her hands are OUT at her ankles, untying. Day 267: bent this far over, her " +
		"back has her face down already, so her neck straightens and she looks at the knot. Hidden hands drop this.")]
	[SerializeField] private Vector2 untieAnklesPitch = new Vector2(-20f, 12f);
	[Tooltip("The same at the two ropes round her knees.")]
	[SerializeField] private Vector2 untieKneesPitch = new Vector2(-16f, 0f);

	[Tooltip("Ease time constant (s) for the look. 0.08 ≈ 95% of the way in 0.25 s.")]
	[SerializeField] private float lookTau = 0.08f;

	[Tooltip("The head's beat yaw is scaled by this while a bond is selected. The head shows " +
		"the selection, the torso shows the beat: one channel per job.")]
	[Range(0f, 1f)]
	[SerializeField] private float headBeatWhileLooking = 0.3f;

	[Header("Debug")]
	[Tooltip("Overrides the press envelope with the two sliders below so you can HOLD a " +
		"struggle frame in Play Mode. Presses are ignored while this is on. Needed for " +
		"anything you have to judge or photograph — the struggle is event-driven and has " +
		"no timeline, so without this the only way to see it is to mash. Remember to untick.")]
	[SerializeField] private bool debugScrubEnabled = false;

	[Tooltip("Effort level to hold. 1 = the intensity a sustained mash settles at.")]
	[Range(0f, 1f)]
	[SerializeField] private float debugIntensity = 1f;

	[Tooltip("Position within one grind cycle, 0..1. The twist extremes — and so the " +
		"worst case for anything bound to a wrist — are at 0.25 and 0.75. 0 and 0.5 are " +
		"the neutral crossings.")]
	[Range(0f, 1f)]
	[SerializeField] private float debugPhase01 = 0.25f;

	private float _energy;      // press target: topped to 1 per attempt, decays over `sustain`
	private float _intensity;   // smoothed follower of _energy — what actually scales the motion
	private float _phase;       // continuous oscillation phase (radians), never restarted mid-motion
	private Vector3 _lookHead;  // eased bond-look offsets (Day 208)
	private Vector3 _lookSpine;
	private float _headBeatScale = 1f;

	// Day 263: what her legs need to move with her (CassieLegsDriver runs after this layer).
	/// <summary>How hard she's struggling right now, 0..1: the same number that scales her torso.</summary>
	public float Effort => _intensity;
	/// <summary>The duel: how far into the brace she is, 0..1.</summary>
	public float BraceAmount => _brace;
	/// <summary>The duel: his pull on her. x = toward her right, y = forward; 1 = a full yank.</summary>
	public Vector2 TugPull { get; private set; }
	/// <summary>The covert Perfect: how far one shoulder is down, -1..1. + is the side she swings to after an even beat.</summary>
	public float ShoulderDrop { get; private set; }
	/// <summary>Set by CassieGagDriver, 0 to 1: she's done with her bonds. At 1 she doesn't look down at one,
	/// or struggle, while she takes her gag off and says her line.</summary>
	public float Composed { get; set; }
	/// <summary>She's on the slow wriggle (not one of the older sways).</summary>
	public bool Wriggling => struggle != null && (swayShape == SwayShape.Wriggle || swayShape == SwayShape.RopeCatches || struggle.feelForTheGive);
	/// <summary>Day 265: the wriggle with the beat where the rope stops her.</summary>
	private bool Catching => swayShape == SwayShape.RopeCatches && !Feeling;
	/// <summary>Day 263 prototype: the player's sticks move her, not the beat.</summary>
	private bool Feeling => struggle != null && struggle.feelForTheGive && !debugScrubEnabled
		&& !struggle.CanCut(struggle.Selected);   // a blade in her free hands: that's still on the beat
	/// <summary>Which limb she's working, eased: x = wrists, y = elbows, z = ankles. Adds up to 1.</summary>
	public Vector3 Working { get; private set; } = new Vector3(1f, 0f, 0f);
	/// <summary>How big the swing is now: grows as the rope gives, small while he watches.</summary>
	public float SwingSize { get; private set; } = 1f;
	/// <summary>Where she is in the swing, -1..1, `lag` beats behind her shoulders.</summary>
	public float Swing(float lag = 0f)
	{
		if (struggle == null) return 0f;
		// What trails behind her shoulders trails less: three stops one after another would blur the one on the beat.
		if (Catching) return Caught(Clock - lag * 0.35f, out _);
		float x = Mathf.PI * (Clock - lag), s = Mathf.Sin(x), c = Mathf.Cos(x);
		// A sine with its ends held (the rope stops her), leaning late (she strains on). Smooth all the
		// way round: no cusp, no jerk.
		return (s + 0.1f * Mathf.Sin(3f * x) - strainOn * c * s * s) / (0.9f + 0.2f * strainOn + 0.25f * strainOn * strainOn);
	}
	/// <summary>How hard the rope is stopping her, 0 to 1. The wriggle: 0 on the beat, 1 halfway between.
	/// RopeCatches: it comes on as it catches her, on the beat, and goes as she swings back.</summary>
	public float Strain
	{
		get
		{
			if (struggle == null) return 0f;
			if (!Catching) return 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * Clock);
			Caught(Clock, out float held);
			return held;
		}
	}
	/// <summary>Day 265. Jack: "the beat is much harder to find... too much like guessing." In the plain wriggle
	/// every change you can see (she slows, she stops, she turns) is halfway between two beats, and on the beat
	/// she only passes through the middle. Here she swings across with nothing holding her, faster and faster,
	/// and the rope stops her on the beat. It stretches a little and springs back, she strains on against it,
	/// then she goes the other way. It's how a bouncing ball shows you when it'll land. `beats` since the bout
	/// began; -1..1 (a little past, as she strains) and how hard the rope has her.</summary>
	private float Caught(float beats, out float held)
	{
		float interval = Mathf.Max(0.05f, struggle.beatInterval);
		beats += catchLead / interval;
		int n = Mathf.FloorToInt(beats);
		float side = (n & 1) == 0 ? 1f : -1f, p = beats - n, far = 1f + catchGain, across = 1f - catchHold;
		if (p >= catchHold)
		{
			// Nothing holding her: faster and faster. She straightens as she sets off and bows into the end of it.
			float u = (p - catchHold) / across;
			held = u < BowFrom ? 1f - Mathf.SmoothStep(0f, 1f, u / BowFrom) : Mathf.Pow((u - BowFrom) / (1f - BowFrom), catchRush);
			return side * (far - (1f + far) * Mathf.Pow(u, catchRush));
		}
		// Caught. All of her comes to a stop at once, on a spring, in about catchStop. Then she strains on.
		float t = p * interval, w = 1.6f / Mathf.Max(0.01f, catchStop), z = 1f - catchSpring, wd = w * Mathf.Sqrt(Mathf.Max(0.01f, 1f - z * z));
		float on = Mathf.SmoothStep(0f, 1f, p / catchHold);
		float give = Mathf.Exp(-z * w * t) * Mathf.Sin(wd * t) * (1f - on) / wd * catchRush / (across * interval);   // from the speed she arrives at
		held = 1f + give / (1f - BowFrom);
		return side * (1f + catchGain * on + give * (1f + far));
	}
	private const float BowFrom = 0.4f;   // of the way across
	private float Clock => debugScrubEnabled ? debugPhase01 * 2f : Feeling ? _own : struggle.Beats;

	// Day 265: feel for the give. How far she's settled into it (on the beat she always is), and her own clock.
	private float _settled = 1f, _settledVel, _own, _try = 1f, _tryNext = 1f, _tryVel, _folded;
	private float _lookSide = 1f;            // which shoulder she looks over, when she's feeling for it
	private float _ropeAt, _chairAt;         // on her clock: when the rope next creaks, and the chair
	private float _squealed = -9f;           // ...and when it last squealed
	/// <summary>How far round she's looking at the bond, 0 to 1: at rest, and while she's only feeling for it.
	/// Not under his eye.</summary>
	private float Looking => Mathf.Max(Mathf.SmoothStep(0f, 1f, _lookShare), (1f - _settled) * (1f - _sitUp));

	// Nobody counts her in here. In the groove it's a swing after a swing, quicker the harder she rubs. Feeling for
	// it, she tries one side, holds it there, then tries the other, and no two tries are the same.
	private void OwnTime(float dt, bool busy)
	{
		float groove = Feeling ? struggle.feel.Groove : 1f;
		_settled = Mathf.SmoothDamp(_settled, groove, ref _settledVel, settleTime * 0.6f, Mathf.Infinity, dt);
		if (!Feeling || (!busy && _intensity <= 0.0005f))
		{
			_own = Feeling ? Mathf.Round(_own) : struggle.Beats;   // at rest: the next one starts from the middle
			_ropeAt = _own + 0.25f;
			_chairAt = _own + 1f;
			_squealed = -9f;
			_try = _tryNext = 1f;
			_tryVel = 0f;
			return;
		}
		_try = Mathf.SmoothDamp(_try, _tryNext, ref _tryVel, 0.2f, Mathf.Infinity, dt);
		float s = Mathf.Sin(Mathf.PI * _own), hold = 0.75f;
		float trying = (1f - hold * s * s) / (Mathf.Max(0.1f, trySwing) * Mathf.Sqrt(1f - hold));
		float going = 1f / Mathf.Max(0.1f, Mathf.Lerp(grooveSwing.x, grooveSwing.y, struggle.feel.Pace));
		int was = Mathf.FloorToInt(_own);
		_own += dt * Mathf.Lerp(trying, going, _settled);
		if (Mathf.FloorToInt(_own) != was) _tryNext = Random.Range(0.6f, 1.15f);
		Creaks();
	}

	// What you hear is her, not the thumbs: the rope creaks as it stops her, and now and then the chair as her
	// weight goes over. Small and gentle is faint. Hard, he can hear it too. Picking at a knot, neither.
	private void Creaks()
	{
		float how = _intensity * (1f - _folded) * Mathf.Lerp(0.5f, 1f, _settled) * Mathf.Lerp(0.5f, 1f, struggle.feel.Pace);
		// Going too fast, it squeals: straight away, so the thumbs know what did it, and then with every swing.
		if (struggle.TooFast && _own >= _squealed + 0.7f)
		{
			_squealed = _own;
			struggle.Creak(true, 1f);
			_ropeAt = _own + 0.7f;
		}
		else if (_own >= _ropeAt)
		{
			struggle.Creak(true, how * Random.Range(0.7f, 1f));
			_ropeAt = Mathf.Round(_own - 0.25f) + 0.25f + (Random.value < 0.35f * _settled ? 2f : 1f) + Random.Range(-0.05f, 0.08f);
		}
		if (_own >= _chairAt)
		{
			struggle.Creak(false, how * Random.Range(0.6f, 1f));
			_chairAt = Mathf.Round(_own) + Random.Range(2, 4) + Random.Range(-0.1f, 0.1f);
		}
	}

	// Day 263: the wriggle.
	private Transform _ribs;                 // the bone her neck and shoulders grow out of. Not mapped on her avatar
	private Quaternion _ribsRest;
	private Vector3 _ribsTurn;               // this frame's turn of it (deg), applied in PostApply
	private float _intensityVel, _give, _lookShare = 1f;
	private float _craneT = -1f, _craneSide = -1f, _cranedAt = -99f;
	private int _workedOn = -1;              // the bond she was last working
	private float _seenProgress;             // how far it had come when she last looked

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Spine);
		Declare(HumanBodyBones.Chest);          // optional — skipped if absent
		Declare(HumanBodyBones.Neck);           // Day 263: shares a head turn
		Declare(HumanBodyBones.Head);
		Declare(HumanBodyBones.LeftLowerArm);   // forearm roll = wrist twist
		Declare(HumanBodyBones.RightLowerArm);
	}

	protected override void Awake()
	{
		base.Awake();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (player == null)
			Debug.LogWarning("[CassieStruggleDriver] No PlayerController — struggle beats " +
				"won't fire.");
		if (struggle == null && player != null) struggle = player.GetComponent<BondStruggle>();

		// Same moment CassieRig captures rest: the authored seated pose.
		Animator body = GetComponent<Animator>();
		if (body != null && body.isHuman && body.GetBoneTransform(HumanBodyBones.Chest) == null)
		{
			Transform neck = body.GetBoneTransform(HumanBodyBones.Neck);
			if (neck != null && neck.parent != body.GetBoneTransform(HumanBodyBones.Spine)) _ribs = neck.parent;
			if (_ribs != null) _ribsRest = _ribs.localRotation;
		}
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (player != null) player.OnStruggleAttempt += OnStruggle;
		if (struggle != null) { struggle.OnPerfectPull += OnPerfect; struggle.OnConPayoff += OnConPayoff; struggle.OnBondSlip += OnSlip; struggle.OnRopeGives += OnGives; }
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (player != null) player.OnStruggleAttempt -= OnStruggle;
		if (struggle != null) { struggle.OnPerfectPull -= OnPerfect; struggle.OnConPayoff -= OnConPayoff; struggle.OnBondSlip -= OnSlip; struggle.OnRopeGives -= OnGives; }
		if (_ribs != null) _ribs.localRotation = _ribsRest;
	}

	// Day 242: the exhale envelope. _exhaleT < 0 = idle.
	private float _exhaleT = -1f;
	private float _exhaleScale = 1f;
	private void OnConPayoff(float net) { _exhaleT = 0f; _exhaleScale = net >= 0f ? 1f : exhaleBadScale; }

	private void ApplyExhale(float dt)
	{
		if (_exhaleT < 0f) return;
		_exhaleT += dt;
		float e;
		if (_exhaleT < exhaleIn) e = Mathf.SmoothStep(0f, 1f, _exhaleT / Mathf.Max(0.01f, exhaleIn));
		else
		{
			float u = (_exhaleT - exhaleIn) / Mathf.Max(0.01f, exhaleOut);
			if (u >= 1f) { _exhaleT = -1f; return; }
			e = Mathf.SmoothStep(1f, 0f, u);
		}
		e *= _exhaleScale;
		AddLocalEuler(HumanBodyBones.Spine, exhaleLean * e, 0f, 0f);
		AddLocalEuler(HumanBodyBones.Chest, exhaleChest * e, 0f, 0f);
		AddLocalEuler(HumanBodyBones.Head, exhaleHead * e, 0f, 0f);
	}

	// Day 238: duel body state.
	private float _brace;            // 0..1 eased brace pose
	private bool _wasBraced;
	private float _sagT = -1f;       // time since release, -1 idle
	private float _bracedPeakScale = 1f;
	private float _lastSeenPeak = -99f;

	// Day 238: his tug and her brace, on her body. Eyes stay on her (Day 207 rule).
	private void ApplyDuel(float dt)
	{
		float now = Time.time;
		bool braced = struggle.Braced;

		// Brace pose eases in / out.
		_brace = Mathf.MoveTowards(_brace, braced ? 1f : 0f,
			dt / Mathf.Max(0.001f, braced ? braceIn : braceOut));
		if (_wasBraced && !braced) _sagT = 0f;
		_wasBraced = braced;

		// Day 240: two stages. The take-up draws her back and HOLDS (the read), then the yank.
		float tug = 0f;
		float wind = 0f;
		float next = struggle.NextTugTime;
		if (next > 0f)
		{
			float lead = next - now;
			if (lead >= 0f && lead < tugLead)
			{
				float set = Mathf.Clamp(tugSetAt, 0.01f, tugLead - 0.01f);
				wind = lead > set ? Mathf.SmoothStep(0f, 1f, (tugLead - lead) / (tugLead - set)) : 1f;
				if (lead <= set) tug = Mathf.Pow(1f - lead / set, tugShape);
				// Day 245: this tug's size (his haul varies; she takes what he gives).
				wind *= struggle.NextTugScale;
				tug *= struggle.NextTugScale;
			}
		}
		float last = struggle.LastTugPeak;
		if (last > _lastSeenPeak)
		{
			_lastSeenPeak = last;
			_bracedPeakScale = braced ? (struggle.RopeFrom.HasValue ? ropeBracedScale : tugBracedScale) : 1f;   // braced at the peak = it lands small
		}
		float since = now - last;
		if (since >= 0f && since < tugRecoil)
		{
			float r = Mathf.SmoothStep(1f, 0f, since / Mathf.Max(0.001f, tugRecoil));
			tug = Mathf.Max(tug, _bracedPeakScale * r * struggle.LastTugScale);
			wind = Mathf.Max(wind, r);   // the take-up lets go with the recoil
		}
		// Before the peak, bracing also softens the take-up a little: she's set against it.
		if (since < 0f || since >= tugRecoil) tug *= Mathf.Lerp(1f, 0.8f, _brace);

		float sag = 0f;
		if (_sagT >= 0f)
		{
			_sagT += dt;
			float u = _sagT / Mathf.Max(0.001f, releaseSagTime);
			if (u >= 1f) _sagT = -1f;
			else sag = releaseSag * Mathf.Sin(u * Mathf.PI);
		}

		// Day 245: covert brace = small and square; the old brace heaved and shook.
		float bChest = covertBrace ? covertChest : braceChest;
		float bHead = covertBrace ? covertHead : braceHead;
		float bTremor = covertBrace ? covertTremor : braceTremor;
		float tremor = bTremor * _brace * Mathf.Sin(now * braceTremorHz * Mathf.PI * 2f);
		// Day 244b: the rope pulls her TOWARD him (opposite his lean back). fz = how much of that
		// pull is forward (+) / back (−) on her body, sx = sideways. No guard (F6) = straight back, as before.
		float fz = -1f, sx = 0f;
		if (struggle.RopeFrom.HasValue && player != null)
		{
			Transform root = player.transform;
			Vector3 d = struggle.RopeFrom.Value - root.position;
			d.y = 0f;
			if (d.sqrMagnitude > 0.0001f)
			{
				d.Normalize();
				fz = Vector3.Dot(d, root.forward);
				sx = Vector3.Dot(d, root.right);
			}
		}
		float pullSpine = windupPitch * wind + tugPitch * tug;
		float pullChest = windupChest * wind + tugPitch * 0.5f * tug;
		float roll = -ropeRollSign * sx;
		float pull = Mathf.Max(tug, 0.4f * wind);
		TugPull = new Vector2(pull * sx, pull * fz);
		float spine = pullSpine * fz + sag;
		float chest = pullChest * fz - bChest * _brace + tremor + sag * 0.5f;
		float head = -windupHead * wind - tugHead * tug - bHead * _brace;
		AddLocalEuler(HumanBodyBones.Spine, spine, 0f, pullSpine * roll);
		AddLocalEuler(HumanBodyBones.Chest, chest, 0f, pullChest * roll);
		AddLocalEuler(HumanBodyBones.Head, head, 0f, 0f);

		// Day 245: the trick itself. Wrists pushed apart while braced, so the rope sets with slack.
		if (covertBrace && !struggle.HandsFree && _brace > 0f && Mathf.Abs(covertWristSpread) > 0.0001f)
		{
			Vector3 ax = covertSpreadAxis.sqrMagnitude > 0.0001f ? covertSpreadAxis.normalized : Vector3.forward;
			float a = covertWristSpread * _brace;
			AddOffset(HumanBodyBones.LeftLowerArm,  Quaternion.AngleAxis( a, ax));
			AddOffset(HumanBodyBones.RightLowerArm, Quaternion.AngleAxis(-a, ax));
		}
	}

	// Day 237: a Perfect restarts the heave envelope. _heaveT < 0 = idle.
	private float _heaveT = -1f;
	private float _streakLean, _streakLeanVel;
	// Day 255: a covert Perfect starts the shimmy instead (one shoulder drop, on the sway's
	// side). A heave already running finishes.
	// Day 263: a clock per shoulder. Slowed down, Perfects a beat apart overlap.
	private float _dropA = -1f, _dropB = -1f;
	private float _sitUp, _sitUpVel;   // 0..1, eased toward "he's watching"
	private void OnPerfect(int streak)
	{
		if (struggle != null && struggle.LastPerfectCovert)
		{
			// Same side as the sway. In the prototype they come when they come: not over one that's still going.
			bool a = Feeling ? Swing() >= 0f : (Mathf.RoundToInt(struggle.Beats) & 1) == 0;
			if (Feeling && (a ? _dropA : _dropB) >= 0f) return;
			if (a) _dropA = 0f; else _dropB = 0f;
		}
		else if (Feeling) { }          // the prototype: OnGives, and she looks when the rope slips (OnSlip)
		else if (Wriggling) Crane();   // Day 263: she's found purchase. She looks, she doesn't heave
		else _heaveT = 0f;   // the older sways
	}

	// Day 263 prototype: the bond slipped a notch. She looks to see what she's got.
	private void OnSlip(int bond) => Crane();

	// Day 265 prototype: a Perfect. She was leaning on the rope and it gave: further than before, then it has her again.
	private float _givesT = -1f;
	private void OnGives() => _givesT = 0f;
	private float Further(float dt)
	{
		if (_givesT < 0f) return 0f;
		_givesT += dt;
		if (_givesT < 0.22f) return Mathf.SmoothStep(0f, 1f, _givesT / 0.22f);
		if (_givesT < 0.75f) return Mathf.SmoothStep(1f, 0f, (_givesT - 0.22f) / 0.53f);
		_givesT = -1f;
		return 0f;
	}

	// 0..1..0: eased into the drop over shoulderIn, out over shoulderOut.
	private float ShimmyEnvelope(ref float t, float dt)
	{
		if (t < 0f) return 0f;
		t += Wriggling ? dt * 0.55f : dt;   // Day 263: eased, like the rest of the wriggle
		float tin = Mathf.Max(0.001f, shoulderIn), tout = Mathf.Max(0.001f, shoulderOut);
		if (t < tin) return Mathf.SmoothStep(0f, 1f, t / tin);
		if (t < tin + shoulderHold) return 1f;
		float u = (t - tin - shoulderHold) / tout;
		if (u >= 1f) { t = -1f; return 0f; }
		return Mathf.SmoothStep(1f, 0f, u);
	}

	// 0..1..0: eased rise over heaveIn, eased fall over heaveOut.
	private float HeaveEnvelope()
	{
		if (_heaveT < 0f) return 0f;
		float tin = Mathf.Max(0.001f, heaveIn), tout = Mathf.Max(0.001f, heaveOut);
		if (_heaveT < tin) return Mathf.SmoothStep(0f, 1f, _heaveT / tin);
		float u = (_heaveT - tin) / tout;
		if (u >= 1f) { _heaveT = -1f; return 0f; }
		return Mathf.SmoothStep(1f, 0f, u);
	}

	// Top up the effort. Deliberately the ONLY thing a press does — no phase reset,
	// no direction flip, so any mash rate stays continuous.
	private void OnStruggle() => _energy = 1f;

	public override void Contribute(float dt)
	{
		TugPull = Vector2.zero;   // set again below while he has the rope
		ShoulderDrop = 0f;
		_ribsTurn = Vector3.zero;
		// Tuning mode: pose follows the sliders, the envelope doesn't run. On untick,
		// _energy is wherever the live path left it (normally 0) and _intensity eases
		// back to it over `attack` — so leaving scrub mode is smooth, not a pop.
		// Day 208: the bond look runs in scrub mode too, so selecting a bond and scrubbing
		// holds a frame of the look you can judge.
		if (struggle != null) ApplyBondLook(dt);

		if (debugScrubEnabled)
		{
			_intensity = debugIntensity;
			_phase     = debugPhase01 * Mathf.PI * 2f;
			if (Wriggling) { ApplyWriggle(dt); return; }
			ApplyPose(Mathf.Sin(_phase));
			return;
		}

		// Day 202: BondStruggle levels — the sway is locked to the beat. Pulls top up
		// the effort. Day 211: the idle floor only holds during a bout (BondStruggle
		// boutMode) — she's still until the player starts her, and settles when they stop.
		if (struggle != null)
		{
			ApplyExhale(dt);   // Day 242: the con lands, layered on whatever else she's doing

			// Day 238: while he has the rope, her body is his tug and her brace. Her own
			// struggle settles out (her bout is stopped) and the duel pose runs instead.
			if (struggle.InDuel || _brace > 0f || _sagT >= 0f)
			{
				ApplyDuel(dt);
				if (struggle.InDuel)
				{
					_energy = 0f;
					if (Wriggling) { ApplyWriggle(dt); return; }   // eases out
					_intensity = Mathf.MoveTowards(_intensity, 0f, dt / Mathf.Max(0.01f, attack));
					if (_intensity > 0.0001f) ApplyPose(0f, 1f);   // her lean eases out, no pop
					return;
				}
			}

			_energy = Mathf.MoveTowards(_energy, 0f, dt / Mathf.Max(0.01f, sustain));
			if (Wriggling) { ApplyWriggle(dt); return; }
			float floor = struggle.AnyBound && struggle.InBout ? idleIntensity : 0f;
			_intensity = Mathf.MoveTowards(_intensity, Mathf.Max(_energy, floor),
				dt / Mathf.Max(0.01f, attack));
			if (_intensity <= 0.0001f) return;

			float w;
			if (swayShape == SwayShape.YankOnBeat)
			{
				// Day 203: the fast part has to BE the beat. Nearest beat n sets the side
				// (even +, odd −); d is how far from it, 0..0.5. (1 − 2d)^k is 1 on the
				// beat with a cusp — she hits the peak at speed and reverses — and 0 at
				// the half-beat, where both sides meet so the side flip is continuous.
				float beats = struggle.Beats;
				int n = Mathf.RoundToInt(beats);
				float d = Mathf.Abs(beats - n);
				float side = (n & 1) == 0 ? 1f : -1f;
				w = side * Mathf.Pow(1f - 2f * d, beatShape);
			}
			else
			{
				// Day 202: cos(pi * beats), extreme ON every beat, alternating sides.
				// Dwells at the extreme, crosses neutral fast — on the half-beat.
				float c = Mathf.Cos(Mathf.PI * struggle.Beats);
				w = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), beatSharpness);
			}

			// Free hands don't grind against rope — they're working knots or hidden.
			ApplyPose(w, struggle.HandsFree ? 0f : 1f);

			// Day 237: Perfect heave + streak posture, on the slow torso and head only.
			if (_heaveT >= 0f) _heaveT += dt;
			float heave = HeaveEnvelope();
			// Day 255: under his eye she sits up; the lean comes back when he goes.
			bool watched = sitUpWhenWatched && GuardController.Instance != null
				&& GuardController.Instance.WatchingClosely;
			float streakTarget = struggle.InBout && !watched
				? Mathf.Min(streakLeanMax, streakLeanPerPerfect * struggle.PerfectStreak) : 0f;
			_streakLean = Mathf.SmoothDamp(_streakLean, streakTarget, ref _streakLeanVel,
				streakTarget > _streakLean ? streakLeanRise : streakLeanFall, Mathf.Infinity, dt);
			float sitTarget = watched ? 1f : 0f;
			_sitUp = Mathf.SmoothDamp(_sitUp, sitTarget, ref _sitUpVel,
				sitTarget > _sitUp ? sitUpRise : sitUpFall, Mathf.Infinity, dt);
			if (_sitUp > 0.0001f)
			{
				float back = sitUpPitch * _sitUp * _intensity;
				AddLocalEuler(HumanBodyBones.Spine, -back, 0f, 0f);
				AddLocalEuler(HumanBodyBones.Chest, -back * 0.5f, 0f, 0f);
			}
			float extraLean = (heaveLean * heave + _streakLean) * _intensity;
			if (extraLean > 0.0001f)
			{
				AddLocalEuler(HumanBodyBones.Spine, extraLean, 0f, 0f);
				AddLocalEuler(HumanBodyBones.Chest, extraLean * 0.5f, 0f, 0f);
				AddLocalEuler(HumanBodyBones.Head, heaveHeadDip * heave * _intensity, 0f, 0f);
			}

			ApplyShimmy(dt);
			return;
		}

		// Effort decays toward zero; each press refunds it. Intensity chases through
		// the attack ramp so it can never step.
		_energy    = Mathf.MoveTowards(_energy, 0f, dt / Mathf.Max(0.01f, sustain));
		_intensity = Mathf.MoveTowards(_intensity, _energy, dt / Mathf.Max(0.01f, attack));

		// Fully at rest: contribute nothing and park the phase at neutral, so the next
		// struggle starts from a clean zero-crossing instead of mid-swing.
		if (_intensity <= 0.0001f)
		{
			_phase = 0f;
			return;
		}

		_phase += dt * (Mathf.PI * 2f) / Mathf.Max(0.01f, cyclePeriod);
		ApplyPose(Mathf.Sin(_phase));   // -1..1, the grind oscillation
	}

	// Day 255: the covert Perfect. One shoulder drops with a bit of twist; the head holds still on him.
	private void ApplyShimmy(float dt)
	{
		float sh = ShoulderDrop = (ShimmyEnvelope(ref _dropA, dt) - ShimmyEnvelope(ref _dropB, dt)) * _intensity;
		if (Mathf.Abs(sh) <= 0.0001f) return;
		float drop = shoulderDrop * shoulderDropSign * sh;
		float turn = shoulderTwist * sh;
		if (Wriggling)
		{
			// Her waist gives the other way, so the shoulder goes down and her head stays where it was.
			AddLocalEuler(HumanBodyBones.Spine, 0f, turn * 0.5f, -drop * 0.3f);
			Ribs(new Vector3(0f, turn * 0.5f, drop * 1.2f));
			AddLocalEuler(HumanBodyBones.Head, 0f, -turn * shoulderHeadHold, -drop * 0.9f * shoulderHeadHold);
			return;
		}
		AddLocalEuler(HumanBodyBones.Spine, 0f, turn,        drop * 0.5f);
		AddLocalEuler(HumanBodyBones.Chest, 0f, turn * 0.5f, drop);
		AddLocalEuler(HumanBodyBones.Head,  0f, -turn * 1.5f * shoulderHeadHold, -drop * 1.5f * shoulderHeadHold);
	}

	// ---- The wriggle (Day 263) ----------------------------------------------------------

	private void ApplyWriggle(float dt)
	{
		int sel = struggle.Selected;
		BondStruggle.StruggleBond bond = sel >= 0 && sel < struggle.bonds.Length && struggle.bonds[sel].Bound
			? struggle.bonds[sel] : null;
		bool busy = debugScrubEnabled || (struggle.InBout && struggle.AnyBound && !struggle.InDuel && Composed <= 0f);
		bool watched = sitUpWhenWatched && GuardController.Instance != null
			&& GuardController.Instance.WatchingClosely;

		// How hard she's at it. A pull tops it up, so the swing you just made is the bigger one.
		OwnTime(dt, busy);
		if (!debugScrubEnabled)
		{
			float goal = !busy ? 0f : Feeling ? Mathf.Lerp(grooveEffort.x, grooveEffort.y, struggle.feel.Pace) : Mathf.Max(idleIntensity, _energy);
			_intensity = Mathf.SmoothDamp(_intensity, goal, ref _intensityVel, goal > _intensity ? 0.18f : 0.3f, Mathf.Infinity, dt);
		}
		_sitUp = Mathf.SmoothDamp(_sitUp, watched ? 1f : 0f, ref _sitUpVel, watched ? sitUpRise : sitUpFall, Mathf.Infinity, dt);
		float deeper = busy && !watched ? Mathf.Min(streakLeanMax, streakLeanPerPerfect * struggle.PerfectStreak) * 0.5f : 0f;
		_streakLean = Mathf.SmoothDamp(_streakLean, deeper, ref _streakLeanVel,
			deeper > _streakLean ? streakLeanRise : streakLeanFall, Mathf.Infinity, dt);

		// Which limb she's on, and how far its rope has come.
		float ease = 1f - Mathf.Exp(-dt / 0.25f);
		if (bond != null)
		{
			bool elbows = (bond.limb & BoundLimbs.Elbows) != 0, wrists = (bond.limb & BoundLimbs.Wrists) != 0;
			Working = Vector3.Lerp(Working, new Vector3(wrists ? 1f : 0f, elbows ? 1f : 0f, wrists || elbows ? 0f : 1f), ease);
			_give = Mathf.Lerp(_give, bond.progress, ease);

			// She looks round at it when she's won a good bit of rope, or she's only just turned to it.
			if (sel != _workedOn) { if (_workedOn >= 0 && busy) { _cranedAt = -99f; Crane(); } _workedOn = sel; _seenProgress = bond.progress; }
			else if (!busy || bond.progress < _seenProgress) _seenProgress = bond.progress;   // at rest, or he tightened it
			else if (bond.progress - _seenProgress >= craneProgress) Crane();
		}
		float calm = 1f - _sitUp, e = _intensity;
		SwingSize = Mathf.Lerp(swingTightToLoose.x, swingTightToLoose.y, _give) * Mathf.Lerp(1f, watchedShare, _sitUp) * (Catching ? catchSwing : 1f);
		if (Feeling) SwingSize *= Mathf.Lerp(_try * Mathf.Lerp(trySize.x, trySize.y, struggle.feel.Warm), 1f, _settled) * (1f + perfectSwing * Further(dt));

		// At rest her head turns to the bond she's chosen (ApplyBondLook). Working, it's down in
		// concentration instead, and she cranes round to look only when there's something to see.
		_lookShare = Mathf.MoveTowards(_lookShare, busy && !struggle.HandsOut ? 0f : 1f, dt / 0.6f);
		float crane = CraneEnvelope(dt) * calm * Mathf.Clamp01(e / Mathf.Max(0.1f, idleIntensity));
		if (e <= 0.0005f) return;

		// Folded over a knot with her hands on it, she hardly wriggles: that pose belongs to CassieHandsDriver.
		// Feeling for the give, she's looking at it too, but her tries are their own size already.
		_folded = Mathf.MoveTowards(_folded, struggle.HandsOut ? 1f : 0f, dt / 0.6f);
		float work = 1f - Looking, free = Feeling ? 1f - _folded : work;
		calm *= work;
		crane *= work;

		Vector3 on = Working;
		float w = Swing(), late = Swing(0.12f), size = e * SwingSize * (1f - 0.25f * crane) * Mathf.Lerp(0.35f, 1f, free);

		// Wrists: one shoulder down, then the other. Elbows: she turns them more than she drops them.
		// Ankles: her legs do the work (CassieLegsDriver) and her back only goes along with it.
		float roll = shoulderRoll * (on.x + 0.6f * on.y + 0.35f * on.z) * size;
		float turn = shoulderTurn * (on.x + 1.8f * on.y + 0.4f * on.z) * size;
		// No two swings the same: she leans on the twist for a while, then on the shoulders.
		float drift = 0.6f * Mathf.Sin(Time.time * 0.83f) + 0.4f * Mathf.Sin(Time.time * 0.37f + 1.3f);
		roll *= 1f + 0.25f * drift;
		turn *= 1f - 0.35f * drift;
		float lean = (hunch * (on.x + 0.5f * on.y + 1.6f * on.z) + _streakLean) * e * calm - sitUpPitch * 0.4f * _sitUp * e
			+ (Catching ? catchBow * Mathf.Lerp(1f, 0.35f, _sitUp) : 0.12f * hunch) * Strain * size;   // under his eye she hardly bows
		Vector3 look = craneWrists.spine * on.x + craneElbows.spine * on.y + craneAnkles.spine * on.z;
		look.y *= _craneSide; look.z *= _craneSide;
		look *= crane;

		// Her waist goes one way and her ribs the other: that's what bends her in the middle.
		Vector3 waist = new Vector3(0f, turn * 0.35f * w, -roll * waistCounter * w);
		Vector3 ribs = new Vector3(0f, turn * 0.65f * w, roll * (1f + waistCounter) * w);
		Vector3 quiet = new Vector3(0f, turn * late, roll * late);   // what her head has to give back
		AddLocalEuler(HumanBodyBones.Spine, lean * 0.55f + look.x * 0.5f + waist.x, look.y * 0.4f + waist.y, look.z * 0.5f + waist.z);
		Ribs(new Vector3(lean * 0.45f + look.x * 0.5f + ribs.x, look.y * 0.6f + ribs.y, look.z * 0.5f + ribs.z));

		// Her head stays quieter than her shoulders: it gives back most of what they do, a little behind.
		float hold = Mathf.Lerp(0.55f, 0.9f, _sitUp);
		float breath = 0.75f + 0.25f * Mathf.Sin(Time.time * 0.9f) * Mathf.Sin(Time.time * 0.37f + 1f);
		Vector3 head = new Vector3(headDip * breath * e * calm, 0f, 0f);
		Vector3 round = craneWrists.head * on.x + craneElbows.head * on.y + craneAnkles.head * on.z;
		round.y *= _craneSide; round.z *= _craneSide;
		head = Vector3.Lerp(head, round, crane) - quiet * hold;
		AddLocalEuler(HumanBodyBones.Neck, head.x * neckShare, head.y * neckShare, head.z * neckShare);
		AddLocalEuler(HumanBodyBones.Head, head.x * (1f - neckShare), head.y * (1f - neckShare), head.z * (1f - neckShare));

		// Her forearms roll against each other inside the rope.
		float twist = struggle.HandsFree ? 0f : wristTwistAmplitude * (on.x + 0.3f * on.y) * w * size;
		if (Mathf.Abs(twist) > 0.0001f)
		{
			Vector3 axis = wristTwistAxis.sqrMagnitude > 0.0001f ? wristTwistAxis.normalized : Vector3.up;
			AddOffset(HumanBodyBones.LeftLowerArm,  Quaternion.AngleAxis( twist, axis));
			AddOffset(HumanBodyBones.RightLowerArm, Quaternion.AngleAxis(-twist, axis));
		}
		ApplyShimmy(dt);
	}

	/// <summary>She looks round at the rope, the other way from last time. Not while she's already
	/// looking, and not again straight after.</summary>
	private void Crane()
	{
		if (_craneT >= 0f || Time.time - _cranedAt < craneGap) return;
		_craneT = 0f;
		// Feeling for the give, she goes on looking over that shoulder while she finds where it gives now. If she
		// was looking at it already, she only leans round further.
		bool looking = Feeling && Looking > 0.15f;
		_craneSide = looking ? _lookSide : -_craneSide;
		if (Feeling) _lookSide = _craneSide;
		int sel = struggle.Selected;
		if (sel >= 0 && sel < struggle.bonds.Length) _seenProgress = struggle.bonds[sel].progress;
	}

	private float CraneEnvelope(float dt)
	{
		if (_craneT < 0f) return 0f;
		_craneT += dt;
		_cranedAt = Time.time;   // the gap runs from the end of a look
		if (_craneT < craneTime.x) return Mathf.SmoothStep(0f, 1f, _craneT / craneTime.x);
		float t = _craneT - craneTime.x - craneTime.y;
		if (t < 0f) return 1f;
		if (t >= craneTime.z) { _craneT = -1f; return 0f; }
		return Mathf.SmoothStep(1f, 0f, t / Mathf.Max(0.01f, craneTime.z));
	}

	/// <summary>Bends her at the chest this frame (degrees: x forward, y to her right, z over to her left), on top of what's there.
	/// For a layer that contributes after this one. Only while Wriggling: with the older sways her chest stays still.</summary>
	public void Ribs(Vector3 euler)
	{
		if (_ribs != null) _ribsTurn += euler;
		else AddLocalEuler(HumanBodyBones.Chest, euler.x, euler.y, euler.z);   // an avatar that maps a Chest
	}

	public override void PostApply(float dt)
	{
		if (_ribs != null && Wriggling) _ribs.localRotation = _ribsRest * Quaternion.Euler(_ribsTurn);
	}

	/// <summary>
	/// Applies the pose for one oscillation sample. Split out Day 156 so the debug scrub
	/// and the live envelope drive exactly the same code — a scrub that poses her by a
	/// second route is a scrub you can't trust what you saw in.
	/// </summary>
	private void ApplyPose(float w, float wristScale = 1f)
	{
		// Torso: forward lean held for the duration of the effort (unipolar, with a
		// small surge at each twist peak) plus a side-to-side search twist. Chest adds
		// a fraction so it's a whole-upper-body strain, not a hinge at the waist.
		float lean = leanPitch * _intensity * (1f - beatSurge + beatSurge * Mathf.Abs(w));
		float twist = torsoTwist * w * _intensity;
		AddLocalEuler(HumanBodyBones.Spine, lean,        twist,        0f);
		AddLocalEuler(HumanBodyBones.Chest, lean * 0.5f, twist * 0.5f, 0f);

		// Head: turns opposite the torso, straining to look for the knot. Day 208: scaled
		// down while she's looking at a bond, so the head reads selection, not beat.
		AddLocalEuler(HumanBodyBones.Head, 0f, -headTwist * w * _intensity * _headBeatScale, 0f);

		// Wrists: roll about the forearm axis, counter-rotating — twisting against
		// each other within the rope. Rotation only, so the hands stay together.
		Vector3 axis = wristTwistAxis.sqrMagnitude > 0.0001f ? wristTwistAxis.normalized : Vector3.up;
		float roll = wristTwistAmplitude * w * _intensity * wristScale;
		if (Mathf.Abs(roll) < 0.0001f) return;
		AddOffset(HumanBodyBones.LeftLowerArm,  Quaternion.AngleAxis( roll, axis));
		AddOffset(HumanBodyBones.RightLowerArm, Quaternion.AngleAxis(-roll, axis));
	}

	/// <summary>
	/// Day 208 — the "which bond" channel. Eases the head and a constant torso bias toward
	/// the selected bond, and sets how much beat the head keeps. Additive on top of the
	/// sway, so the oscillation stays centred on the bias and the beat event doesn't move.
	/// </summary>
	private void ApplyBondLook(float dt)
	{
		Vector3 headT = Vector3.zero, spineT = Vector3.zero;
		bool looking = false;

		int sel = struggle.Selected;
		if (bondLook && sel >= 0 && sel < struggle.bonds.Length && struggle.bonds[sel].Bound)
		{
			var b = struggle.bonds[sel];
			LookPose p;
			bool knees = (b.limb & BoundLimbs.Knees) != 0, legs = knees || (b.limb & BoundLimbs.Ankles) != 0;
			if ((b.limb & BoundLimbs.Elbows) != 0)      p = lookElbows;
			else if ((b.limb & BoundLimbs.Wrists) != 0) p = lookWrists;
			else if (legs) p = lookAnkles;   // one rope, one knot: same target for L and R
			else            p = default;

			headT = p.head;
			spineT = p.spine;
			if (!Feeling) _lookSide = 1f;
			else { headT.y *= _lookSide; headT.z *= _lookSide; spineT.y *= _lookSide; spineT.z *= _lookSide; }   // whichever shoulder she last looked over
			if (legs && struggle.HandsOut && struggle.CanUntie(sel))
			{
				Vector2 more = knees ? untieKneesPitch : untieAnklesPitch;
				headT.x  += more.x;
				spineT.x += more.y;
			}
			looking = true;
		}

		float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, lookTau));
		_lookHead  = Vector3.Lerp(_lookHead,  headT,  k);
		_lookSpine = Vector3.Lerp(_lookSpine, spineT, k);
		_headBeatScale = Mathf.Lerp(_headBeatScale, looking ? headBeatWhileLooking : 1f, k);

		if (_lookHead.sqrMagnitude < 1e-6f && _lookSpine.sqrMagnitude < 1e-6f) return;
		float share = Wriggling ? Looking : 1f;   // Day 263: only at rest
		share *= 1f - Mathf.Clamp01(Composed);
		Vector3 h = _lookHead * share, s = _lookSpine * share;
		AddLocalEuler(HumanBodyBones.Spine, s.x,        s.y,        s.z);
		AddLocalEuler(HumanBodyBones.Chest, s.x * 0.5f, s.y * 0.5f, s.z * 0.5f);
		AddLocalEuler(HumanBodyBones.Head,  h.x,        h.y,        h.z);
	}

	/// <summary>Day 162 — recording aid. Tops up effort from script exactly as a press
	/// does. Called only by CassieShot4Driver; no gameplay path calls this.</summary>
	public void ShotPulse() => _energy = 1f;
}
