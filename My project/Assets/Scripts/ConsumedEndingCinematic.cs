using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

/// <summary>
/// THE END (ending "Consumed") - the third life is lost and he puts the player away. Real level, real clown, one long evening:
///   1  the wheels of a bed, somebody hums. The eyes open: strapped down, my own legs, a dark corridor, lamps glide over me.
///      I roll my head back - he is pushing the bed. "Ohhh... you are awake. I hate it when they sleep through the ending."
///   2  the morgue. A drawer is open and I am lying on it. He leans over me: "I made you a little room. No window. No handle. Not on your side."
///   3  he goes round to my feet and pushes. The frame of light gets smaller. "Good night... sleep tight... nobody is coming."
///      The door closes, slowly; his eye stays in the gap until the last moment
///   4  black. Breath, heart, fists
///   5  outside. He listens at the door. "Knock, knock. Who is there? Nobody. Not any more." Then he dances through the morgue,
///      the lamps go out one after the other, the knocking gets weaker - THE END
/// The picture never jumps: it only changes behind closed eyes or in the dark.
///
/// The stage (bed, drawer, lamps) is built by the menu "The Last Corridor / Build Ending Stage" (EndingCinematicSetup).
/// Holding SPACE skips it. Test it with Ctrl+Shift+E.
/// </summary>
public class ConsumedEndingCinematic : MonoBehaviour
{
    [Header("Scene")]
    public string menuScene = "main menue";

    [Header("Text")]
    public string endTitle = "THE END";
    public string endLine = "The asylum has a new patient. He will never be discharged.";

    [Header("Stage (menu: The Last Corridor / Build Ending Stage)")]
    public GameObject stage;
    public Transform wheelBed, tray, door;
    public Transform[] hallLamps = new Transform[0], morgueLamps = new Transform[0];
    [Tooltip("The real things that stand where the stage is; hidden while the film runs")]
    public Renderer[] hide = new Renderer[0];
    public Material strapMaterial;

    public static bool IsPlaying { get; private set; }
    /// <summary>Which part is on (for tests).</summary>
    public static int Part { get; private set; }

    // the corridor in front of the morgue: he pushes the bed from south to north
    private const float RideX = 23.08f, RideFrom = -2.35f;
    // the drawer: closed it reaches from here ... it comes out 2.45 m
    private const float TrayOut = 2.45f, DoorOpen = -124f;

    private Camera cam;
    private Transform eye;
    private EnemyAI enemy;
    private Transform e, head;
    private Animator anim;
    private JokerVoice voice;
    private JokerFace face;
    private JokerFeet feet;
    private EnemyHorrorFX fx;
    private PlayerDouble body;
    private SceneRig rig;
    private Light key;
    private AudioSource sfx, loop, music;
    private AudioLowPassFilter muffle;
    private readonly List<Light> lamps = new List<Light>();
    private readonly List<Material> tubes = new List<Material>();
    private readonly List<float> lampLight = new List<float>();
    private bool alone, skip;
    private float startTime, lift = 1f, black = 1f, titleAlpha, floor;
    private string title = "", titleLine = "";
    private TLCCanvas overlay;
    private Vector3 gaze = Vector3.up;
    private Vector3 trayIn;

    // ------------------------------------------------------------------ entry points
    /// <summary>Plays the film and stops on black; the caller shows what comes next.</summary>
    public static IEnumerator Play()
    {
        ConsumedEndingCinematic c = FindAnyObjectByType<ConsumedEndingCinematic>();
        if (c == null) c = new GameObject("ConsumedEndingCinematic").AddComponent<ConsumedEndingCinematic>();
        c.alone = false;
        yield return c.StartCoroutine(c.Run());
    }

    public static void PlayNow()
    {
        if (IsPlaying) return;
        ConsumedEndingCinematic c = FindAnyObjectByType<ConsumedEndingCinematic>();
        if (c == null) c = new GameObject("ConsumedEndingCinematic").AddComponent<ConsumedEndingCinematic>();
        c.alone = true;
        c.StartCoroutine(c.Run());
    }

    private void Update()
    {
        if (!IsPlaying) return;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (!skip && Time.time - startTime > 1f && FilmSkip.Ask()) skip = true;
    }

    private IEnumerator Run()
    {
        IsPlaying = true; skip = false; Part = 0;
        startTime = Time.time;
        Time.timeScale = 1f;
        black = 1f;
        if (SetUp())
        {
            yield return Ride();
            if (!skip) yield return OnTheTray();
            if (!skip) yield return PushedIn();
            if (!skip) yield return Dark();
            if (!skip) yield return Outside();
            if (skip) yield return FadeOut(0.35f);
        }
        else Debug.LogWarning("[Ending] the stage is missing (menu: The Last Corridor / Build Ending Stage) - only the title is shown.");
        yield return TheEnd();
    }

    // ------------------------------------------------------------------ 1. the bed rolls
    private IEnumerator Ride()
    {
        Part = 1;
        Vector3 dir = Vector3.forward, side = Vector3.right;
        floor = FloorAt(new Vector3(RideX, tray.position.y + 0.6f, RideFrom));
        wheelBed.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, 0f);
        wheelBed.position = new Vector3(RideX, floor, 0f);
        Bounds b = BoundsOf(wheelBed);
        float half = b.extents.z, top = b.max.y - 0.035f, at = RideFrom;       // 'at' = the head end of the bed
        Transform chest = Strap(wheelBed, b.size.x * 0.94f, 0.262f), shins = Strap(wheelBed, b.size.x * 0.94f, 0.155f);

        body = PlayerDouble.Make(new Vector3(RideX, floor, at), Quaternion.LookRotation(dir), "Victim Seizure");
        if (body != null) { body.headless = true; body.fear = 0.7f; body.Anim.speed = 0f; }

        Hands(false);
        anim.speed = 1f;
        Act("Walking", 0f);
        if (fx != null) { fx.stareAt = null; fx.bend = 13f; fx.stepsInScene = true; }
        foreach (Light l in lamps) l.enabled = true;
        LampsOn(hallLamps, 2.1f, 5.4f); LampsOff(morgueLamps);

        float struggle = 0f, watch = 0f, joltY = 0f;
        rig.late = () =>
        {
            float rattle = (Mathf.PerlinNoise(Time.time * 13f, 3f) - 0.5f) * 0.006f + joltY;
            wheelBed.position = new Vector3(RideX, floor + rattle * 0.5f, at + half);
            chest.position = new Vector3(RideX, top + rattle, at + 0.62f); shins.position = new Vector3(RideX, top + rattle, at + 1.52f);
            Lie(new Vector3(RideX, top + rattle, at + 0.09f), dir, struggle);
            // his hands on the rail behind my head
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Vector3 rail = new Vector3(RideX, top + 0.075f + rattle, at - 0.07f) + side * s * 0.27f;
                JokerArms.Reach(anim, i == 0, rail, (dir * 0.8f - Vector3.up * 0.45f - side * s * 0.12f).normalized, (-Vector3.up - dir * 0.35f).normalized, (side * s * 0.7f - Vector3.up - dir * 0.4f).normalized);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, i == 0, f, 38f, 0f);
            }
            Vector3 eyes = MyEyes(dir);
            if (watch > 0.001f) EnemyHorrorFX.LookStraight(anim, head, eyes, 9f * watch, watch);
            LieCam(eyes, -dir, rattle * 60f);
            key.transform.position = Vector3.Lerp(eyes, head.position, 0.45f) + side * 0.32f;
        };

        const float pace = 0.95f, speaks = 1.5f, length = 11.1f;
        loop.clip = Clip("TLC_Gurney_Loop"); loop.loop = true; loop.volume = 0f; loop.Play();
        muffle.cutoffFrequency = 500f;
        gaze = Quaternion.AngleAxis(-4f, side) * dir;
        bool spoke = false, tried = false; float nextJolt = 1.4f;
        key.range = 1.6f; key.color = new Color(0.78f, 0.86f, 1f);
        for (float t = 0f; t < length && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            at += pace * dt;
            MoveHim(new Vector3(RideX, floor, at - 0.44f), dir);
            black = 0f;
            // I come to: the sound first, then blurred light, a long blink, then everything is clear
            float open = Ease(1.3f, 2.5f, t) * (1f - 0.92f * Bump(3.0f, 3.5f, t));
            PlayerFeel.Eyes = Mathf.Max(1f - open, Ease(length - 1.1f, length - 0.15f, t));
            loop.volume = 0.65f * Ease(0f, 1.2f, t) * (1f - Ease(length - 0.9f, length, t));
            muffle.cutoffFrequency = Mathf.Lerp(500f, 22000f, Mathf.Pow(Ease(1.2f, 3.2f, t), 2f));
            if (!spoke && t >= speaks) { spoke = true; Speak("Joker_End_Ride"); }
            if (t > nextJolt) { nextJolt = t + Random.Range(1.1f, 1.9f); joltY = 0.011f; }
            joltY = Mathf.MoveTowards(joltY, 0f, dt * 0.09f);
            // I look down my body and pull on the straps; then up; then back - at him
            if (!tried && t > 2.7f) { tried = true; PlayerFeel.Sound(ProcAudio.Gasp, 0.5f); }
            struggle = Bump(2.7f, 4.0f, t) + 0.6f * Bump(4.9f, 5.8f, t);
            float seen = t - speaks;                                    // the line: hums, "Ohhh..." at 2.6 s
            watch = Ease(2.2f, 3.0f, seen);
            if (fx != null) fx.bend = 13f + 21f * Ease(2.2f, 3.4f, seen);
            if (face != null) { face.grin = Mathf.Lerp(0.1f, 0.85f, Ease(2.6f, 3.4f, seen)); }
            float roll = Mathf.Lerp(4f, 100f, Ease(3.5f, 5.2f, t));
            Vector3 want = Quaternion.AngleAxis(-roll, side) * dir;
            float to = Ease(4.3f, 5.5f, t);
            if (to > 0f) want = Vector3.Slerp(want, (head.position + Vector3.up * 0.02f - eye.position).normalized, to);
            gaze = Vector3.Slerp(gaze, want, 1f - Mathf.Exp(-6f * dt));
            cam.fieldOfView = Mathf.Lerp(66f, 50f, Ease(4.2f, 6.4f, t));
            key.intensity = 0.42f * Ease(4.0f, 5.2f, t);
            Tubes(0, hallLamps.Length, 1f, 0.12f);
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        rig.late = null;
        loop.Stop();
        Destroy(chest.gameObject); Destroy(shins.gameObject);
    }

    // ------------------------------------------------------------------ 2. he leans over me
    private Transform beltA, beltB;
    private float trayAt;                    // 0 = shut in, 1 = all the way out
    private float shake;

    private void TrayAndMe(float struggle, out Vector3 eyes)
    {
        tray.position = trayIn + Vector3.back * (TrayOut * trayAt);
        float end = tray.position.z + 1.21f, top = tray.position.y + 0.012f;
        beltA.position = new Vector3(tray.position.x, top, end - 0.62f); beltB.position = new Vector3(tray.position.x, top, end - 1.52f);
        Lie(new Vector3(tray.position.x, top, end - 0.09f), Vector3.back, struggle);
        eyes = MyEyes(Vector3.back);
    }

    private IEnumerator OnTheTray()
    {
        Part = 2;
        // the bed stands empty beside the drawers
        wheelBed.SetPositionAndRotation(new Vector3(25.55f, FloorAt(new Vector3(25.6f, tray.position.y + 0.6f, 14.9f)), 14.75f), Quaternion.Euler(0f, 84f, 0f));
        beltA = Strap(tray, 0.76f, 0.262f); beltB = Strap(tray, 0.76f, 0.155f);
        trayAt = 1f; tray.position = trayIn + Vector3.back * TrayOut;
        door.localRotation = Quaternion.Euler(0f, DoorOpen, 0f);
        LampsOff(hallLamps); LampsOn(morgueLamps, 1.9f, 6.2f);
        if (body != null) { body.transform.rotation = Quaternion.LookRotation(Vector3.back); body.fear = 1f; }

        Vector3 stand = new Vector3(tray.position.x - 0.76f, floor, tray.position.z + 0.34f), dir = new Vector3(0.62f, 0f, 0.78f);
        floor = FloorAt(stand + Vector3.up); stand.y = floor;
        PlaceHim(stand, dir);
        Act("Male Standing Pose", 0f);
        if (fx != null) { fx.stepsInScene = false; fx.bend = 24f; }
        float lean = 0f, wag = 0f, struggle = 0f, phase = 0f, look = 1f;
        rig.late = () =>
        {
            TrayAndMe(struggle, out Vector3 eyes);
            // his face comes down over mine
            if (feet != null) feet.hold = lean > 0.01f;
            Vector3 at = eyes + new Vector3(-0.14f, 0.56f, -0.17f);
            if (lean > 0.001f) EnemyHorrorFX.PinFace(anim, head, at, lean);
            if (look > 0.001f) EnemyHorrorFX.LookStraight(anim, head, eyes, 7f + 6f * Mathf.Sin(Time.time * 0.9f), look);
            if (lean > 0.001f) EnemyHorrorFX.PinFace(anim, head, at, lean);
            // one hand leans on the edge of the tray; the other one says no
            Vector3 rim = new Vector3(tray.position.x - 0.38f, tray.position.y + 0.12f, eyes.z + 0.02f - 0.42f);
            JokerArms.Reach(anim, true, new Vector3(rim.x, rim.y, eyes.z + 0.17f), new Vector3(0.85f, -0.4f, -0.1f).normalized, new Vector3(-0.3f, -0.9f, 0f).normalized, new Vector3(-0.4f, 0.3f, 1f).normalized, lean);
            for (int f = 1; f < 5; f++) JokerArms.Finger(anim, true, f, 34f, 0f, lean);
            if (wag > 0.001f)
            {
                float a = Mathf.Sin(phase) * 24f;
                Vector3 up = Quaternion.AngleAxis(a, head.forward) * head.up;
                Vector3 w = head.position + head.forward * 0.17f - head.up * 0.17f + head.right * 0.165f;
                JokerArms.Reach(anim, false, w, up, -head.right * 0.35f + head.forward, (head.right - head.up).normalized, wag);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, false, f, f == 1 ? 2f : 74f, 0f, wag);
            }
            LieCam(eyes, Vector3.forward, 20f * lean);              // I turn my head to him
            key.transform.position = Vector3.Lerp(eyes, head.position, 0.4f) + new Vector3(0.26f, 0.04f, -0.20f);
        };

        gaze = Quaternion.AngleAxis(-74f, Vector3.left) * Vector3.back;
        muffle.cutoffFrequency = 900f;
        AudioClip line = voice != null ? voice.Named("Joker_End_Room") : null;
        float speech = line != null ? line.length : 6.7f;
        const float speaks = 1.7f; bool spoke = false;
        float length = speaks + speech + 0.45f;
        PlayerFeel.Sound(Clip("TLC_Tray_Stop"), 0.5f);                  // that woke me up again
        key.range = 1.5f;
        for (float t = 0f; t < length && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime, said = t - speaks;
            PlayerFeel.Eyes = 1f - Ease(0.5f, 1.5f, t) * (1f - 0.9f * Bump(1.75f, 2.1f, t));
            muffle.cutoffFrequency = Mathf.Lerp(900f, 22000f, Ease(0.6f, 2f, t));
            lean = Ease(0.7f, 2.3f, t);
            if (fx != null) fx.bend = Mathf.Lerp(24f, 46f, lean);
            if (!spoke && t >= speaks) { spoke = true; Speak("Joker_End_Room"); }
            wag = Ease(2.0f, 2.5f, said) * (1f - Ease(4.5f, 5.1f, said));
            phase += dt * 9.5f * wag;
            struggle = 0.8f * Bump(3.9f, 5.2f, said);
            if (face != null) face.grin = 0.25f + 0.65f * Ease(3.9f, 4.5f, said);
            Vector3 want = (head.position + Vector3.up * 0.02f - eye.position).normalized;
            gaze = Vector3.Slerp(gaze, want, 1f - Mathf.Exp(-3.4f * dt));
            cam.fieldOfView = Mathf.Lerp(60f, 50f, Ease(1f, 5f, t));
            key.intensity = 0.42f * Ease(0.8f, 2.2f, t);
            Tubes(0, morgueLamps.Length, 1f, 0.10f);
            yield return null;
        }

        // ---- he goes round to my feet: I follow him with my eyes
        Vector3 foot = new Vector3(tray.position.x, floor, tray.position.z - 1.21f - 0.60f);
        Vector3[] way = { stand, new Vector3(stand.x - 0.05f, floor, foot.z + 0.55f), new Vector3(stand.x + 0.42f, floor, foot.z - 0.05f), foot };
        float whole = 0f; for (int i = 1; i < way.Length; i++) whole += Vector3.Distance(way[i - 1], way[i]);
        Act("Walking", 0.35f);
        if (fx != null) fx.stepsInScene = true;
        float gone = 0f, v = 0f;
        for (float t = 0f; t < 7f && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            lean = 1f - Ease(0f, 0.75f, t);
            look = Mathf.Max(1f - Ease(0.1f, 0.8f, t), Ease(whole - 0.7f, whole, gone));
            if (fx != null) fx.bend = Mathf.Lerp(46f, 6f, Ease(0f, 0.9f, t));
            v = Mathf.MoveTowards(v, gone > whole - 0.5f ? 0.45f : t > 0.35f ? 1.15f : 0f, dt * 2.2f);
            gone = Mathf.Min(whole, gone + v * dt);
            Vector3 p = Along(way, gone, out Vector3 going);
            float arrive = Ease(whole - 0.45f, whole, gone);
            Vector3 facing = Vector3.Slerp(going, Vector3.forward, arrive);
            e.position = p + Vector3.up * lift;
            e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-(gone < 0.05f ? 3f : 6f) * dt));
            enemy.KeepGrounded();
            Vector3 want = (head.position - eye.position).normalized;
            gaze = Vector3.Slerp(gaze, want, 1f - Mathf.Exp(-4.2f * dt));
            cam.fieldOfView = Mathf.Lerp(50f, 58f, Ease(0.3f, 2.4f, t));
            key.intensity = Mathf.Lerp(0.42f, 0f, Ease(0f, 1.2f, t));
            if (face != null) face.grin = Mathf.Lerp(0.9f, 0.3f, Ease(0f, 1f, t));
            Tubes(0, morgueLamps.Length, 1f, 0.10f);
            yield return null;
            if (gone >= whole - 0.001f && Vector3.Angle(e.forward, Vector3.forward) < 6f) break;
        }
        if (skip) rig.late = null;
    }

    // ------------------------------------------------------------------ 3. he pushes me in and shuts the door
    private IEnumerator PushedIn()
    {
        Part = 3;
        float hold = 0f, struggle = 0f, look = 1f, stoop = 0f, wave = 0f, grip = 0f;
        Vector3 peek = Vector3.zero;
        Transform leaf = door;
        rig.late = () =>
        {
            TrayAndMe(struggle, out Vector3 eyes);
            if (feet != null) feet.hold = stoop > 0.01f;
            if (stoop > 0.001f) EnemyHorrorFX.PinFace(anim, head, peek, stoop);
            EnemyHorrorFX.LookStraight(anim, head, eyes, 8f * stoop + 5f * Mathf.Sin(Time.time * 0.8f), look);
            if (stoop > 0.001f) EnemyHorrorFX.PinFace(anim, head, peek, stoop);
            Vector3 end = new Vector3(tray.position.x, tray.position.y + 0.075f, tray.position.z - 1.21f - 0.05f);
            for (int i = 0; i < 2 && hold > 0.001f; i++)
            {
                float s = i == 0 ? -1f : 1f;
                JokerArms.Reach(anim, i == 0, end + Vector3.right * s * 0.24f, new Vector3(-s * 0.1f, -0.35f, 0.9f).normalized, new Vector3(0f, -0.9f, -0.35f).normalized, new Vector3(s * 0.8f, -0.7f, -0.2f).normalized, hold);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, i == 0, f, 40f, 0f, hold);
            }
            if (wave > 0.001f)
            {
                // the left hand waves good-bye beside his face, only with the fingers
                Vector3 w = head.position + new Vector3(-0.20f, -0.10f, 0.14f);
                JokerArms.Reach(anim, true, w, new Vector3(-0.12f, 1f, 0.1f).normalized, Vector3.forward, new Vector3(-1f, -0.8f, 0f).normalized, wave);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, true, f, 12f + 38f * Mathf.Max(0f, Mathf.Sin(Time.time * 8f - f * 0.7f)), (f - 2.4f) * 4f, wave);
            }
            if (grip > 0.001f)
            {
                // the right hand takes the edge of the door and brings it round
                Vector3 edge = leaf.TransformPoint(new Vector3(-0.90f, 0.06f, 0f));
                Vector3 outward = leaf.TransformDirection(Vector3.back);
                JokerArms.Reach(anim, false, edge + outward * 0.10f, leaf.TransformDirection(new Vector3(0.75f, 0.1f, 0.35f)).normalized, -outward, new Vector3(0.8f, -0.8f, -0.3f).normalized, grip);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, false, f, 26f, 0f, grip);
            }
            LieCam(eyes, Vector3.forward, shake);
            if (stoop < 0.01f) { key.transform.position = head.position + new Vector3(0.40f, 0.10f, 0.55f); key.intensity = 0.40f * hold; }
        };
        key.range = 1.7f;

        // ---- the hands on the tray, the first push, then the light gets smaller
        Act("Male Standing Pose", 0.35f);
        if (fx != null) fx.stepsInScene = false;
        for (float t = 0f; t < 0.8f && !skip; t += Time.deltaTime)
        {
            hold = Ease(0f, 0.65f, t);
            if (fx != null) fx.bend = Mathf.Lerp(6f, 30f, Ease(0f, 0.8f, t));
            if (face != null) face.grin = Mathf.Lerp(0.3f, 0.8f, t);
            Gaze(4f); Tubes(0, morgueLamps.Length, 1f, 0.10f);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.UiKnock, 0.5f);
        PlayerFeel.Sound(Clip("TLC_Tray_Roll"), 0.85f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.5f);
        Act("Walking", 0.4f);
        if (fx != null) fx.stepsInScene = true;
        const float roll = 4.5f;
        float gap = tray.position.z - e.position.z;
        for (float t = 0f; t < roll && !skip; t += Time.deltaTime)
        {
            trayAt = 1f - Mathf.SmoothStep(0f, 1f, t / roll);
            tray.position = trayIn + Vector3.back * (TrayOut * trayAt);
            MoveHim(new Vector3(tray.position.x, floor, tray.position.z - gap), Vector3.forward);
            struggle = Bump(0.8f, 3.6f, t);
            float going = Bump(0f, roll, t);
            shake = (Mathf.PerlinNoise(Time.time * 17f, 5f) - 0.5f) * 0.9f * going;
            cam.fieldOfView = Mathf.Lerp(58f, 44f, Ease(0.6f, roll, t));
            loopInside = Ease(1.5f, roll, t);
            muffle.cutoffFrequency = Mathf.Lerp(22000f, 5200f, loopInside);
            Gaze(4f); Tubes(0, morgueLamps.Length, 1f, 0.10f);
            yield return null;
        }
        shake = 0f;
        PlayerFeel.Sound(Clip("TLC_Tray_Stop"), 1f);

        // ---- "Good night..." he bends down and looks in
        Act("Male Standing Pose", 0.45f);
        if (fx != null) fx.stepsInScene = false;
        Vector3 stand0 = new Vector3(e.position.x, floor, e.position.z), stand1 = new Vector3(tray.position.x - 0.10f, floor, 15.30f);
        Vector3 hole = new Vector3(tray.position.x - 0.04f, tray.position.y + 0.36f, 15.86f);
        AudioClip line = voice != null ? voice.Named("Joker_End_Night") : null;
        const float speaks = 0.95f, shut = 3.0f;      // seconds of the line when the door starts to move
        const float swing = 3.6f;
        float length = speaks + shut + swing; bool spoke = false, creaks = false;
        key.range = 2.3f; key.color = new Color(0.86f, 0.90f, 1f);
        for (float t = 0f; t < length && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime, said = t - speaks, s = said - shut;
            if (!spoke && t >= speaks) { spoke = true; Speak("Joker_End_Night"); }
            MoveHim(Vector3.Lerp(stand0, stand1, Ease(0f, 0.9f, t)), Vector3.forward);
            hold = 1f - Ease(0f, 0.5f, t);
            stoop = Ease(0.1f, 1.1f, t);
            if (fx != null) fx.bend = Mathf.Lerp(30f, 50f, stoop);
            struggle = 0.7f * Bump(2.4f, 3.6f, t) + Bump(4.6f, 6.6f, t);
            wave = Ease(1.35f, 1.8f, said) * (1f - Ease(3.4f, 4.0f, said));
            grip = Ease(shut - 0.75f, shut - 0.1f, said);
            if (!creaks && s >= 0f) { creaks = true; PlayerFeel.Sound(Clip("TLC_Steel_Creak"), 0.9f); }
            // the door: slowly to a gap, it waits there, then the rest
            float angle = s < 0f ? DoorOpen : s < 2.5f ? Mathf.Lerp(DoorOpen, -19f, Mathf.Sin(Mathf.Clamp01(s / 2.5f) * Mathf.PI * 0.5f)) : Mathf.Lerp(-19f, 0f, Mathf.Pow(Mathf.Clamp01((s - 3.25f) / (swing - 3.25f)), 2f));
            door.localRotation = Quaternion.Euler(0f, angle, 0f);
            // his face stays in the part that is still open
            peek = Vector3.Lerp(hole, Gap(hole, angle), Ease(-0.2f, 0.9f, s));
            float light = 1f - 0.86f * Ease(0.2f, 2.5f, s);
            for (int i = 0; i < morgueLamps.Length; i++) lampLight[hallLamps.Length + i] = light;
            key.transform.position = peek + new Vector3(0.10f, 0.12f, Mathf.Lerp(0.44f, 0.34f, Ease(0.4f, 2.6f, s)));      // just outside, it only falls on his face
            key.intensity = 0.34f * stoop * (1f - 0.35f * Ease(0.4f, 2.6f, s)); key.range = Mathf.Lerp(2.3f, 0.68f, stoop);
            if (face != null) face.grin = Mathf.Lerp(0.8f, 0.15f, Ease(0f, 1f, t)) + 0.8f * Ease(1.6f, 2.6f, s);
            cam.fieldOfView = Mathf.Lerp(44f, 27f, Ease(0.4f, length - 1.2f, t));
            muffle.cutoffFrequency = Mathf.Lerp(5200f, 900f, Ease(0f, swing, s));
            Vector3 want = (Vector3.Lerp(head.position, peek, 0.5f) - eye.position).normalized;
            gaze = Vector3.Slerp(gaze, want, 1f - Mathf.Exp(-4f * dt));
            Tubes(0, morgueLamps.Length, 1f, 0.06f);
            yield return null;
        }
        if (skip) { rig.late = null; yield break; }
        black = 1f;
        PlayerFeel.Sound(Clip("TLC_Steel_Shut"), 1f);
        rig.late = null;
        key.intensity = 0f;
        for (int i = 0; i < morgueLamps.Length; i++) lampLight[hallLamps.Length + i] = 1f;
    }
    private float loopInside;

    /// <summary>The middle of what is still open between the edge of the door and the frame, seen from inside.</summary>
    private Vector3 Gap(Vector3 hole, float angle)
    {
        Vector3 from = eye.position;
        Vector3 edge = door.TransformPoint(new Vector3(-0.93f, 0f, 0f)), jamb = new Vector3(tray.position.x - 0.45f, hole.y, 16.25f);
        float z = 15.72f;
        float Cross(Vector3 p) => from.x + (p.x - from.x) * (z - from.z) / Mathf.Min(-0.01f, p.z - from.z);
        float right = angle < -86f ? hole.x + 0.4f : Cross(edge), left = Cross(jamb);
        return new Vector3(Mathf.Clamp((left + right) * 0.5f, left + 0.05f, hole.x), hole.y - 0.02f, z);
    }

    private void Gaze(float speed)
    {
        gaze = Vector3.Slerp(gaze, (head.position - eye.position).normalized, 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    // ------------------------------------------------------------------ 4. inside
    private IEnumerator Dark()
    {
        Part = 4;
        if (voice != null) voice.Hush();
        if (body != null) { Destroy(body.gameObject); body = null; }
        if (beltA != null) Destroy(beltA.gameObject);
        if (beltB != null) Destroy(beltB.gameObject);
        muffle.cutoffFrequency = 22000f;
        yield return Wait(0.9f);
        if (!skip) PlayerFeel.Sound(ProcAudio.Gasp, 0.9f);
        yield return Wait(0.8f);
        float[] beats = { 0.34f, 0.27f, 0.5f, 0.24f, 0.24f, 0.55f };
        foreach (float b in beats)
        {
            if (skip) yield break;
            PlayerFeel.Sound(ProcAudio.Thud, Random.Range(0.55f, 0.9f));
            yield return Wait(b);
        }
        if (!skip) PlayerFeel.Sound(ProcAudio.Gasp, 0.7f);
        yield return Wait(0.5f);
    }

    // ------------------------------------------------------------------ 5. outside: he listens, and then he dances
    private IEnumerator Outside()
    {
        Part = 5;
        PlayerFeel.Eyes = 0f;
        trayAt = 0f; tray.position = trayIn; door.localRotation = Quaternion.identity;
        Vector3 stand = new Vector3(tray.position.x - 0.62f, floor, 15.62f);
        PlaceHim(stand, Vector3.right);
        anim.speed = 1f; Act("Male Standing Pose", 0f);
        if (fx != null) { fx.bend = 26f; fx.stareAt = null; fx.stepsInScene = false; }
        if (feet != null) { feet.hold = true; feet.Fresh(); }
        LampsOn(morgueLamps, 5.5f, 7.5f);
        foreach (Light l in lamps) if (l.enabled) l.transform.position += Vector3.down * 0.35f;

        float ear = 1f, rap = 0f, dance = 0f, shush = 0f, camK = 0f;
        Vector3 spot = new Vector3(tray.position.x - 0.10f, tray.position.y + 0.42f, 15.93f);
        Vector3 look = spot; Vector3 doorRest = door.localEulerAngles;
        rig.late = () =>
        {
            if (feet != null) feet.hold = ear > 0.01f;
            if (ear > 0.001f)
            {
                // the ear on the steel, the eyes towards us
                EnemyHorrorFX.PinFace(anim, head, spot, ear);
                EnemyHorrorFX.LookStraight(anim, head, head.position + new Vector3(1f, -0.06f + 0.05f * Mathf.Sin(Time.time * 0.7f), -0.62f), -17f, ear);
                EnemyHorrorFX.PinFace(anim, head, spot, ear);
                JokerArms.Reach(anim, true, new Vector3(spot.x + 0.06f, spot.y + 0.10f, 16.04f), new Vector3(0.35f, 0.93f, 0.02f).normalized, Vector3.forward, new Vector3(-0.5f, -0.9f, -0.2f).normalized, ear);
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, true, f, 3f, (f - 2.4f) * 7f, ear);
                Vector3 fist = new Vector3(spot.x + 0.36f, spot.y - 0.20f, 15.90f + 0.10f * rap);
                JokerArms.Reach(anim, false, fist, new Vector3(0.12f, 0.35f, 0.93f).normalized, new Vector3(-0.75f, -0.55f, 0.2f).normalized, new Vector3(0.5f, -0.9f, -0.4f).normalized, ear * (1f - shush));
                for (int f = 1; f < 5; f++) JokerArms.Finger(anim, false, f, 78f, 0f, ear * (1f - shush));
            }
            // the camera glides away from him, all the time
            Vector3 from = new Vector3(28.62f, tray.position.y + 0.52f, 14.45f), to = new Vector3(28.42f, tray.position.y + 1.22f, 9.75f);
            float k = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Pow(1f - camK, 1.6f));
            Vector3 p = Vector3.Lerp(from, to, k) + new Vector3(Mathf.PerlinNoise(Time.time * 0.35f, 1f) - 0.5f, Mathf.PerlinNoise(Time.time * 0.4f, 7f) - 0.5f, 0f) * 0.03f;
            eye.position = p;
            eye.rotation = Quaternion.LookRotation(look - p);
            key.transform.position = Vector3.Lerp(head.position + new Vector3(0.45f, 0.25f, -0.55f), anim.GetBoneTransform(HumanBodyBones.Hips).position + new Vector3(0.95f, 1.35f, -1.55f), dance);
            key.range = Mathf.Lerp(1.9f, 5.2f, dance);
        };

        // ---- he listens, he knocks
        AudioClip line = voice != null ? voice.Named("Joker_End_Knock") : null;
        const float speaks = 1.5f; float speech = line != null ? line.length : 4.8f;
        float listen = speaks + speech + 0.7f, total = listen + 15.5f;
        bool spoke = false, pounds = false; int raps = 0;
        AudioClip pound = Clip("TLC_Pound_Inside");
        key.range = 1.9f; key.color = new Color(0.80f, 0.90f, 1f);
        music.clip = Clip("TLC_Menu_MusicBox_02"); music.loop = true; music.volume = 0f; music.pitch = 0.94f; music.Play();
        muffle.cutoffFrequency = 22000f;
        float time = 0f;
        for (float t = 0f; t < listen && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime; time += dt;
            black = 1f - Ease(0f, 1.6f, t);
            camK = time / total;
            float said = t - speaks;
            rap = Mathf.Max(Hit(0.12f, said), Hit(0.50f, said));
            if (raps == 0 && said >= 0.12f) { raps = 1; PlayerFeel.Sound(ProcAudio.UiKnock, 0.8f); }
            if (raps == 1 && said >= 0.50f) { raps = 2; PlayerFeel.Sound(ProcAudio.UiKnock, 0.8f); }
            if (!spoke && t >= speaks) { spoke = true; Speak("Joker_End_Knock"); }
            if (!pounds && said > 1.75f) { pounds = true; loop.clip = pound; loop.loop = true; loop.volume = 0.75f; loop.pitch = 1f; loop.Play(); loop.time = 2.0f; }
            Rattle(doorRest, pounds ? 0.8f : 0f);
            if (face != null) { face.grin = 0.12f + 0.75f * Ease(1.9f, 2.4f, said); }
            look = Vector3.Lerp(look, head.position + new Vector3(0.18f, -0.02f, 0f), 1f - Mathf.Exp(-5f * dt));
            cam.fieldOfView = 36f + 5f * Ease(0f, listen, t);
            key.intensity = 0.38f * Ease(0f, 1.4f, t);
            music.volume = 0.32f * Ease(speaks + 2.5f, listen, t);
            Tubes(0, morgueLamps.Length, 1f, 0.08f);
            yield return null;
        }

        System.Action pose = rig.late;
        rig.late = () => { StayThere(); pose(); };

        // ---- he lets go of the door, turns away and dances through the room
        Vector3 floorTo = new Vector3(28.30f, floor, 14.75f);
        Speak("Joker_Chuckle_02");
        bool walks = false, danced = false, changed = false, bowed = false;
        for (float t = 0f; time < total && !skip; t += Time.deltaTime)
        {
            float dt = Time.deltaTime; time += dt;
            camK = Mathf.Min(1f, time / total);
            ear = 1f - Ease(0.1f, 1.0f, t);
            if (fx != null) fx.bend = Mathf.Lerp(26f, 0f, Ease(0.1f, 1.1f, t));
            // three steps away from the door
            Vector3 facing = Vector3.Slerp(Vector3.Slerp(Vector3.right, (floorTo - stand).normalized, Ease(0.7f, 1.4f, t)), Vector3.back, Ease(2.3f, 3.3f, t));
            if (!walks && t > 0.95f) { walks = true; Act("Walking", 0.4f); if (fx != null) fx.stepsInScene = true; }
            float g = Mathf.Clamp01((t - 1.1f) / 1.9f);
            Vector3 p = Vector3.Lerp(stand, floorTo, Mathf.SmoothStep(0f, 1f, g));
            if (t < 3.05f) e.position = p + Vector3.up * lift;
            if (t < 5f) e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-6f * dt));
            enemy.KeepGrounded();
            if (!danced && t > 2.75f) { danced = true; anim.speed = 1f; Act("Ballet", 0.55f); if (fx != null) fx.stepsInScene = false; }
            if (!changed && t > 8.6f) { changed = true; FadeTo("Charleston", 0.6f); }
            if (!bowed && t > 12.4f) { bowed = true; FadeTo("Bow", 0.6f); }
            dance = Ease(1.0f, 4.2f, t);
            // the knocking inside gets weaker
            float weak = 1f - Ease(2.5f, 12f, t);
            loop.volume = 0.62f * weak * weak; loop.pitch = Mathf.Lerp(0.9f, 1f, weak);
            Rattle(doorRest, 0.6f * weak);
            // the lamps go out one after the other, the farthest first; the one over the drawer stays the longest
            for (int i = 0; i < morgueLamps.Length; i++)
            {
                float off = morgueLamps.Length > 1 && i == 0 ? 6.4f : 12.4f;
                lampLight[hallLamps.Length + i] = 1f - Ease(off, off + 1.5f, t);
            }
            if (teal != null) teal.intensity = tealFull * (1f - Ease(9.2f, 11.0f, t));
            key.intensity = Mathf.Lerp(0.38f, 1.9f, dance) * (1f - Ease(12.8f, 14.2f, t));
            if (face != null) face.grin = 0.9f;
            Vector3 hip = anim.GetBoneTransform(HumanBodyBones.Hips).position;
            Vector3 mid = Vector3.Lerp(head.position + new Vector3(0.18f, -0.02f, 0f), new Vector3(Mathf.Lerp(hip.x, tray.position.x, 0.25f), floor + 1.12f, hip.z), Ease(0.2f, 3f, t));
            look = Vector3.Lerp(look, mid, 1f - Mathf.Exp(-3f * dt));
            cam.fieldOfView = 41f + 7f * Ease(0f, 5f, t);
            music.volume = Mathf.Lerp(0.32f, 0.7f, Ease(0f, 3.5f, t));
            black = Ease(total - 1.9f, total - 0.1f, time);
            Tubes(0, morgueLamps.Length, 1f, 0.06f);
            yield return null;
        }
        loop.Stop();
        rig.late = null;
    }

    /// <summary>A new movement. BUG FIX: "Speed" says walk or stand; when it was forgotten he walked on the spot while he stood and spoke.</summary>
    private void Act(string state, float fade)
    {
        anim.SetFloat("Speed", state == "Walking" ? 1.2f : 0f);
        if (fade <= 0f) anim.Play(state, 0, 0f); else anim.CrossFadeInFixedTime(state, fade, 0);
    }

    // The dances travel over the floor inside their clips. When one goes over into the next one his body stays where it is.
    private Vector3 there; private float thereFor;
    private void FadeTo(string state, float fade)
    {
        there = anim.GetBoneTransform(HumanBodyBones.Hips).position; thereFor = fade + 0.05f;
        Act(state, fade);
    }
    private void StayThere()
    {
        if (thereFor <= 0f) return;
        thereFor -= Time.deltaTime;
        Vector3 off = there - anim.GetBoneTransform(HumanBodyBones.Hips).position; off.y = 0f;
        e.position += off;
    }

    private static float Hit(float at, float t) { return t < at - 0.16f || t > at + 0.18f ? 0f : t < at ? Mathf.SmoothStep(0f, 1f, (t - at + 0.16f) / 0.16f) : Mathf.SmoothStep(1f, 0f, (t - at) / 0.18f); }

    /// <summary>The steel door trembles with the blows from inside.</summary>
    private void Rattle(Vector3 rest, float k)
    {
        if (k <= 0f || loop.clip == null || !loop.isPlaying) { door.localEulerAngles = rest; return; }
        loop.GetOutputData(wave, 0);
        float s = 0f; foreach (float x in wave) s += x * x;
        s = Mathf.Clamp01(Mathf.Sqrt(s / wave.Length) * 6f);
        door.localRotation = Quaternion.Euler(0f, -Mathf.Abs(Mathf.Sin(Time.time * 47f)) * 0.55f * s * k, 0f);
    }
    private readonly float[] wave = new float[256];

    // ------------------------------------------------------------------ the title
    private IEnumerator FadeOut(float seconds)
    {
        float b = black, v = loop != null ? loop.volume : 0f, m = music != null ? music.volume : 0f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            black = Mathf.Lerp(b, 1f, k);
            if (loop != null) loop.volume = v * (1f - k);
            if (music != null) music.volume = m * (1f - k);
            yield return null;
        }
        black = 1f;
    }

    private IEnumerator TheEnd()
    {
        Part = 6;
        black = 1f;
        if (rig != null) rig.late = null;
        if (voice != null) voice.Hush();
        if (loop != null) loop.Stop();
        PlayerFeel.Eyes = 0f;
        float m = music != null ? music.volume : 0f;
        yield return null;
        if (cam != null) { cam.cullingMask = 0; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
        if (enemy != null) enemy.gameObject.SetActive(false);
        title = endTitle; titleLine = endLine;
        const float length = 6.2f;
        for (float t = 0f; t < length; t += Time.deltaTime)
        {
            titleAlpha = Ease(0.5f, 2.2f, t) * (1f - Ease(length - 1.4f, length - 0.1f, t));
            if (music != null) music.volume = m * (1f - Ease(length - 2.2f, length, t));
            yield return null;
        }
        titleAlpha = 0f; title = titleLine = "";
        if (music != null) music.Stop();
        yield return null;
        IsPlaying = false; Part = 0;
        if (!alone)
        {
            // the summary comes next: a black picture stays behind, the screen is given back
            if (overlay != null) TLCCanvas.SetActive(overlay.cinematic, false);
            yield break;
        }
        Time.timeScale = 1f;
        IntroState.skipIntro = false;
        SceneLoader.Load(menuScene);
    }

    // ------------------------------------------------------------------ set up
    private Light teal; private float tealFull;

    private bool SetUp()
    {
        enemy = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        if (enemy == null || stage == null || wheelBed == null || tray == null || door == null) return false;
        enemy.EnsureActive();
        e = enemy.transform; anim = enemy.enemyAnimator;
        if (anim == null || !anim.isHuman) return false;
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        fx = enemy.GetComponent<EnemyHorrorFX>(); face = enemy.GetComponent<JokerFace>(); feet = enemy.GetComponent<JokerFeet>(); voice = enemy.Voice;
        if (fx != null) { fx.enabled = true; fx.stareAt = null; fx.bend = 0f; fx.faceWeight = 0f; }
        if (feet != null) { feet.enabled = true; feet.weight = 1f; feet.hold = false; feet.freePace = false; feet.Fresh(); }
        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
        if (agent != null) { lift = agent.baseOffset; agent.enabled = false; }
        enemy.BeginKillScene();
        enemy.enabled = false;
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; anim.speed = 1f;
        anim.SetFloat("WalkGait", 0f); anim.SetFloat("Speed", 1.2f);

        // the player himself is gone, his double lies on the bed
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        Camera src = pc != null ? pc.GetComponentInChildren<Camera>(true) : Camera.main;
        if (pc != null)
        {
            pc.SetBodyVisible(false);
            pc.enabled = false;
            foreach (Light l in pc.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (InteractionRaycast r in pc.GetComponentsInChildren<InteractionRaycast>(true)) r.enabled = false;
            foreach (AudioSource a in pc.GetComponentsInChildren<AudioSource>()) a.Stop();
            CharacterController cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = tray.position + Vector3.down * 30f;
        }

        stage.SetActive(true);
        foreach (Renderer r in hide) if (r != null) r.enabled = false;
        trayIn = tray.position;

        // an own camera; every other camera and canvas is off
        GameObject g = new GameObject("CinematicCamera");
        cam = g.AddComponent<Camera>(); eye = g.transform;
        if (src != null) cam.CopyFrom(src);
        cam.targetTexture = null; cam.rect = new Rect(0f, 0f, 1f, 1f); cam.depth = 100f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        int ui = LayerMask.NameToLayer("UI");
        cam.cullingMask = ui >= 0 ? ~(1 << ui) : ~0;
        UniversalAdditionalCameraData mine = cam.GetUniversalAdditionalCameraData();
        if (src != null)
        {
            UniversalAdditionalCameraData his = src.GetUniversalAdditionalCameraData();
            mine.volumeLayerMask = his.volumeLayerMask; mine.antialiasing = his.antialiasing; mine.antialiasingQuality = his.antialiasingQuality; mine.dithering = his.dithering;
        }
        mine.renderPostProcessing = true; mine.renderShadows = true;
        cam.enabled = true;
        g.AddComponent<AudioListener>();
        muffle = g.AddComponent<AudioLowPassFilter>(); muffle.cutoffFrequency = 22000f;
        sfx = Source(g); loop = Source(g); music = Source(g); music.bypassListenerEffects = true;
        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude)) if (c != cam) c.enabled = false;
        foreach (AudioListener al in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) if (al.gameObject != g) al.enabled = false;
        overlay = TLCCanvas.Ensure();
        foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) if (cv.isRootCanvas && cv.GetComponent<TLCCanvas>() == null && cv.GetComponent<FilmSkip>() == null) cv.enabled = false;

        rig = new GameObject("[Last Scene]").AddComponent<SceneRig>();
        key = MakeLight("Key", rig.transform, new Color(0.8f, 0.88f, 1f), 0f, 1.6f);

        // the lamps of the stage; whatever burns here in the game is out (only the cold work lamp in the corner stays)
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l.type == LightType.Directional || l == key || l.transform.IsChildOf(stage.transform)) continue;
            Vector3 p = l.transform.position;
            if (p.y > tray.position.y + 3.2f || p.y < tray.position.y - 1.5f || p.x < 19f) continue;
            if (teal == null && Vector3.Distance(p, new Vector3(26.47f, -1.72f, 12.24f)) < 0.6f) { teal = l; tealFull = 1.5f; l.intensity = tealFull; continue; }
            l.enabled = false;
        }
        lamps.Clear(); tubes.Clear(); lampLight.Clear();
        foreach (Transform[] set in new[] { hallLamps, morgueLamps })
            foreach (Transform t in set)
            {
                Light l = MakeLight("Lamp Light", t, new Color(0.86f, 0.95f, 1f), 0f, 5f);
                l.transform.position = t.position + Vector3.down * 0.30f;
                lamps.Add(l); lampLight.Add(0f);
                Renderer r = t.GetComponentInChildren<Renderer>();
                tubes.Add(r != null ? r.material : null);
            }
        return true;
    }

    private AudioSource Source(GameObject g)
    {
        GameObject o = new GameObject("Sound");                 // not on the camera itself: its filter would sit on the source as well
        o.transform.SetParent(g.transform, false);
        AudioSource a = o.AddComponent<AudioSource>();
        a.playOnAwake = false; a.spatialBlend = 0f; a.priority = 10;
        return a;
    }

    private static Light MakeLight(string n, Transform parent, Color c, float intensity, float range)
    {
        Light l = new GameObject(n).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        return l;
    }

    // ------------------------------------------------------------------ lamps
    private float strong = 2f;
    private void LampsOn(Transform[] set, float intensity, float range)
    {
        strong = intensity;
        int from = set == hallLamps ? 0 : hallLamps.Length;
        for (int i = 0; i < set.Length; i++) { lampLight[from + i] = 1f; lamps[from + i].range = range; lamps[from + i].enabled = true; }
        current = from;
    }
    private void LampsOff(Transform[] set)
    {
        int from = set == hallLamps ? 0 : hallLamps.Length;
        for (int i = 0; i < set.Length; i++) { lampLight[from + i] = 0f; lamps[from + i].intensity = 0f; lamps[from + i].enabled = false; Glow(from + i, 0f); }
    }
    private int current;

    /// <summary>Old neon tubes: a soft hum in the light, now and then a short dip - never a strobe.</summary>
    private void Tubes(int first, int count, float k, float nervous)
    {
        for (int i = 0; i < count; i++)
        {
            int n = current + first + i;
            float dip = Mathf.PerlinNoise(Time.time * 3.1f, n * 7.3f), fast = Mathf.PerlinNoise(Time.time * 21f, n * 3.1f);
            float f = 1f - nervous * fast - (dip > 0.78f ? (dip - 0.78f) * 3f * fast : 0f);
            float v = Mathf.Clamp01(f) * lampLight[n] * k;
            lamps[n].intensity = strong * v;
            Glow(n, v);
        }
    }
    private void Glow(int n, float v) { if (tubes[n] != null) tubes[n].SetColor("_EmissionColor", new Color(0.86f, 0.95f, 1f) * (2.4f * v)); }

    // ------------------------------------------------------------------ me on my back
    /// <summary>The double lies here: 'top' = under the back of the head, 'dir' = towards the feet.</summary>
    private void Lie(Vector3 top, Vector3 dir, float struggle)
    {
        if (body == null) return;
        Animator a = body.Anim;
        Transform t = body.transform, hips = a.GetBoneTransform(HumanBodyBones.Hips);
        t.rotation = Quaternion.LookRotation(dir);
        float q = Time.time * 9f;
        Vector3 pull = new Vector3(Mathf.PerlinNoise(q, 1f) - 0.5f, Mathf.Max(0f, Mathf.PerlinNoise(q, 5f) - 0.35f), Mathf.PerlinNoise(q, 9f) - 0.5f) * struggle;
        Vector3 h = top + dir * 0.80f + Vector3.up * (0.125f + pull.y * 0.10f) + t.right * pull.x * 0.05f;
        t.position += h - hips.position;
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0; float s = left ? -1f : 1f;
            Transform up = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), low = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot), toe = a.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            Vector3 ankle = new Vector3(h.x, top.y + 0.085f, h.z) + dir * (0.80f - 0.03f * Mathf.Abs(pull.z)) + t.right * s * 0.115f;
            JokerFeet.Bend(up, low, foot, ankle, t.right);
            if (toe != null)
            {
                Vector3 now = toe.position - foot.position, want = (Vector3.up * 0.92f + dir * 0.42f + t.right * s * 0.28f).normalized;
                foot.rotation = Quaternion.FromToRotation(now, want) * foot.rotation;
            }
            Vector3 wrist = new Vector3(h.x, top.y + 0.075f + 0.05f * pull.y, h.z) + dir * (0.02f + 0.05f * pull.z) + t.right * s * (0.275f + 0.02f * pull.x);
            JokerArms.Reach(a, left, wrist, (dir - t.right * s * 0.12f).normalized, Vector3.down, (t.right * s + Vector3.down * 0.3f).normalized);
            for (int f = 1; f < 5; f++) JokerArms.Finger(a, left, f, 16f + 40f * struggle * Mathf.PerlinNoise(q * 0.6f, f + 3f * i), 0f);
        }
    }

    private Vector3 MyEyes(Vector3 dir)
    {
        if (body == null) return eye.position;
        float lifted = Mathf.SmoothStep(0f, 1f, Vector3.Dot(gaze.normalized, dir));         // to see my feet I lift my head
        return body.Head.position + Vector3.up * (0.125f + 0.13f * lifted) + dir * (-0.045f + 0.07f * lifted);
    }

    /// <summary>A head on its back: the picture's "up" is the crown of the head when I look at the ceiling, and up when I look at my feet.</summary>
    private void LieCam(Vector3 eyes, Vector3 crown, float roll)
    {
        float breath = Mathf.Sin(Time.time * 3.1f) * 0.0035f;
        eye.position = eyes + Vector3.up * breath;
        Vector3 g = gaze.normalized;
        Vector3 up = Vector3.up * Mathf.Sqrt(Mathf.Max(0f, 1f - g.y * g.y)) * (Vector3.Dot(g, -crown) >= 0f ? 1f : -1f) + crown * g.y;
        // beside my head there is no "back": blend, so the picture never flips over
        float across = Mathf.Abs(Vector3.Dot(g, -crown));
        if (g.y > 0.2f) up = Vector3.up * Vector3.Dot(g, -crown) + crown * g.y;
        else if (across < 0.2f) up = Vector3.up;
        Quaternion q = Quaternion.LookRotation(g, up);
        float n = Time.time * 0.8f;
        eye.rotation = q * Quaternion.Euler((Mathf.PerlinNoise(n, 2f) - 0.5f) * 1.3f, (Mathf.PerlinNoise(n, 6f) - 0.5f) * 1.3f, roll + (Mathf.PerlinNoise(n, 11f) - 0.5f) * 1.6f);
    }

    /// <summary>A leather belt over the body, from edge to edge.</summary>
    private Transform Strap(Transform parent, float width, float high)
    {
        const int n = 24; const float half = 0.036f;
        Vector3[] v = new Vector3[(n + 1) * 2]; Vector2[] uv = new Vector2[v.Length]; List<int> tri = new List<int>();
        for (int i = 0; i <= n; i++)
        {
            float x = i / (float)n * 2f - 1f, y = high * (1f - Mathf.Pow(Mathf.Abs(x), 4.2f));
            v[i * 2] = new Vector3(x * width * 0.5f, y, -half); v[i * 2 + 1] = new Vector3(x * width * 0.5f, y, half);
            uv[i * 2] = new Vector2(i / (float)n * 5f, 0f); uv[i * 2 + 1] = new Vector2(i / (float)n * 5f, 0.4f);
            if (i == n) break;
            int a = i * 2;
            tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2, a, a + 2, a + 1, a + 1, a + 2, a + 3 });
        }
        Mesh m = new Mesh { name = "Strap", vertices = v, uv = uv, triangles = tri.GetRange(0, tri.Count).ToArray() };
        m.RecalculateNormals(); m.RecalculateBounds();
        Vector3[] nor = new Vector3[v.Length];
        for (int i = 0; i < nor.Length; i++) nor[i] = new Vector3(v[i].x * 1.2f, 0.6f, 0f).normalized;
        m.normals = nor;
        GameObject g = new GameObject("Strap", typeof(MeshFilter), typeof(MeshRenderer));
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = strapMaterial;
        g.transform.position = parent.position;
        return g.transform;
    }

    // ------------------------------------------------------------------ him
    private void PlaceHim(Vector3 at, Vector3 facing)
    {
        e.SetPositionAndRotation(at + Vector3.up * lift, Quaternion.LookRotation(facing));
        enemy.KeepGrounded();
        if (feet != null) feet.Fresh();
    }

    private void MoveHim(Vector3 at, Vector3 facing)
    {
        e.position = at + Vector3.up * lift;
        e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-7f * Time.deltaTime));
        enemy.KeepGrounded();
    }

    private void Hands(bool on)
    {
        JokerTalk t = enemy.GetComponent<JokerTalk>();
        if (t != null) t.inScene = on;
    }

    private void Speak(string clip)
    {
        AudioClip c = voice != null ? voice.Named(clip) : null;
        if (c != null) voice.Speak(c, 1f);
    }

    // ------------------------------------------------------------------ small tools
    private static AudioClip Clip(string n) { return Resources.Load<AudioClip>("HorrorAudio/" + n); }
    private static float Ease(float a, float b, float t) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)); }
    /// <summary>0 at a, 1 in the middle, 0 at b.</summary>
    private static float Bump(float a, float b, float t) { return t <= a || t >= b ? 0f : 0.5f - 0.5f * Mathf.Cos((t - a) / (b - a) * Mathf.PI * 2f); }
    private IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds && !skip; t += Time.deltaTime) yield return null; }

    private static Bounds BoundsOf(Transform t)
    {
        Renderer[] r = t.GetComponentsInChildren<Renderer>();
        Bounds b = r[0].bounds;
        foreach (Renderer x in r) b.Encapsulate(x.bounds);
        return b;
    }

    private static float FloorAt(Vector3 from)
    {
        float best = from.y - 1.4f, bestD = 99f;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.7f && h.distance < bestD && h.collider.name.ToLower().Contains("floor")) { best = h.point.y; bestD = h.distance; }
        return best;
    }

    /// <summary>A place on the way through these points, with the corners rounded off by the turning speed of the walker.</summary>
    private static Vector3 Along(Vector3[] w, float d, out Vector3 dir)
    {
        dir = (w[1] - w[0]).normalized;
        for (int i = 1; i < w.Length; i++)
        {
            float seg = Vector3.Distance(w[i - 1], w[i]);
            dir = (w[i] - w[i - 1]).normalized;
            if (d <= seg || i == w.Length - 1) return Vector3.Lerp(w[i - 1], w[i], seg > 0.001f ? Mathf.Clamp01(d / seg) : 1f);
            d -= seg;
        }
        return w[w.Length - 1];
    }

    // ------------------------------------------------------------------ overlay (TLC_UI / CinematicOverlay)
    private void LateUpdate()
    {
        if (!IsPlaying) return;
        if (overlay == null) overlay = TLCCanvas.Ensure();
        if (overlay == null || overlay.cinematic == null) return;
        TLCCanvas o = overlay;
        TLCCanvas.SetActive(o.cinematic, true);
        TLCCanvas.SetActive(o.hud, false);
        TLCCanvas.SetActive(o.objectivePanel, false);
        o.cinematic.transform.SetAsLastSibling();
        o.cineBlack.color = new Color(0f, 0f, 0f, black);
        o.cineBlood.color = Color.clear; o.cineRed.color = Color.clear;
        o.lidTop.rectTransform.sizeDelta = o.lidBottom.rectTransform.sizeDelta = Vector2.zero;
        TLCCanvas.SetText(o.cineSubtitle, Time.unscaledTime < Subtitles.Until ? Subtitles.Current : "");
        TLCCanvas.SetText(o.cineTitle, title);
        TLCCanvas.SetText(o.cineTitleLine, titleLine);
        if (!string.IsNullOrEmpty(title))
        {
            o.cineTitle.color = new Color(0.72f, 0.18f, 0.1f, titleAlpha);
            o.cineTitleLine.color = new Color(0.85f, 0.8f, 0.72f, titleAlpha);
        }
    }
}
