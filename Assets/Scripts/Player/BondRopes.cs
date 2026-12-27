using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Day 262: rope you can see on her bonds.
///
/// Every frame, after CassieRig has posed her (and the arm IK has run), this draws a rope
/// mesh around each bond's two bones, so the rope follows her through the struggle, the
/// shimmy, the tip and the haul. Its look comes from the bond's own numbers:
///
///   progress 0 (tight)   snug, evenly spaced turns, cinch hard against them, short tail.
///   progress -> 1        the rope stands off her, the turns tilt, lose their spacing and
///                        slide toward her hands / feet, the underside sags, the cinch goes
///                        slack, the tail hangs longer. progress 1 = free = no rope.
///   tightness            every catch adds 0.3 (BondStruggle.tightenPerCatch); each
///                        tightnessPerTurn of it adds a turn, so a re-tie looks re-tied.
///
/// Purely visual: it reads BondStruggle and CassieHandsDriver and writes to neither, so no
/// gameplay value changes. The hands still reach for CassieHandsDriver's knot; the drawn knot
/// sits on the rope nearest that spot.
///
/// Shapes:
///   Bundle   turns around both limbs together, cinch turns between them, ends running over
///            the turns into a knot, two tails (wrists, ankles).
///   Pair     a loop around each limb, joined by two strands across her back with the knot in
///            the middle (elbows: they don't meet in the current pose; the elbow-tie pose is
///            post-demo).
///
/// The meshes are built in world space on their own objects at the scene root ("Rope
/// (Wrists)" etc., Play mode only), so nothing under the player moves them twice.
///
/// Replaces the Day 154 Rope_Wrists pieces: their renderers are switched off at Start while
/// hideOldRopes is on. Nothing is deleted; untick it to compare.
///
/// Sizes come from the Day 262 measure of Cassie_Blockout.fbx: forearm radius 0.040 at the
/// wrist (0.052 at the elbow), shin 0.053 at the ankle, upper arm 0.052, torso half-depth
/// 0.12. The rope is 1.5 cm across because real 6-8 mm rope is 2-3 pixels at VS_Demo's
/// camera (orthographic size 1.5).
/// </summary>
[DefaultExecutionOrder(10000)]   // after CassieRig.LateUpdate (order 0) has written the pose
public class BondRopes : MonoBehaviour
{
	public enum TieShape
	{
		Bundle,   // both limbs inside the same turns, cinch between them
		Pair,     // a loop on each limb, a span between them
	}

	[System.Serializable]
	public class Tie
	{
		[Tooltip("The BondStruggle bond this rope shows, by name (Wrists, Ankles, Elbows).")]
		public string bond = "Wrists";
		public TieShape shape = TieShape.Bundle;
		[Tooltip("The joint each side of the rope sits at (wrist = Hand, ankle = Foot, elbow = LowerArm).")]
		public HumanBodyBones jointA = HumanBodyBones.LeftHand;
		public HumanBodyBones jointB = HumanBodyBones.RightHand;
		[Tooltip("The joint above each of those. Above -> joint is the limb's direction.")]
		public HumanBodyBones aboveA = HumanBodyBones.LeftLowerArm;
		public HumanBodyBones aboveB = HumanBodyBones.RightLowerArm;
		[Tooltip("How far up the limb from the joint the rope sits (m).")]
		public float upLimb = 0.03f;
		[Tooltip("The limb's radius where the rope sits (m), measured to the blockout's corners.")]
		public float limbRadius = 0.042f;
		[Tooltip("Turns of rope at tightness 1. Pair: turns on each limb.")]
		public int turns = 4;
		[Tooltip("Bundle only: cinch turns between the limbs. 0 = none.")]
		public int cinches = 2;
		[Tooltip("Length of the two tails hanging from the knot when tight (m).")]
		public float tail = 0.045f;
		[Tooltip("While her hands are free but hidden (feigning), still show this rope, fully loose. " +
			"The GDD's Feign rule: restraints 'visually re-applied (loose, but reads as bound from a " +
			"distance)'. Gone while her hands are out. Wrists only.")]
		public bool looseWhileFeigning;
		[Tooltip("Nudge the whole tie in her facing frame (x right, y up, z forward), m.")]
		public Vector3 offset;
	}

	[Header("Sources")]
	[Tooltip("Empty = found on this object, then in the scene.")]
	[SerializeField] private BondStruggle struggle;
	[Tooltip("Cassie's Humanoid Animator. Empty = found under this object, then via CassieRig.")]
	[SerializeField] private Animator rig;
	[Tooltip("For where each knot goes: the hands reach for its knot. Empty = found in the scene; " +
		"none = the knot sits on top of the turns.")]
	[SerializeField] private CassieHandsDriver hands;

	[Header("Ties")]
	public Tie[] ties =
	{
		new Tie { bond = "Wrists", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftHand, jointB = HumanBodyBones.RightHand,
			aboveA = HumanBodyBones.LeftLowerArm, aboveB = HumanBodyBones.RightLowerArm,
			upLimb = 0.03f, limbRadius = 0.042f, turns = 4, cinches = 2, tail = 0.045f,
			looseWhileFeigning = true },
		new Tie { bond = "Ankles", shape = TieShape.Bundle,
			jointA = HumanBodyBones.LeftFoot, jointB = HumanBodyBones.RightFoot,
			aboveA = HumanBodyBones.LeftLowerLeg, aboveB = HumanBodyBones.RightLowerLeg,
			upLimb = 0.06f, limbRadius = 0.055f, turns = 4, cinches = 2, tail = 0.05f },
		new Tie { bond = "Elbows", shape = TieShape.Pair,
			jointA = HumanBodyBones.LeftLowerArm, jointB = HumanBodyBones.RightLowerArm,
			aboveA = HumanBodyBones.LeftUpperArm, aboveB = HumanBodyBones.RightUpperArm,
			upLimb = 0.04f, limbRadius = 0.052f, turns = 2, cinches = 0, tail = 0.04f },
	};

	[Header("Rope")]
	[Tooltip("Mat_Rope_Cel, the room's rope (thin outline already).")]
	[SerializeField] private Material ropeMaterial;
	[Tooltip("Rope radius (m). 0.0075 = 1.5 cm across.")]
	public float ropeRadius = 0.0075f;
	[Range(3, 12)] public int sides = 6;
	[Range(8, 64)] public int samplesPerTurn = 28;

	[Header("Tight to loose (bond progress 0 to 1)")]
	[Tooltip("How progress maps to looseness. Under 1 shows early work sooner.")]
	[Range(0.3f, 2f)] public float loosePower = 0.8f;
	[Tooltip("How far the rope stands off her when fully loose (m).")]
	public float looseGap = 0.018f;
	[Tooltip("Extra spacing between turns when fully loose, in rope widths.")]
	public float looseSpread = 0.9f;
	[Tooltip("How far each turn tilts when fully loose (m, at the rim).")]
	public float looseTilt = 0.012f;
	[Tooltip("How far the turns slide toward her hands / feet when fully loose (m).")]
	public float looseSlide = 0.02f;
	[Tooltip("How far the underside droops when fully loose (m).")]
	public float looseSag = 0.012f;
	[Tooltip("Extra tail length when fully loose (m).")]
	public float looseTail = 0.05f;
	[Tooltip("Seconds to ease to a new looseness, so a tug or a re-tie reads as motion, not a pop.")]
	public float settleTime = 0.12f;

	[Header("Re-ties")]
	[Tooltip("Tightness per extra turn. A catch adds 0.3, so 0.3 = one more turn per catch.")]
	public float tightnessPerTurn = 0.3f;
	public int maxExtraTurns = 3;

	[Header("Elbows (Pair)")]
	[Tooltip("The span between the elbows stays at least this far behind her spine bone (m). " +
		"Her torso's half-depth is 0.12.")]
	public float spanClearance = 0.14f;

	[Header("Old ropes")]
	[Tooltip("The Day 154 Rope_Wrists pieces. Their renderers go off at Start while hideOldRopes is on.")]
	[SerializeField] private GameObject[] oldRopes;
	[SerializeField] private bool hideOldRopes = true;

	// ---------------------------------------------------------------------------------------

	class Live
	{
		public int bond = -1;
		public GameObject go;
		public Mesh mesh;
		public MeshRenderer mr;
		public float loose, looseVel;
		public bool shown;
		public float[] jitter, phase, amp;   // per turn, seeded: the same sloppiness every frame
		public readonly List<Vector3> verts = new List<Vector3>();
		public readonly List<Vector3> norms = new List<Vector3>();
		public readonly List<Vector2> uvs = new List<Vector2>();
		public readonly List<int> tris = new List<int>();
		public readonly List<int> topo = new List<int>();
		public readonly List<int> lastTopo = new List<int>();
	}

	const int Seeds = 64;
	Live[] live;
	readonly List<Vector3> pts = new List<Vector3>();
	readonly List<Vector3> pts2 = new List<Vector3>();
	Material fallback;

	void Start()
	{
		if (struggle == null) struggle = GetComponent<BondStruggle>();
		if (struggle == null) struggle = FindFirstObjectByType<BondStruggle>();
		if (hands == null) hands = FindFirstObjectByType<CassieHandsDriver>();
		ResolveRig();

		if (hideOldRopes && oldRopes != null)
			foreach (GameObject old in oldRopes)
				if (old != null)
					foreach (Renderer r in old.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

		live = new Live[ties.Length];
		for (int i = 0; i < ties.Length; i++)
		{
			var L = new Live();
			L.go = new GameObject("Rope (" + ties[i].bond + ")");   // world space: stays at the origin
			L.mesh = new Mesh { name = "Rope " + ties[i].bond };
			L.mesh.MarkDynamic();
			L.go.AddComponent<MeshFilter>().sharedMesh = L.mesh;
			L.mr = L.go.AddComponent<MeshRenderer>();
			L.mr.sharedMaterial = ropeMaterial != null ? ropeMaterial : Fallback();
			L.mr.enabled = false;

			var rnd = new System.Random(1009 + 7919 * i);
			L.jitter = new float[Seeds]; L.phase = new float[Seeds]; L.amp = new float[Seeds];
			for (int k = 0; k < Seeds; k++)
			{
				L.jitter[k] = (float)rnd.NextDouble() * 2f - 1f;
				L.phase[k] = (float)rnd.NextDouble() * Mathf.PI * 2f;
				L.amp[k] = 0.4f + 0.6f * (float)rnd.NextDouble();
			}
			L.bond = FindBond(ties[i].bond);
			if (L.bond < 0) Debug.LogWarning($"[BondRopes] No bond named '{ties[i].bond}' on BondStruggle.");
			live[i] = L;
		}
	}

	void OnDisable()
	{
		if (live == null) return;
		foreach (Live L in live) if (L != null && L.mr != null) L.mr.enabled = false;
	}

	void OnDestroy()
	{
		if (live == null) return;
		foreach (Live L in live)
		{
			if (L == null) continue;
			if (L.go != null) Destroy(L.go);
			if (L.mesh != null) Destroy(L.mesh);
		}
		if (fallback != null) Destroy(fallback);
	}

	void LateUpdate()
	{
		if (live == null || struggle == null || struggle.bonds == null) return;
		if (rig == null) ResolveRig();
		if (rig == null) return;

		bool facing = Facing(out Vector3 right, out Vector3 up, out Vector3 fwd);
		float dt = Time.deltaTime;

		for (int i = 0; i < live.Length; i++)
		{
			Live L = live[i];
			Tie t = ties[i];
			if (L.bond < 0 || L.bond >= struggle.bonds.Length) L.bond = FindBond(t.bond);
			if (L.bond < 0) { L.mr.enabled = false; continue; }

			BondStruggle.StruggleBond b = struggle.bonds[L.bond];
			bool show;
			float target;
			if (b.Bound)
			{
				show = true;
				target = Mathf.Pow(Mathf.Clamp01(b.progress), loosePower);
			}
			else if (t.looseWhileFeigning && b.active && !struggle.HandsOut && AnyBound())
			{
				show = true;    // slipped out, hands hidden behind her: the loop is still there
				target = 1f;
			}
			else
			{
				show = false;
				target = 1f;
			}

			if (!show)
			{
				L.mr.enabled = false;
				L.shown = false;
				continue;
			}

			if (!L.shown) { L.loose = target; L.looseVel = 0f; }   // a fresh tie appears as it is
			L.loose = settleTime > 0f
				? Mathf.SmoothDamp(L.loose, target, ref L.looseVel, settleTime, Mathf.Infinity, dt)
				: target;
			L.shown = true;

			int extra = Mathf.Clamp(Mathf.RoundToInt((b.tightness - 1f) / Mathf.Max(0.01f, tightnessPerTurn)),
				0, maxExtraTurns);
			int turns = Mathf.Clamp(t.turns + extra, 1, Seeds - 2);
			L.mr.enabled = Build(L, t, Mathf.Clamp01(L.loose), turns, facing, right, up, fwd);
		}
	}

	// ---------------------------------------------------------------------------------------
	// Building

	bool Build(Live L, Tie t, float loose, int turns, bool facing, Vector3 right, Vector3 up, Vector3 fwd)
	{
		Transform jA = rig.GetBoneTransform(t.jointA), jB = rig.GetBoneTransform(t.jointB);
		Transform aA = rig.GetBoneTransform(t.aboveA), aB = rig.GetBoneTransform(t.aboveB);
		if (jA == null || jB == null || aA == null || aB == null) return false;

		Vector3 dA = jA.position - aA.position, dB = jB.position - aB.position;
		if (dA.sqrMagnitude < 1e-8f || dB.sqrMagnitude < 1e-8f) return false;
		dA.Normalize();
		dB.Normalize();
		Vector3 nudge = facing ? right * t.offset.x + up * t.offset.y + fwd * t.offset.z : Vector3.zero;
		Vector3 cA = jA.position - dA * t.upLimb + nudge;
		Vector3 cB = jB.position - dB * t.upLimb + nudge;

		Begin(L);
		if (t.shape == TieShape.Bundle) BuildBundle(L, t, loose, turns, cA, cB, dA, dB);
		else BuildPair(L, t, loose, turns, cA, cB, dA, dB, facing, fwd);
		End(L);
		return true;
	}

	void BuildBundle(Live L, Tie t, float loose, int turns, Vector3 cA, Vector3 cB, Vector3 dA, Vector3 dB)
	{
		float rho = ropeRadius;
		Vector3 axis = dA + dB;
		axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : dA;     // points toward her hands / feet
		Vector3 m = (cA + cB) * 0.5f;
		Vector3 u = Vector3.ProjectOnPlane(cB - cA, axis);
		u = u.sqrMagnitude > 1e-8f ? u.normalized : AnyPerp(axis);
		Vector3 v = Vector3.Cross(axis, u);

		float off = rho * 1.05f + looseGap * loose;   // rope centre line, out from her skin
		float pitch = 2f * rho * (1.08f + looseSpread * loose);
		float length = turns * pitch;
		float z0 = -length * 0.5f + looseSlide * loose;
		float zMid = z0 + length * 0.5f;

		// Where the knot goes: on the turns, toward the spot the hands reach for.
		Vector3 want = m + Vector3.up;   // default: the top
		if (hands != null && hands.TryKnotWorld(L.bond, out Vector3 k)) want = k;
		LimbAt(cA, dA, m, axis, u, v, zMid, t.limbRadius, out Limb2 midA);
		LimbAt(cB, dB, m, axis, u, v, zMid, t.limbRadius, out Limb2 midB);
		Vector2 centre = (midA.c + midB.c) * 0.5f;
		Vector2 want2 = new Vector2(Vector3.Dot(want - m, u), Vector3.Dot(want - m, v)) - centre;
		float phiK = want2.sqrMagnitude > 1e-10f ? Mathf.Atan2(want2.y, want2.x) : Mathf.PI * 0.5f;

		// 1. The turns: one coil around both limbs, starting and ending under the knot. At each
		//    point the two limbs are cut where they really cross that slice (they converge, and a
		//    slanted limb's slice is an ellipse), so the rope rides on them instead of through them.
		int spt = Mathf.Max(8, samplesPerTurn);
		int n = spt * turns;
		pts.Clear();
		for (int i = 0; i <= n; i++)
		{
			float tau = (float)i / spt;
			int turn = Mathf.Min((int)tau, turns - 1);
			float frac = tau - turn;
			float jt = Mathf.Lerp(L.jitter[turn], L.jitter[turn + 1], Smooth(frac));
			float wob = L.amp[turn] * Mathf.Sin(frac * 2f * Mathf.PI + L.phase[turn]);
			float z = z0 + tau * pitch + loose * (looseTilt * wob + 0.6f * rho * jt);
			float phi = phiK + frac * 2f * Mathf.PI;
			Vector2 nrm = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
			LimbAt(cA, dA, m, axis, u, v, z, t.limbRadius, out Limb2 la);
			LimbAt(cB, dB, m, axis, u, v, z, t.limbRadius, out Limb2 lb);
			Vector2 p2 = Hull(la, lb, nrm, out _) + nrm * off;
			pts.Add(Sag(m + u * p2.x + v * p2.y + axis * z, u * nrm.x + v * nrm.y, loose));
		}
		Tube(L, pts);

		// The knot: on the outside of the turns, mid-coil, at the knot's angle.
		Vector2 nk = new Vector2(Mathf.Cos(phiK), Mathf.Sin(phiK));
		Vector2 kp = Hull(midA, midB, nk, out _) + nk * off;
		Vector3 out3 = u * nk.x + v * nk.y;
		Vector3 tangent = Vector3.Cross(axis, out3).normalized;
		Vector3 knot = m + u * kp.x + v * kp.y + axis * zMid + out3 * (rho * 2.2f);

		// 2. The two ends run over the turns into the knot.
		Vector3 start = pts[0], end = pts[pts.Count - 1];
		Lead(L, start + out3 * rho * 1.6f, knot, out3, rho);
		Lead(L, end + out3 * rho * 1.6f, knot, out3, rho);

		// 3. Cinch turns between the limbs, around the turns, in the plane of the axis and the
		//    across-the-bridge direction.
		if (t.cinches > 0)
		{
			Vector2 e = midB.c - midA.c;
			e = e.sqrMagnitude > 1e-10f ? e / e.magnitude : new Vector2(1f, 0f);
			Vector2 f = new Vector2(-e.y, e.x);
			float slack = looseGap * 0.6f * loose;
			Hull(midA, midB, f, out float upSide);
			Hull(midA, midB, f * -1f, out float downSide);
			float reach = Mathf.Max(upSide - Dot2(centre, f), downSide + Dot2(centre, f));
			float A = length * 0.5f + rho * 2.1f + slack;
			float B = reach + off + rho * 2.1f + slack;
			Vector3 f3 = u * f.x + v * f.y;
			for (int c = 0; c < t.cinches; c++)
			{
				Vector2 cc2 = centre + e * ((c - (t.cinches - 1) * 0.5f) * rho * 2.1f);
				Vector3 cc = m + u * cc2.x + v * cc2.y + axis * zMid;
				pts.Clear();
				int cn = 40;
				for (int i = 0; i <= cn; i++)
				{
					float a = (float)i / cn * Mathf.PI * 2f;
					Vector2 q = SuperEllipse(a, A, B, 6f);
					Vector3 o = (axis * Mathf.Cos(a) + f3 * Mathf.Sin(a)).normalized;
					pts.Add(Sag(cc + axis * q.x + f3 * q.y, o, loose));
				}
				Tube(L, pts);
			}
		}

		// 4. The knot itself: two crossed loops make a lump.
		KnotLump(L, knot, axis, tangent, out3, rho);

		// 5. Two tails hanging from it.
		float tail = t.tail + looseTail * loose;
		Tail(L, knot, tangent, tail, 0.35f, rho);
		Tail(L, knot, -tangent, tail * 0.8f, 0.25f, rho);
	}

	/// <summary>One limb's slice at axial position z: where its centre line crosses the plane,
	/// and the ellipse a slanted cylinder of radius r makes there (long axis along the slant).</summary>
	struct Limb2 { public Vector2 c, p, q; public float a, b; }

	static void LimbAt(Vector3 cI, Vector3 dI, Vector3 m, Vector3 axis, Vector3 u, Vector3 v, float z, float r,
		out Limb2 l)
	{
		float cos = Mathf.Max(0.35f, Vector3.Dot(dI, axis));
		float s = (z - Vector3.Dot(cI - m, axis)) / cos;
		Vector3 P = cI + dI * s - m;
		l.c = new Vector2(Vector3.Dot(P, u), Vector3.Dot(P, v));
		Vector2 pp = new Vector2(Vector3.Dot(dI, u), Vector3.Dot(dI, v));
		float pm = pp.magnitude;
		l.p = pm > 1e-4f ? pp / pm : new Vector2(1f, 0f);
		l.q = new Vector2(-l.p.y, l.p.x);
		l.a = r / cos;
		l.b = r;
	}

	/// <summary>The point of the two slices' convex hull whose outward normal is n (unit), and
	/// how far out it is along n. A rope pulled around both limbs follows this hull.</summary>
	static Vector2 Hull(in Limb2 A, in Limb2 B, Vector2 n, out float reach)
	{
		float ra = Support(A, n, out Vector2 pa);
		float rb = Support(B, n, out Vector2 pb);
		reach = Mathf.Max(ra, rb);
		return ra >= rb ? pa : pb;
	}

	static float Support(in Limb2 l, Vector2 n, out Vector2 point)
	{
		float pn = Dot2(l.p, n), qn = Dot2(l.q, n);
		float k = Mathf.Sqrt(l.a * l.a * pn * pn + l.b * l.b * qn * qn);
		float ik = k > 1e-8f ? 1f / k : 0f;
		point = l.c + (l.p * (l.a * l.a * pn) + l.q * (l.b * l.b * qn)) * ik;
		return Dot2(l.c, n) + k;
	}

	static float Dot2(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;

	void BuildPair(Live L, Tie t, float loose, int turns, Vector3 cA, Vector3 cB, Vector3 dA, Vector3 dB,
		bool facing, Vector3 fwd)
	{
		float rho = ropeRadius;
		float R = t.limbRadius + rho * 1.05f + looseGap * loose;
		float pitch = 2f * rho * (1.08f + looseSpread * loose);
		float length = turns * pitch;
		int spt = Mathf.Max(8, samplesPerTurn);

		Vector3 inA = Loop(L, t, loose, turns, cA, dA, cB, R, pitch, length, spt, 0);
		Vector3 inB = Loop(L, t, loose, turns, cB, dB, cA, R, pitch, length, spt, Seeds / 2);

		// The span: two strands across her back, kept behind her spine, sagging when loose.
		Vector3 mid = (inA + inB) * 0.5f;
		if (facing)
		{
			Transform spine = rig.GetBoneTransform(HumanBodyBones.Spine);
			if (spine == null) spine = rig.GetBoneTransform(HumanBodyBones.Chest);
			if (spine != null)
			{
				float ahead = Vector3.Dot(mid - spine.position, fwd) + spanClearance;
				if (ahead > 0f) mid -= fwd * ahead;
			}
		}
		mid += Vector3.down * (looseSag * 2f * loose);
		Vector3 avgDir = (dA + dB).sqrMagnitude > 1e-6f ? (dA + dB).normalized : dA;
		for (int sIdx = 0; sIdx < 2; sIdx++)
		{
			Vector3 off = avgDir * ((sIdx - 0.5f) * rho * 2.2f);
			pts.Clear();
			int sn = 20;
			for (int i = 0; i <= sn; i++)
			{
				float b = (float)i / sn;
				pts.Add(Bezier(inA + off, mid + off, inB + off, b));
			}
			Tube(L, pts);
		}

		// The knot in the middle of the span, with its tails.
		Vector3 across = (inB - inA).sqrMagnitude > 1e-8f ? (inB - inA).normalized : AnyPerp(avgDir);
		Vector3 knot = Bezier(inA, mid, inB, 0.5f);
		Vector3 outK = facing ? -fwd : Vector3.Cross(across, avgDir).normalized;
		KnotLump(L, knot, avgDir, across, outK, rho);
		float tail = t.tail + looseTail * loose;
		Tail(L, knot, across, tail, 0.3f, rho);
		Tail(L, knot, -across, tail * 0.8f, 0.2f, rho);
	}

	/// <summary>A few turns around one limb, starting and ending on its inner side (toward the
	/// other limb). Returns the inner point, where the span leaves.</summary>
	Vector3 Loop(Live L, Tie t, float loose, int turns, Vector3 c, Vector3 dir, Vector3 other,
		float R, float pitch, float length, int spt, int seedBase)
	{
		Vector3 u = Vector3.ProjectOnPlane(other - c, dir);
		u = u.sqrMagnitude > 1e-8f ? u.normalized : AnyPerp(dir);
		Vector3 v = Vector3.Cross(dir, u);
		float z0 = -length * 0.5f + looseSlide * loose;   // + = toward the elbow
		int n = spt * turns;
		pts2.Clear();
		for (int i = 0; i <= n; i++)
		{
			float tau = (float)i / spt;
			int turn = Mathf.Min((int)tau, turns - 1);
			float frac = tau - turn;
			int sk = Mathf.Min(seedBase + turn, Seeds - 2);
			float a = frac * Mathf.PI * 2f;
			Vector3 o = u * Mathf.Cos(a) + v * Mathf.Sin(a);
			float jt = Mathf.Lerp(L.jitter[sk], L.jitter[sk + 1], Smooth(frac));
			float wob = L.amp[sk] * Mathf.Sin(a + L.phase[sk]);
			float z = z0 + tau * pitch + loose * (looseTilt * wob + 0.6f * ropeRadius * jt);
			pts2.Add(Sag(c + o * R + dir * z, o, loose));
		}
		Tube(L, pts2);
		return c + u * (R + ropeRadius * 0.5f) + dir * (z0 + length * 0.5f);
	}

	void Lead(Live L, Vector3 from, Vector3 to, Vector3 lift, float rho)
	{
		pts.Clear();
		int n = 8;
		Vector3 bow = (from + to) * 0.5f + lift * rho;
		for (int i = 0; i <= n; i++) pts.Add(Bezier(from, bow, to, (float)i / n));
		Tube(L, pts);
	}

	void KnotLump(Live L, Vector3 c, Vector3 a, Vector3 b, Vector3 outward, float rho)
	{
		float r = rho * 1.7f;
		for (int loop = 0; loop < 2; loop++)
		{
			Vector3 e1 = Vector3.ProjectOnPlane(loop == 0 ? a : b, outward);
			e1 = e1.sqrMagnitude > 1e-8f ? e1.normalized : AnyPerp(outward);
			pts.Clear();
			int n = 14;
			for (int i = 0; i <= n; i++)
			{
				float ang = (float)i / n * Mathf.PI * 2f;
				pts.Add(c + (e1 * Mathf.Cos(ang) + outward * Mathf.Sin(ang)) * r);
			}
			Tube(L, pts);
		}
	}

	/// <summary>A rope end hanging from the knot: leaves along `side`, then falls.</summary>
	void Tail(Live L, Vector3 from, Vector3 side, float len, float spread, float rho)
	{
		pts.Clear();
		int n = 8;
		Vector3 dir0 = (side * spread + Vector3.down).normalized;
		Vector3 p = from;
		pts.Add(p);
		for (int i = 1; i <= n; i++)
		{
			float f = (float)i / n;
			Vector3 d = Vector3.Slerp(dir0, Vector3.down, f);
			p += d * (len / n);
			pts.Add(p);
		}
		Tube(L, pts);
	}

	Vector3 Sag(Vector3 p, Vector3 outward, float loose)
	{
		float under = Mathf.Max(0f, -Vector3.Dot(outward, Vector3.up));
		return p + Vector3.down * (looseSag * loose * under);
	}

	// ---------------------------------------------------------------------------------------
	// Shapes

	static Vector2 SuperEllipse(float a, float A, float B, float e)
	{
		float c = Mathf.Cos(a), s = Mathf.Sin(a);
		float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / e) * A;
		float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / e) * B;
		return new Vector2(x, y);
	}

	static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
	{
		float it = 1f - t;
		return a * (it * it) + b * (2f * it * t) + c * (t * t);
	}

	static float Smooth(float x) => x * x * (3f - 2f * x);

	static Vector3 AnyPerp(Vector3 a)
	{
		Vector3 p = Vector3.Cross(a, Vector3.up);
		if (p.sqrMagnitude < 1e-6f) p = Vector3.Cross(a, Vector3.right);
		return p.normalized;
	}

	// ---------------------------------------------------------------------------------------
	// Mesh

	void Begin(Live L)
	{
		L.verts.Clear(); L.norms.Clear(); L.uvs.Clear(); L.tris.Clear(); L.topo.Clear();
	}

	void End(Live L)
	{
		bool same = L.topo.Count == L.lastTopo.Count;
		for (int i = 0; same && i < L.topo.Count; i++) same = L.topo[i] == L.lastTopo[i];
		if (!same)
		{
			L.mesh.Clear();
			L.mesh.SetVertices(L.verts);
			L.mesh.SetNormals(L.norms);
			L.mesh.SetUVs(0, L.uvs);
			L.mesh.SetTriangles(L.tris, 0);
			L.lastTopo.Clear();
			L.lastTopo.AddRange(L.topo);
		}
		else
		{
			L.mesh.SetVertices(L.verts);
			L.mesh.SetNormals(L.norms);
			L.mesh.SetUVs(0, L.uvs);
		}
		L.mesh.RecalculateBounds();
	}

	/// <summary>A tube of ropeRadius along the polyline, capped at both ends. Frames are
	/// parallel-transported, so the rope doesn't twist along the turns.</summary>
	void Tube(Live L, List<Vector3> line)
	{
		int count = line.Count;
		if (count < 2) return;
		float rho = ropeRadius;
		int sd = Mathf.Max(3, sides);
		int ring = sd + 1;
		int baseIndex = L.verts.Count;
		L.topo.Add(count);

		Vector3 prevT = (line[1] - line[0]);
		prevT = prevT.sqrMagnitude > 1e-12f ? prevT.normalized : Vector3.forward;
		Vector3 N = AnyPerp(prevT);
		float along = 0f;

		for (int i = 0; i < count; i++)
		{
			Vector3 d = i == 0 ? line[1] - line[0]
				: i == count - 1 ? line[i] - line[i - 1]
				: line[i + 1] - line[i - 1];
			Vector3 T = d.sqrMagnitude > 1e-12f ? d.normalized : prevT;
			N = Vector3.ProjectOnPlane(N, T);
			N = N.sqrMagnitude > 1e-10f ? N.normalized : AnyPerp(T);
			Vector3 B = Vector3.Cross(T, N);
			if (i > 0) along += (line[i] - line[i - 1]).magnitude;
			for (int j = 0; j <= sd; j++)
			{
				float a = (float)j / sd * Mathf.PI * 2f;
				Vector3 dir = N * Mathf.Cos(a) + B * Mathf.Sin(a);
				L.verts.Add(line[i] + dir * rho);
				L.norms.Add(dir);
				L.uvs.Add(new Vector2(along / (4f * Mathf.PI * rho), (float)j / sd));
			}
			prevT = T;
		}

		for (int i = 0; i < count - 1; i++)
		{
			int r0 = baseIndex + i * ring, r1 = r0 + ring;
			for (int j = 0; j < sd; j++)
			{
				int v00 = r0 + j, v01 = r0 + j + 1, v10 = r1 + j, v11 = r1 + j + 1;
				L.tris.Add(v00); L.tris.Add(v11); L.tris.Add(v10);
				L.tris.Add(v00); L.tris.Add(v01); L.tris.Add(v11);
			}
		}

		// Caps: a centre vertex and a fan, facing out of each end.
		Vector3 t0 = (line[1] - line[0]).normalized;
		Vector3 t1 = (line[count - 1] - line[count - 2]).normalized;
		int c0 = L.verts.Count;
		L.verts.Add(line[0]); L.norms.Add(-t0); L.uvs.Add(Vector2.zero);
		int c1 = L.verts.Count;
		L.verts.Add(line[count - 1]); L.norms.Add(t1); L.uvs.Add(Vector2.zero);
		int first = baseIndex, last = baseIndex + (count - 1) * ring;
		for (int j = 0; j < sd; j++)
		{
			L.tris.Add(c0); L.tris.Add(first + j + 1); L.tris.Add(first + j);
			L.tris.Add(c1); L.tris.Add(last + j); L.tris.Add(last + j + 1);
		}
	}

	// ---------------------------------------------------------------------------------------
	// Lookups

	int FindBond(string name)
	{
		if (struggle == null || struggle.bonds == null) return -1;
		for (int i = 0; i < struggle.bonds.Length; i++)
			if (string.Equals(struggle.bonds[i].name, name, System.StringComparison.OrdinalIgnoreCase)) return i;
		return -1;
	}

	bool AnyBound()
	{
		foreach (BondStruggle.StruggleBond b in struggle.bonds) if (b.Bound) return true;
		return false;
	}

	void ResolveRig()
	{
		if (rig != null && rig.isHuman) return;
		rig = GetComponentInChildren<Animator>();
		if (rig == null || !rig.isHuman)
		{
			CassieRig cr = FindFirstObjectByType<CassieRig>();
			if (cr != null)
			{
				rig = cr.GetComponent<Animator>();
				if (rig == null) rig = cr.GetComponentInParent<Animator>();
				if (rig == null) rig = cr.GetComponentInChildren<Animator>();
			}
		}
		if (rig != null && !rig.isHuman) rig = null;
	}

	/// <summary>Her facing frame, the same way CassieHandsDriver gets it: hips to knees,
	/// flattened.</summary>
	bool Facing(out Vector3 right, out Vector3 up, out Vector3 fwd)
	{
		up = Vector3.up;
		right = fwd = Vector3.zero;
		Transform hl = rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
		Transform hr = rig.GetBoneTransform(HumanBodyBones.RightUpperLeg);
		Transform kl = rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
		Transform kr = rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);
		if (hl == null || hr == null || kl == null || kr == null) return false;
		Vector3 f = Vector3.ProjectOnPlane((kl.position + kr.position - hl.position - hr.position) * 0.5f, up);
		if (f.sqrMagnitude < 1e-6f) return false;
		fwd = f.normalized;
		right = Vector3.Cross(up, fwd);
		return true;
	}

	Material Fallback()
	{
		if (fallback != null) return fallback;
		Shader sh = Shader.Find("Universal Render Pipeline/Lit");
		if (sh == null) sh = Shader.Find("Standard");
		fallback = new Material(sh) { color = new Color(0.886f, 0.812f, 0.627f) };
		return fallback;
	}
}
