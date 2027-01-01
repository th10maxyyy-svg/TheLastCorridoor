using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;

/// <summary>
/// KEYBOARD, MOUSE AND CONTROLLER in one place. The whole game asks here instead of UnityEngine.Input:
///   Pad.Down(KeyCode.E)   pressed in this frame, on the keyboard or the button of the controller that means the same
///   Pad.Held(...)         is held        Pad.Axis("Mouse X")   mouse + right stick        Pad.Dir   one step in a menu (cross / left stick)
/// The layout:  left stick walk - right stick look - LT or L3 run - B crouch / back - X use - A breath, skip, confirm - Y headlamp - RB look behind -
///              RT taser - cross down drop - VIEW journal - MENU pause.
/// Every text that names a key changes with the device that was used last (Pad.Say, Pad.Label). The controller trembles with the
/// heart of the player and with every hit (PlayerFeel.Rumble).
/// </summary>
[DefaultExecutionOrder(-900)]
public class Pad : MonoBehaviour
{
    private static Pad inst;
    private static bool running;                       // L3: he runs until the stick is let go
    private static Vector2 step;
    private static float stepAt;
    private static Vector2 stepWas;
    private float low, high;
    private bool inGame;

    /// <summary>The controller was used last (not keyboard or mouse).</summary>
    public static bool Active { get; private set; }
    /// <summary>One step in a menu in this frame (first push at once, then repeated while held).</summary>
    public static Vector2 Dir => step;
    /// <summary>Something is on the screen that B closes.</summary>
    public static bool InMenu { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        Active = false; running = false; step = stepWas = Vector2.zero; labels.Clear();
        GameObject go = new GameObject("[Pad]") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        inst = go.AddComponent<Pad>();
    }

    // ------------------------------------------------------------------ questions
    public static bool Down(KeyCode k)
    {
        if (Input.GetKeyDown(k)) return true;
        Gamepad g = Gamepad.current;
        if (g == null) return false;
        if (k == KeyCode.Escape) return g.startButton.wasPressedThisFrame || InMenu && g.buttonEast.wasPressedThisFrame;
        if (k == KeyCode.LeftControl && InMenu) return false;
        ButtonControl b = Button(g, k);
        return b != null && b.wasPressedThisFrame;
    }

    public static bool Held(KeyCode k)
    {
        if (Input.GetKey(k)) return true;
        Gamepad g = Gamepad.current;
        if (g == null) return false;
        if (k == KeyCode.LeftShift) return running || g.leftTrigger.ReadValue() > 0.35f;
        ButtonControl b = Button(g, k);
        return b != null && b.isPressed;
    }

    /// <summary>Left mouse button or the right trigger.</summary>
    public static bool Fire => Input.GetMouseButtonDown(0) || Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame;

    /// <summary>Any key, mouse button or controller button in this frame.</summary>
    public static bool AnyDown => Input.anyKeyDown || Input.GetMouseButtonDown(0) || PadButton(Gamepad.current);

    /// <summary>"Horizontal", "Vertical", "Mouse X", "Mouse Y".</summary>
    public static float Axis(string name)
    {
        float v = Input.GetAxis(name);
        Gamepad g = Gamepad.current;
        if (g == null) return v;
        switch (name)
        {
            case "Horizontal": return Mathf.Clamp(v + g.leftStick.ReadValue().x, -1f, 1f);
            case "Vertical": return Mathf.Clamp(v + g.leftStick.ReadValue().y, -1f, 1f);
            case "Mouse X": return v + Curve(g.rightStick.ReadValue()).x * 95f * Time.deltaTime;        // (the player turns 2 degrees for 1: 190 degrees in a second)
            case "Mouse Y": return v + Curve(g.rightStick.ReadValue()).y * 62f * Time.deltaTime;
        }
        return v;
    }

    /// <summary>How fast he walks with a half pushed stick (1 on the keyboard).</summary>
    public static float Pace(Vector2 move) => Gamepad.current != null && Gamepad.current.leftStick.ReadValue() != Vector2.zero && !Held(KeyCode.LeftShift) ? Mathf.Clamp(move.magnitude, 0.35f, 1f) : 1f;

    // fine near the middle, fast at the edge
    private static Vector2 Curve(Vector2 s) { float m = s.magnitude; return m < 0.001f ? Vector2.zero : s / m * Mathf.Pow(Mathf.Min(1f, m), 1.7f); }

    private static ButtonControl Button(Gamepad g, KeyCode k)
    {
        switch (k)
        {
            case KeyCode.E: return g.buttonWest;
            case KeyCode.Space: case KeyCode.Return: return g.buttonSouth;
            case KeyCode.F: return g.buttonNorth;
            case KeyCode.G: return g.dpad.down;
            case KeyCode.LeftControl: return g.buttonEast;
            case KeyCode.Q: return g.rightShoulder;
            case KeyCode.Tab: return g.selectButton;
            case KeyCode.Backspace: return g.buttonWest;
        }
        return null;
    }

    private static bool PadButton(Gamepad g)
    {
        if (g == null) return false;
        return g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame
            || g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame
            || g.leftTrigger.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.leftStickButton.wasPressedThisFrame || g.rightStickButton.wasPressedThisFrame
            || g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame;
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        Gamepad g = Gamepad.current;
        inGame = RespawnManager.instance != null;
        InMenu = !inGame || Time.timeScale <= 0f || KeypadController.IsAnyKeypadOpen;
        // (the windows have their own way to walk through the buttons: the second one of Unity would press everything twice)
        if (EventSystem.current != null && EventSystem.current.sendNavigationEvents) EventSystem.current.sendNavigationEvents = false;

        if (g == null) { step = Vector2.zero; running = false; Use(false); return; }

        Vector2 l = g.leftStick.ReadValue(), r = g.rightStick.ReadValue();
        if (PadButton(g) || l.sqrMagnitude > 0.03f || r.sqrMagnitude > 0.03f || g.leftTrigger.ReadValue() > 0.35f) Use(true);
        else if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame
              || Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > 16f || Mouse.current.leftButton.wasPressedThisFrame)) Use(false);

        if (g.leftStickButton.wasPressedThisFrame) running = !running;
        if (l.magnitude < 0.45f || InMenu) running = false;

        Vector2 d = g.dpad.ReadValue();
        if (d.sqrMagnitude < 0.1f) d = l.magnitude > 0.6f ? l : Vector2.zero;
        d = d == Vector2.zero ? d : Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
        step = Vector2.zero;
        if (d != stepWas) { stepWas = d; if (d != Vector2.zero) { step = d; stepAt = Time.unscaledTime + 0.42f; } }
        else if (d != Vector2.zero && Time.unscaledTime >= stepAt) { step = d; stepAt = Time.unscaledTime + 0.11f; }

        Vector2 want = Active && inGame && !InMenu && Application.isFocused ? PlayerFeel.Rumble : Vector2.zero;
        if (Mathf.Abs(want.x - low) > 0.02f || Mathf.Abs(want.y - high) > 0.02f || want == Vector2.zero && (low > 0f || high > 0f))
        {
            low = want.x; high = want.y;
            g.SetMotorSpeeds(low, high);
        }
    }

    void OnDisable() { if (Gamepad.current != null) Gamepad.current.ResetHaptics(); }
    void OnApplicationFocus(bool on) { if (!on && Gamepad.current != null) { Gamepad.current.ResetHaptics(); low = high = 0f; } }

    private static void Use(bool pad)
    {
        if (Active == pad) return;
        Active = pad;
        for (int i = labels.Count - 1; i >= 0; i--) if (labels[i].text == null) labels.RemoveAt(i); else Write(labels[i]);
    }

    // ------------------------------------------------------------------ the names of the buttons
    private static bool Sony => Gamepad.current is DualShockGamepad;
    private static string Name(string key, bool menu)
    {
        bool s = Sony;
        switch (key)
        {
            case "E": return s ? "SQUARE" : "X";
            case "SPACE": case "ENTER": return s ? "CROSS" : "A";
            case "ESC": return menu ? (s ? "CIRCLE" : "B") : s ? "OPTIONS" : "MENU";
            case "TAB": return s ? "SHARE" : "VIEW";
            case "CTRL": return s ? "CIRCLE" : "B";
            case "SHIFT": return s ? "L2 / L3" : "LT / L3";
            case "F": return s ? "TRIANGLE" : "Y";
            case "G": return "D-PAD DOWN";
            case "Q": return s ? "R1" : "RB";
            case "LEFT CLICK": return s ? "R2" : "RT";
            case "MOUSE": return "RIGHT STICK";
            case "W A S D": return "LEFT STICK";
            case "W S": return "LEFT STICK";
            case "F1": return "-";
        }
        return key;
    }

    private static readonly Regex words = new Regex(@"\bSPACE\b|\bENTER\b|\bESC\b|\bTAB\b|\b(?:CTRL|Ctrl)\b|\bLEFT CLICK\b|\bW +S\b|(?<=\()[EFG](?=\)| to )|(?<=\b[Hh]old |\b[Pp]ress )[EQ]\b", RegexOptions.Compiled);

    /// <summary>A text that names keys, for the device in the player's hands. "menu" = ESC means "back" here.</summary>
    public static string Say(string s, bool menu = false)
    {
        if (!Active || string.IsNullOrEmpty(s)) return s;
        if (s.StartsWith("Press E")) s = "Press " + Name("E", menu) + s.Substring(7);
        if (s.StartsWith("PRESS") && s.EndsWith("KEY")) return s.Substring(0, s.Length - 3) + "BUTTON";
        return words.Replace(s, m => Name(m.Value.StartsWith("W") ? "W S" : m.Value.ToUpperInvariant(), menu));
    }
    /// <summary>The name of the "use" button for the key cap next to the crosshair.</summary>
    public static string UseKey => Active ? Name("E", false) : "E";

    private class Lab { public Text text; public string keys; public bool menu, cell; }
    private static readonly List<Lab> labels = new List<Lab>();

    /// <summary>This text always names the right buttons from now on. "cell" = the whole text is one key (the CONTROLS window).</summary>
    public static void Label(Text t, bool menu = false, bool cell = false)
    {
        if (t == null) return;
        foreach (Lab o in labels) if (o.text == t) { o.keys = t.text; Write(o); return; }
        Lab l = new Lab { text = t, keys = t.text, menu = menu, cell = cell };
        labels.Add(l);
        if (Active) Write(l);
    }

    private static void Write(Lab l)
    {
        string s = !Active ? l.keys : l.cell ? Name(l.keys, l.menu) : Swap(l.keys, l.menu);
        if (l.text.text != s) l.text.text = s;
    }

    private static readonly Regex lone = new Regex(@"(?<=>)E(?=<)", RegexOptions.Compiled);           // <color=...>E</color>
    private static string Swap(string s, bool menu) => lone.Replace(Say(s, menu), Name("E", menu));
}
