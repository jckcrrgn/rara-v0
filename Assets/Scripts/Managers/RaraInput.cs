// RaraInput.cs — Day 202. One place that reads the pad, so BondStruggle, PlayerController
// and MutterSystem agree on what was pressed this frame. Keyboard stays where it was
// (each script reads its own keys); this file is pad only.
//
// Sampled once per frame and cached, so any number of callers can ask for "pressed this
// frame" without one of them eating the edge.
//
// PAD MAP (Day 202; sticks Day 251)
//   left stick   flick L/R rocks        (LT held: move the chair instead)
//   right stick  select bond            (only with BondStruggle.chooseBond, Day 265)
//   RT           pull (struggle) · brace (he re-ties)
//   LT  (hold)   move layer
//   Day 265, feel for the give (BondStruggle.feelForTheGive): both sticks are her hands, no RT.
//   LT held, both are the chair's: left moves it, right flicked L/R rocks it.
//   D-pad        untie (follow the knot)
//   LB           hide hands / feign
//   A            pick up / set down (Day 214) · dismiss mutter (bubbleMode off only)
//   X            strike
//   Start        restart (LevelManager, Day 214)
//   Y            end card: open the owned channel (Day 215)
//
// PROMPTS (Day 215)
//   Buttons are read by position (south/west/...), so any pad the Input System knows
//   works: Xbox, PlayStation, Switch Pro, generic XInput/HID. Names above are Xbox.
//   Label(Button.X) gives the name on the player's pad ("X", "Square", "Y" on Switch).
//   Pad.usingPad = the last thing touched was the pad -> show pad prompts, else keys.
//
// SETUP
//   Input System package installed (Active Input Handling = Both): nothing to do.
//   Legacy only — add these in the Input Manager, or triggers / D-pad stay dead:
//     "RightTrigger"  Joystick Axis, 10th axis, Joy Num all, Dead 0.05, Sens 1
//     "LeftTrigger"   Joystick Axis,  9th axis, Joy Num all, Dead 0.05, Sens 1
//     "DPadX"         Joystick Axis,  6th axis, Joy Num all, Dead 0.1,  Sens 1
//     "DPadY"         Joystick Axis,  7th axis, Joy Num all, Dead 0.1,  Sens 1
//   (Windows XInput numbering. Same as StruggleProto's header, plus LeftTrigger.)
//   Legacy left stick arrives through Horizontal/Vertical, which also carry WASD —
//   harmless: BondStruggle treats WASD and the stick as the same direction input.

using UnityEngine;

public static class RaraInput
{
	public struct Pad
	{
		public bool connected;
		public Vector2 stick;      // left stick, -1..1 (Day 251: LT + stick moves the chair)
		public Vector2 look;       // Day 251: right stick, -1..1. Chooses the bond: she looks at it
		public bool pull;          // RT pressed this frame
		public bool pullHeld;      // Day 238: RT held (the cinch-duel brace)
		public bool moveLayer;     // LT held
		public int dpad;           // pressed this frame: -1 none, 0 up, 1 right, 2 down, 3 left
		public bool hide;          // LB pressed this frame
		public bool interact;      // A pressed this frame
		public bool interactHeld;  // A held (mutter release gate)
		public bool strike;        // X pressed this frame
		public bool restart;       // Start pressed this frame
		public bool secondary;     // Y pressed this frame (Day 215: end card channel link)
		public int rock;           // Day 251: left stick flicked left / right this frame, LT not held: -1, +1, 0
		public int flick;          // Day 265: the same for the right stick, LT or not
		public bool usingPad;      // Day 215: last input came from the pad (prompts follow this)
	}

	/// <summary>Pad buttons by position, Xbox names. Label() gives the player's pad's name.</summary>
	public enum Button { A, B, X, Y, LB, RB, LT, RT, Start, Select }

	/// <summary>
	/// Day 215: what this button is called on the connected pad. "X" on Xbox, "Square" on
	/// PlayStation, "Y" on Switch Pro. Falls back to the Xbox name with no pad.
	/// </summary>
	public static string Label(Button b)
	{
#if ENABLE_INPUT_SYSTEM
		var gp = UnityEngine.InputSystem.Gamepad.current;
		if (gp == null) return b.ToString();
		UnityEngine.InputSystem.Controls.ButtonControl c = b switch
		{
			Button.A => gp.buttonSouth,
			Button.B => gp.buttonEast,
			Button.X => gp.buttonWest,
			Button.Y => gp.buttonNorth,
			Button.LB => gp.leftShoulder,
			Button.RB => gp.rightShoulder,
			Button.LT => gp.leftTrigger,
			Button.RT => gp.rightTrigger,
			Button.Start => gp.startButton,
			_ => gp.selectButton,
		};
		// Device layouts name the button ("Cross", "L1", "Options"); the generic layout's
		// names are long ("Button South", "Left Shoulder") and its short names are Xbox.
		string name = c.displayName;
		if (string.IsNullOrEmpty(name) || name.Contains(" ") || name.Length > 8)
			name = string.IsNullOrEmpty(c.shortDisplayName) ? b.ToString() : c.shortDisplayName;
		return name;
#else
		return b.ToString();
#endif
	}

	const float TriggerPress = 0.6f;
	const float TriggerRelease = 0.3f;

	static int cachedFrame = -1;
	static Pad cached;

#if ENABLE_INPUT_SYSTEM
	static bool usingPadInit, lastUsedPad;
	static bool stickWasOut, ltWasHeld;   // Day 239: edges, so a resting / drifting stick can't lock it
	static bool moveLayerHeld;            // Day 252: LT hysteresis (press 0.2, release 0.1)
	static float ltPeak;                  // Day 252: diagnostic, the furthest a short press got
	static bool rockWasOut;               // Day 249: left-stick flick edge (the chair rock)
	static bool flickWasOut;              // Day 265: and the right stick's
	static float rumbleL, rumbleR;        // Day 263: what the pad was last told
#else
	static bool axesChecked, hasRT, hasLT, hasDpad;
	static bool rtHeld, dpadHeld;
#endif

	public static Pad Read()
	{
		if (cachedFrame == Time.frameCount) return cached;
		cachedFrame = Time.frameCount;
		cached = Sample();
		return cached;
	}

#if ENABLE_INPUT_SYSTEM
	/// <summary>Day 252: LT on ANY connected pad (Steam / DS4 tools can add a second, virtual
	/// one, and Gamepad.current flips between them), with its own lower press point and
	/// hysteresis like RT. Was a bare `Gamepad.current.leftTrigger > 0.6`, which Jack's pad
	/// stopped reaching. Logs when the layer engages, and the peak of a press that didn't.</summary>
	// Day 252: Jack's pad reports a full LT pull as only 0.27–0.31 (RT is fine), so the
	// press point sits well under that. A resting trigger reads 0, so 0.2 can't false-fire.
	const float LtPress = 0.2f, LtRelease = 0.1f;

	static bool ReadMoveLayer()
	{
		float lt = 0f;
		var pads = UnityEngine.InputSystem.Gamepad.all;
		for (int i = 0; i < pads.Count; i++) lt = Mathf.Max(lt, pads[i].leftTrigger.ReadValue());

		if (!moveLayerHeld && lt > LtPress)
		{
			moveLayerHeld = true;
			ltPeak = 0f;
			string names = "";
			for (int i = 0; i < pads.Count; i++) names += (i > 0 ? ", " : "") + pads[i].displayName;
			Debug.Log($"[RaraInput] LT down ({lt:F2}): moving the chair. Pads: {names}");
		}
		else if (moveLayerHeld && lt < LtRelease) moveLayerHeld = false;
		else if (!moveLayerHeld)
		{
			if (lt > 0.05f) ltPeak = Mathf.Max(ltPeak, lt);
			else if (ltPeak > 0f)
			{
				Debug.Log($"[RaraInput] LT only reached {ltPeak:F2} (needs {LtPress:F2}).");
				ltPeak = 0f;
			}
		}
		return moveLayerHeld;
	}
#endif

	static Pad Sample()
	{
		var p = new Pad { dpad = -1 };
#if ENABLE_INPUT_SYSTEM
		var gp = UnityEngine.InputSystem.Gamepad.current;
		if (gp == null) { usingPadInit = true; lastUsedPad = false; return p; }
		p.connected = true;
		p.stick = gp.leftStick.ReadValue();
		p.pull = gp.rightTrigger.wasPressedThisFrame;
		p.pullHeld = gp.rightTrigger.ReadValue() > TriggerRelease;
		p.moveLayer = ReadMoveLayer();
		if (gp.dpad.up.wasPressedThisFrame) p.dpad = 0;
		else if (gp.dpad.right.wasPressedThisFrame) p.dpad = 1;
		else if (gp.dpad.down.wasPressedThisFrame) p.dpad = 2;
		else if (gp.dpad.left.wasPressedThisFrame) p.dpad = 3;
		p.hide = gp.leftShoulder.wasPressedThisFrame;
		p.interact = gp.buttonSouth.wasPressedThisFrame;
		p.interactHeld = gp.buttonSouth.isPressed;
		p.strike = gp.buttonWest.wasPressedThisFrame;
		p.restart = gp.startButton.wasPressedThisFrame;
		p.secondary = gp.buttonNorth.wasPressedThisFrame;

		// Day 251 (Jack's scheme): the left stick is her body. Flicked left / right it rocks
		// the chair; with LT held (her hands gripping the seat) it hops and moves it. The
		// right stick is her eyes: it chooses the bond. Rock hysteresis: fires past 0.6,
		// mostly sideways, re-arms back under 0.3, so holding it doesn't repeat. A flick
		// that started under LT still has to come back to centre before it can rock.
		p.look = gp.rightStick.ReadValue();
		float lx = p.stick.x;
		if (!rockWasOut && Mathf.Abs(lx) > 0.6f && Mathf.Abs(lx) > Mathf.Abs(p.stick.y))
		{
			rockWasOut = true;
			if (!p.moveLayer) p.rock = lx > 0f ? 1 : -1;
		}
		else if (rockWasOut && Mathf.Abs(lx) < 0.3f) rockWasOut = false;
		float rx = p.look.x;
		if (!flickWasOut && Mathf.Abs(rx) > 0.6f && Mathf.Abs(rx) > Mathf.Abs(p.look.y)) { flickWasOut = true; p.flick = rx > 0f ? 1 : -1; }
		else if (flickWasOut && Mathf.Abs(rx) < 0.3f) flickWasOut = false;

		// Day 215: who touched what last. Pad wins at start if one is plugged in.
		// Day 239: every pad signal is an EDGE (pressed this frame, or a stick / trigger
		// crossing out of rest). Held states (a stick resting off-centre, a drifting axis, a
		// second virtual pad) used to count every frame, so the pad won every tie and the
		// prompts never flipped to keys. Keys also check the legacy anyKeyDown as a backstop.
		float stickMag = Mathf.Max(p.stick.sqrMagnitude, gp.rightStick.ReadValue().sqrMagnitude);
		bool stickOut = stickWasOut ? stickMag > 0.09f : stickMag > 0.36f;   // out past 0.6, back under 0.3
		bool stickEdge = stickOut && !stickWasOut;
		stickWasOut = stickOut;
		bool ltEdge = p.moveLayer && !ltWasHeld;
		ltWasHeld = p.moveLayer;
		bool padTouched = p.pull || ltEdge || stickEdge || p.dpad >= 0 || p.hide || p.interact ||
			p.strike || p.restart || p.secondary || gp.buttonEast.wasPressedThisFrame ||
			gp.selectButton.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame;
		var kb = UnityEngine.InputSystem.Keyboard.current;
		var mouse = UnityEngine.InputSystem.Mouse.current;
		bool keysTouched = (kb != null && kb.anyKey.wasPressedThisFrame) ||
			(mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) ||
			LegacyKeyDown();
		if (!usingPadInit) { usingPadInit = true; lastUsedPad = true; }
		bool was = lastUsedPad;
		if (padTouched) lastUsedPad = true;
		else if (keysTouched) lastUsedPad = false;
		if (was != lastUsedPad)
			Debug.Log($"[RaraInput] prompts -> {(lastUsedPad ? "pad" : "keys")}");
		p.usingPad = lastUsedPad;
#else
		if (!axesChecked)
		{
			axesChecked = true;
			hasRT = AxisExists("RightTrigger");
			hasLT = AxisExists("LeftTrigger");
			hasDpad = AxisExists("DPadX") && AxisExists("DPadY");
		}
		p.connected = Input.GetJoystickNames().Length > 0;
		p.stick = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

		if (hasRT)
		{
			float rt = Input.GetAxisRaw("RightTrigger");
			if (!rtHeld && rt > TriggerPress) { rtHeld = true; p.pull = true; }
			else if (rtHeld && rt < TriggerRelease) rtHeld = false;
			p.pullHeld = rtHeld;
		}
		if (hasLT) p.moveLayer = Input.GetAxisRaw("LeftTrigger") > TriggerPress;
		if (hasDpad) p.dpad = ReadDpad();

		p.interact = Input.GetKeyDown(KeyCode.JoystickButton0);    // A
		p.interactHeld = Input.GetKey(KeyCode.JoystickButton0);
		p.strike = Input.GetKeyDown(KeyCode.JoystickButton2);      // X
		p.hide = Input.GetKeyDown(KeyCode.JoystickButton4);        // LB
		p.restart = Input.GetKeyDown(KeyCode.JoystickButton7);     // Start
		p.secondary = Input.GetKeyDown(KeyCode.JoystickButton3);   // Y
		p.usingPad = p.connected;
#endif
		return p;
	}

#if ENABLE_INPUT_SYSTEM
	// Day 239: a keyboard key went down this frame (legacy, when Active Input Handling =
	// Both). anyKeyDown also fires for joystick buttons, so those are ruled out.
	static bool LegacyKeyDown()
	{
		try
		{
			if (!Input.anyKeyDown) return false;
			for (int i = 0; i < 20; i++)
				if (Input.GetKeyDown(KeyCode.JoystickButton0 + i)) return false;
			return true;
		}
		catch (System.InvalidOperationException) { return false; }   // Input System only
	}
#endif

	/// <summary>Day 263: how far the mouse moved this frame, in pixels.</summary>
	public static Vector2 MouseMove()
	{
#if ENABLE_INPUT_SYSTEM
		var mouse = UnityEngine.InputSystem.Mouse.current;
		return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
#else
		return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20f;
#endif
	}

	/// <summary>Day 263: shake the pad, 0..1 for each hand. The heavy motor sits in the left grip and the
	/// light one in the right. It keeps shaking until told otherwise, so whoever starts it stops it.</summary>
	public static void Rumble(float left, float right)
	{
#if ENABLE_INPUT_SYSTEM
		left = Mathf.Clamp01(left);
		right = Mathf.Clamp01(right);
		bool stop = left <= 0.01f && right <= 0.01f;
		if (stop) left = right = 0f;
		if (stop ? rumbleL == 0f && rumbleR == 0f : Mathf.Abs(left - rumbleL) + Mathf.Abs(right - rumbleR) < 0.03f) return;
		rumbleL = left;
		rumbleR = right;
		var pads = UnityEngine.InputSystem.Gamepad.all;
		for (int i = 0; i < pads.Count; i++) pads[i].SetMotorSpeeds(left, right);
#endif
	}

	/// <summary>Empty when the pad is fully usable; otherwise what's missing. HUD shows it.</summary>
	public static string Status()
	{
#if ENABLE_INPUT_SYSTEM
		return UnityEngine.InputSystem.Gamepad.current == null ? "PAD: none detected" : "";
#else
		Read();
		if (hasRT && hasLT && hasDpad) return "";
		return "PAD: " + (hasRT ? "" : "RT ") + (hasLT ? "" : "LT ") + (hasDpad ? "" : "D-pad ") +
			"not set up — see RaraInput.cs header";
#endif
	}

#if !ENABLE_INPUT_SYSTEM
	static bool AxisExists(string axis)
	{
		try { Input.GetAxisRaw(axis); return true; }
		catch (System.ArgumentException)
		{
			Debug.LogWarning($"RaraInput: no Input Manager axis '{axis}'. See RaraInput.cs header.");
			return false;
		}
	}

	static int ReadDpad()
	{
		float x = Input.GetAxisRaw("DPadX"), y = Input.GetAxisRaw("DPadY");
		if (dpadHeld)
		{
			if (Mathf.Abs(x) < 0.3f && Mathf.Abs(y) < 0.3f) dpadHeld = false;
			return -1;
		}
		int dir = -1;
		if (y > 0.5f) dir = 0; else if (x > 0.5f) dir = 1;
		else if (y < -0.5f) dir = 2; else if (x < -0.5f) dir = 3;
		if (dir >= 0) dpadHeld = true;
		return dir;
	}
#endif
}
