using UnityEngine;

/// <summary>
/// Day 263. A STAND-IN mouth. Cassie_D136 has none, modelled or painted: the gag has covered the spot for the
/// whole demo. Now she pulls the gag down and talks, so until she gets a real one this inks a smirk on her
/// face, in the same black as her eyes, and opens it with her line. It only shows once the gag is off it.
/// Settings are on CassieGagDriver, which owns this. Switch it off there when her face has its own mouth.
/// </summary>
[System.Serializable]
public class CassieMouth
{
	[Tooltip("Off = no mouth, just her face as painted.")]
	public bool draw = true;
	[Tooltip("Corner to corner (m).")]
	public float width = 0.042f;
	[Tooltip("Height above her Head bone (m). Her nose ends at 0.04, her chin at -0.01.")]
	public float height = 0.021f;
	[Tooltip("How thick the line is when it's shut (m).")]
	public float line = 0.003f;
	[Tooltip("How much higher one corner sits (m): the smirk. + = her right corner, the one away from her hand.")]
	public float smirk = 0.008f;
	[Tooltip("How far it opens on an 'ah' (m).")]
	public float open = 0.011f;
	public Color ink = new Color(0.03f, 0.02f, 0.02f);

	const int Steps = 14;
	GameObject go;
	MeshRenderer mr;
	Mesh mesh;
	Material mat;
	readonly Vector3[] verts = new Vector3[(Steps + 1) * 2];
	float jaw;   // how open it is now, 0 to 1, eased

	/// <summary>Draws it on her face. `head` is her Head bone, `frame` the way her face points. `line` is what
	/// she's saying and `through` how far into it she is, or null when she's quiet.</summary>
	public void Show(Vector3 head, Quaternion frame, Material like, string line, float through, float dt)
	{
		if (!draw || like == null) { Hide(); return; }
		if (go == null) Make(like);
		mr.enabled = true;
		go.transform.position = head;
		go.transform.rotation = frame;
		float want = 0f;
		if (!string.IsNullOrEmpty(line))
			want = Shape(line[Mathf.Clamp(Mathf.FloorToInt(through * line.Length), 0, line.Length - 1)]);
		jaw = Mathf.Lerp(jaw, want, 1f - Mathf.Exp(-dt / 0.035f));
		Draw();
	}

	/// <summary>How open it is now, 0 to 1.</summary>
	public float Jaw => jaw;

	public void Hide() { if (mr != null) mr.enabled = false; }

	public void Clear()
	{
		if (go != null) Object.Destroy(go);
		if (mesh != null) Object.Destroy(mesh);
		if (mat != null) Object.Destroy(mat);
		go = null;
	}

	/// <summary>How far a letter opens it. Lips meet on m, b and p.</summary>
	static float Shape(char c)
	{
		switch (char.ToLowerInvariant(c))
		{
			case 'a': case 'o': return 1f;
			case 'e': case 'i': case 'u': case 'y': return 0.7f;
			case 'm': case 'b': case 'p': case '.': case ',': case '!': case '?': return 0f;
			case 'f': case 'v': case 'w': return 0.15f;
			case ' ': return 0.2f;
			default: return 0.4f;
		}
	}

	void Make(Material like)
	{
		go = new GameObject("Cassie's mouth (stand-in)");
		mesh = new Mesh { name = "Mouth (stand-in)" };
		mesh.MarkDynamic();
		mat = new Material(like) { name = "Mouth ink (runtime)" };
		if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ink);
		if (mat.HasProperty("_Color")) mat.SetColor("_Color", ink);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		mr = go.AddComponent<MeshRenderer>();
		mr.sharedMaterial = mat;
		mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

		var norms = new Vector3[verts.Length];
		var uvs = new Vector2[verts.Length];
		var tris = new int[Steps * 6];
		for (int i = 0; i < verts.Length; i++) norms[i] = Vector3.forward;
		for (int i = 0; i < Steps; i++)
		{
			int a = i * 2, t = i * 6;   // a = top, a + 1 = bottom, left to right as she'd see it
			tris[t] = a; tris[t + 1] = a + 1; tris[t + 2] = a + 2;
			tris[t + 3] = a + 2; tris[t + 4] = a + 1; tris[t + 5] = a + 3;
		}
		Draw();
		mesh.normals = norms;
		mesh.uv = uvs;
		mesh.triangles = tris;
	}

	void Draw()
	{
		for (int i = 0; i <= Steps; i++)
		{
			float u = 2f * i / Steps - 1f;   // -1 her left corner, 1 her right
			float full = 1f - u * u, x = u * width * 0.5f;
			float corner = Mathf.Clamp01((u + 0.25f) / 1.25f);
			float y = height + smirk * corner * corner - 0.0015f * full;
			float half = line * (0.35f + 0.65f * full) * 0.5f, gape = open * jaw * Mathf.Sqrt(full);
			verts[i * 2] = OnFace(x, y + half + gape * 0.25f);
			verts[i * 2 + 1] = OnFace(x, y - half - gape * 0.75f);
		}
		mesh.vertices = verts;
		mesh.RecalculateBounds();
	}

	/// Just off her skin. Measured on D136: her lips slope out going up, and fall away past 18 mm from the middle.
	static Vector3 OnFace(float x, float y)
	{
		float a = Mathf.Abs(x);
		return new Vector3(x, y, 0.1115f + 0.45f * (y - 0.018f) - 0.1f * Mathf.Min(a, 0.018f) - 0.37f * Mathf.Max(0f, a - 0.018f));
	}
}
