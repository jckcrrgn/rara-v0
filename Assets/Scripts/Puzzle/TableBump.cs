using System.Collections;
using UnityEngine;

/// <summary>
/// Day 252 (slice 2, step 3): she knocks the lamp off by bumping the table.
///
/// Each hop into the table is a loud thud (noise, like a hop but more) and the lamp
/// walks one step toward the table's open side. The last bump topples it off that edge;
/// the floor does the rest (LampSmashTrigger smashes it on impact, the crash brings him).
///
/// OPEN SIDE: worked out once at Start. From the table's centre, each of its four edges
/// looks out across the floor; the edge with the most clear floor wins. That's the room,
/// not the wall, so the glass lands where she can tip to it.
///
/// WHY SCRIPTED STEPS, NOT PHYSICS: a static table doesn't move when she hits it, so the
/// lamp would never feel the bump. Friction-driven sliding is also hard to tune to "three
/// bumps". So each bump slides the lamp a fixed step with a wobble (kinematic for the
/// step), and only the final topple is handed back to physics.
///
/// SETUP: add to the Table (the object with the BoxCollider she hits). Lamp is found
/// automatically (the LampSmashTrigger in the scene) unless one is assigned.
/// Day 256: the table has legs. The Table's own BoxCollider is just the tabletop slab
/// (its footprint is the lamp's walk; its top is where the lamp sits), so she still
/// bumps it at hop height. Legs and the TableEdge post are child colliders.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class TableBump : MonoBehaviour
{
	[Tooltip("The lamp's Rigidbody. Empty = the scene's LampSmashTrigger.")]
	[SerializeField] private Rigidbody lamp;

	[Tooltip("Bumps to get the lamp off the table. The last one topples it.")]
	[SerializeField] private int bumpsToTopple = 3;

	[Tooltip("Slowest hit (m/s) that counts as a bump. Watch the console log to tune.")]
	[SerializeField] private float minBumpSpeed = 0.8f;

	[Tooltip("One bump per this many seconds: a hop makes several contacts.")]
	[SerializeField] private float bumpCooldown = 0.5f;

	[Tooltip("Noise per bump. A hop is 0.12; two bumps make him call out (0.3).")]
	[SerializeField] private float bumpNoise = 0.15f;

	[Tooltip("Thud on each bump (optional).")]
	[SerializeField] private AudioClip bumpClip;
	[SerializeField] private float bumpVolume = 0.8f;

	[Tooltip("Lamp rattle on each step (optional; the bump clip covers it if empty).")]
	[SerializeField] private AudioClip rattleClip;
	[SerializeField] private float rattleVolume = 0.6f;

	[Tooltip("Seconds each step takes.")]
	[SerializeField] private float stepSeconds = 0.18f;

	[Tooltip("Degrees the lamp rocks during a step.")]
	[SerializeField] private float wobbleDegrees = 8f;

	[Tooltip("Push off the edge on the last bump (m/s, outward).")]
	[SerializeField] private float toppleSpeed = 0.9f;

	private BoxCollider box;
	private Vector3 openDir;          // world, flat: toward the room
	private float edgeFromCentre;     // metres from table centre to that edge
	private int bumps;
	private Vector3 lampHomePos;      // Day 254: where he puts it back if he catches her at it
	private Quaternion lampHomeRot;
	private bool lampHomeKinematic;
	private float lastBumpAt = -10f;
	private bool stepping;

	void Start()
	{
		box = GetComponent<BoxCollider>();
		if (lamp == null)
		{
			LampSmashTrigger l = FindAnyObjectByType<LampSmashTrigger>();
			if (l != null) lamp = l.GetComponent<Rigidbody>();
		}
		if (lamp != null)
		{
			lampHomePos = lamp.position;
			lampHomeRot = lamp.rotation;
			lampHomeKinematic = lamp.isKinematic;
		}
		FindOpenSide();
	}

	void FindOpenSide()
	{
		Vector3 half = Vector3.Scale(box.size * 0.5f, transform.lossyScale);
		Vector3 centre = transform.TransformPoint(box.center);
		float lookHeight = centre.y + half.y - 0.4f;   // below the top, above the floor

		Vector3[] dirs = { transform.right, -transform.right, transform.forward, -transform.forward };
		float[] halves = { half.x, half.x, half.z, half.z };
		float best = -1f;
		for (int i = 0; i < 4; i++)
		{
			Vector3 d = Vector3.ProjectOnPlane(dirs[i], Vector3.up).normalized;
			// Day 258: cast from the centre, not the edge. A table flush against a wall put the
			// edge start inside the wall, a ray never sees a collider it starts in, so the wall
			// side read as 4 m of open floor and the lamp walked off the back. Our own legs are
			// skipped in ClearDistance, so starting inside the table is safe.
			Vector3 from = new Vector3(centre.x, lookHeight, centre.z);
			float clear = Mathf.Max(0f, ClearDistance(from, d, 4f + halves[i]) - halves[i]);
			if (clear > best) { best = clear; openDir = d; edgeFromCentre = halves[i]; }
		}
		Debug.Log($"[TableBump] Open side {openDir} ({best:F1} m clear). Lamp: {(lamp != null ? lamp.name : "NONE")}.");
	}

	float ClearDistance(Vector3 from, Vector3 dir, float max)
	{
		float nearest = max;
		foreach (RaycastHit h in Physics.RaycastAll(from, dir, max, ~0, QueryTriggerInteraction.Ignore))
		{
			if (h.collider.transform.IsChildOf(transform)) continue;
			if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
			if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;   // loose props
			if (h.distance < nearest) nearest = h.distance;
		}
		return nearest;
	}

	void OnCollisionEnter(Collision collision)
	{
		PlayerController player = collision.gameObject.GetComponentInParent<PlayerController>();
		if (player == null) return;
		if (Time.time - lastBumpAt < bumpCooldown) return;

		float speed = collision.relativeVelocity.magnitude;
		if (speed < minBumpSpeed)
		{
			Debug.Log($"[TableBump] Too soft: {speed:F2} m/s (bump at {minBumpSpeed}).");
			return;
		}
		lastBumpAt = Time.time;

		if (player.Struggle != null) player.Struggle.AddNoise(bumpNoise);
		if (AudioManager.Instance != null && bumpClip != null)
			AudioManager.Instance.PlaySFX(bumpClip, bumpVolume, Random.Range(0.92f, 1.05f));

		if (lamp == null || !lamp.gameObject.activeInHierarchy || stepping) return;
		if (!OnTable(lamp.position)) return;   // already gone

		bumps++;
		bool topple = bumps >= bumpsToTopple;
		Debug.Log($"[TableBump] Bump {bumps}/{bumpsToTopple} at {speed:F2} m/s.");
		StartCoroutine(Step(topple));

		// Day 254: if he's watching, going for the lamp is an escape attempt.
		if (GuardController.Instance != null) GuardController.Instance.OnTableBump(this, topple);
	}

	/// <summary>Day 254: he caught her at it. The lamp goes back to where it started and her
	/// bumps start over. Called under the catch fade.</summary>
	public void ResetLamp()
	{
		if (lamp == null || !lamp.gameObject.activeInHierarchy) return;
		StopAllCoroutines();
		stepping = false;
		bumps = 0;
		lamp.isKinematic = true;
		lamp.transform.SetPositionAndRotation(lampHomePos, lampHomeRot);
		lamp.position = lampHomePos;
		lamp.rotation = lampHomeRot;
		Physics.SyncTransforms();
		lamp.isKinematic = lampHomeKinematic;
		if (!lamp.isKinematic)
		{
			lamp.linearVelocity = Vector3.zero;
			lamp.angularVelocity = Vector3.zero;
		}
		Debug.Log("[TableBump] He set the lamp back in the middle. Bumps start over.");
	}

	bool OnTable(Vector3 p)
	{
		Vector3 local = transform.InverseTransformPoint(p) - box.center;
		return Mathf.Abs(local.x) <= box.size.x * 0.5f && Mathf.Abs(local.z) <= box.size.z * 0.5f
			&& p.y > transform.TransformPoint(box.center).y;
	}

	IEnumerator Step(bool topple)
	{
		stepping = true;
		Vector3 centre = transform.TransformPoint(box.center);
		Vector3 start = lamp.position;
		float along = Vector3.Dot(start - centre, openDir);
		Collider lampCol = lamp.GetComponent<Collider>();
		float lampHalf = lampCol != null ? Mathf.Max(lampCol.bounds.extents.x, lampCol.bounds.extents.z) : 0.15f;
		float lastStop = edgeFromCentre - lampHalf;   // teetering: its side flush with the lip
		// Not the last bump: walk evenly so the bump before the last leaves it at the lip.
		// Last bump: its centre goes just past the edge, so its own weight takes it over.
		int left = Mathf.Max(1, bumpsToTopple - bumps);
		float stepLen = topple ? Mathf.Max(0f, edgeFromCentre + 0.03f - along)
			: Mathf.Max(0f, (lastStop - along) / left);
		Vector3 end = start + openDir * stepLen;

		if (AudioManager.Instance != null && rattleClip != null)
			AudioManager.Instance.PlaySFX(rattleClip, rattleVolume, Random.Range(0.95f, 1.08f));

		Quaternion rest = lamp.rotation;
		Vector3 tiltAxis = Vector3.Cross(Vector3.up, openDir);
		bool wasKinematic = lamp.isKinematic;
		lamp.isKinematic = true;
		for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, stepSeconds))
		{
			float wob = Mathf.Sin(t * Mathf.PI * 2f) * wobbleDegrees * (1f - t);
			lamp.MovePosition(Vector3.Lerp(start, end, t));
			lamp.MoveRotation(Quaternion.AngleAxis(wob, tiltAxis) * rest);
			yield return null;
		}
		lamp.MovePosition(end);
		lamp.MoveRotation(rest);
		yield return new WaitForFixedUpdate();
		lamp.isKinematic = wasKinematic;

		if (topple)
		{
			// Over the lip: tip it outward and let it fall. LampSmashTrigger takes the landing.
			// She usually bumps from the open side, so she's where it falls: it falls past her
			// chair rather than coming to rest against it unbroken.
			PlayerController her = FindAnyObjectByType<PlayerController>();
			if (her != null && lampCol != null)
				foreach (Collider c in her.GetComponentsInChildren<Collider>())
					Physics.IgnoreCollision(lampCol, c, true);
			lamp.linearVelocity = openDir * toppleSpeed;
			lamp.AddTorque(tiltAxis * 2f, ForceMode.VelocityChange);
			Debug.Log("[TableBump] Lamp toppled off the open side.");
		}
		stepping = false;
	}
}
