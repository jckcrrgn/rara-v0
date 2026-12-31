using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Day 263 (Jack): he sweeps up the lamp glass. The broom and dustpan he brings, and his body
/// while he uses them.
///
/// THE BRIEF: he wants the glass gone and he thinks he's above this. ("Just watch the girl, they
/// said...") So it's short, heavy strokes from the shoulder, and he never bends further than he has to.
///
/// HOW: he's one unrigged mesh, twelve loose boxes. While he sweeps, a copy of his upright model
/// stands in for it and this moves the boxes: he bends at the waist, turns into each stroke and puts
/// his weight behind it, his right arm swings the broom, his left holds the pan. Walking, standing
/// and leaning in he's the model as it always was, with the two props in his hands.
///
/// When he needs both hands (her ropes) he stands the set on the floor, broom in the pan, and comes
/// back for it.
///
/// GuardController runs the show: where he stands, what he says, when he looks up. It calls Take and
/// PutAway, SetDown and PickUp, Plant (pan down, ready), and one stroke at a time. This draws it and
/// moves the glass ahead of the brush. Glass in the pan is gone for good (Jack): it leaves with him.
///
/// "His space" below: metres, from the floor between his feet, z the way he faces, x his right.
///
/// SETUP: on the Guard object (the GuardController's guardBody). Needs Read/Write on in
/// Guard_D133's import settings, or he sweeps without moving his arms. The props are built here.
/// </summary>
[DefaultExecutionOrder(50)]   // after GuardController has moved him
public class GuardBroom : MonoBehaviour
{
	[Header("Look")]
	[Tooltip("Colours, and the outlines too: where the lamp was is the dark end of the room, so out there " +
		"he's a line drawing and so is his broom.")]
	[SerializeField] private Color wood = new Color(0.66f, 0.46f, 0.27f);
	[SerializeField] private Color straw = new Color(0.90f, 0.74f, 0.40f);
	[SerializeField] private Color tin = new Color(0.62f, 0.67f, 0.73f);
	[Tooltip("Outline on the props (m). His own is 0.015, too heavy for a stick.")]
	[Range(0f, 0.02f)] [SerializeField] private float outline = 0.008f;

	[Header("One stroke")]
	[Tooltip("Seconds to swing the brush out past the glass.")]
	[SerializeField] private float reachSeconds = 0.36f;
	[Tooltip("Seconds to drag it back to the pan.")]
	[SerializeField] private float dragSeconds = 0.46f;
	[Tooltip("Seconds for the glass to slide into the pan.")]
	[SerializeField] private float flickSeconds = 0.16f;
	[Tooltip("How high the brush comes off the floor on the way out (m).")]
	[SerializeField] private float brushLift = 0.1f;

	[Header("His body")]
	[Tooltip("Bend at the waist with the brush at the pan / all the way out (deg).")]
	[SerializeField] private Vector2 bend = new Vector2(9f, 25f);
	[Tooltip("He turns his chest after the brush (deg per metre sideways, and the most he'll turn).")]
	[SerializeField] private Vector2 twist = new Vector2(30f, 18f);
	[Tooltip("His weight: hips back with the brush at the pan, forward with it all the way out (m).")]
	[SerializeField] private Vector2 weightShift = new Vector2(-0.025f, 0.055f);
	[Tooltip("His body starts each move this long before the brush does (s). He swings it, not the other way round.")]
	[SerializeField] private float bodyLead = 0.07f;
	[Tooltip("Seconds to get the pan down and start, or straighten up again.")]
	[SerializeField] private float plantSeconds = 0.4f;

	[Header("Sound (stand-ins until the SFX pass)")]
	[Tooltip("Empty = Resources/GuardBroom/sweep.")]
	[SerializeField] private AudioClip sweepClip;
	[Tooltip("Empty = Resources/GuardBroom/glass.")]
	[SerializeField] private AudioClip glassClip;
	[Range(0f, 1f)] [SerializeField] private float volume = 0.6f;

	// Sizes, in his space. Measured on Guard_D133, whose hands hang at 0.85 m.
	const float BroomLength = 1.36f, BrushWide = 0.36f, BrushDeep = 0.09f, BrushTall = 0.17f;
	const float GripFromFloor = 1.10f;       // where on the stick his hand is while he sweeps
	const float PanWide = 0.38f, PanDeep = 0.30f, PanTall = 0.09f;
	const float PanHandle = 0.772f;          // hinge to grip
	const float HandOut = 0.088f;            // hanging, he holds a stick against the outside of his hand
	static readonly Vector3 PanGrip = new Vector3(-0.17f, 0.78f, 0.31f);    // his left hand while he sweeps
	static readonly Vector3 PanHinge = new Vector3(-0.17f, 0.04f, 0.53f);   // the back of the pan, on the floor
	static readonly Vector3 ElbowOut = new Vector3(0.9f, 0.1f, -0.4f);      // which side his right hand works on
	static readonly Vector3 LeanHand = new Vector3(0f, -0.22f, -0.194f);    // his hands in Guard_D133_Lean, from hanging

	/// <summary>Where the glass goes in: the front edge of the pan, on the floor.</summary>
	static Vector3 Mouth => new Vector3(PanHinge.x, 0f, PanHinge.z + PanDeep);

	Transform holder, stick, pan, panHandle;
	Mesh bristles;
	readonly Vector3[] bristleV = new Vector3[24], bristleN = new Vector3[24];
	MeshFilter standing;
	GameObject leaning;
	Quaternion facing = Quaternion.identity;   // his space -> this object's space
	bool ready;

	readonly List<LampShard> inPan = new List<LampShard>();

	/// <summary>He has the broom with him.</summary>
	public bool Out { get; private set; }
	/// <summary>The pan's down and he's bent to it.</summary>
	public bool Planted => plant >= 1f;
	/// <summary>Upright again, both props hanging in his hands.</summary>
	public bool Upright => plant <= 0f;
	/// <summary>He has hold of it (not standing on the floor, or on its way there).</summary>
	public bool InHand => Out && !setDown && letGo <= 0f;

	bool wantPlant;
	float plant;          // 0 carrying .. 1 sweeping
	bool setDown;         // stood on the floor by itself
	float letGo;          // 0 in his hands .. 1 there
	Vector3 stoodAt;      // world
	Quaternion stoodRot;

	// -------------------------------------------------------------------------
	// Called by GuardController
	// -------------------------------------------------------------------------

	/// <param name="facingOffset">GuardController's: this object's rotation = his heading * facingOffset.</param>
	public void Setup(GameObject standingModel, GameObject leanModel, Quaternion facingOffset)
	{
		facing = Quaternion.Inverse(facingOffset);
		leaning = leanModel;
		standing = standingModel != null ? standingModel.GetComponentInChildren<MeshFilter>(true) : null;
		if (sweepClip == null) sweepClip = Resources.Load<AudioClip>("GuardBroom/sweep");
		if (glassClip == null) glassClip = Resources.Load<AudioClip>("GuardBroom/glass");
		ReadBody();
		ready = true;
	}

	/// <summary>He's fetched it. Off screen, so nobody sees it appear.</summary>
	public void Take()
	{
		if (!ready || Out) return;
		if (holder == null) Build();
		Out = true;
		wantPlant = setDown = false;
		plant = letGo = 0f;
		stroke = Stroke.None;
		brush = CarryBrush(false);
		holder.gameObject.SetActive(true);
		Draw(0f);
	}

	/// <summary>Out of the room with it, and with whatever's in the pan.</summary>
	public void PutAway()
	{
		Drop();
		foreach (LampShard s in inPan)
			if (s != null) { s.transform.SetParent(null, true); s.gameObject.SetActive(false); }
		inPan.Clear();
		Out = wantPlant = setDown = false;
		plant = letGo = 0f;
		if (holder != null) holder.gameObject.SetActive(false);
		ShowPosed(false);
	}

	/// <summary>Pan down and bend to it, or straighten up. Takes plantSeconds.</summary>
	public void Plant(bool down)
	{
		if (down && !wantPlant && plant <= 0f) brush = Mouth + new Vector3(0.02f, 0f, 0.1f);
		wantPlant = down;
	}

	/// <summary>Something pulled him off it (he's coming to check her). The glass he was
	/// moving stays on the floor where it got to. What's over the lip of the pan is in the pan.</summary>
	public void Drop()
	{
		foreach (Moving m in moving)
		{
			if (m.glass == null) continue;
			if (m.sliding) PutInPan(m.glass);
			else SetLoose(m.glass, true);
		}
		moving.Clear();
		stroke = Stroke.None;
		wantPlant = false;
	}

	/// <summary>He needs both hands: the set stands on the floor beside him, the broom in the pan.</summary>
	public void SetDown()
	{
		if (!Out || setDown) return;
		// His right, his left, or behind him: wherever nothing's in the way.
		Vector3 spot = mid + new Vector3(0.62f, 0f, 0f);
		foreach (Vector3 at in new[] { new Vector3(0.62f, 0f, 0f), new Vector3(-0.62f, 0f, 0f), new Vector3(0f, 0f, -0.55f) })
			if (!Physics.CheckSphere(ToWorld(mid + at + Vector3.up * 0.4f), 0.22f, ~0, QueryTriggerInteraction.Ignore)) { spot = mid + at; break; }
		stoodAt = ToWorld(spot);
		stoodRot = ToWorldRot;
		setDown = true;
	}

	/// <summary>Takes it up again. He has to be next to it: see StandingAt.</summary>
	public void PickUp() => setDown = false;

	/// <summary>Where he stood it, or false if it's in his hands.</summary>
	public bool StandingAt(out Vector3 at) { at = stoodAt; return Out && setDown; }

	/// <summary>All of these at once, under a fade: into the pan if he has it with him, else just gone.</summary>
	public void TakeAll(List<LampShard> glass)
	{
		foreach (LampShard s in glass)
		{
			if (!Out) { s.gameObject.SetActive(false); continue; }
			SetLoose(s, false);
			PutInPan(s);
		}
	}

	void PutInPan(LampShard s)
	{
		if (!inPan.Contains(s)) inPan.Add(s);
		s.transform.SetParent(pan, true);
		InPan(inPan.IndexOf(s), out Vector3 at, out Quaternion rot);
		s.transform.localPosition = at;
		s.transform.localRotation = rot;
	}

	/// <summary>Every piece of lamp glass on the floor. Not one in her hand (inactive) or in the pan.</summary>
	public void OnFloor(List<LampShard> into)
	{
		into.Clear();
		foreach (LampShard s in FindObjectsByType<LampShard>(FindObjectsSortMode.None))
			if (s.gameObject.activeInHierarchy && !inPan.Contains(s)) into.Add(s);
	}

	public void PlaySweep() => Play(sweepClip, 1f);
	public void PlayGlass() => Play(glassClip, 1f);

	void Play(AudioClip clip, float loud)
	{
		if (clip != null && AudioManager.Instance != null)
			AudioManager.Instance.PlaySFX(clip, volume * loud, Random.Range(0.92f, 1.08f));
	}

	// -------------------------------------------------------------------------
	// Where he stands to do it
	// -------------------------------------------------------------------------

	const float StandOff = 1.10f;        // from him to the piece he's going for
	const float ClearOfHer = 0.85f;      // his body and her chair both fit
	const float BrushClearOfHer = 0.45f; // and he doesn't sweep under her
	const float BodyRadius = 0.30f;

	Quaternion ToWorldRot => transform.rotation * facing;
	Vector3 ToWorld(Vector3 his) => transform.position + ToWorldRot * his;
	Vector3 ToHis(Vector3 world) => Quaternion.Inverse(ToWorldRot) * (world - transform.position);

	/// <summary>He can sweep this piece from where he's standing.</summary>
	public bool Reaches(Vector3 world)
	{
		Vector3 p = ToHis(world);
		return InReach(p.x, p.z);
	}

	static bool InReach(float x, float z) =>
		z > Mouth.z + 0.04f && z < 1.32f && Mathf.Abs(x - Mouth.x) < 0.5f;

	/// <summary>The next piece: one he can reach from here if there is one, else the nearest. Null = all done.</summary>
	/// <param name="not">Pieces he can't get at. He leaves those.</param>
	public LampShard Next(List<LampShard> glass, HashSet<LampShard> not)
	{
		LampShard best = null;
		float bestAt = float.MaxValue;
		foreach (LampShard s in glass)
		{
			if (not.Contains(s)) continue;
			float at = Flat(s.transform.position - transform.position).magnitude;
			if (!Reaches(s.transform.position)) at += 100f;
			if (at < bestAt) { bestAt = at; best = s; }
		}
		return best;
	}

	/// <summary>
	/// Where to stand for a piece, and which way to face. Clear of her and the furniture, not far
	/// to walk, with more of the glass in front of him, facing the camera if he can, and not between
	/// it and her: the player needs to see them both. False if there's nowhere to do it from.
	/// </summary>
	public bool StandFor(LampShard target, List<LampShard> glass, Transform her, Collider mine, Vector3 cameraForward,
		out Vector3 stand, out Vector3 look)
	{
		Vector3 at = Flat(target.transform.position), herAt = Flat(her.position);
		Vector3 cam = Flat(cameraForward).normalized, camSide = Vector3.Cross(Vector3.up, cam);
		stand = transform.position;
		look = Flat(at - stand).normalized;
		float best = float.MaxValue;
		for (int i = 0; i < 24; i++)
		{
			Vector3 dir = Quaternion.AngleAxis(i * 15f, Vector3.up) * Vector3.forward;   // the way he'd face
			Vector3 side = Vector3.Cross(Vector3.up, dir);
			for (int far = 0; far < 3; far++)
			{
				// The pan's off to his left, so he stands a little to the right of the piece.
				Vector3 p = at - dir * (StandOff + (far == 1 ? 0.15f : far == 2 ? -0.12f : 0f)) - side * (Mouth.x * 0.6f);
				p.y = transform.position.y;
				float cost = Flat(p - transform.position).magnitude + 0.55f * (1f + Vector3.Dot(dir, cam)) + 0.1f * far;
				foreach (LampShard s in glass)
				{
					if (s == target) continue;
					Vector3 d = Flat(s.transform.position) - Flat(p);
					if (InReach(Vector3.Dot(d, side), Vector3.Dot(d, dir))) cost -= 0.45f;
				}
				Vector3 fromHer = Flat(p) - herAt;
				if (Vector3.Dot(fromHer, cam) < 0f && Mathf.Abs(Vector3.Dot(fromHer, camSide)) < 0.7f) cost += 1.5f;
				Vector3 mouth = Flat(p) + side * Mouth.x + dir * Mouth.z;
				if (Along(herAt, mouth, at + Flat(at - mouth).normalized * 0.17f) < BrushClearOfHer) cost += 3f;
				if (cost >= best || Blocked(p, her, mine)) continue;   // cheap reasons first: this asks the physics
				if (!Clear(transform.position, p, her, mine)) cost += 0.8f;
				if (cost < best) { best = cost; stand = p; look = dir; }
			}
		}
		return best < float.MaxValue;
	}

	// How close the line a..b comes to p, on the floor.
	static float Along(Vector3 p, Vector3 a, Vector3 b)
	{
		Vector3 ab = b - a;
		float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
		return (a + ab * t - p).magnitude;
	}

	const float Cell = 0.25f;
	static readonly Vector2Int[] Steps =
	{
		new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
		new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
	};

	/// <summary>
	/// The walk there, round her and the furniture: the corners he turns at, ending at `to`. A straight
	/// line if it's clear. False if there's no way through. (Shortest path over a 25 cm grid.)
	/// </summary>
	public bool Route(Vector3 from, Vector3 to, Transform her, Collider mine, List<Vector3> corners)
	{
		corners.Clear();
		if (Clear(from, to, her, mine)) { corners.Add(to); return true; }

		Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
		Vector3 At(Vector2Int c) => new Vector3(c.x * Cell, from.y, c.y * Cell);
		Vector2Int start = CellOf(from), goal = CellOf(to);
		var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
		var walked = new Dictionary<Vector2Int, float> { [start] = 0f };
		var shut = new HashSet<Vector2Int>();
		var open = new List<Vector2Int> { start };
		bool found = false;
		for (int looked = 0; open.Count > 0 && looked < 500; looked++)
		{
			int next = 0;
			for (int i = 1; i < open.Count; i++)
				if (walked[open[i]] + Left(open[i], goal) < walked[open[next]] + Left(open[next], goal)) next = i;
			Vector2Int c = open[next];
			open.RemoveAt(next);
			if (c == goal) { found = true; break; }
			if (!shut.Add(c)) continue;
			foreach (Vector2Int step in Steps)
			{
				Vector2Int n = c + step;
				float far = walked[c] + (step.x != 0 && step.y != 0 ? 1.4142f : 1f);
				if (shut.Contains(n) || (walked.TryGetValue(n, out float was) && was <= far)) continue;
				// Where he is and where he's going were settled already, even if they're a tight fit.
				if (n != goal && Flat(At(n) - from).magnitude > Cell && Blocked(At(n), her, mine)) { shut.Add(n); continue; }
				walked[n] = far;
				cameFrom[n] = c;
				open.Add(n);
			}
		}
		if (!found) return false;

		var path = new List<Vector3> { to };
		for (Vector2Int c = cameFrom[goal]; c != start; c = cameFrom[c]) path.Add(At(c));
		path.Reverse();
		// Straighten it: from each corner, on to the furthest one he can walk straight to.
		Vector3 stand = from;
		for (int i = 0; i < path.Count; i++)
		{
			int j = path.Count - 1;
			while (j > i && !Clear(stand, path[j], her, mine)) j--;
			corners.Add(path[j]);
			stand = path[j];
			i = j;
		}
		return true;
	}

	static float Left(Vector2Int a, Vector2Int b)
	{
		int x = Mathf.Abs(a.x - b.x), y = Mathf.Abs(a.y - b.y);
		return Mathf.Max(x, y) + 0.4142f * Mathf.Min(x, y);
	}

	bool Clear(Vector3 a, Vector3 b, Transform her, Collider mine)
	{
		float len = Flat(b - a).magnitude;
		// Not the ends: he's already standing on one, and the other was checked.
		for (float d = 0.15f; d < len - 0.1f; d += 0.15f)
			if (Blocked(Vector3.Lerp(a, b, d / len), her, mine)) return false;
		return true;
	}

	static bool Blocked(Vector3 p, Transform her, Collider mine) =>
		(her != null && Flat(her.position - p).magnitude < ClearOfHer) || InFurniture(p, her, mine);

	/// <summary>Would he be standing in the furniture there? She and the glass don't count.</summary>
	public static bool InFurniture(Vector3 p, Transform her, Collider mine)
	{
		Vector3 floor = p;
		foreach (Collider c in Physics.OverlapCapsule(floor + Vector3.up * 0.36f, floor + Vector3.up * 1.3f, BodyRadius,
			~0, QueryTriggerInteraction.Ignore))
		{
			if (c == mine || (her != null && c.transform.IsChildOf(her))) continue;
			if (c.GetComponentInParent<LampShard>() != null) continue;
			return true;
		}
		return false;
	}

	static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

	// -------------------------------------------------------------------------
	// A stroke
	// -------------------------------------------------------------------------

	enum Stroke { None, Glass, Tidy }
	class Moving { public LampShard glass; public float along, side, spin, yaw; public Quaternion rot; public Vector3 slideFrom; public Quaternion slideRot; public bool sliding; }

	Stroke stroke;
	float strokeT;
	Vector3 strokeFrom, strokeOut, strokeIn, strokeDir;   // his space, on the floor
	readonly List<Moving> moving = new List<Moving>();
	bool swept;
	Vector3 brush;              // his space: where the bristles touch
	float brushYaw;             // which way the brush is turned, deg

	/// <summary>Reach past this piece and drag it into the pan. Any other piece in the way comes too.</summary>
	public void BeginStroke(LampShard target, List<LampShard> glass)
	{
		Vector3 p = Flat(ToHis(target.transform.position));
		strokeDir = Flat(Mouth - p).normalized;
		if (strokeDir == Vector3.zero) strokeDir = Vector3.back;
		StartStroke(Stroke.Glass, p - strokeDir * 0.17f);
		float len = Flat(strokeIn - strokeOut).magnitude;
		foreach (LampShard s in glass)
		{
			Vector3 d = Flat(ToHis(s.transform.position)) - strokeOut;
			float along = Vector3.Dot(d, strokeDir), side = Vector3.Dot(d, Vector3.Cross(Vector3.up, strokeDir));
			if (s != target && (along < 0.05f || along > len + 0.05f || Mathf.Abs(side) > BrushWide * 0.5f)) continue;
			SetLoose(s, false);
			moving.Add(new Moving { glass = s, along = along, side = side, spin = Random.Range(-70f, 70f),
				rot = Quaternion.Inverse(ToWorldRot) * s.transform.rotation });
		}
	}

	/// <summary>A stroke for the crumbs: nothing to move, he's just finishing the job.</summary>
	public void BeginTidy(float side)
	{
		Vector3 p = Mouth + new Vector3(side, 0f, 0.42f);
		strokeDir = Flat(Mouth - p).normalized;
		StartStroke(Stroke.Tidy, p);
	}

	void StartStroke(Stroke kind, Vector3 outTo)
	{
		stroke = kind;
		strokeT = 0f;
		swept = false;
		moving.Clear();
		strokeFrom = brush;
		strokeOut = outTo;
		strokeIn = Mouth - strokeDir * 0.06f;
	}

	/// <summary>One frame of the stroke. False when it's over.</summary>
	public bool Step(float dt)
	{
		if (stroke == Stroke.None) return false;
		strokeT += dt;
		brush = BrushAt(strokeT);
		if (!swept && strokeT >= reachSeconds) { swept = true; Play(sweepClip, 1f); }

		float len = Flat(strokeIn - strokeOut).magnitude;
		float gone = strokeT < reachSeconds ? 0f : Vector3.Dot(Flat(brush) - strokeOut, strokeDir);
		Vector3 across = Vector3.Cross(Vector3.up, strokeDir);
		float flickT = strokeT - reachSeconds - dragSeconds;
		foreach (Moving m in moving)
		{
			if (m.glass == null || !m.glass.gameObject.activeInHierarchy) continue;
			if (flickT <= 0f)
			{
				// Pushed: it rides just ahead of the bristles once they get to it, and turns as it goes.
				float push = Mathf.Max(m.along, gone + 0.12f);
				if (push <= m.along) continue;
				float done = Mathf.Clamp01((push - m.along) / Mathf.Max(0.05f, len + 0.12f - m.along));
				Vector3 at = strokeOut + strokeDir * push + across * Mathf.Lerp(m.side, m.side * 0.35f, done);
				at.y = 0.03f;
				m.glass.transform.SetPositionAndRotation(ToWorld(at),
					ToWorldRot * (Quaternion.AngleAxis(m.spin * done, Vector3.up) * m.rot));
			}
			else
			{
				if (!m.sliding)
				{
					m.sliding = true;
					m.glass.transform.SetParent(pan, true);
					m.slideFrom = m.glass.transform.localPosition;
					m.slideRot = m.glass.transform.localRotation;
					inPan.Add(m.glass);
					Play(glassClip, 1f);
				}
				float k = Mathf.SmoothStep(0f, 1f, flickT / Mathf.Max(0.01f, flickSeconds));
				InPan(inPan.IndexOf(m.glass), out Vector3 lp, out Quaternion lr);
				m.glass.transform.localPosition = Vector3.Lerp(m.slideFrom, lp, k);
				m.glass.transform.localRotation = Quaternion.Slerp(m.slideRot, lr, k);
			}
		}
		if (strokeT < reachSeconds + dragSeconds + flickSeconds) return true;
		moving.Clear();
		stroke = Stroke.None;
		return false;
	}

	// Pieces lie in the pan end-on, one on another, sticking out the front if they're long.
	static void InPan(int i, out Vector3 pos, out Quaternion rot)
	{
		pos = new Vector3((i % 3 - 1) * 0.09f, 0.03f + 0.022f * i, PanDeep * 0.52f + 0.02f * (i % 2));
		rot = Quaternion.Euler(-4f, (i % 2 == 0 ? 1f : -1f) * (9f + 5f * (i % 3)), 6f * (i % 3 - 1));
	}

	Vector3 BrushAt(float t)
	{
		if (stroke == Stroke.None) return brush;
		if (t < reachSeconds)
		{
			float k = Mathf.Clamp01(t / Mathf.Max(0.01f, reachSeconds));
			Vector3 p = Vector3.Lerp(strokeFrom, strokeOut, Mathf.SmoothStep(0f, 1f, k));
			p.y = brushLift * Mathf.Sin(k * Mathf.PI);
			return p;
		}
		// Slow to bite, quick at the end: he leans on it.
		float d = Mathf.Clamp01((t - reachSeconds) / Mathf.Max(0.01f, dragSeconds));
		d = Mathf.Lerp(Mathf.SmoothStep(0f, 1f, d), d * d, 0.5f);
		return Vector3.Lerp(strokeOut, strokeIn, d);
	}

	static void SetLoose(LampShard s, bool loose)
	{
		Rigidbody rb = s.GetComponent<Rigidbody>();
		if (rb != null)
		{
			if (!loose && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
			rb.isKinematic = !loose;
		}
		foreach (Collider c in s.GetComponentsInChildren<Collider>()) c.enabled = loose;
		// Switching a collider off forgets who it ignores: her chair still rolls over it (Day 251).
		if (loose) s.LetPlayerPass(FindAnyObjectByType<PlayerController>());
	}

	// -------------------------------------------------------------------------
	// Drawing him
	// -------------------------------------------------------------------------

	void LateUpdate()
	{
		if (Out) Draw(Time.deltaTime);
	}

	Vector3 lastBrush;
	Vector3 bristleLag;

	void Draw(float dt)
	{
		plant = Mathf.MoveTowards(plant, wantPlant ? 1f : 0f, dt / Mathf.Max(0.05f, plantSeconds));
		float w = Mathf.SmoothStep(0f, 1f, plant);
		bool lean = leaning != null && leaning.activeInHierarchy;

		// --- his body, from where the brush is about to be ---
		Vector3 ahead = BrushAt(strokeT + bodyLead);
		float outBy = Mathf.Clamp01((Flat(ahead - Mouth).magnitude - 0.06f) / 0.5f);
		float bendNow = Mathf.Lerp(bend.x, bend.y, outBy) * w;
		float twistNow = Mathf.Clamp((ahead.x - mid.x) * twist.x, -twist.y, twist.y) * w;
		Vector3 hips = new Vector3(Mathf.Clamp(ahead.x - mid.x, -0.4f, 0.4f) * 0.06f, 0f, Mathf.Lerp(weightShift.x, weightShift.y, outBy)) * w;
		upper = Quaternion.AngleAxis(twistNow, Vector3.up) * Quaternion.AngleAxis(bendNow, Vector3.right);
		waist = new Vector3(mid.x, 0.92f, mid.z);
		hipShift = hips;

		// --- his hands ---
		Vector3 hangR = handR + (lean ? LeanHand : Vector3.zero), hangL = handL + (lean ? LeanHand : Vector3.zero);
		Vector3 carry = CarryBrush(lean);
		Vector3 tip = Vector3.Lerp(carry, brush, w);
		if (w > 0f && w < 1f) tip.y += 0.05f * Mathf.Sin(w * Mathf.PI);
		Vector3 right = Vector3.Lerp(hangR, ReachBroom(Upper(shoulderR), brush), w);
		Vector3 left = Vector3.Lerp(hangL, PanGrip, w);

		// --- the broom ---
		Vector3 grip = right + Vector3.right * (HandOut * (1f - w));
		Vector3 shaft = (grip - tip).normalized;
		float yaw = 0f;
		if (stroke != Stroke.None)
		{
			yaw = Mathf.Atan2(strokeDir.x, strokeDir.z) * Mathf.Rad2Deg;
			yaw = Mathf.Repeat(yaw + 90f, 180f) - 90f;   // front and back of the brush are the same
		}
		brushYaw = Mathf.MoveTowards(brushYaw, yaw * w, 420f * dt);
		Vector3 brushFace = Quaternion.AngleAxis(brushYaw, Vector3.up) * Vector3.forward;
		Quaternion broomRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(brushFace, shaft).normalized, shaft);
		letGo = Mathf.MoveTowards(letGo, setDown ? 1f : 0f, dt / 0.3f);
		float own = Mathf.SmoothStep(0f, 1f, letGo);   // how much it's standing on its own
		Vector3 stood = Vector3.zero;
		Quaternion stoodTurn = Quaternion.identity;
		if (own > 0f)
		{
			stood = ToHis(stoodAt);
			stoodTurn = Quaternion.Inverse(ToWorldRot) * stoodRot;
			tip = Vector3.Lerp(tip, stood + stoodTurn * new Vector3(0f, 0.02f, 0.09f), own);
			broomRot = Quaternion.Slerp(broomRot, stoodTurn * Quaternion.Euler(-4f, 0f, 0f), own);   // back against the pan's handle
			brushFace = Vector3.ProjectOnPlane(broomRot * Vector3.forward, Vector3.up).normalized;
		}
		stick.localPosition = tip;
		stick.localRotation = broomRot;

		// The bristles drag behind it.
		Vector3 v = dt > 0f ? (tip - lastBrush) / dt : Vector3.zero;
		lastBrush = tip;
		Vector3 lagTo = tip.y < 0.02f ? Vector3.ClampMagnitude(Flat(v) * -0.045f, 0.07f) : Vector3.zero;
		bristleLag = Vector3.Lerp(bristleLag, lagTo, 1f - Mathf.Exp(-18f * dt));
		DrawBristles(tip, broomRot, brushFace);

		// --- the pan ---
		Vector3 panGrip = left - Vector3.right * (HandOut * (1f - w));
		Vector3 down = Vector3.down;
		if (lean)
		{
			// Leaning in, his hand's lower than the handle is long: the pan rests on the floor in front of him.
			float drop = Mathf.Clamp((panGrip.y - PanHinge.y) / PanHandle, 0f, 1f);
			down = new Vector3(0f, -drop, Mathf.Sqrt(1f - drop * drop));
		}
		down = Vector3.Slerp(down, (PanHinge - PanGrip).normalized, w).normalized;
		Vector3 hinge = panGrip + down * PanHandle;
		hinge = Vector3.Lerp(hinge, stood, own);
		panHandle.localPosition = hinge;
		panHandle.localRotation = Quaternion.Slerp(Quaternion.FromToRotation(Vector3.up, -down), stoodTurn, own);
		pan.localPosition = hinge;
		// Carried, it hangs back so nothing falls out.
		pan.localRotation = Quaternion.Slerp(Quaternion.Euler(lean ? 0f : -30f * (1f - w), 0f, 0f), stoodTurn, own);

		// --- and him ---
		if (w > 0f && !lean && posed != null)
		{
			ShowPosed(true);
			PoseBody(right, left);
		}
		else ShowPosed(false);
	}

	Vector3 CarryBrush(bool lean) => lean
		? new Vector3(handR.x + HandOut, 0f, 0.06f)
		: new Vector3(handR.x + HandOut, 0.03f, handR.z + 0.14f);

	// His hand on the stick: arm and stick are the two sides of a triangle from his shoulder to the brush.
	Vector3 ReachBroom(Vector3 shoulder, Vector3 to)
	{
		Vector3 d = to - shoulder;
		// His arm eases toward straight and never locks: at full stretch the elbow would snap. His hand
		// slides up the stick a little instead.
		const float Ease = 0.08f;
		float far = d.magnitude, soft = GripFromFloor + armLength - Ease;
		if (far > soft) far = soft + Ease * (1f - Mathf.Exp((soft - far) / Ease));
		far = Mathf.Max(far, Mathf.Abs(GripFromFloor - armLength) + 0.01f);
		Vector3 n = d.normalized;
		float along = (armLength * armLength - GripFromFloor * GripFromFloor + far * far) / (2f * far);
		float off = Mathf.Sqrt(Mathf.Max(0f, armLength * armLength - along * along));
		return shoulder + n * along + Vector3.ProjectOnPlane(ElbowOut, n).normalized * off;
	}

	// -------------------------------------------------------------------------
	// His mesh, box by box
	// -------------------------------------------------------------------------

	enum Box { Feet, Legs, Hips, Chest, Head, ArmR, ArmL, HandR, HandL }

	Mesh original, posed;
	Vector3[] restV, restN, outV, outN;   // rest: his space. out: the model's space
	Box[] box;
	Vector3 modelPos, modelScale;
	Quaternion modelRot;
	Vector3 mid = new Vector3(0.124f, 0f, -0.06f);                 // the middle of him
	Vector3 handR = new Vector3(0.437f, 0.852f, 0.148f), handL = new Vector3(-0.188f, 0.852f, 0.148f);
	Vector3 shoulderR = new Vector3(0.444f, 1.47f, 0.145f), shoulderL = new Vector3(-0.195f, 1.47f, 0.145f);
	float armLength = 0.618f;
	Vector3 waist, hipShift;
	Quaternion upper = Quaternion.identity;

	Vector3 Upper(Vector3 p) => waist + hipShift + upper * (p - waist);

	void ReadBody()
	{
		if (standing == null || standing.sharedMesh == null) return;
		original = standing.sharedMesh;
		if (!original.isReadable)
		{
			Debug.LogWarning($"[GuardBroom] {original.name} isn't readable, so he sweeps without moving his arms. " +
				"Turn on Read/Write in Guard_D133's import settings.");
			return;
		}
		Transform t = standing.transform;
		// Down from this object to the model (it may sit under a holder).
		modelRot = Quaternion.identity; modelPos = Vector3.zero; modelScale = t.localScale;
		for (Transform k = t; k != null && k != transform; k = k.parent)
		{
			modelPos = k.localPosition + k.localRotation * modelPos;
			modelRot = k.localRotation * modelRot;
		}

		Vector3[] v = original.vertices, n = original.normals;
		int[] tris = original.triangles;
		int count = v.Length;
		restV = new Vector3[count]; restN = new Vector3[count]; outV = new Vector3[count]; outN = new Vector3[count];
		box = new Box[count];
		Quaternion toHis = Quaternion.Inverse(facing);
		for (int i = 0; i < count; i++)
		{
			restV[i] = toHis * (modelPos + modelRot * Vector3.Scale(v[i], modelScale));
			restN[i] = toHis * (modelRot * n[i]);
		}

		// The loose boxes: corners in the same place are one corner, triangles join corners.
		int[] root = new int[count];
		for (int i = 0; i < count; i++) root[i] = i;
		int Root(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
		var seen = new Dictionary<Vector3Int, int>();
		for (int i = 0; i < count; i++)
		{
			var key = new Vector3Int(Mathf.RoundToInt(restV[i].x * 2000f), Mathf.RoundToInt(restV[i].y * 2000f), Mathf.RoundToInt(restV[i].z * 2000f));
			if (seen.TryGetValue(key, out int j)) root[Root(i)] = Root(j); else seen[key] = i;
		}
		for (int i = 0; i + 2 < tris.Length; i += 3)
		{
			root[Root(tris[i + 1])] = Root(tris[i]);
			root[Root(tris[i + 2])] = Root(tris[i]);
		}

		var lo = new Dictionary<int, Vector3>();
		var hi = new Dictionary<int, Vector3>();
		Vector3 allLo = Vector3.one * 1e9f, allHi = Vector3.one * -1e9f;
		for (int i = 0; i < count; i++)
		{
			int r = Root(i);
			lo[r] = Vector3.Min(lo.TryGetValue(r, out Vector3 a) ? a : restV[i], restV[i]);
			hi[r] = Vector3.Max(hi.TryGetValue(r, out Vector3 b) ? b : restV[i], restV[i]);
			allLo = Vector3.Min(allLo, restV[i]);
			allHi = Vector3.Max(allHi, restV[i]);
		}
		float tall = allHi.y - allLo.y, midX = (allLo.x + allHi.x) * 0.5f;
		var kind = new Dictionary<int, Box>();
		int arms = 0, hands = 0;
		foreach (int r in lo.Keys)
		{
			Vector3 c = (lo[r] + hi[r]) * 0.5f;
			float side = c.x - midX, up = (c.y - allLo.y) / tall;
			Box k;
			if (Mathf.Abs(side) > 0.14f * tall && up > 0.4f)
			{
				bool isHand = up < 0.56f;
				k = isHand ? (side > 0f ? Box.HandR : Box.HandL) : (side > 0f ? Box.ArmR : Box.ArmL);
				if (isHand) { hands++; if (side > 0f) handR = c; else handL = c; }
				else
				{
					arms++;
					Vector3 joint = new Vector3(c.x, hi[r].y - 0.05f, c.z);
					if (side > 0f) shoulderR = joint; else shoulderL = joint;
				}
			}
			else k = up > 0.86f ? Box.Head : up > 0.53f ? Box.Chest : up > 0.4f ? Box.Hips : up > 0.1f ? Box.Legs : Box.Feet;
			if (k == Box.Head) mid = new Vector3(midX, 0f, c.z);
			kind[r] = k;
		}
		if (arms != 2 || hands != 2)
		{
			Debug.LogWarning($"[GuardBroom] Found {arms} arms and {hands} hands on {original.name}, so he sweeps without moving them.");
			return;
		}
		for (int i = 0; i < count; i++) box[i] = kind[Root(i)];
		armLength = (handR - shoulderR).magnitude;

		posed = Instantiate(original);
		posed.name = original.name + " (sweeping)";
		posed.MarkDynamic();
	}

	void ShowPosed(bool on)
	{
		if (posed == null || standing == null) return;
		Mesh want = on ? posed : original;
		if (standing.sharedMesh != want) standing.sharedMesh = want;
	}

	void PoseBody(Vector3 right, Vector3 left)
	{
		Vector3 neck = new Vector3(mid.x, 1.53f, mid.z);
		Quaternion nod = Quaternion.AngleAxis(12f * Mathf.SmoothStep(0f, 1f, plant), Vector3.right);   // eyes on the floor
		Arm(shoulderR, handR, right, out Vector3 jR, out Quaternion rR, out Vector3 downR, out float sR);
		Arm(shoulderL, handL, left, out Vector3 jL, out Quaternion rL, out Vector3 downL, out float sL);
		Quaternion hipsTurn = Quaternion.Slerp(Quaternion.identity, upper, 0.25f);

		Quaternion toModel = Quaternion.Inverse(modelRot) * facing;
		Vector3 inv = new Vector3(1f / modelScale.x, 1f / modelScale.y, 1f / modelScale.z);
		Quaternion facingInv = Quaternion.Inverse(facing);
		Vector3 origin = facingInv * modelPos;
		for (int i = 0; i < restV.Length; i++)
		{
			Vector3 p = restV[i], n = restN[i];
			switch (box[i])
			{
				case Box.Legs: p += hipShift * Mathf.Clamp01((p.y - 0.06f) / 0.63f); break;   // planted feet, hips over them
				case Box.Hips: p = waist + hipShift + hipsTurn * (p - waist); n = hipsTurn * n; break;
				case Box.Chest: p = Upper(p); n = upper * n; break;
				case Box.Head: p = Upper(neck + nod * (p - neck)); n = upper * (nod * n); break;
				case Box.ArmR: p = jR + rR * Stretch(p - shoulderR, downR, sR); n = rR * n; break;
				case Box.ArmL: p = jL + rL * Stretch(p - shoulderL, downL, sL); n = rL * n; break;
				case Box.HandR: p = right + rR * (p - handR); n = rR * n; break;
				case Box.HandL: p = left + rL * (p - handL); n = rL * n; break;
			}
			outV[i] = Vector3.Scale(toModel * (p - origin), inv);
			outN[i] = toModel * n;
		}
		posed.vertices = outV;
		posed.normals = outN;
		posed.RecalculateBounds();
	}

	// Swing an arm from where it hangs to where the hand has to be. One straight box: it swings, it doesn't bend.
	void Arm(Vector3 shoulder, Vector3 hand, Vector3 to, out Vector3 joint, out Quaternion rot, out Vector3 down, out float stretch)
	{
		joint = Upper(shoulder);
		Vector3 hang = hand - shoulder;
		down = hang.normalized;
		Vector3 d = to - joint;
		stretch = Mathf.Clamp(d.magnitude / hang.magnitude, 0.75f, 1.25f);
		rot = Quaternion.FromToRotation(upper * down, d.normalized) * upper;
	}

	static Vector3 Stretch(Vector3 q, Vector3 down, float s) => q + down * (Vector3.Dot(q, down) * (s - 1f));

	// -------------------------------------------------------------------------
	// The props
	// -------------------------------------------------------------------------

	void Build()
	{
		holder = new GameObject("Broom and pan").transform;   // no MeshFilter: GuardIdleSway sways his direct children that have one
		holder.SetParent(transform, false);
		holder.localPosition = Vector3.zero;
		holder.localRotation = facing;

		Renderer his = standing != null ? standing.GetComponent<Renderer>() : null;
		Material src = his != null ? his.sharedMaterial : null;

		// The stick, and the block the bristles are set in. Origin where the bristles touch the floor.
		var m = new Shape();
		m.Rod(new Vector3(0f, BrushTall, 0f), new Vector3(0f, BroomLength, 0f), 0.015f, 6);
		m.Block(new Vector3(0f, BrushTall, 0f), new Vector3(BrushWide * 0.84f, 0.05f, 0.055f));
		stick = Piece("Stick", m.ToMesh("Broom stick"), Tint(src, wood));

		bristles = new Mesh { name = "Bristles" };
		bristles.MarkDynamic();
		Piece("Bristles", bristles, Tint(src, straw));

		// The pan. Origin at the hinge, at the back on the floor.
		m = new Shape();
		const float thin = 0.012f;
		m.Block(new Vector3(0f, thin * 0.5f, PanDeep * 0.5f), new Vector3(PanWide, thin, PanDeep));
		m.Block(new Vector3(0f, PanTall * 0.5f, thin * 0.5f), new Vector3(PanWide, PanTall, thin));
		m.Block(new Vector3(PanWide * 0.5f, PanTall * 0.4f, PanDeep * 0.42f), new Vector3(thin, PanTall * 0.8f, PanDeep * 0.84f));
		m.Block(new Vector3(-PanWide * 0.5f, PanTall * 0.4f, PanDeep * 0.42f), new Vector3(thin, PanTall * 0.8f, PanDeep * 0.84f));
		Material tinMat = Tint(src, tin);
		pan = Piece("Pan", m.ToMesh("Dustpan"), tinMat);

		m = new Shape();
		m.Rod(Vector3.zero, new Vector3(0f, PanHandle + 0.1f, 0f), 0.012f, 6);
		panHandle = Piece("Pan handle", m.ToMesh("Dustpan handle"), tinMat);
	}

	Transform Piece(string name_, Mesh mesh, Material mat)
	{
		var go = new GameObject(name_);
		go.transform.SetParent(holder, false);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer r = go.AddComponent<MeshRenderer>();
		if (mat != null) r.sharedMaterial = mat;
		return go.transform;
	}

	// His own material in another colour, so the props sit in the same drawing as he does.
	Material Tint(Material src, Color c)
	{
		if (src == null) return null;
		var m = new Material(src) { name = src.name + " (broom)" };
		m.SetColor("_BaseColor", c);
		if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", outline);
		if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", c);
		return m;
	}

	// The bristles run from the block to the floor whatever the tilt, wider at the bottom, trailing the stroke.
	readonly List<int> bristleT = new List<int>();
	readonly Vector3[] bristleC = new Vector3[8];
	void DrawBristles(Vector3 tip, Quaternion broomRot, Vector3 face)
	{
		Vector3 top = tip + broomRot * new Vector3(0f, BrushTall - 0.02f, 0f);
		Vector3 wideTop = broomRot * Vector3.right * (BrushWide * 0.4f), deepTop = broomRot * Vector3.forward * 0.024f;
		Vector3 wideLow = Vector3.Cross(Vector3.up, face).normalized * (BrushWide * 0.5f), deepLow = face.normalized * (BrushDeep * 0.5f);
		Vector3 low = tip + bristleLag;
		bristleC[0] = low - wideLow - deepLow; bristleC[1] = low + wideLow - deepLow;
		bristleC[2] = low + wideLow + deepLow; bristleC[3] = low - wideLow + deepLow;
		bristleC[4] = top - wideTop - deepTop; bristleC[5] = top + wideTop - deepTop;
		bristleC[6] = top + wideTop + deepTop; bristleC[7] = top - wideTop + deepTop;
		Shape.Hexahedron(bristleC, bristleV, bristleN, 0);
		if (bristleT.Count == 0) Shape.BoxTriangles(bristleT, 0);
		bristles.Clear();
		bristles.vertices = bristleV;
		bristles.normals = bristleN;
		bristles.SetTriangles(bristleT, 0);
		bristles.RecalculateBounds();
	}

	void OnDestroy()
	{
		if (posed != null) Destroy(posed);
		if (bristles != null) Destroy(bristles);
	}

	/// <summary>Flat-sided shapes, a normal per face, the way his model is built.</summary>
	class Shape
	{
		readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
		readonly List<int> t = new List<int>();

		static readonly int[,] Faces =
		{
			{ 0, 1, 2, 3 }, { 4, 7, 6, 5 }, { 0, 4, 5, 1 }, { 1, 5, 6, 2 }, { 2, 6, 7, 3 }, { 3, 7, 4, 0 },
		};

		/// <summary>Eight corners, bottom ring then top ring, to 24 flat-shaded ones.</summary>
		public static void Hexahedron(Vector3[] c, Vector3[] v, Vector3[] n, int at)
		{
			for (int f = 0; f < 6; f++)
			{
				Vector3 a = c[Faces[f, 0]], b = c[Faces[f, 1]], d = c[Faces[f, 2]], e = c[Faces[f, 3]];
				Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
				v[at + f * 4] = a; v[at + f * 4 + 1] = b; v[at + f * 4 + 2] = d; v[at + f * 4 + 3] = e;
				for (int k = 0; k < 4; k++) n[at + f * 4 + k] = normal;
			}
		}

		public static void BoxTriangles(List<int> t, int at)
		{
			for (int f = 0; f < 6; f++)
			{
				int i = at + f * 4;
				t.Add(i); t.Add(i + 1); t.Add(i + 2);
				t.Add(i); t.Add(i + 2); t.Add(i + 3);
			}
		}

		public void Block(Vector3 centre, Vector3 size)
		{
			Vector3 h = size * 0.5f;
			var c = new[]
			{
				centre + new Vector3(-h.x, -h.y, -h.z), centre + new Vector3(h.x, -h.y, -h.z),
				centre + new Vector3(h.x, -h.y, h.z), centre + new Vector3(-h.x, -h.y, h.z),
				centre + new Vector3(-h.x, h.y, -h.z), centre + new Vector3(h.x, h.y, -h.z),
				centre + new Vector3(h.x, h.y, h.z), centre + new Vector3(-h.x, h.y, h.z),
			};
			var cv = new Vector3[24];
			var cn = new Vector3[24];
			Hexahedron(c, cv, cn, 0);
			BoxTriangles(t, v.Count);
			v.AddRange(cv);
			n.AddRange(cn);
		}

		public void Rod(Vector3 a, Vector3 b, float r, int sides)
		{
			Vector3 up = (b - a).normalized;
			Vector3 x = Vector3.ProjectOnPlane(Mathf.Abs(up.x) < 0.9f ? Vector3.right : Vector3.forward, up).normalized * r;
			Vector3 z = Vector3.Cross(x, up);
			for (int i = 0; i < sides; i++)
			{
				float p = i * 2f * Mathf.PI / sides, q = (i + 1) * 2f * Mathf.PI / sides;
				Vector3 d0 = x * Mathf.Cos(p) + z * Mathf.Sin(p), d1 = x * Mathf.Cos(q) + z * Mathf.Sin(q);
				Quad(a + d0, b + d0, b + d1, a + d1, d0 + d1);
			}
			for (int i = 1; i + 1 < sides; i++)   // the top end; the bottom's inside the brush or the pan
			{
				float p = i * 2f * Mathf.PI / sides, q = (i + 1) * 2f * Mathf.PI / sides;
				Tri(b + x, b + x * Mathf.Cos(p) + z * Mathf.Sin(p), b + x * Mathf.Cos(q) + z * Mathf.Sin(q), up);
			}
		}

		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
		{
			Tri(a, b, c, outward);
			Tri(a, c, d, outward);
		}

		void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
		{
			Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
			if (Vector3.Dot(normal, outward) < 0f) { Vector3 s = b; b = c; c = s; normal = -normal; }
			int i = v.Count;
			v.Add(a); v.Add(b); v.Add(c);
			n.Add(normal); n.Add(normal); n.Add(normal);
			t.Add(i); t.Add(i + 1); t.Add(i + 2);
		}

		public Mesh ToMesh(string name_)
		{
			var m = new Mesh { name = name_ };
			m.SetVertices(v);
			m.SetNormals(n);
			m.SetTriangles(t, 0);
			m.RecalculateBounds();
			return m;
		}
	}
}
