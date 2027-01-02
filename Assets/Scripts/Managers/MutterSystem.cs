using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Retro-style mutter system. The detective is gagged and bound; she can't
/// dialogue properly. Instead: text appears in a box, character-by-character,
/// accompanied by random grunt clips per word. Player presses dismissKey to
/// continue.
///
/// Aesthetic reference: Phoenix Wright, Undertale, classic Pokemon. Stylized
/// gibberish-as-speech that fits a gagged character better than voice acting
/// would.
///
/// Singleton-ish: lives in the scene's Canvas, accessed via Instance. Only
/// one mutter plays at a time; new Play() calls during an active mutter are
/// queued (FIFO, cap 3, drop-newest on overflow). Queue drains on Dismiss().
/// Added Day 37 to support paired sequences like L6's guard-then-Cassie
/// failure-loop entry; see GDD L6 mutter chain addendum.
///
/// PER-SPEAKER STYLING (Day 37)
/// ----------------------------
/// Each mutter is attributed to a Speaker (enum: Cassie, Guard). Each speaker
/// has its own SpeakerConfig with grunt pool, volume, pitch range, and
/// optional text color override. Play() defaults speaker to Cassie when not
/// specified, preserving the existing call signature for callers that don't
/// need to specify (MutterTrigger, BarehandStuckMutter, LevelManager entry
/// mutters).
///
/// Input integration: while a mutter is active, IsActive returns true.
/// PlayerController and FloorRestraint check this and freeze player input
/// (the world pauses while the player reads). Steering, struggle, pickup,
/// kick, move, flip -- all gated. The dismiss key (Space by default) also
/// happens to be Struggle's key, so we explicitly suppress Struggle on the
/// frame the mutter is dismissed (see PlayerController).
///
/// DISMISS BEHAVIOR (Day 28 update)
/// --------------------------------
/// dismissKey has two roles depending on reveal state:
///   - Pressed DURING reveal: skip-to-end. Whole content populates instantly,
///     state transitions to waiting-for-dismiss. Player can immediately press
///     again to dismiss. (Standard JRPG/VN convention.)
///   - Pressed AFTER reveal: dismiss the mutter.
///
/// DISMISS PROMPT BEHAVIOR (Day 28, second pass)
/// ---------------------------------------------
/// The dismiss prompt teaches the dismiss control. Once the player has
/// dismissed at least one mutter, the prompt has done its job -- showing it
/// every time afterward is visual noise that trains players to ignore it.
/// Behavior is controlled by promptMode (PromptMode enum):
///
///   - TieredDelay (default): prompt appears after a short delay on the
///     player's first mutter (promptDelayFirst, ~1.5s) and a longer delay
///     thereafter (promptDelaySubsequent, ~5s). Long delay means the prompt
///     only shows up when the player is genuinely stuck. Best balance of
///     teaching + not-noise for most situations.
///
///   - FirstMutterOnly: prompt appears on the first mutter the player has
///     ever seen (after promptDelayFirst), and never again that session.
///     Use when you trust the player to retain the dismiss control after
///     learning it once. Cleanest UX, riskier if the player is distracted
///     during their first mutter.
///
///   - Always: prompt appears after promptDelayFirst on every mutter. Use
///     for accessibility / "always show controls" toggle.
///
///   - Never: prompt never appears. Use for cinematic mutters where the
///     player is meant to wait or for testing.
///
/// Once visible, the prompt fades in over promptFadeDuration and pulses
/// gently to read as "active prompt" rather than "static HUD chrome."
/// (Pokemon-arrow convention: animation is the thing that keeps prompts
/// from going invisible to the eye.)
///
/// hasEverDismissed is a static bool: it persists across mutters within a
/// session but resets on game restart. That's correct -- a returning player
/// in a fresh session benefits from the teach-prompt timing on their first
/// mutter again.
///
/// BUBBLE MODE (Day 210)
/// ---------------------
/// bubbleMode = true turns every mutter into a non-blocking speech bubble.
/// Callers don't change: Blocking Play() calls still queue in order (so
/// guard-then-Cassie pairs play in sequence), but they never freeze input
/// (BlocksInput stays false) and each one dismisses itself after roughly the
/// time it takes to say it: max(bubbleMinOnScreen, words x bubbleSecondsPerWord)
/// + bubbleTail, measured from the first character. No dismiss key, no prompt.
///
/// Sequencers that wait on IsActive / WasJustDismissed (caught sequence,
/// taken, slipped out) keep working: IsActive still means "a line is showing
/// or queued", and the auto-dismiss still pulses WasJustDismissed.
///
/// Anchors: in bubble mode a speaker's worldAnchor is used even without a
/// panel override, so Cassie's default panel can follow her. Parent her
/// anchor to the chair / root, NOT the Head bone -- a bubble that bobs on the
/// struggle sway is a second beat channel (GDD Feedback channels).
///
/// Narrative lines win over ambient ones: a queued line that needs the panel
/// an ambient (Background) line is using tears the ambient one down; an
/// ambient line that would land on the narrative line's panel drops.
///
/// EMPHASIS (Day 263)
/// ------------------
/// A word written *like this* in any line shows in italics, no asterisks. The tag goes in
/// whole, so the typing never shows half of one.
///
/// TRAILING OFF (Day 263)
/// ----------------------
/// PlayTrailing is an ambient line said over the shoulder: its letters come in while the
/// whole line shrinks to nothing, voice with it, as its speaker walks off screen.
/// </summary>
public class MutterSystem : MonoBehaviour
{
	/// <summary>
	/// Speakers in the world. Each one needs a corresponding entry in
	/// speakerConfigs at the matching array index. Cassie is index 0 and is
	/// the canonical default for Play() calls that don't specify a speaker.
	/// Add new entries at the end; do NOT reorder, since that would silently
	/// remap existing speakerConfigs entries to wrong speakers.
	///
	/// Roster:
	///   Cassie - the player character. Default speaker.
	///   Guard  - L6 offstage antagonist. Debuts in L6's failure-loop sequence
	///            (paired with mutter queue, also Day 37).
	/// </summary>
	public enum Speaker
	{
		Cassie = 0,
		Guard = 1,
	}

	/// <summary>
	/// Per-speaker audio + visual settings. One entry per Speaker enum value,
	/// stored in speakerConfigs array at the index matching the Speaker int.
	///
	/// Text color is OPTIONAL — when overrideTextColor is false, the speaker
	/// inherits whatever color is already on mutterText (i.e. the
	/// inspector-default Cassie styling). Guard sets overrideTextColor true
	/// with a distinct color so the player feels the speaker shift even
	/// without reading the line.
	/// </summary>
	[System.Serializable]
	public class SpeakerConfig
	{
		[Tooltip("Display name for this speaker. Editor-only convenience for " +
			"inspector legibility; not used at runtime. Match the Speaker enum " +
			"value at the same array index.")]
		public string speakerName = "Cassie";

		[Tooltip("Pool of grunt clips for this speaker. One is picked at random " +
			"per word during reveal. Multiple clips give the gibberish a more " +
			"lifelike texture; with one clip it sounds machine-like. Cassie " +
			"uses her existing pool; Guard needs his own (lower pitch, more " +
			"masculine).")]
		public AudioClip[] gruntClips;

		[Tooltip("Volume for grunt clips. Quiet — they're punctuation, not " +
			"speech. Reasonable starting point: 0.4 (Cassie's existing value).")]
		[Range(0f, 1f)]
		public float gruntVolume = 0.4f;

		[Tooltip("Random pitch range applied per grunt for variety. Cassie's " +
			"default is (0.92, 1.08) — a tight band. Guard can use a lower " +
			"band like (0.7, 0.85) to read masculine without needing distinct " +
			"clips on day one.")]
		public Vector2 gruntPitchRange = new Vector2(0.92f, 1.08f);

		[Tooltip("Optional. If set, grunts for this speaker route through this " +
			"world-positioned AudioSource instead of AudioManager's 2D channel. " +
			"Use for diegetic speakers (e.g. the offstage guard) where spatial " +
			"attenuation is the mechanic. Leave null for Cassie / non-diegetic. " +
			"Gotcha: PlayOneShot with pitch applies pitch to ALL sounds currently " +
			"playing on the source, not just the one-shot. Fine for sparse grunts; " +
			"revisit if grunts ever overlap on a single source.")]
		public AudioSource audioSourceOverride;

		[Tooltip("Optional. If set, this speaker's mutters appear in this panel " +
			"instead of the default mutterRoot. Use to position a speaker's UI " +
			"elsewhere on screen (e.g. the offstage guard's text anchored over " +
			"his hallway position). Must be a sibling of mutterRoot under the " +
			"same Canvas. Leave null for speakers that use the default panel.")]
		public GameObject mutterRootOverride;

		[Tooltip("Required if mutterRootOverride is set. The TMP_Text inside " +
			"the override panel that receives the character-by-character reveal. " +
			"Leave null if no root override.")]
		public TMP_Text mutterTextOverride;

		[Tooltip("Optional companion to mutterRootOverride. If set, the override " +
			"panel's screen position is updated each frame to track this " +
			"transform's projected position in world space. Use for diegetic " +
			"speakers whose UI should feel anchored to a world location (e.g. " +
			"the offstage guard's audio source). Leave null for static-position " +
			"override panels.")]
		public Transform worldAnchor;

		[Tooltip("If true, applies textColor to the mutter text when this " +
			"speaker is talking. If false, the speaker inherits whatever color " +
			"the mutterText was inspector-configured with (typically Cassie's " +
			"default white/cream). Leave false for Cassie's entry to preserve " +
			"existing styling.")]
		public bool overrideTextColor = false;

		[Tooltip("Text color to apply when overrideTextColor is true. Used to " +
			"visually distinguish speakers. Guard candidate: muted yellow or " +
			"desaturated red — reads as 'not Cassie' without screaming menace.")]
		public Color textColor = Color.white;
	}

	/// <summary>
	/// How the dismiss prompt should behave across a session. See class docstring
	/// for the full rationale; quick guide:
	///   TieredDelay     - short delay first time, long delay thereafter (default)
	///   FirstMutterOnly - shows once on first mutter, never again that session
	///   Always          - shows on every mutter after the standard delay
	///   Never           - never shows (cinematic / testing)
	/// </summary>
	public enum PromptMode
	{
		TieredDelay,
		FirstMutterOnly,
		Always,
		Never,
	}

	/// <summary>
	/// How a mutter interacts with the input gate and dismiss flow.
	///
	///   Blocking   - default. Reveals, waits for player dismiss, freezes input
	///                while active (IsActive returns true). Queues if another
	///                blocking mutter is showing. The narrative-beat mode: every
	///                pre-L6 mutter, the failure-loop Beat 6 sequence, etc.
	///
	///   Background - ambient pressure mode. Reveals, auto-dismisses after
	///                backgroundHoldDuration, does NOT count toward IsActive,
	///                shows no dismiss prompt, drops (does not queue) if another
	///                background mutter is already showing. Coexists visually
	///                with a concurrent blocking mutter as long as the speaker's
	///                panel is different.
	///
	/// Debuts in L6 Beat 5 — the 50% timer threshold fires a guard pressure
	/// mutter that must NOT freeze the player (the level is a time-pressure
	/// beat; blocking input there would be the opposite of what the design
	/// wants). The Beat 6a/6b failure-loop guard+Cassie sequence remains
	/// Blocking — the player is meant to read those.
	/// </summary>
	public enum MutterMode
	{
		Blocking,
		Background,
	}

	public static MutterSystem Instance { get; private set; }

	// Static so it persists across MutterSystem instances within a session.
	// (Each level has its own MutterSystem, but the player's knowledge of how
	// to dismiss persists.) Resets on game restart, which is fine.
	private static bool hasEverDismissed = false;

	[Header("UI References")]
	[Tooltip("Root GameObject of the mutter UI (panel + text). Toggled active/inactive " +
		"as mutters start and end.")]
	[SerializeField] private GameObject mutterRoot;

	[Tooltip("TextMeshProUGUI that displays the mutter content. Set its starting text to " +
		"empty in the inspector.")]
	[SerializeField] private TMP_Text mutterText;

	[Tooltip("Optional. A small UI element (text saying '[SPACE]', a blinking " +
		"chevron, etc.) shown after a delay once the mutter has fully revealed. " +
		"Hidden during reveal and during the prompt delay window. Safe to leave " +
		"null while wiring up the prefab; the system still works without it.")]
	[SerializeField] private GameObject dismissPrompt;

	[Tooltip("Optional. CanvasGroup on the dismissPrompt (or one of its parents). " +
		"Used for fade-in and pulse animations. If null, the prompt just pops in " +
		"without animation -- still works, just less polished.")]
	[SerializeField] private CanvasGroup dismissPromptCanvasGroup;

	[Tooltip("Camera used to project world-anchored speaker panels to screen " +
		"space. If null, falls back to Camera.main. Required only if any " +
		"SpeakerConfig has a worldAnchor set.")]
	[SerializeField] private Camera anchorCamera;

	[Header("Reveal Tuning")]
	[Tooltip("Characters per second during the reveal animation. Lower = slower mutter " +
		"(she's gagged and labored). 15-20 is in the right zone for this character. " +
		"30+ feels too snappy.")]
	[SerializeField] private float charsPerSecond = 18f;

	[Tooltip("Background mutters only. Seconds the fully-revealed text stays on " +
		"screen before auto-dismissing. No dismiss prompt is shown — the mutter " +
		"appears, reveals, holds, vanishes. 3.0 is enough to read a short " +
		"pressure beat; tune in playtest. Ignored for Blocking mutters.")]
	[SerializeField] private float backgroundHoldDuration = 3.0f;

	[Header("Bubbles (Day 210)")]
	[Tooltip("Every mutter becomes a self-dismissing, non-blocking bubble. Blocking " +
		"calls still queue in order but never freeze input. See class docstring.")]
	[SerializeField] private bool bubbleMode = false;

	[Tooltip("Spoken-pace clock: seconds per word. 0.30-0.35 is talking speed.")]
	[SerializeField] private float bubbleSecondsPerWord = 0.35f;

	[Tooltip("Floor on the spoken time, so one-word lines don't flash.")]
	[SerializeField] private float bubbleMinOnScreen = 1.2f;

	[Tooltip("Extra read time after the spoken time. Also the minimum hold after a " +
		"reveal that ran longer than the spoken time.")]
	[SerializeField] private float bubbleTail = 0.6f;

	[Tooltip("Bubble mode only. Keeps world-anchored panels this many pixels inside " +
		"the screen edge.")]
	[SerializeField] private float bubbleEdgeMargin = 40f;

	[Header("Trailing off (Day 263)")]
	[Tooltip("PlayTrailing: how far through the walk the line stays full size before it starts to shrink.")]
	[Range(0f, 0.9f)] [SerializeField] private float trailHold = 0.2f;
	[Tooltip("PlayTrailing: how far through the walk the last letter is in. Later letters are smaller.")]
	[Range(0.2f, 1f)] [SerializeField] private float trailTyped = 0.7f;
	[Tooltip("PlayTrailing: the shape of the shrink. 1 = steady, higher = holds its size, then goes.")]
	[Range(0.5f, 3f)] [SerializeField] private float trailCurve = 1.5f;

	[Header("Floating text (Day 215)")]
	[Tooltip("No box. Hides each mutter panel's background Image and gives the text a " +
		"soft dark halo (TMP underlay) so it reads over the room.")]
	[SerializeField] private bool floatingText = true;
	[SerializeField] private Color haloColor = new Color(0f, 0f, 0f, 0.85f);
	[Tooltip("How far the halo spreads past the letters.")]
	[Range(0f, 1f)] [SerializeField] private float haloDilate = 0.4f;
	[Tooltip("0 = hard edge, 1 = soft glow.")]
	[Range(0f, 1f)] [SerializeField] private float haloSoftness = 0.6f;
	[Tooltip("Halo offset in font units (-1..1). Small down-right reads as a drop shadow.")]
	[SerializeField] private Vector2 haloOffset = new Vector2(0.3f, -0.3f);

	[Header("Audio")]
	[Tooltip("Per-speaker configuration. Index of this array maps 1:1 to the " +
		"Speaker enum order — element 0 is Cassie, element 1 is Guard, etc. " +
		"Each entry carries that speaker's grunt pool, volume, pitch range, " +
		"and optional text color override. Cassie's entry should always exist " +
		"as the canonical default (Play() with no speaker arg defaults to her).")]
	[SerializeField] private SpeakerConfig[] speakerConfigs;

	[Header("Input")]
	[Tooltip("Key the player presses to skip-to-end (during reveal) or dismiss " +
		"(after reveal). Defaults to Space, which matches Struggle's key -- " +
		"PlayerController suppresses Struggle on the frame of dismissal so they " +
		"don't double-fire.")]
	[SerializeField] private KeyCode dismissKey = KeyCode.Space;

	[Tooltip("Minimum seconds the mutter stays visible before dismissKey can dismiss it. " +
		"Prevents accidental skip if the player happened to press the key as the mutter " +
		"appeared. 0.3 is enough to feel intentional but not annoying. Note: this only " +
		"gates the final dismiss -- skip-to-end during reveal is always allowed.")]
	[SerializeField] private float minVisibleTime = 0.3f;

	[Header("Dismiss Prompt Timing")]
	[Tooltip("How the dismiss prompt should behave. See PromptMode enum docstring.\n" +
		"  TieredDelay (default): short delay on first mutter, long delay after.\n" +
		"  FirstMutterOnly: shown once on first mutter, never again this session.\n" +
		"  Always: shown on every mutter after promptDelayFirst.\n" +
		"  Never: prompt never appears (cinematic / testing).")]
	[SerializeField] private PromptMode promptMode = PromptMode.TieredDelay;

	[Tooltip("Seconds after reveal completes before the dismiss prompt appears " +
		"on the player's FIRST EVER mutter. Short, because the prompt is teaching " +
		"the dismiss control. 1.5 is just past comfortable reading speed.")]
	[SerializeField] private float promptDelayFirst = 1.5f;

	[Tooltip("Seconds after reveal completes before the dismiss prompt appears " +
		"on every mutter AFTER the first dismiss. Long, because the player has " +
		"already learned the control -- prompt only needs to rescue genuinely " +
		"stuck players. 5 is past 'reading' and into 'they're lost.'")]
	[SerializeField] private float promptDelaySubsequent = 5f;

	[Tooltip("Seconds the dismiss prompt takes to fade in once its delay elapses. " +
		"~0.3 reads as a soft appearance rather than a UI pop.")]
	[SerializeField] private float promptFadeDuration = 0.3f;

	[Tooltip("Period of the prompt's pulse cycle in seconds. Lower = faster pulse. " +
		"~1.0-1.2 reads as a calm 'I'm here' rhythm; faster reads as urgent.")]
	[SerializeField] private float promptPulsePeriod = 1.1f;

	[Tooltip("Minimum alpha during pulse. The prompt fades between this and full " +
		"alpha (1.0). 0.4 keeps it always legible; lower feels more breathing.")]
	[Range(0f, 1f)]
	[SerializeField] private float promptPulseMinAlpha = 0.4f;

	// Timestamp when the current mutter started revealing. Used to compute whether
	// minVisibleTime has elapsed before allowing dismiss.
	private float mutterStartTime;
	private bool isRevealing;
	private bool isWaitingForDismiss;
	private float bubbleDismissAt;   // Day 210: when Update auto-dismisses the current bubble

	// Set true on the frame Dismiss() runs; cleared at the end of the next
	// LateUpdate. PlayerController checks this to suppress Struggle on the
	// dismiss frame, since Space is shared between dismiss and Struggle.
	private bool wasJustDismissed;

	// Set true when Dismiss() runs and there's another mutter queued behind
	// it. Forces the player to release dismissKey before the next mutter
	// accepts skip-to-end or dismiss input. Cleared in Update() the first
	// frame we see the key isn't held. Prevents machine-gunning through
	// paired mutters (e.g. L6 Beat 6 guard-then-Cassie sequence).
	private bool requireDismissKeyRelease;

	// Set true when the player presses dismissKey during reveal. The reveal
	// coroutine checks this each iteration and short-circuits if set.
	private bool skipRequested;

	// Coroutine handle for the prompt animation (delay -> fade-in -> pulse).
	// Tracked so we can cancel it cleanly on dismiss.
	private Coroutine promptAnimCoroutine;

	// The root/text actually in use for the current (or most-recently-active)
	// mutter. Resolved from SpeakerConfig.mutterRootOverride at the start of
	// RevealCycle; falls back to the default mutterRoot/mutterText. Tracked
	// so Dismiss and LateUpdate can find the right pair even when an override
	// was used. Null between mutters is fine — Dismiss is no-op-safe.
	private GameObject activeRoot;
	private TMP_Text activeText;
	private Transform activeWorldAnchor;
	private Vector2 activeLineSize;       // Day 216: the full line's size, for the screen clamp

	// Background mutter state. Runs in parallel to the blocking pipeline above
	// (different state vars, different coroutine, different panel — guard's
	// override panel in current use, but in principle any panel that isn't the
	// blocking-active one). Background mutters do NOT contribute to IsActive,
	// so the player retains input control while a background mutter is on
	// screen. There is at most one background mutter at a time; subsequent
	// Background Play() calls drop while one is already running.
	private bool isBackgroundActive;
	private Speaker backgroundSpeaker;
	private Coroutine backgroundCoroutine;
	private GameObject backgroundActiveRoot;
	private TMP_Text backgroundActiveText;
	private Transform backgroundActiveWorldAnchor;
	private Vector2 backgroundLineSize;
	private bool trailing;                 // Day 263: the ambient line is shrinking away
	private float trailScale = 1f;         // 1 = full size, 0 = gone
	private Vector3 trailBaseScale;        // the panel's own scale, put back when the line ends

	/// <summary>
	/// True if a mutter is currently showing (either revealing characters or waiting
	/// for the player to dismiss it) OR if a mutter is queued and pending. Other
	/// systems gate input on this. Including queued mutters in this check ensures
	/// PlayerController never gets a one-frame input window between two queued
	/// mutters in a sequence.
	/// </summary>
	public bool IsActive => isRevealing || isWaitingForDismiss || queuedMutters.Count > 0;

	/// <summary>
	/// True when a mutter should freeze player input. Input gates read this, not
	/// IsActive. Sequencers keep reading IsActive. Always false in bubble mode.
	/// </summary>
	public bool BlocksInput => !bubbleMode && IsActive;

	public bool BubbleMode => bubbleMode;

	/// <summary>
	/// True for one frame after the player dismisses a mutter. Used by
	/// PlayerController to suppress Struggle on that frame (Space is shared).
	/// </summary>
	public bool WasJustDismissed => wasJustDismissed;

	private string activeLine;            // Day 263: the line showing now, and who's saying it
	private Speaker activeSpeaker;

	/// <summary>
	/// Day 263: what `who` is saying right now and how far through it they are, 0 to 1, so their head can
	/// move with the words (CassieGagDriver). Paced by how long it takes to say, not how long it stays up.
	/// False when they're not talking. Ambient lines don't count.
	/// </summary>
	public bool Saying(Speaker who, out string line, out float through)
	{
		line = activeLine;
		through = 0f;
		if (string.IsNullOrEmpty(line) || who != activeSpeaker || !(isRevealing || isWaitingForDismiss)) return false;
		float spoken = Mathf.Max(CountWords(line) * bubbleSecondsPerWord, line.Length / Mathf.Max(charsPerSecond, 0.01f));
		through = (Time.time - mutterStartTime) / Mathf.Max(0.1f, spoken);
		return through < 1f;
	}

	void Awake()
	{
		if (Instance != null && Instance != this)
		{
			Debug.LogWarning("Multiple MutterSystems in scene; destroying duplicate.");
			Destroy(gameObject);
			return;
		}
		Instance = this;

		if (mutterRoot != null) mutterRoot.SetActive(false);
		if (dismissPrompt != null) dismissPrompt.SetActive(false);

		// Hide any per-speaker override roots so a speaker's panel isn't left
		// visible from inspector setup. Scene-authored state shouldn't survive
		// the first frame.
		if (speakerConfigs != null)
		{
			foreach (var cfg in speakerConfigs)
			{
				if (cfg != null && cfg.mutterRootOverride != null)
				{
					cfg.mutterRootOverride.SetActive(false);
				}
			}
		}

		if (floatingText)
		{
			MakeFloating(mutterRoot, mutterText);
			if (speakerConfigs != null)
				foreach (var cfg in speakerConfigs)
					if (cfg != null) MakeFloating(cfg.mutterRootOverride, cfg.mutterTextOverride);
		}
	}

	/// <summary>
	/// Day 215: box off, halo on, text centred above the speaker's anchor. Uses a material copy per text (not the font's shared
	/// material), so other text using the font is untouched.
	/// </summary>
	void MakeFloating(GameObject root, TMP_Text text)
	{
		if (root != null)
		{
			var box = root.GetComponent<Image>();
			if (box != null) box.enabled = false;

			// Hang from the speaker: bottom-centre on the world anchor, lines stack upward.
			if (root.transform is RectTransform rt) rt.pivot = new Vector2(0.5f, 0f);
			var layout = root.GetComponent<HorizontalOrVerticalLayoutGroup>();
			if (layout != null) layout.childAlignment = TextAnchor.LowerCenter;
		}
		if (text == null) return;
		text.horizontalAlignment = HorizontalAlignmentOptions.Center;
		text.verticalAlignment = VerticalAlignmentOptions.Bottom;
		if (text.fontSharedMaterial == null) return;

		var mat = new Material(text.fontSharedMaterial) { name = text.fontSharedMaterial.name + " (Floating)" };
		mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
		mat.SetColor(ShaderUtilities.ID_UnderlayColor, haloColor);
		mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, haloOffset.x);
		mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, haloOffset.y);
		mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, haloDilate);
		mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, haloSoftness);
		text.fontSharedMaterial = mat;
		text.UpdateMeshPadding();
	}

	void OnDestroy()
	{
		if (Instance == this) Instance = null;
	}

	void Update()
	{
		// Bubbles dismiss themselves. No key, and pad A stays free for pick up.
		// Dismissed here (Update runs before coroutines) so the WasJustDismissed
		// pulse is visible to every sequencer coroutine this frame.
		if (bubbleMode)
		{
			if (isWaitingForDismiss && Time.time >= bubbleDismissAt)
				Dismiss(byPlayer: false);
			return;
		}

		// Release-before-input gate: when a mutter is dismissed and the queue
		// has another mutter waiting, that next mutter must NOT accept input
		// until the dismiss key has been released at least once. Without this,
		// a rapid double-tap (or held key) on the dismiss key could
		// machine-gun through paired mutters like L6's Beat 6 guard-then-Cassie
		// sequence. Cleared the first frame we see the key isn't held.
		if (requireDismissKeyRelease)
		{
			// Day 202: pad A dismisses too (RaraInput).
			if (!Input.GetKey(dismissKey) && !RaraInput.Read().interactHeld)
			{
				requireDismissKeyRelease = false;
			}
			return;
		}

		if (!Input.GetKeyDown(dismissKey) && !RaraInput.Read().interact) return;

		// Skip-to-end: pressed during reveal. The reveal coroutine sees the flag
		// and short-circuits, populating the rest of the text instantly and
		// transitioning to isWaitingForDismiss. The player can press again on a
		// subsequent frame to dismiss. Crucially: skip-to-end does NOT also
		// dismiss in the same frame -- two presses are required to leave a
		// mutter, ensuring the player gets to read the full text.
		if (isRevealing)
		{
			skipRequested = true;
			return;
		}

		// Dismiss: pressed after reveal, after minVisibleTime.
		if (isWaitingForDismiss && Time.time - mutterStartTime >= minVisibleTime)
		{
			Dismiss();
		}
	}

	/// <summary>
	/// Show a mutter. If one is already active, the new mutter is queued
	/// (up to QueueCapacity) and will fire when the active mutter is dismissed.
	/// Returns true if the mutter started immediately OR was successfully
	/// queued (caller treats both as "the player will see this, consume your
	/// fire-once charge"). Returns false ONLY if the queue is full and the
	/// new mutter was dropped — in that case the caller should NOT consume
	/// its fire-once charge.
	///
	/// Speaker defaults to Cassie when not specified, preserving the existing
	/// Play(content) call signature for all callers that don't need to
	/// specify a speaker.
	///
	/// Mode defaults to Blocking (existing behavior). Background mutters
	/// bypass the queue entirely: they fire immediately on a separate parallel
	/// pipeline, do not affect IsActive, auto-dismiss after backgroundHoldDuration,
	/// and DROP rather than queue if another background mutter is already on
	/// screen. Background returns true on fire, false on drop.
	/// </summary>
	public bool Play(string content, Speaker speaker = Speaker.Cassie,
		MutterMode mode = MutterMode.Blocking)
	{
		if (mutterRoot == null || mutterText == null)
		{
			Debug.LogError("MutterSystem: UI references not assigned.");
			return false;
		}
		content = Emphasis(content);

		// Background path: parallel pipeline. Does not interact with the
		// blocking queue or IsActive. Drops if another background mutter is
		// already running — background mutters are ambient pressure, not
		// narrative beats; queueing them would create stale-pressure bugs.
		if (mode == MutterMode.Background)
		{
			if (isBackgroundActive)
			{
				Debug.Log($"MutterSystem: background already active, dropping new background mutter \"{content}\".");
				return false;
			}
			// Day 210: ambient lines never overwrite a narrative line on the same panel.
			if ((isRevealing || isWaitingForDismiss) && activeRoot != null
				&& ResolvePanelRoot(GetSpeakerConfig(speaker)) == activeRoot)
			{
				Debug.Log($"MutterSystem: panel busy with a narrative line, dropping background mutter \"{content}\".");
				return false;
			}
			backgroundCoroutine = StartCoroutine(BackgroundRevealCycle(content, speaker));
			return true;
		}

		// Blocking path: existing queue-or-fire semantics.
		if (IsActive)
		{
			if (queuedMutters.Count >= QueueCapacity)
			{
				Debug.Log($"MutterSystem: queue full ({QueueCapacity}), dropping new mutter \"{content}\".");
				return false;
			}
			queuedMutters.Enqueue(new QueuedMutter(content, speaker));
			return true;
		}

		StartCoroutine(RevealCycle(content, speaker));
		return true;
	}

	/// <summary>
	/// UnityEvent-friendly wrapper: plays a guard mutter (Blocking mode).
	/// Inspector can't pass enum arguments, so we expose typed helpers for
	/// cross-system wiring.
	/// </summary>
	public void PlayAsGuard(string content) => Play(content, Speaker.Guard, MutterMode.Blocking);

	/// <summary>
	/// UnityEvent-friendly wrapper: plays a guard mutter in Background mode.
	/// L6 wires LevelTimer.OnThresholdReached(0.5) to this so the offstage
	/// guard pressure beat doesn't freeze input on a time-pressure level.
	/// </summary>
	public void PlayAsGuardBackground(string content) => Play(content, Speaker.Guard, MutterMode.Background);

	/// <summary>
	/// Day 218: a line that can't wait. Whatever is showing or queued (narrative or
	/// ambient, any speaker) is cancelled, and this plays now. For the beats a sequence is
	/// timed around: caught, taken, slipped out, the lean-in, the win line. A plain Play()
	/// straight after it queues behind it as usual, so guard-then-Cassie pairs still work.
	///
	/// Why: Play() queues, and the sequences wait on the queue (IsActive) or on the next
	/// dismiss (WasJustDismissed). A line stuck behind older chatter played late, and the
	/// caught sequence could take an older line's dismiss for its own and fade in early.
	///
	/// The cancel pulses WasJustDismissed for this frame, same as ForceDismissAndClear.
	/// Callers that then wait on the pulse already skip a frame first.
	/// </summary>
	public bool PlayNow(string content, Speaker speaker = Speaker.Cassie)
	{
		ForceDismissAndClear();
		return Play(content, speaker, MutterMode.Blocking);
	}

	/// <summary>
	/// Day 218: a reaction line (taunt, suspicion tell). Never waits in the queue: a
	/// reaction that plays late is wrong. Newest wins: it replaces an ambient line that's
	/// still showing. A narrative line on the same speaker's panel wins over it: then this
	/// drops (returns false). Doesn't count toward IsActive, so sequences don't wait on it.
	/// </summary>
	public bool PlayAmbient(string content, Speaker speaker = Speaker.Cassie)
	{
		if ((isRevealing || isWaitingForDismiss) && activeRoot != null
			&& ResolvePanelRoot(GetSpeakerConfig(speaker)) == activeRoot)
		{
			Debug.Log($"MutterSystem: panel busy with a narrative line, dropping ambient mutter \"{content}\".");
			return false;
		}
		if (isBackgroundActive)
		{
			if (backgroundCoroutine != null) StopCoroutine(backgroundCoroutine);
			TearDownBackground();
		}
		return Play(content, speaker, MutterMode.Background);
	}

	/// <summary>Day 266: is `who` in the middle of an ambient line? Another one would take its place.</summary>
	public bool AmbientFrom(Speaker who) => isBackgroundActive && backgroundSpeaker == who;

	/// <summary>True while a PlayTrailing line is still shrinking away.</summary>
	public bool IsTrailing => isBackgroundActive && trailing;

	/// <summary>
	/// Day 263 (Jack): said while walking away. An ambient line, but the whole of it shrinks to
	/// nothing over `seconds` (the time it takes the speaker to walk off screen), and his voice
	/// goes with it. Same rules as PlayAmbient: newest wins, a narrative line on the panel wins.
	/// </summary>
	public bool PlayTrailing(string content, Speaker speaker, float seconds)
	{
		if (mutterRoot == null || mutterText == null || string.IsNullOrEmpty(content)) return false;
		if ((isRevealing || isWaitingForDismiss) && activeRoot != null
			&& ResolvePanelRoot(GetSpeakerConfig(speaker)) == activeRoot)
			return false;
		if (isBackgroundActive)
		{
			if (backgroundCoroutine != null) StopCoroutine(backgroundCoroutine);
			TearDownBackground();
		}
		backgroundCoroutine = StartCoroutine(TrailingCycle(Emphasis(content), speaker, Mathf.Max(0.5f, seconds)));
		return true;
	}

	/// <summary>Day 263: he breaks off mid-line (something turned him round). No-op if nothing is trailing.</summary>
	public void CutTrailing()
	{
		if (!IsTrailing) return;
		if (backgroundCoroutine != null) StopCoroutine(backgroundCoroutine);
		TearDownBackground();
	}

	/// <summary>Day 263: seconds a line is on screen as a bubble (spoken time plus the tail).</summary>
	public float SpokenSeconds(string content) =>
		string.IsNullOrEmpty(content) ? 0f
			: Mathf.Max(Mathf.Max(bubbleMinOnScreen, CountWords(content) * bubbleSecondsPerWord),
				content.Length / Mathf.Max(charsPerSecond, 0.01f)) + bubbleTail;

	/// <summary>Day 263: *word* becomes italics. Anything without a closing asterisk is left alone.</summary>
	private static string Emphasis(string s)
	{
		if (string.IsNullOrEmpty(s) || s.IndexOf('*') < 0) return s;
		return System.Text.RegularExpressions.Regex.Replace(s, @"\*(\S(?:[^*]*\S)?)\*", "<i>$1</i>");
	}

	/// <summary>Index of the '>' closing the tag that starts at i, or -1 if there's no tag there.</summary>
	private static int TagEnd(string s, int i)
	{
		if (s[i] != '<') return -1;
		int end = s.IndexOf('>', i);
		return end > i && end - i <= 24 ? end : -1;
	}

	/// <summary>
	/// Immediately close any active mutter and drain the queue. Used by
	/// systems that need to interrupt the mutter flow with their own
	/// sequence — e.g. FailureLoopController on timer expiry, where the
	/// in-progress 50% pressure mutter is rendered moot by the failure
	/// happening. Narratively: whatever was being said matters less than
	/// what's about to be said.
	///
	/// Differs from a regular Dismiss() in that it skips the
	/// requireDismissKeyRelease gate (the caller is in control of timing,
	/// not the player) and cancels any in-flight reveal coroutine. After
	/// this call, IsActive is false, the queue is empty, and any background
	/// mutter has been torn down — safe to immediately Play() a new mutter.
	///
	/// No-op if nothing (blocking or background) is active.
	/// </summary>
	public void ForceDismissAndClear()
	{
		bool anythingActive = IsActive || isBackgroundActive;
		if (!anythingActive) return;

		// Cancel any in-flight reveal so we don't get stray characters
		// appearing after we've torn down the UI. StopAllCoroutines also
		// kills the background coroutine if one was running.
		StopAllCoroutines();
		isRevealing = false;
		isWaitingForDismiss = false;
		skipRequested = false;
		requireDismissKeyRelease = false;

		// Drain the queue first so no further mutters fire on Dismiss().
		queuedMutters.Clear();

		// Tear down background state explicitly. StopAllCoroutines killed the
		// coroutine but we still own the UI teardown — hide the panel, clear
		// the text, clear the flag. backgroundCoroutine handle is stale now.
		TearDownBackground();

		// Reuse Dismiss for the rest of the blocking teardown (panel hide,
		// text clear, prompt cancellation, hasEverDismissed bookkeeping, etc.).
		// Since the queue is now empty, Dismiss won't start anything new.
		// Safe even if no blocking mutter was active — Dismiss is no-op-safe
		// on already-cleared state.
		Dismiss();
	}

	/// <summary>
	/// Tear down the background mutter's UI and flag, without touching the
	/// coroutine handle (caller is expected to have stopped the coroutine).
	/// Safe to call when no background mutter is active.
	/// </summary>
	private void TearDownBackground()
	{
		if (trailing)
		{
			// Day 263: the panel is shared with his other lines. Full size, every letter, for the next one.
			if (backgroundActiveRoot != null) backgroundActiveRoot.transform.localScale = trailBaseScale;
			if (backgroundActiveText != null) backgroundActiveText.maxVisibleCharacters = 99999;   // TMP's default
			trailing = false;
			trailScale = 1f;
		}
		if (backgroundActiveRoot != null) backgroundActiveRoot.SetActive(false);
		if (backgroundActiveText != null) backgroundActiveText.text = "";
		backgroundActiveRoot = null;
		backgroundActiveText = null;
		backgroundActiveWorldAnchor = null;
		isBackgroundActive = false;
		backgroundCoroutine = null;
	}

	/// <summary>
	/// Cap on the mutter queue. 3 is intentional: the legitimate use case is
	/// paired mutters (queue depth 2, e.g. L6 Beat 6 guard-then-Cassie), and
	/// a +1 buffer absorbs accidental overlap without runaway. Drop-newest on
	/// overflow preserves the integrity of in-progress sequences.
	/// </summary>
	private const int QueueCapacity = 3;

	/// <summary>
	/// FIFO of mutters queued behind the active one. Drains via Dismiss().
	/// </summary>
	private readonly System.Collections.Generic.Queue<QueuedMutter> queuedMutters
		= new System.Collections.Generic.Queue<QueuedMutter>();

	private readonly struct QueuedMutter
	{
		public readonly string Content;
		public readonly Speaker Speaker;
		public QueuedMutter(string content, Speaker speaker)
		{
			Content = content;
			Speaker = speaker;
		}
	}

	private IEnumerator RevealCycle(string content, Speaker speaker)
	{
		isRevealing = true;
		skipRequested = false;
		mutterStartTime = Time.time;
		activeLine = content;
		activeSpeaker = speaker;
		if (dismissPrompt != null) dismissPrompt.SetActive(false);

		// Resolve which root/text to use for this mutter. If the speaker has
		// an override root configured, use it; otherwise fall back to the
		// default mutterRoot/mutterText. Stored on instance fields so Dismiss
		// and LateUpdate can find the right pair without re-resolving.
		SpeakerConfig config = GetSpeakerConfig(speaker);
		ResolveActivePanel(config);

		if (activeRoot == null || activeText == null)
		{
			Debug.LogError("MutterSystem: no active root/text resolved for speaker " + speaker);
			isRevealing = false;
			yield break;
		}

		// Day 210: narrative wins. If an ambient line holds this panel, end it.
		if (isBackgroundActive && backgroundActiveRoot == activeRoot)
		{
			if (backgroundCoroutine != null) StopCoroutine(backgroundCoroutine);
			TearDownBackground();
		}

		activeRoot.SetActive(true);
		activeText.text = "";
		activeLineSize = LineSize(activeRoot, activeText, content);

		// Apply per-speaker text color if configured. Cassie's entry leaves
		// overrideTextColor=false, so her mutters inherit whatever color
		// activeText was inspector-configured with. Guard sets the override
		// so his lines read as a distinct speaker even before the player
		// parses the words.
		if (config != null && config.overrideTextColor)
		{
			activeText.color = config.textColor;
		}

		// Reveal character-by-character. Grunt SFX fires once per word -- when we
		// hit the first non-space character of a new word. Loop checks
		// skipRequested each iteration; if set, populate the rest instantly.
		bool startOfWord = true;
		float secondsPerChar = 1f / Mathf.Max(charsPerSecond, 0.01f);

		for (int i = 0; i < content.Length; i++)
		{
			if (skipRequested)
			{
				// Player asked to skip. Dump the rest of the string in one go.
				// Skipping forfeits the remaining grunt SFX -- it would feel
				// noisy to fire all of them at once.
				activeText.text = content;
				break;
			}

			int tag = TagEnd(content, i);   // Day 263: a tag goes in whole
			if (tag > 0) { activeText.text += content.Substring(i, tag - i + 1); i = tag; continue; }

			char c = content[i];
			activeText.text += c;

			if (char.IsWhiteSpace(c))
			{
				startOfWord = true;
			}
			else if (startOfWord)
			{
				PlayGrunt(config);
				startOfWord = false;
			}

			yield return new WaitForSeconds(secondsPerChar);
		}

		isRevealing = false;
		isWaitingForDismiss = true;
		// mutterStartTime stays as-is; minVisibleTime is measured from when the
		// mutter first appeared, not from when reveal finished.

		// Day 210: bubble — hold for the spoken time, then Update dismisses it.
		// Must be Update, not here: sequencers poll the one-frame WasJustDismissed
		// pulse from their own coroutines, and a dismiss fired from inside a
		// coroutine can land after they've polled that frame (caught-sequence hang).
		if (bubbleMode)
		{
			bubbleDismissAt = Time.time + BubbleHold(content, mutterStartTime);
			yield break;
		}

		// Kick off the prompt's delayed-appear-then-pulse animation. The delay
		// to use (or whether to show at all) depends on promptMode and whether
		// the player has dismissed any mutter this session.
		if (dismissPrompt != null && TryGetPromptDelay(out float delay))
		{
			promptAnimCoroutine = StartCoroutine(PromptAnimCycle(delay));
		}
	}

	/// <summary>
	/// Background-mode reveal. Runs on its own state pipeline parallel to
	/// RevealCycle. No dismiss prompt, no input gating, auto-dismisses after
	/// backgroundHoldDuration. Uses the speaker's override panel if present
	/// (the Guard's hallway-anchored panel for the L6 50% pressure beat);
	/// falls back to the default panel otherwise — but note that "default
	/// panel for a background mutter" would visually collide with any
	/// concurrent blocking mutter on the same panel. Speakers used in
	/// Background mode SHOULD have a panel override configured.
	/// </summary>
	private IEnumerator BackgroundRevealCycle(string content, Speaker speaker)
	{
		float startTime = Time.time;
		SpeakerConfig config = GetSpeakerConfig(speaker);
		if (!OpenBackground(config, speaker, content)) yield break;
		TMP_Text text = backgroundActiveText;

		// Character-by-character reveal. No skip support — background mutters
		// aren't dismissable, so skipRequested has no meaning here. No grunt
		// pool change: PlayGrunt routes through the speaker's audioSourceOverride
		// if set, which for the guard means his diegetic source.
		bool startOfWord = true;
		float secondsPerChar = 1f / Mathf.Max(charsPerSecond, 0.01f);

		for (int i = 0; i < content.Length; i++)
		{
			int tag = TagEnd(content, i);   // Day 263: a tag goes in whole
			if (tag > 0) { text.text += content.Substring(i, tag - i + 1); i = tag; continue; }

			char c = content[i];
			text.text += c;

			if (char.IsWhiteSpace(c))
			{
				startOfWord = true;
			}
			else if (startOfWord)
			{
				PlayGrunt(config);
				startOfWord = false;
			}

			yield return new WaitForSeconds(secondsPerChar);
		}

		// Hold the fully-revealed text on screen, then auto-dismiss. No prompt,
		// no input — this is ambient pressure, not a beat that demands attention.
		yield return new WaitForSeconds(bubbleMode
			? BubbleHold(content, startTime)
			: backgroundHoldDuration);

		TearDownBackground();
	}

	/// <summary>
	/// Take the panel for an ambient line and show it, empty. False if there's no panel.
	/// </summary>
	private bool OpenBackground(SpeakerConfig config, Speaker speaker, string content)
	{
		isBackgroundActive = true;
		backgroundSpeaker = speaker;

		// Resolve panel for background. Mirrors ResolveActivePanel logic but
		// writes to the background state fields, leaving the blocking pipeline's
		// activeRoot/activeText untouched. A partially-configured override is
		// treated as misconfiguration and falls back, matching the blocking path.
		GameObject root;
		TMP_Text text;
		Transform anchor;
		if (config != null && config.mutterRootOverride != null && config.mutterTextOverride != null)
		{
			root = config.mutterRootOverride;
			text = config.mutterTextOverride;
			anchor = config.worldAnchor;
		}
		else
		{
			if (config != null && (config.mutterRootOverride != null || config.mutterTextOverride != null))
			{
				Debug.LogWarning("MutterSystem (background): speaker has partial override " +
					"configuration. Falling back to default panel — note this may visually " +
					"collide with a concurrent blocking mutter.");
			}
			root = mutterRoot;
			text = mutterText;
			anchor = (bubbleMode && config != null) ? config.worldAnchor : null;
		}

		if (root == null || text == null)
		{
			Debug.LogError("MutterSystem: no root/text resolved for background speaker " + speaker);
			isBackgroundActive = false;
			return false;
		}

		backgroundActiveRoot = root;
		backgroundActiveText = text;
		backgroundActiveWorldAnchor = anchor;

		root.SetActive(true);
		text.text = "";
		backgroundLineSize = LineSize(root, text, content);

		if (config != null && config.overrideTextColor)
		{
			text.color = config.textColor;
		}

		return true;
	}

	/// <summary>
	/// Day 263: PlayTrailing. The whole line is laid out from the start and only its letters come
	/// in, so it doesn't re-wrap while it shrinks. Timed off the clock, not per letter, so it ends
	/// when he's off screen however fast the frames come.
	/// </summary>
	private IEnumerator TrailingCycle(string content, Speaker speaker, float seconds)
	{
		SpeakerConfig config = GetSpeakerConfig(speaker);
		if (!OpenBackground(config, speaker, content)) yield break;
		GameObject root = backgroundActiveRoot;
		TMP_Text text = backgroundActiveText;

		trailing = true;
		trailScale = 1f;
		trailBaseScale = root.transform.localScale;
		text.text = content;
		text.maxVisibleCharacters = 0;

		// What shows, letter by letter, without the tags: grunts go on the first letter of a word.
		string shown = System.Text.RegularExpressions.Regex.Replace(content, "<[^>]*>", "");
		// Never slower than he talks: a long walk leaves the line up, not dragging.
		float typed = Mathf.Min(seconds * trailTyped,
			Mathf.Max(CountWords(shown) * bubbleSecondsPerWord, shown.Length / Mathf.Max(charsPerSecond, 0.01f)));
		int seen = 0;
		float start = Time.time;
		while (true)
		{
			float t = Time.time - start;
			float p = Mathf.Clamp01(t / seconds);
			float going = Mathf.Clamp01((p - trailHold) / Mathf.Max(0.01f, 1f - trailHold));
			trailScale = Mathf.Max(0.01f, 1f - Mathf.Pow(going, trailCurve));   // never quite 0: TMP divides by it
			root.transform.localScale = trailBaseScale * trailScale;

			int upTo = Mathf.Min(shown.Length, Mathf.FloorToInt(t / typed * shown.Length) + 1);
			for (; seen < upTo; seen++)
				if (!char.IsWhiteSpace(shown[seen]) && (seen == 0 || char.IsWhiteSpace(shown[seen - 1])))
					PlayGrunt(config, trailScale);
			text.maxVisibleCharacters = seen;

			if (p >= 1f) break;
			yield return null;
		}
		TearDownBackground();
	}

	/// <summary>
	/// Day 210. Seconds to hold a fully-revealed bubble so its total time on
	/// screen (from startTime) is the spoken time plus the tail. Never less
	/// than the tail, so a long reveal still gets a beat to be read.
	/// </summary>
	private float BubbleHold(string content, float startTime)
	{
		int words = CountWords(content);
		float total = Mathf.Max(bubbleMinOnScreen, words * bubbleSecondsPerWord) + bubbleTail;
		float elapsed = Time.time - startTime;
		return Mathf.Max(bubbleTail, total - elapsed);
	}

	private static int CountWords(string s)
	{
		if (string.IsNullOrEmpty(s)) return 0;
		int count = 0;
		bool inWord = false;
		foreach (char c in s)
		{
			if (char.IsWhiteSpace(c)) inWord = false;
			else if (!inWord) { inWord = true; count++; }
		}
		return count;
	}

	/// <summary>
	/// The root a speaker's line would land on, without touching state.
	/// Mirrors ResolveActivePanel.
	/// </summary>
	private GameObject ResolvePanelRoot(SpeakerConfig config)
	{
		if (config != null && config.mutterRootOverride != null && config.mutterTextOverride != null)
			return config.mutterRootOverride;
		return mutterRoot;
	}

	/// <summary>
	/// Pick the root/text/anchor to use for the speaker, with fallback to the
	/// default mutterRoot/mutterText. A partially-configured override
	/// (root set but text not, or vice versa) is treated as misconfiguration:
	/// log and fall back to the default rather than half-render.
	/// </summary>
	private void ResolveActivePanel(SpeakerConfig config)
	{
		if (config != null && config.mutterRootOverride != null && config.mutterTextOverride != null)
		{
			activeRoot = config.mutterRootOverride;
			activeText = config.mutterTextOverride;
			activeWorldAnchor = config.worldAnchor;
			return;
		}

		if (config != null && (config.mutterRootOverride != null || config.mutterTextOverride != null))
		{
			Debug.LogWarning("MutterSystem: speaker has mutterRootOverride or " +
				"mutterTextOverride set but not both. Falling back to default panel.");
		}

		activeRoot = mutterRoot;
		activeText = mutterText;
		// Day 210: in bubble mode the default panel can follow a speaker too.
		activeWorldAnchor = (bubbleMode && config != null) ? config.worldAnchor : null;
	}

	/// <summary>
	/// Resolve a Speaker enum value to its SpeakerConfig. Returns null if the
	/// array index doesn't exist (misconfiguration); callers should fall back
	/// gracefully (no grunts, no color override) rather than throw.
	/// </summary>
	private SpeakerConfig GetSpeakerConfig(Speaker speaker)
	{
		int idx = (int)speaker;
		if (speakerConfigs == null || idx < 0 || idx >= speakerConfigs.Length)
		{
			Debug.LogWarning($"MutterSystem: no SpeakerConfig at index {idx} ({speaker}). " +
				"Check speakerConfigs array length matches Speaker enum.");
			return null;
		}
		return speakerConfigs[idx];
	}

	/// <summary>
	/// Resolve promptMode + hasEverDismissed into a delay value. Returns false
	/// if the prompt should not appear at all for this mutter.
	/// </summary>
	private bool TryGetPromptDelay(out float delay)
	{
		delay = 0f;
		switch (promptMode)
		{
			case PromptMode.Never:
				return false;

			case PromptMode.FirstMutterOnly:
				if (hasEverDismissed) return false;
				delay = promptDelayFirst;
				return true;

			case PromptMode.Always:
				delay = promptDelayFirst;
				return true;

			case PromptMode.TieredDelay:
			default:
				delay = hasEverDismissed ? promptDelaySubsequent : promptDelayFirst;
				return true;
		}
	}

	/// <summary>
	/// Wait, fade in, then pulse forever (until cancelled by Dismiss).
	///
	/// Why one coroutine instead of three: the lifecycle is a single timeline.
	/// Splitting into separate coroutines would mean tracking three handles
	/// for cancellation. One handle, one cancellation point.
	/// </summary>
	private IEnumerator PromptAnimCycle(float delay)
	{
		// Phase 1: wait. During this phase the prompt is inactive and invisible.
		yield return new WaitForSeconds(delay);

		// Phase 2: fade in. Activate the GameObject and ramp alpha 0 -> 1.
		// If no CanvasGroup is wired, fall back to instant pop -- still
		// functional, just less polished. (Wire up the CanvasGroup when you
		// have a moment; it's a 30-second prefab change.)
		dismissPrompt.SetActive(true);

		if (dismissPromptCanvasGroup != null)
		{
			float t = 0f;
			while (t < promptFadeDuration)
			{
				t += Time.deltaTime;
				dismissPromptCanvasGroup.alpha = Mathf.Clamp01(t / promptFadeDuration);
				yield return null;
			}
			dismissPromptCanvasGroup.alpha = 1f;
		}

		// Phase 3: pulse forever. Sin wave between min alpha and 1.0. Only
		// runs if we have a CanvasGroup -- otherwise the prompt sits at full
		// alpha (which is fine, just not animated).
		if (dismissPromptCanvasGroup != null)
		{
			float pulseT = 0f;
			while (true)
			{
				pulseT += Time.deltaTime;
				// 0.5 + 0.5*sin maps [-1, 1] -> [0, 1]; we then map [0, 1] -> [min, 1]
				float wave01 = 0.5f + 0.5f * Mathf.Sin(pulseT * 2f * Mathf.PI / promptPulsePeriod);
				dismissPromptCanvasGroup.alpha = Mathf.Lerp(promptPulseMinAlpha, 1f, wave01);
				yield return null;
			}
		}
	}

	private void PlayGrunt(SpeakerConfig config, float loudness = 1f)
	{
		if (config == null) return;
		if (config.gruntClips == null || config.gruntClips.Length == 0) return;

		AudioClip clip = config.gruntClips[Random.Range(0, config.gruntClips.Length)];
		if (clip == null) return;

		float pitch = Random.Range(config.gruntPitchRange.x, config.gruntPitchRange.y);

		if (config.audioSourceOverride != null)
		{
			// Diegetic route: world-positioned source handles spatial attenuation.
			config.audioSourceOverride.pitch = pitch;
			config.audioSourceOverride.PlayOneShot(clip, config.gruntVolume * loudness);
		}
		else
		{
			// Default route: AudioManager's 2D channel.
			if (AudioManager.Instance == null) return;
			AudioManager.Instance.PlaySFX(clip, config.gruntVolume * loudness, pitch);
		}
	}

	void LateUpdate()
	{
		// Clear the dismiss flag at end of frame. By LateUpdate of the dismiss
		// frame, all other Update() callers have had a chance to see it.
		wasJustDismissed = false;

		// Track the active panel(s) to a world position if one is set. Runs in
		// LateUpdate so any camera movement this frame is already applied.
		// The L6 camera is fixed, so this is essentially constant — but doing
		// it every frame is cheap and means we don't have to special-case
		// future levels that move the camera. Background and blocking pipelines
		// each get their own anchor tracking so a guard background mutter can
		// be world-anchored to the hallway while a Cassie blocking mutter sits
		// center-screen.
		Camera cam = anchorCamera != null ? anchorCamera : Camera.main;
		if (cam == null) return;

		TrackPanelToAnchor(activeRoot, activeWorldAnchor, cam, activeLineSize, bubbleEdgeMargin);
		// Day 263: a trailing line's margin shrinks with it, so it goes out at the edge he left by.
		TrackPanelToAnchor(backgroundActiveRoot, backgroundActiveWorldAnchor, cam, backgroundLineSize,
			trailing ? bubbleEdgeMargin * trailScale : bubbleEdgeMargin);
	}

	/// <summary>
	/// Day 216: how big the whole line will be once typed out (wrapped to the panel's
	/// width), in the panel's own units. Measured once per line so the clamp doesn't
	/// creep while the letters come in.
	/// </summary>
	private static Vector2 LineSize(GameObject root, TMP_Text text, string content)
	{
		RectTransform rt = root != null ? root.transform as RectTransform : null;
		if (rt == null || text == null || string.IsNullOrEmpty(content)) return Vector2.zero;
		float maxW = rt.rect.width;
		if (maxW <= 0f) return Vector2.zero;
		Vector2 p = text.GetPreferredValues(content, maxW, 0f);
		return new Vector2(Mathf.Min(p.x, maxW), p.y);
	}

	private static float ClampInside(float v, float min, float max) =>
		min > max ? (min + max) * 0.5f : Mathf.Clamp(v, min, max);

	/// <summary>
	/// Project a world anchor to screen space and apply to the panel's
	/// RectTransform. No-op if anchor or root is null. Assumes an Overlay
	/// canvas (direct screen-coord assignment); Camera/World canvas would
	/// need a conversion. L6 uses Overlay.
	/// </summary>
	private void TrackPanelToAnchor(GameObject root, Transform anchor, Camera cam, Vector2 lineSize, float margin)
	{
		if (anchor == null || root == null) return;
		RectTransform rt = root.transform as RectTransform;
		if (rt == null) return;
		Vector3 sp = cam.WorldToScreenPoint(anchor.position);
		if (bubbleMode)
		{
			// Behind the camera the projection is mirrored. Un-mirror it and send the
			// text to the edge on his side, so an offscreen speaker still reads. (Day 216;
			// it used to hold its last position, which could be off screen.)
			if (sp.z < 0f)
			{
				sp.x = (Screen.width - sp.x) < Screen.width * 0.5f ? float.MinValue : float.MaxValue;
				sp.y = Screen.height - sp.y;
			}

			// Day 216: keep the WHOLE line on screen, not just the point it hangs from.
			// Floating text is centred on the anchor and stacks upward from it, so the
			// old point clamp let most of a line run past the edge.
			Vector2 size = floatingText && lineSize.x > 0f ? lineSize : rt.rect.size;
			Vector3 scale = rt.lossyScale;
			float left = size.x * rt.pivot.x * scale.x;
			float right = size.x * (1f - rt.pivot.x) * scale.x;
			float down = size.y * rt.pivot.y * scale.y;
			float up = size.y * (1f - rt.pivot.y) * scale.y;
			float m = margin;
			sp.x = ClampInside(sp.x, m + left, Screen.width - m - right);
			sp.y = ClampInside(sp.y, m + down, Screen.height - m - up);
		}
		rt.position = sp;
	}

	/// <summary>
	/// byPlayer false = a bubble ending itself (Day 210). It still pulses
	/// WasJustDismissed (sequencers wait on it), but doesn't count as the player
	/// learning the dismiss key, and doesn't make the next line wait for a key release.
	/// </summary>
	private void Dismiss(bool byPlayer = true)
	{
		isWaitingForDismiss = false;
		wasJustDismissed = true;
		if (byPlayer) hasEverDismissed = true; // teach-mode is over for the rest of the session.

		// Cancel the prompt animation if it's still running (either still in
		// the delay phase, mid-fade, or pulsing). Without this, a fast dismiss
		// would leave the coroutine running until it next yields and noticed
		// the GameObject was inactive.
		if (promptAnimCoroutine != null)
		{
			StopCoroutine(promptAnimCoroutine);
			promptAnimCoroutine = null;
		}

		if (mutterRoot != null) mutterRoot.SetActive(false);
		if (dismissPrompt != null) dismissPrompt.SetActive(false);
		if (dismissPromptCanvasGroup != null) dismissPromptCanvasGroup.alpha = 0f;
		if (mutterText != null) mutterText.text = "";

		// Hide whichever root we actually showed (default or override), and
		// clear its paired text. activeWorldAnchor is also cleared so
		// LateUpdate stops trying to track a stale transform. The default
		// mutterRoot/mutterText are also hidden above for safety; one of these
		// pairs is redundant per dismiss but the cost is a no-op SetActive.
		if (activeRoot != null) activeRoot.SetActive(false);
		if (activeText != null) activeText.text = "";
		activeWorldAnchor = null;

		// Drain queue: if there's a mutter waiting, start it. Set the
		// release-required gate so the player has to lift the dismiss key
		// before the next mutter accepts input. Without the gate, a held or
		// rapidly-tapped key could machine-gun through paired sequences.
		if (queuedMutters.Count > 0)
		{
			QueuedMutter next = queuedMutters.Dequeue();
			requireDismissKeyRelease = byPlayer;
			StartCoroutine(RevealCycle(next.Content, next.Speaker));
		}
	}
}
