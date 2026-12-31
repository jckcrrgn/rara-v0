using UnityEngine;

/// <summary>
/// Day 265, Jack: "we should add a door sound when he enters and leaves."
///
/// It's shut while he's out. It opens just before he's through it, and that's her last chance (Day 266, Jack): from
/// here he can hear her, and in 2.7 seconds he can see her. Up to 4.2 if he stops in the doorway to listen, 2.1 if he's
/// heard something and he's in a hurry. It stays open while he's in the room. He pulls it to behind him, and that means
/// he's gone. After a catch he goes in the dark, so it shuts as the lights come back.
///
/// Shut, his steps come through it muffled. Open, they're clear (GuardSteps).
///
/// GuardController owns it and says every frame which it should be. The camera never gets as far as the door, so it's
/// a sound and nothing else. The clips are stand-ins.
/// </summary>
[System.Serializable]
public class GuardDoor
{
	[Range(0f, 1f)] public float opensVolume = 0.6f;
	[Range(0f, 1f)] public float shutsVolume = 0.6f;
	[Tooltip("He's heard something: he comes through it this much quicker, and louder.")]
	public float inAHurry = 1.15f;
	[Tooltip("Seconds into the open... clips that it comes away from the frame. His steps are clear from then on.")]
	public float ajarAt = 0.3f;
	[Tooltip("Seconds into the shut... clips that it hits the frame. His steps are muffled from then on.")]
	public float bangsAt = 0.45f;
	[Tooltip("Empty = the ones in Resources/GuardDoor (open... and shut...).")]
	public AudioClip[] opens, shuts;

	/// <summary>He's opened it, and he hasn't shut it again.</summary>
	public bool IsOpen { get; private set; }

	/// <summary>It's shut, with him on the other side.</summary>
	public bool Between(float now) => IsOpen ? now < _moved + ajarAt : now >= _moved + bangsAt;

	float _moved = -10f;
	int _lastOpen = -1, _lastShut = -1;
	AudioClip[] _loaded;

	/// <param name="hurried">He's heard something.</param>
	/// <param name="at">Where it is, for the side it's heard from.</param>
	public void Set(bool open, bool hurried, Vector3 at, float now)
	{
		if (open == IsOpen) return;
		IsOpen = open;
		_moved = now;
		AudioClip clip = Pick(open);
		if (clip == null || AudioManager.Instance == null) return;
		float rush = open && hurried ? inAHurry : 1f;
		float volume = Mathf.Clamp01((open ? opensVolume : shutsVolume) * rush * rush);
		AudioManager.Instance.PlaySFX(clip, volume, rush * Random.Range(0.97f, 1.03f), GuardSteps.Side(at));
	}

	/// <summary>One of them, and not the same as last time.</summary>
	AudioClip Pick(bool open)
	{
		AudioClip[] all = open ? opens : shuts;
		if (all == null || all.Length == 0)
		{
			_loaded ??= Resources.LoadAll<AudioClip>("GuardDoor");
			all = System.Array.FindAll(_loaded, c => c.name.StartsWith(open ? "open" : "shut"));
		}
		if (all.Length == 0) return null;
		int last = open ? _lastOpen : _lastShut;
		int i = Random.Range(0, all.Length);
		if (i == last) i = (i + Random.Range(1, Mathf.Max(2, all.Length))) % all.Length;
		if (open) _lastOpen = i; else _lastShut = i;
		return all[i];
	}
}
