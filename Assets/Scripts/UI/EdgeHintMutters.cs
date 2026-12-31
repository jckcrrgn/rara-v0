using UnityEngine;

/// <summary>
/// Day 220: Cassie hints the room, she doesn't prompt it. Prompts teach controls; mutters
/// hint the table edge (GDD, Table edge, locked Nov 14). All three lines are Jack's.
///
///   Look-around line  after a few good barehand pulls on her wrists, while they're still bound:
///                     there's a faster way than this. Day 266, in place of "This could take a while..."
///   Edge line         the first time she's within a SharpEdge's reach (its interactionRange,
///                     facing any way) with her wrists still bound.
///   Edge pull line    Day 266: her first good pull against the edge. That's what the player just
///                     found out: the rope gave about four times what it does by hand.
///
/// Each is said once, as an ambient line (no pause, mid-struggle is fine), and never with him in the
/// room. The look-around line is a long one, so it waits until he's out in the hall and there's time
/// for it. A line that can't be said yet tries again on the next chance. Once she has seen the edge
/// she doesn't need telling to look round, and once she has used it she doesn't need either.
///
/// Lives next to BondStruggle on Cassie.
/// </summary>
[RequireComponent(typeof(BondStruggle))]
public class EdgeHintMutters : MonoBehaviour
{
	[Header("Look around")]
	[Tooltip("Line by Jack.")]
	[TextArea(1, 3)] [SerializeField] private string lookAroundLine =
		"There's gotta be something around here I can use to cut these ropes.";
	[Tooltip("Good barehand pulls on the wrists before the line. 8 ≈ 6 s of clean pulling " +
		"(beat 0.7 s), about a fifth of the way through the wrists barehand.")]
	[SerializeField] private int barehandHits = 8;

	[Header("Edge line")]
	[Tooltip("Fires inside the edge's own reach (SharpEdge interactionRange, 0.75 in VS_Demo). " +
		"Not wider: she starts ~0.9 m from the table edge, so a wider ring fires on load. Line by Jack.")]
	[TextArea(1, 3)] [SerializeField] private string edgeLine = "The table edge...";

	[Header("First good pull against the edge (Day 266)")]
	[Tooltip("Line by Jack. Empty = she says nothing.")]
	[TextArea(1, 3)] [SerializeField] private string edgePullLine = "Yes!";

	BondStruggle struggle;
	SharpEdge[] edges;
	int hits;
	bool lookDone, edgeDone, pullDone;

	void Start()
	{
		struggle = GetComponent<BondStruggle>();
		edges = FindObjectsByType<SharpEdge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		struggle.OnPullResolved += OnPull;
	}

	void OnDestroy()
	{
		if (struggle != null) struggle.OnPullResolved -= OnPull;
	}

	bool WristsBound => struggle.WristsIndex >= 0 && struggle.bonds[struggle.WristsIndex].Bound;

	void OnPull(BondStruggle.PullKind kind, bool toolEngaged)
	{
		if (kind != BondStruggle.PullKind.Hit || !WristsBound) return;
		if (toolEngaged && struggle.LastPullOnEdge && !pullDone)
			pullDone = string.IsNullOrEmpty(edgePullLine) || Say(edgePullLine, cutIn: true);
		if (struggle.Selected != struggle.WristsIndex) return;
		if (toolEngaged)
		{
			// She found it. No more hints.
			lookDone = edgeDone = true;
			return;
		}
		if (lookDone) return;
		hits++;
		if (hits >= barehandHits && HeIsOut && Say(lookAroundLine)) lookDone = true;
	}

	void Update()
	{
		if (edgeDone || edges == null || struggle == null) return;
		if (!WristsBound) { edgeDone = true; return; }
		foreach (var e in edges)
		{
			if (e == null || !e.gameObject.activeInHierarchy) continue;
			if (Vector3.Distance(transform.position, e.transform.position) > e.InteractionRange) continue;
			if (Say(edgeLine)) edgeDone = lookDone = true;
			return;
		}
	}

	static bool HeIsOut => GuardController.Instance == null
		|| GuardController.Instance.CurrentState == GuardController.GuardState.Offstage;

	/// <param name="cutIn">It answers something that has just happened: it takes over from an ambient line of hers.</param>
	static bool Say(string line, bool cutIn = false)
	{
		MutterSystem m = MutterSystem.Instance;
		if (string.IsNullOrEmpty(line) || m == null) return false;
		// Not to his face, and not over him.
		if (GuardController.Instance != null && GuardController.Instance.Attention > 0f) return false;
		if (m.AmbientFrom(MutterSystem.Speaker.Guard)) return false;
		return cutIn ? m.PlayAmbient(line, MutterSystem.Speaker.Cassie)
			: m.Play(line, MutterSystem.Speaker.Cassie, MutterSystem.MutterMode.Background);
	}
}
