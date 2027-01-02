using UnityEngine;

/// <summary>
/// What's left of the bottle once she's hit him with it: the neck and a jagged edge, still in her fist (Day 267).
///
/// Jack's brief has her ready in case he's not down, with the bottle still in her right hand. But it shatters when it
/// lands, so the neck stays. She holds it up at him, broken end first, and tosses it back over her shoulder as she
/// relaxes. That's how you know she's satisfied he's down.
///
/// BottleSmashOnContact leaves one when it hides the whole bottle. Nothing to wire: it's made here, out of the same
/// glass, in the size of the bottle's own neck. Once she lets go it's an ordinary falling object, on the shards' layer.
/// </summary>
[DefaultExecutionOrder(100)]   // after CassieRig has posed her, so it leaves from where her hand is
public class BottleNeck : MonoBehaviour
{
	/// <summary>How far she's eased off when she lets go of it, 0 to 1: halfway through the flick of her wrist.</summary>
	private const float LetsGoAt = 0.03f;
	/// <summary>How fast it turns over in the air (radians a second).</summary>
	private const float Tumble = 7f;
	/// <summary>How soon it stops rolling on the floor. Unity's own 0.05 would have it roll for half a minute.</summary>
	private const float Settles = 4f;

	// The bottle from its lip (-) to where it broke (+): how far along, how wide (m). 0 is the middle of its neck.
	private static readonly Vector2[] Shape = { new Vector2(-0.044f, 0.012f), new Vector2(0.034f, 0.0105f), new Vector2(0.044f, 0.02f), new Vector2(0.069f, 0.041f) };
	// How far along each of its sides broke. Five teeth, no two alike.
	private static readonly float[] Teeth = { 0.080f, 0.114f, 0.152f, 0.106f, 0.084f, 0.128f, 0.092f, 0.078f, 0.120f, 0.160f, 0.122f, 0.088f, 0.102f, 0.140f, 0.098f, 0.082f };
	private const float Thick = 0.006f;

	private CassieStrikeDriver _strike;
	private bool _held, _landed;
	private Mesh _mesh;
	private Material _edge;
	private Rigidbody _body;

	/// <summary>Leaves the neck of `bottle` in the hand it hangs from.</summary>
	/// <param name="at">Where the middle of the neck is in her hand (m: towards her palm, her knuckles, her thumb).</param>
	public static void Leave(CassieStrikeDriver strike, GameObject bottle, Vector3 at)
	{
		Transform hand = bottle.transform.parent;
		var glass = bottle.GetComponentInChildren<MeshRenderer>(true);
		if (strike == null || !strike.MakingSure || hand == null || glass == null) return;

		var go = new GameObject("BottleNeck") { layer = Mathf.Max(0, LayerMask.NameToLayer("Shard")) };
		if (!strike.SwingsRight) at.x = -at.x;
		go.transform.SetPositionAndRotation(hand.position + hand.rotation * at, hand.rotation);   // the broken end is out by her thumb
		go.transform.SetParent(hand, true);
		var neck = go.AddComponent<BottleNeck>();
		neck._strike = strike;
		neck._held = true;
		neck._mesh = Build();
		go.AddComponent<MeshFilter>().sharedMesh = neck._mesh;
		neck._edge = new Material(glass.sharedMaterial) { name = "Cut glass" };   // catches the light, so it reads from across the room
		neck._edge.SetColor("_BaseColor", new Color(0.66f, 0.8f, 0.58f));
		neck._edge.SetFloat("_AmbientStrength", 1f);
		neck._edge.SetFloat("_OutlineWidth", 0f);
		go.AddComponent<MeshRenderer>().sharedMaterials = new[] { glass.sharedMaterial, neck._edge };
		strike.Armed = true;
	}

	void LateUpdate()
	{
		if (!_held) return;
		if (_strike == null || _strike.Eased > LetsGoAt) LetGo();
	}

	private void LetGo()
	{
		_held = false;
		transform.SetParent(null, true);
		var shape = gameObject.AddComponent<CapsuleCollider>();
		shape.direction = 2;
		shape.radius = 0.034f;
		shape.height = 0.17f;
		shape.center = new Vector3(0f, 0f, 0.035f);
		PlayerController her = _strike != null ? _strike.GetComponentInParent<PlayerController>() : null;
		if (her != null)   // it falls past her and her chair, not onto the box round them
			foreach (Collider c in her.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(shape, c, true);

		_body = gameObject.AddComponent<Rigidbody>();
		_body.mass = 0.1f;
		_body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
		if (_strike == null) return;
		// If she only opened her hand, it would fall through her own arm and the seat.
		Vector3 toss = _strike.Toss;
		_body.AddForce(toss, ForceMode.VelocityChange);
		_body.AddTorque(Vector3.Cross(Vector3.up, toss).normalized * Tumble, ForceMode.VelocityChange);
	}

	void OnCollisionEnter(Collision hit)
	{
		if (_held || _landed) return;
		_landed = true;
		_body.angularDamping = Settles;
		if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(Resources.Load<AudioClip>("BottleNeck/clink"), 0.5f);   // a stand-in, for the SFX pass
	}

	void OnDestroy()
	{
		if (_mesh != null) Destroy(_mesh);
		if (_edge != null) Destroy(_edge);
	}

	/// <summary>Its neck, its shoulder and the teeth, and the inside of it as far as its neck. Every face is flat.</summary>
	private static Mesh Build()
	{
		int n = Teeth.Length, rings = Shape.Length;
		var points = new System.Collections.Generic.List<Vector3>();
		var normals = new System.Collections.Generic.List<Vector3>();
		var glass = new System.Collections.Generic.List<int>();
		var edge = new System.Collections.Generic.List<int>();

		Vector3 Out(int i) => new Vector3(Mathf.Cos(2f * Mathf.PI * i / n), Mathf.Sin(2f * Mathf.PI * i / n), 0f);
		Vector3 Side(int ring, int i, float inside) => ring < rings
			? Out(i) * (Shape[ring].y - inside) + Vector3.forward * Shape[ring].x
			: Out(i) * (Shape[rings - 1].y - inside) + Vector3.forward * Teeth[i % n];
		void Face(System.Collections.Generic.List<int> to, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
		{
			Vector3 normal = Vector3.Cross(b - a, c - a);
			if (Vector3.Dot(normal, facing) < 0f) { (b, c) = (c, b); normal = -normal; }
			foreach (Vector3 p in new[] { a, b, c }) { to.Add(points.Count); points.Add(p); normals.Add(normal.normalized); }
		}
		void Four(System.Collections.Generic.List<int> to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing) { Face(to, a, b, c, facing); Face(to, a, c, d, facing); }

		for (int i = 0; i < n; i++)
		{
			Vector3 mid = Out(i) + Out(i + 1);
			for (int r = 0; r < rings; r++) Four(glass, Side(r, i, 0f), Side(r, i + 1, 0f), Side(r + 1, i + 1, 0f), Side(r + 1, i, 0f), mid);
			for (int r = 2; r < rings; r++) Four(glass, Side(r, i, Thick), Side(r, i + 1, Thick), Side(r + 1, i + 1, Thick), Side(r + 1, i, Thick), -mid);
			Face(glass, Side(0, i, 0f), Side(0, i + 1, 0f), Vector3.forward * Shape[0].x, Vector3.back);
			Face(glass, Side(2, i, Thick), Side(2, i + 1, Thick), Vector3.forward * Shape[2].x, Vector3.forward);
			Four(edge, Side(rings, i, 0f), Side(rings, i + 1, 0f), Side(rings, i + 1, Thick), Side(rings, i, Thick), Vector3.forward);
		}
		var mesh = new Mesh { name = "BottleNeck" };
		mesh.SetVertices(points);
		mesh.SetNormals(normals);
		mesh.subMeshCount = 2;
		mesh.SetTriangles(glass, 0);
		mesh.SetTriangles(edge, 1);
		mesh.RecalculateBounds();
		return mesh;
	}
}
