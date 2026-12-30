using UnityEngine;

public class AudioManager : MonoBehaviour
{
	public static AudioManager Instance { get; private set; }

	[Header("Pool")]
	[SerializeField] private int poolSize = 6;
	[SerializeField] private AudioSource sourcePrefab; // optional — leave null to auto-create

	private AudioSource[] pool;

	void Awake()
	{
		if (Instance != null && Instance != this)
		{
			Destroy(gameObject);
			return;
		}
		Instance = this;
		DontDestroyOnLoad(gameObject);

		pool = new AudioSource[poolSize];
		for (int i = 0; i < poolSize; i++) pool[i] = MakeSource(i);
	}

	private AudioSource MakeSource(int i)
	{
		GameObject go = new GameObject($"SFXSource_{i}");
		go.transform.SetParent(transform);
		AudioSource src = go.AddComponent<AudioSource>();
		src.playOnAwake = false;
		src.spatialBlend = 0f; // 2D by default; override per-call if you want positional later
		return src;
	}

	// Day 265: one that's free, or one more. They used to be taken in turn whether they were done or not, so with
	// her creaking away the sound of the guard coming was cut off partway through.
	private AudioSource FreeSource()
	{
		foreach (AudioSource src in pool)
			if (!src.isPlaying) return src;
		if (pool.Length < maxSources)
		{
			System.Array.Resize(ref pool, pool.Length + 1);
			return pool[pool.Length - 1] = MakeSource(pool.Length - 1);
		}
		// That many at once: the one with the least left to play.
		AudioSource least = pool[0];
		float left = float.MaxValue;
		foreach (AudioSource src in pool)
		{
			float l = src.clip != null ? (src.clip.length - src.time) / Mathf.Max(0.1f, Mathf.Abs(src.pitch)) : 0f;
			if (l < left) { left = l; least = src; }
		}
		return least;
	}
	private const int maxSources = 16;

	/// <param name="pan">Day 265: -1 left, 1 right, 0 (as it always was) the middle.</param>
	public void PlaySFX(AudioClip clip, float volume = 1f, float pitch = 1f, float pan = 0f)
	{
		if (clip == null) return;

		AudioSource src = FreeSource();
		src.clip = clip;
		src.volume = volume;
		src.pitch = pitch;
		src.panStereo = pan;
		src.Play();
	}
}