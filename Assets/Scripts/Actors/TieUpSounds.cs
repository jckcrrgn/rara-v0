using System.Collections;
using UnityEngine;

/// <summary>
/// Day 265, Jack: "we need sfx to communicate that the guard is tying her up during the catch and fade-to-black.
/// I'm thinking rope sounds and a muffled (read: gagged) cry of feminine indignation. (Think "ow! Hey!" muffled by a
/// gag)"
///
/// So the picture goes and you hear it instead: rope hauled tight, her through the gag, another haul, two tugs on
/// the knot. GuardController starts it with the fade and he talks over it (Day 268). When the lights come back, the
/// rope he's added shines for a moment (BondRopes).
///
/// The cries are PLACEHOLDERS, bent out of two of her grunts. "ow! Hey!" is Jack's line and wants his recording:
/// put it in Assets/Resources/TieUp under a name that starts with "cry" and the PLACEHOLDER ones stop playing.
/// </summary>
[System.Serializable]
public class TieUpSounds
{
	[Range(0f, 1f)] public float ropeVolume = 0.9f;
	[Range(0f, 1f)] public float cryVolume = 1f;
	[Tooltip("Seconds into the fade before the first haul on the rope.")]
	public float startsAt = 0.1f;
	[Tooltip("Seconds after that, she cries out: the rope has just come up tight.")]
	public float criesAfter = 0.3f;
	[Tooltip("Empty = the ones in Resources/TieUp (haul..., cinch..., cry...). The cries go in order, one for each " +
		"catch.")]
	public AudioClip[] hauls, cinches, cries;

	/// <summary>There's something to play.</summary>
	public bool Ready => Of(hauls, "haul").Length > 0;

	/// <summary>All of it, about two and a half seconds. `before`: how often he'd caught her before this.</summary>
	public IEnumerator Play(int before)
	{
		AudioClip[] rope = Of(hauls, "haul"), knot = Of(cinches, "cinch"), her = Of(cries, "cry");
		int one = Random.Range(0, rope.Length);
		int another = (one + Random.Range(1, Mathf.Max(2, rope.Length))) % rope.Length;
		AudioClip cry = her.Length > 0 ? her[before % her.Length] : null;

		yield return new WaitForSeconds(startsAt);
		Sound(rope[one], ropeVolume);
		yield return new WaitForSeconds(criesAfter);
		Sound(cry, cryVolume);
		yield return new WaitForSeconds(cry != null ? Mathf.Max(0.3f, cry.length - 0.2f) : 0.3f);
		Sound(rope[another], ropeVolume);
		yield return new WaitForSeconds(0.5f);
		int tug = Random.Range(0, Mathf.Max(1, knot.Length));
		if (knot.Length > 0) Sound(knot[tug], ropeVolume);
		lastHaul = another;
		lastTug = tug;
		yield return new WaitForSeconds(0.65f);
	}

	int lastHaul, lastTug;

	/// <summary>Day 268: and when he's had his say, one more haul and one more tug, neither the last one again. Then the lights.</summary>
	public IEnumerator PlayOn()
	{
		AudioClip[] rope = Of(hauls, "haul"), knot = Of(cinches, "cinch");
		yield return new WaitForSeconds(0.25f);
		if (rope.Length > 0) Sound(rope[(lastHaul + 1) % rope.Length], ropeVolume);
		yield return new WaitForSeconds(0.8f);
		if (knot.Length > 0) Sound(knot[(lastTug + 1) % knot.Length], ropeVolume);
		yield return new WaitForSeconds(0.65f);
	}

	static void Sound(AudioClip clip, float volume)
	{
		if (clip != null && AudioManager.Instance != null) AudioManager.Instance.PlaySFX(clip, volume);
	}

	static AudioClip[] Of(AudioClip[] mine, string kind) =>
		mine != null && mine.Length > 0 ? mine : StandIn.Clips("TieUp", kind);
}
