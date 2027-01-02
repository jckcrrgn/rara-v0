using UnityEngine;

/// <summary>
/// Detects the lamp smashing — i.e. the lamp's Rigidbody striking another
/// collider with enough relative velocity to count as a "shatter" — and:
///   1. Starts the L6 soft timer (idempotent, "first occurrence wins")
///   2. Spawns LampShard fragments (scene-rooted, persist across attempts)
///   3. Disappears the lamp body itself
///
/// WHY VELOCITY-GATED
/// ------------------
/// The lamp lives on the nightstand and will register collisions constantly
/// during normal play: nightstand jostle nudges the lamp a millimeter, the
/// lamp wiggles against its resting collider, etc. Without a velocity gate,
/// every micro-collision would trigger the smash and break the "loud event"
/// premise of §6.
///
/// IDEMPOTENT BY TWO PATHS
/// -----------------------
/// 1. Local: `hasSmashed` short-circuits after the first qualifying impact,
///    so this component never fires twice in a level lifetime.
/// 2. System: LevelTimer.StartTimer is itself idempotent — if the chair tip
///    fired first, our call is a silent no-op. This is the "first occurrence
///    wins" mechanic from §6, defense in depth.
///
/// PLACEMENT
/// ---------
/// Attach to the same GameObject as the lamp's Rigidbody + Collider. Needs
/// physical collision to fire — `OnCollisionEnter`, not trigger. Lamp should
/// be a non-kinematic Rigidbody so jostle-and-fall works.
///
/// SHARD SPAWN PATTERN
/// -------------------
/// Mirrors ChairRestraint.SpawnChairShards — same prefab+count+scatter+impulse
/// fields, same scene-root parenting (so shards persist across failure-loop
/// attempts per §7), same per-axis scale randomization for broken-glass variety.
/// Lamp shards subclass BladeTool (3-Struggle cut), not PointTool (5-Struggle
/// cut), making them the fastest cut in the level — paid for with the loudest
/// trigger and longest floor-crawl.
///
/// SHARD FLOOR SEATING
/// -------------------
/// Shards are seated on the floor via a downward raycast, NOT by a blind Y
/// offset from the smash point. The smash fires on impact, and that impact can
/// happen at floor level (the lamp topples and the qualifying hit is against
/// the floor, not the nightstand). A blind negative Y offset from a low smash
/// point spawns shards BELOW the floor collider, where they land on the wrong
/// side and fall into the void. Raycasting down against the ground layer and
/// seating each shard a small clearance above the hit guarantees shards always
/// spawn on top of the floor, regardless of how high or low the smash occurred.
/// Shard Rigidbodies are also set to Continuous Speculative collision detection
/// so a small, fast fragment can't tunnel a thin floor on its first bounce.
///
/// LAMP DISAPPEARS POST-SMASH
/// --------------------------
/// Per design call: the lamp body is consumed into shards. Cleaner visually
/// than a smashed-lamp prop sitting next to the shards, and removes any
/// ambiguity about whether the lamp can still be jostled/kicked further.
/// Disabling the GameObject also prevents further OnCollisionEnter fires,
/// matching the hasSmashed local guard.
///
/// OPTIONAL SFX
/// ------------
/// `smashClip` is the glass-break sound; routed through AudioManager 2D
/// channel so it reads as a Cassie-perspective event, not diegetic-spatial.
/// The guard mutter at the 50% threshold is the diegetic counterpart.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class LampSmashTrigger : MonoBehaviour
{
	[Header("Smash Detection")]
	[Tooltip("Minimum relative velocity (m/s) at impact to count as a smash. " +
		"Below this, the collision is treated as a jostle and ignored. " +
		"Tune in playtest — first guess 2.5 covers a fall from nightstand " +
		"height under normal gravity without false-firing on bumps.")]
	[SerializeField] private float smashVelocityThreshold = 2.5f;

	[Header("Shard Spawn")]
	[Tooltip("Prefab to instantiate on smash. Should have a LampShard component " +
		"(BladeTool subclass), a collider, and a Rigidbody for tumble-on-spawn. " +
		"Leave null on levels where you want a smash event without shards, " +
		"e.g. cinematic-only lamp smash; warning logs if shards were expected.")]
	[SerializeField] private GameObject lampShardPrefab;

	[Tooltip("Number of shards to spawn on smash. 3 is the L6 default — enough " +
		"that the player has shard supply across multiple failed attempts " +
		"(shards persist per §7) without flooding the floor.")]
	[SerializeField] private int shardCount = 3;

	[Tooltip("Horizontal scatter radius for spawned shards, in world units. " +
		"Each shard's XZ position is offset by a random unit-circle vector " +
		"scaled by this radius from the smash point. Keeps shards from " +
		"stacking inside one another at the impact point.")]
	[SerializeField] private float shardScatterRadius = 0.4f;

	[Tooltip("Small upward impulse applied to each shard at spawn. Gives a " +
		"brief tumble for visual life and lets the physics engine resolve any " +
		"initial collider overlap. Too high and shards fling across the room; " +
		"1.0-2.0 is the sweet spot.")]
	[SerializeField] private float shardSpawnImpulse = 1.5f;

	[Tooltip("Scale randomization range applied to each spawned shard. Each " +
		"axis is independently scaled by a value in this range, so shards " +
		"differ in proportion (thin/long shards vs squat ones) as well as " +
		"overall size. Identical shards read as 'three copies'; varied " +
		"shards read as 'pieces of one broken thing.'")]
	[SerializeField] private Vector2 shardScaleRange = new Vector2(0.6f, 1.4f);

	[Header("Shard Floor Seating")]
	[Tooltip("Layers treated as floor for shard seating. Leave at 0/Nothing to " +
		"auto-resolve to the \"Ground\" layer in Awake (same pattern as " +
		"ChairTipMarker, so a 0 mask doesn't silently mean 'hit everything'). " +
		"Each shard raycasts down against this to find the floor to rest on.")]
	[SerializeField] private LayerMask groundLayer;

	[Tooltip("How high above the scatter point the seating raycast starts, in " +
		"world units. Must exceed the largest gap between a possible smash " +
		"height and the floor; 2.0 covers a nightstand-height smash comfortably.")]
	[SerializeField] private float shardRaycastHeight = 2.0f;

	[Tooltip("How far above the detected floor each shard spawns. Small positive " +
		"value so shards rest on the floor without spawning inside it. Replaces " +
		"the old blind shardSpawnYOffset, which could drop shards BELOW the floor " +
		"when the lamp smashed low — they'd land on the wrong side and fall away.")]
	[SerializeField] private float shardSpawnClearance = 0.05f;

	[Tooltip("Day 249: a shard only lands where nothing but floor is within this radius " +
		"(walls, the table, the chair). Up to shardPlacementTries directions are tried, " +
		"widening the scatter each time; the open floor wins.")]
	[SerializeField] private float shardOpenRadius = 0.15f;

	[Tooltip("Day 249: how many scatter directions to try per shard before settling for " +
		"the last one.")]
	[SerializeField] private int shardPlacementTries = 12;

	[Header("SFX (optional)")]
	[Tooltip("Glass-break sound, played once on smash. Routed through " +
		"AudioManager.PlaySFX (2D, non-diegetic) — the diegetic guard " +
		"response is the mutter at the 50% timer threshold, not this " +
		"clip. Leave empty if no clip wired yet.")]
	[SerializeField] private AudioClip smashClip;

	[Tooltip("Volume for the smash clip. Default 1.0.")]
	[SerializeField] private float smashVolume = 1.0f;

	[Tooltip("Day 252: noise the crash makes (BondStruggle scale; his inspect threshold is " +
		"0.6). 1 = he comes straight in, whatever he was doing offstage.")]
	[SerializeField] private float smashNoise = 1f;

	private bool hasSmashed;
	/// <summary>Day 254: the guard reads this to know there's glass on the floor.</summary>
	public bool HasSmashed => hasSmashed;

	void Awake()
	{
		// A 0 mask means "everything", which would let the seating ray hit the
		// player, props, or trigger volumes instead of the floor. Resolve to the
		// Ground layer explicitly — same convention as ChairTipMarker.
		if (groundLayer == 0)
			groundLayer = LayerMask.GetMask("Ground");
	}

	void OnCollisionEnter(Collision collision)
	{
		if (hasSmashed) return;
		if (collision.gameObject.GetComponent<BottleNeck>() != null) return;   // she only tossed it (Day 267)

		// relativeVelocity is the relative speed at the moment of impact;
		// magnitude collapses it to a scalar comparable against the threshold.
		// This is the standard Unity idiom for "how hard did this hit?"
		float impactSpeed = collision.relativeVelocity.magnitude;
		if (impactSpeed < smashVelocityThreshold) return;

		Smash();

		Debug.Log($"[LampSmashTrigger] Smash detected. Impact speed: " +
			$"{impactSpeed:F2} m/s (threshold {smashVelocityThreshold}).");
	}

	/// <summary>
	/// Execute the smash sequence: mark smashed, start timer, spawn shards,
	/// play SFX, disappear the lamp body. Extracted so the debug context menu
	/// can drive the same path as a real collision.
	/// </summary>
	private void Smash()
	{
		hasSmashed = true;

		if (LevelTimer.Instance != null)
		{
			LevelTimer.Instance.StartTimer();
		}
		else
		{
			Debug.LogWarning("[LampSmashTrigger] Smash detected but no " +
				"LevelTimer.Instance exists in this scene. Timer will not " +
				"start. This is fine for L1–L5 (no timer by design) but " +
				"means L6 is misconfigured if you see this in L6.");
		}

		if (lampShardPrefab != null)
		{
			SpawnLampShards(transform.position);
		}
		else
		{
			Debug.LogWarning("[LampSmashTrigger] Lamp smashed but no " +
				"lampShardPrefab is configured. Skipping shard spawn. The " +
				"loud/lamp-shard solve path requires shards — if this level " +
				"needs that path, wire the prefab.");
		}

		if (smashClip != null && AudioManager.Instance != null)
		{
			AudioManager.Instance.PlaySFX(smashClip, smashVolume, 1f);
		}

		// Day 252: the crash is her bait. Heard like any noise she makes, so it brings him in.
		BondStruggle her = FindAnyObjectByType<BondStruggle>();
		if (her != null && smashNoise > 0f) her.AddNoise(smashNoise);

		// Disappear the lamp. SetActive(false) prevents further collision
		// events, hides the visual, and stops the Rigidbody from interacting
		// with the world — all in one call. We don't Destroy it because we
		// don't need to: the object lives on the scene root, the failure
		// loop doesn't repopulate it (§7: smashed stays smashed), and
		// keeping it around (disabled) is harmless and would let us
		// re-enable for debugging without scene reload.
		gameObject.SetActive(false);
	}

	/// <summary>
	/// Spawn shardCount LampShards around the given world position. Each
	/// shard is scene-rooted (no parent) — same parenting rule as
	/// ChairRestraint.SpawnChairShards, for the same reason: scene root
	/// is the only parent that survives the failure loop intact (chair
	/// resets, lamp disappears, player moves).
	///
	/// Each shard is seated on the floor via a downward raycast rather than a
	/// blind Y offset from the (possibly low) smash point — see the class-level
	/// SHARD FLOOR SEATING note for why. Rigidbody is required on the prefab so
	/// the upward settle impulse works; it's also forced to Continuous
	/// Speculative collision detection so a small fast fragment can't tunnel a
	/// thin floor.
	/// </summary>
	private void SpawnLampShards(Vector3 originWorldPos)
	{
		PlayerController her = FindAnyObjectByType<PlayerController>();
		for (int i = 0; i < shardCount; i++)
		{
			// Radial-outward placement on the unit circle (not insideUnitCircle):
			// guarantees each shard lands AT shardScatterRadius from the smash
			// point, not somewhere between 0 and shardScatterRadius. Mirrors
			// ChairRestraint's choice — keeps shards from spawning stacked
			// inside one another at the exact impact point.
			// Day 249: try directions until the shard lands on open floor, widening the
			// scatter each try. Near a wall or inside the table's footprint, the old single
			// roll lost shards into furniture or wedged them against the wall.
			Vector3 scatterXZ = originWorldPos;
			for (int t = 0; t < Mathf.Max(1, shardPlacementTries); t++)
			{
				float r = shardScatterRadius * (1f + 0.25f * t);
				Vector2 offset2D = Random.insideUnitCircle.normalized * r;
				scatterXZ = originWorldPos + new Vector3(offset2D.x, 0f, offset2D.y);
				if (IsOpenFloor(scatterXZ)) break;
			}

			// Seat the shard on the floor instead of blindly offsetting down from
			// the smash height. The smash can occur low (lamp hits floor, not
			// nightstand); a negative Y offset then spawns the shard below the
			// floor collider, where it falls into the void. Raycast down to the
			// ground so the shard always spawns on top of the floor.
			Vector3 rayStart = scatterXZ + Vector3.up * shardRaycastHeight;
			Vector3 spawnPos;
			if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit floorHit,
				    shardRaycastHeight * 2f, groundLayer, QueryTriggerInteraction.Ignore))
			{
				spawnPos = floorHit.point + Vector3.up * shardSpawnClearance;
			}
			else
			{
				// No floor under the scatter point (shouldn't happen in a sealed
				// room). Fall back to the smash height + clearance — never below it.
				Debug.LogWarning($"[LampSmashTrigger] No ground found under shard " +
					$"scatter point {scatterXZ}. Check the floor is on the " +
					$"groundLayer. Falling back to smash-height spawn.");
				spawnPos = scatterXZ + Vector3.up * shardSpawnClearance;
			}

			// Random Y rotation only — shards look more natural lying flat in
			// varied orientations than tumbling with random pitch/roll baked in.
			Quaternion spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

			GameObject shard = Instantiate(lampShardPrefab, spawnPos, spawnRot);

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

			// Day 251: her chair passes over the glass. A shard under one edge held her
			// part-way over, stuck, in the middle of the room.
			Pickupable shardItem = shard.GetComponent<Pickupable>();
			if (shardItem != null) shardItem.LetPlayerPass(her);

			// Brief upward impulse for tumble + collider-overlap resolution.
			// Mostly vertical with a tiny horizontal component so they spread
			// a bit rather than landing perfectly atop their spawn point.
			Rigidbody shardRb = shard.GetComponent<Rigidbody>();
			if (shardRb != null)
			{
				// Speculative CCD: small, fast bodies are exactly what tunnel
				// thin floor colliders. Forcing it here means it can't be
				// forgotten on the prefab. (If you prefer, set it on the prefab
				// Rigidbody instead and drop this line — they're equivalent.)
				shardRb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

				Vector3 impulseDir = (Vector3.up + Random.insideUnitSphere * 0.3f).normalized;
				shardRb.AddForce(impulseDir * shardSpawnImpulse, ForceMode.Impulse);
			}
		}

		Debug.Log($"[LampSmashTrigger] Spawned {shardCount} lamp shards near " +
			$"{originWorldPos} (scatter {shardScatterRadius}, impulse {shardSpawnImpulse}, " +
			$"seated on groundLayer).");
	}

	// Day 249: floor under the point, and nothing but floor (or this lamp) around it.
	private bool IsOpenFloor(Vector3 xz)
	{
		Vector3 rayStart = xz + Vector3.up * shardRaycastHeight;
		if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit floorHit,
			    shardRaycastHeight * 2f, groundLayer, QueryTriggerInteraction.Ignore))
			return false;
		// Anything standing above the floor here (a wall, the table, a chair leg) blocks it.
		Vector3 c = floorHit.point + Vector3.up * (shardOpenRadius + 0.05f);
		foreach (Collider col in Physics.OverlapSphere(c, shardOpenRadius, ~groundLayer,
			         QueryTriggerInteraction.Ignore))
		{
			if (col.transform.IsChildOf(transform)) continue;
			return false;
		}
		// The floor under a tabletop is still floor: check the column above too, so shards
		// don't land under the table where she can't get to them.
		if (Physics.Raycast(floorHit.point + Vector3.up * 0.05f, Vector3.up, out RaycastHit above,
			    1.5f, ~groundLayer, QueryTriggerInteraction.Ignore)
			&& !above.collider.transform.IsChildOf(transform))
			return false;
		return true;
	}

	[ContextMenu("Debug: Force Smash")]
	private void DebugForceSmash()
	{
		if (hasSmashed)
		{
			Debug.Log("[LampSmashTrigger] Already smashed. Ignoring.");
			return;
		}
		Debug.Log("[LampSmashTrigger] Debug-forced smash.");
		Smash();
	}
}
