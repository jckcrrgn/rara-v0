using UnityEngine;
using GuardState = GuardController.GuardState;

/// <summary>
/// Day 268 (Jack): "she should look towards him when he enters."
///
/// THE BRIEF: the door goes. She wants to know who it is, how close he is and how long she's got. He's coming in behind her, and
/// she's tied to a chair. So her head comes round first, over her shoulder, and then as much of her chest as the ropes let
/// her. She watches him all the way in and looks him in the eye. Then she turns her back on him: nothing to see here.
///
/// Two more, from the same day's other note. When he runs at her she can't take her eyes off him, and she shrinks away as he gets to her.
/// When she's slipped every rope behind his back she watches him out of the door.
///
/// HOW: GuardController says where he is (Face: the door, until he's through it). This turns her chest with everything else
/// that bends it, and then her neck and head on top of the finished pose, the way she talks to him after the strike. The
/// rest of her goes on with what it was doing: her hands stay on their knot, and her shoulders are still the beat.
///
/// Nobody in the room, nothing to look at: it does nothing at all. ChairRestraint puts this on her when the level starts, as
/// it does CassieChairDriver.
/// </summary>
public class CassieLookDriver : CassieRigLayer
{
	[Header("References (empty = found)")]
	[SerializeField] private PlayerController player;
	[SerializeField] private BondStruggle struggle;
	[SerializeField] private CassieStruggleDriver torso;
	[SerializeField] private CassieStrikeDriver strike;
	[SerializeField] private BondRopes ropes;

	[Header("Looking round")]
	[Tooltip("How far round her head goes from her chest (deg). Past about 55 the player sees the back of it.")]
	[Range(0f, 90f)] [SerializeField] private float turnHead = 55f;
	[Tooltip("How far her chest goes round with it, and the same while her hands are at a knot (deg).")]
	[SerializeField] private Vector2 turnBody = new Vector2(20f, 7f);
	[Tooltip("Seconds from the door to her head moving.")]
	[SerializeField] private float startled = 0.1f;
	[Tooltip("How long she takes to look round, and to look away again (s, about a third of the whole move).")]
	[SerializeField] private Vector2 takes = new Vector2(0.1f, 0.2f);
	[Tooltip("The fastest her head turns (deg/s). Out of a pull it has half a circle to go, and without this it whips round.")]
	[SerializeField] private float fastest = 520f;
	[Tooltip("Once we can see him she looks him in the eye this long (s), and then turns away.")]
	[SerializeField] private float holdsHisEye = 0.8f;

	[Header("He's running at her")]
	[Tooltip("She starts to shrink from him when he's this close, and can't get any further when he's this close (m).")]
	[SerializeField] private Vector2 shrinksAt = new Vector2(3f, 1.4f);
	[Tooltip("Hunched over, leaning away from him (deg).")]
	[SerializeField] private Vector2 shrinks = new Vector2(11f, 9f);

	const float NeckShare = 0.4f;
	const float Furthest = 70f;    // her face from her chest, whichever way she's bent (deg)

	private Animator _animator;
	private Transform _chest, _neck, _head;
	private bool _looking;
	private float _since, _met, _w, _wVel, _far, _round, _turn, _turnVel, _shrink, _shrinkVel;

	protected override void DeclareBones()
	{
		Declare(HumanBodyBones.Spine);
		Declare(HumanBodyBones.Neck);
		Declare(HumanBodyBones.Head);
	}

	protected override void Awake()
	{
		if (order == 0) order = 6;   // put on her in code, after CassieChairDriver (5): this is the last word on where her face is
		base.Awake();
		if (player == null) player = FindFirstObjectByType<PlayerController>();
		if (struggle == null && player != null) struggle = player.GetComponent<BondStruggle>();
		if (torso == null) torso = GetComponent<CassieStruggleDriver>();
		if (strike == null) strike = GetComponent<CassieStrikeDriver>();
		if (ropes == null) ropes = FindFirstObjectByType<BondRopes>();
		_animator = GetComponent<Animator>();
		if (_animator == null || !_animator.isHuman) return;
		_head = _animator.GetBoneTransform(HumanBodyBones.Head);
		_neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
		_chest = _neck != null ? _neck.parent : null;
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (struggle != null) struggle.OnLightsBack += FaceFront;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		if (struggle != null) struggle.OnLightsBack -= FaceFront;
	}

	// He's had her in the dark for a few seconds. She isn't still looking round when the lights come back.
	private void FaceFront()
	{
		_looking = false;
		_since = _met = _w = _wVel = _turn = _turnVel = _shrink = _shrinkVel = 0f;
	}

	/// <summary>Is there somebody to look at?</summary>
	private bool Look(GuardController him, float dt)
	{
		GuardState at = him.CurrentState;
		if (at == GuardState.Caught) return _looking;                       // it's going dark. She stays as she is
		if (at == GuardState.Rushing) return true;
		if (struggle.SlippedOut) return him.OnHisWayOut;
		bool comingIn = him.DoorIsOpen && (at == GuardState.Approaching || at == GuardState.AtDoor
			|| at == GuardState.LeanIn || at == GuardState.Checking);
		if (!comingIn) { _met = 0f; return false; }
		if (him.Attention >= him.SeenAttention) _met += dt;                  // he can see her when we can see him
		return _met < holdsHisEye;
	}

	public override void Contribute(float dt)
	{
		GuardController him = GuardController.Instance;
		bool look = him != null && struggle != null && _head != null && !(strike != null && strike.OwnsArms)
			&& !(player.CurrentRestraint is ChairRestraint chair && chair.IsTipped) && Look(him, dt);
		if (look != _looking) { _looking = look; _since = 0f; }
		_since += dt;
		if (!look && _w < 0.001f) { _w = _wVel = _turn = _turnVel = _shrink = _shrinkVel = 0f; return; }
		if (dt > 0f) Turn(him, look, dt);

		float away = _shrink * shrinks.y * Mathf.Sign(_round);               // he's on her right: over to her left
		AddLocalEuler(HumanBodyBones.Spine, _shrink * shrinks.x * 0.5f, _turn * 0.4f, away * 0.5f);
		if (torso != null) torso.Ribs(new Vector3(_shrink * shrinks.x * 0.5f, _turn * 0.6f, away * 0.5f));
	}

	private void Turn(GuardController him, bool look, float dt)
	{
		if (him != null)
		{
			// Right behind her she keeps to the side she started on.
			Vector3 to = Quaternion.Inverse(_animator.transform.rotation) * (him.Face - _head.position);
			float round = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
			_round = _w > 0.001f ? _round + Mathf.DeltaAngle(_round, round) : round;
		}

		// Her head leads. Her chest comes after it, as far as it can.
		bool on = look && _since > startled;
		_w = Mathf.SmoothDamp(_w, on ? 1f : 0f, ref _wVel, on ? takes.x : takes.y, fastest / Mathf.Max(_far, 45f), dt);
		float body = struggle.HandsOut ? turnBody.y : turnBody.x;
		_turn = Mathf.SmoothDamp(_turn, on ? Mathf.Clamp(_round * 0.4f, -body, body) : 0f, ref _turnVel, on ? 0.17f : 0.22f, Mathf.Infinity, dt);

		bool running = look && (him.CurrentState == GuardState.Rushing || (him.CurrentState == GuardState.Caught && _shrink > 0f));
		float near = running ? Mathf.InverseLerp(shrinksAt.x, shrinksAt.y, Vector3.Distance(him.Face, _head.position)) : 0f;
		_shrink = Mathf.SmoothDamp(_shrink, near, ref _shrinkVel, 0.08f, Mathf.Infinity, dt);
	}

	/// <summary>Her face, on top of the finished pose. Level with the chair, whichever way the rest of her is bent.</summary>
	public override void PostApply(float dt)
	{
		if (_w < 0.001f || ropes == null || !ropes.PartFrame(_chest, out Quaternion chest) || !ropes.PartFrame(_head, out Quaternion face)) return;
		GuardController him = GuardController.Instance;
		if (him == null) return;
		Quaternion facing = _animator.transform.rotation, back = Quaternion.Inverse(facing);
		Vector3 to = back * (him.Face - _head.position), side = back * (chest * Vector3.right);
		float body = Mathf.Atan2(-side.z, side.x) * Mathf.Rad2Deg;
		float down = Mathf.Atan2(-to.y, Mathf.Sqrt(to.x * to.x + to.z * to.z)) * Mathf.Rad2Deg;
		Quaternion look = facing * Quaternion.Euler(Mathf.Clamp(down, -20f, 20f), Mathf.Clamp(_round, body - turnHead, body + turnHead), 0f);
		Quaternion goal = Quaternion.RotateTowards(chest, look, Furthest);
		_far = Quaternion.Angle(face, goal);
		goal = Quaternion.Slerp(face, goal, _w);
		_neck.rotation = Quaternion.Slerp(Quaternion.identity, goal * Quaternion.Inverse(face), NeckShare) * _neck.rotation;
		ropes.PartFrame(_head, out face);
		_head.rotation = goal * Quaternion.Inverse(face) * _head.rotation;
	}
}
