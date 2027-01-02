using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Day 268: the boxes he's made of. He's one unrigged mesh, twelve loose boxes, so to move an arm or a
/// leg a copy of his upright model stands in for it and the boxes in that are moved. This finds them and
/// keeps the copy. GuardBroom moves them while he sweeps (it was written there, Day 263), GuardRun while
/// he runs. The rest of the time he's the model as it always was.
///
/// "His space": metres, from the floor between his feet, z the way he faces, x his right.
///
/// SETUP: needs Read/Write on in Guard_D133's import settings, or his arms and legs stay where they are.
/// </summary>
public class GuardBoxes
{
	public enum Box { FootR, FootL, LegR, LegL, Hips, Chest, Head, ArmR, ArmL, HandR, HandL }

	readonly MeshFilter standing;
	readonly Quaternion facing;           // his space -> the Guard object's
	Mesh original, posed;
	Vector3[] restV, restN, outV, outN;   // rest: his space. out: the model's space
	Box[] box;
	Vector3 origin, unscale;              // his space -> the model's
	Quaternion toModel;

	/// <summary>There's a copy of him to move.</summary>
	public bool Ready => posed != null;
	/// <summary>The middle of him.</summary>
	public Vector3 Mid { get; private set; } = new Vector3(0.124f, 0f, -0.06f);
	/// <summary>Where his hands hang, and what from.</summary>
	public Vector3 HandR { get; private set; } = new Vector3(0.437f, 0.852f, 0.148f);
	public Vector3 HandL { get; private set; } = new Vector3(-0.188f, 0.852f, 0.148f);
	public Vector3 ShoulderR { get; private set; } = new Vector3(0.444f, 1.47f, 0.145f);
	public Vector3 ShoulderL { get; private set; } = new Vector3(-0.195f, 1.47f, 0.145f);
	public float ArmLength { get; private set; } = 0.618f;
	/// <summary>The bottom of each leg, where his shoes are.</summary>
	public Vector3 AnkleR { get; private set; }
	public Vector3 AnkleL { get; private set; }
	/// <summary>What he's drawn with.</summary>
	public Material Look { get; }

	/// <param name="standingModel">His upright model.</param>
	/// <param name="guard">The Guard object it's under.</param>
	/// <param name="facingOffset">GuardController's: that object's rotation = his heading * facingOffset.</param>
	public GuardBoxes(GameObject standingModel, Transform guard, Quaternion facingOffset)
	{
		facing = Quaternion.Inverse(facingOffset);
		standing = standingModel != null ? standingModel.GetComponentInChildren<MeshFilter>(true) : null;
		if (standing == null) return;
		Renderer drawn = standing.GetComponent<Renderer>();
		Look = drawn != null ? drawn.sharedMaterial : null;
		Find(guard);
	}

	void Find(Transform guard)
	{
		if (standing.sharedMesh == null) return;
		original = standing.sharedMesh;
		if (!original.isReadable)
		{
			Debug.LogWarning($"[GuardBoxes] {original.name} isn't readable, so he sweeps and runs without moving his arms or legs. " +
				"Turn on Read/Write in Guard_D133's import settings.");
			return;
		}
		Transform t = standing.transform;
		// Down from the Guard object to the model (it may sit under a holder).
		Quaternion modelRot = Quaternion.identity;
		Vector3 modelPos = Vector3.zero, modelScale = t.localScale;
		for (Transform k = t; k != null && k != guard; k = k.parent)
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
		origin = toHis * modelPos;
		unscale = new Vector3(1f / modelScale.x, 1f / modelScale.y, 1f / modelScale.z);
		toModel = Quaternion.Inverse(modelRot) * facing;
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
			bool right = side > 0f;
			Box k;
			if (Mathf.Abs(side) > 0.14f * tall && up > 0.4f)
			{
				bool isHand = up < 0.56f;
				k = isHand ? (right ? Box.HandR : Box.HandL) : (right ? Box.ArmR : Box.ArmL);
				if (isHand) { hands++; if (right) HandR = c; else HandL = c; }
				else
				{
					arms++;
					Vector3 joint = new Vector3(c.x, hi[r].y - 0.05f, c.z);
					if (right) ShoulderR = joint; else ShoulderL = joint;
				}
			}
			else if (up > 0.4f) k = up > 0.86f ? Box.Head : up > 0.53f ? Box.Chest : Box.Hips;
			else if (up > 0.1f)
			{
				k = right ? Box.LegR : Box.LegL;
				Vector3 ankle = new Vector3(c.x, lo[r].y, c.z);
				if (right) AnkleR = ankle; else AnkleL = ankle;
			}
			else k = right ? Box.FootR : Box.FootL;
			if (k == Box.Head) Mid = new Vector3(midX, 0f, c.z);
			kind[r] = k;
		}
		if (arms != 2 || hands != 2)
		{
			Debug.LogWarning($"[GuardBoxes] Found {arms} arms and {hands} hands on {original.name}, so he sweeps and runs without moving them.");
			return;
		}
		for (int i = 0; i < count; i++) box[i] = kind[Root(i)];
		ArmLength = (HandR - ShoulderR).magnitude;

		posed = Object.Instantiate(original);
		posed.name = original.name + " (moving)";
		posed.MarkDynamic();
	}

	// -------------------------------------------------------------------------
	// Moving them: every corner from where it is at rest to where it goes, then Draw
	// -------------------------------------------------------------------------

	public int Count => restV.Length;
	public Box Of(int i) => box[i];
	public Vector3 At(int i) => restV[i];
	public Vector3 Normal(int i) => restN[i];

	public void Put(int i, Vector3 at, Vector3 normal)
	{
		outV[i] = Vector3.Scale(toModel * (at - origin), unscale);
		outN[i] = toModel * normal;
	}

	public void Draw()
	{
		posed.vertices = outV;
		posed.normals = outN;
		posed.RecalculateBounds();
	}

	/// <summary>The copy, or the model as it is.</summary>
	public void Show(bool moving)
	{
		if (posed == null || standing == null) return;
		Mesh want = moving ? posed : original;
		if (standing.sharedMesh != want) standing.sharedMesh = want;
	}

	/// <summary>A box made longer or shorter along `down` (1 = as it is). `q` is from the joint it hangs by.</summary>
	public static Vector3 Stretch(Vector3 q, Vector3 down, float s) => q + down * (Vector3.Dot(q, down) * (s - 1f));

	/// <summary>The scene's going.</summary>
	public void Clear()
	{
		if (posed != null) Object.Destroy(posed);
	}
}
