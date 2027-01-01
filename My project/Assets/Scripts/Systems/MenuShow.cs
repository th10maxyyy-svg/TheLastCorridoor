using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// THE MAIN MENU IS A SCENE, NOT A PICTURE. The last corridor at night: one swinging lamp, one chair - and the joker on it.
/// He knows that somebody is there. He looks at the mouse pointer, laughs, applauds, talks. When the lamp fails he is somewhere
/// else: far away in the dark, behind the chair, right beside you - and then he sits there again as if nothing had happened.
/// What you choose is answered: START GAME puts out the lamp and he comes for you, RESUME: "You came back."
/// After the player has escaped once, cold morning light falls into the far end of the corridor.
/// Built by: The Last Corridor > Setup Main Menu. Everything is a normal object in the scene.
/// </summary>
[DisallowMultipleComponent]
public class MenuShow : MonoBehaviour
{
    public enum Choice { NewGame, Resume, Quit }
    public static MenuShow Instance { get; private set; }

    [Header("Camera")]
    public Camera cam;
    [Tooltip("The first picture (title, PRESS ANY KEY)")] public Transform wideView;
    [Tooltip("The picture behind the menu")] public Transform menuView;

    [Header("The joker")]
    public GameObject joker;
    public Transform chair;
    [Tooltip("Where his feet are when he sits")] public Transform seat;
    public Transform farPlace, behindChair;
    [Tooltip("He runs from the first to the second")] public Transform dashFrom, dashTo;

    [Header("Light")]
    [Tooltip("The lamp swings around this point")] public Transform lampPivot;
    public Light lamp;
    public Light lampGlow;
    public Renderer bulb, cone;
    public Light eyeLight;
    public Light farLamp;
    public Renderer farTube;
    [Tooltip("Shown once the player has escaped")] public GameObject morning;
    public ParticleSystem dust;

    [Header("Interface")]
    public CanvasGroup title;
    public CanvasGroup pressKey;
    public CanvasGroup menu;
    public Image curtain;
    public Image titleGlow, titleDoor;

    [Header("Sound")]
    public AudioSource music;
    public AudioSource sfx;
    public AudioSource buzz;
    public AudioClip crackle, sting, breathIn;
    public AudioClip[] heavySteps;

    private Animator anim;
    private Transform head;
    private JokerVoice voice;
    private JokerFeet feet;
    private const float FloorHeight = 0.018f;      // the tiles (the menu has no colliders)
    private JokerFace mouth;
    private Material bulbMat, coneMat, tubeMat;
    private Color bulbColor, tubeColor;
    private float lampFull, glowFull, farFull, buzzFull, coneFull, musicFull;
    private float power = 0f, swing = 5f, dip = 1f, seed;
    private float view;                 // 0 = wide picture, 1 = menu picture
    private float stare = 1f;           // how much his head follows
    private float shakeHead, aside;
    private Vector3 gaze;
    private float pinDistance = 0.5f;
    private float faceWeight;
    private Vector2 lastMouse;
    private float mouseMoved = -99f;
    private bool seated, farOn, busy;
    private static bool seenTitle;      // the title is shown once per visit of the game, not after every "main menu"

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { seenTitle = false; Instance = null; }

    void Awake()
    {
        Instance = this;
        seed = Random.Range(0f, 100f);
        foreach (Animator a in joker.GetComponentsInChildren<Animator>(true)) if (a.isHuman) { anim = a; break; }
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        voice = joker.GetComponent<JokerVoice>();
        feet = JokerFeet.On(joker, anim);
        feet.flatFloor = FloorHeight;
        mouth = joker.GetComponent<JokerFace>();
        lampFull = lamp.intensity; glowFull = lampGlow != null ? lampGlow.intensity : 0f; farFull = farLamp != null ? farLamp.intensity : 0f;
        bulbMat = bulb != null ? bulb.material : null; if (bulbMat != null) bulbColor = bulbMat.GetColor("_EmissionColor");
        tubeMat = farTube != null ? farTube.material : null; if (tubeMat != null && tubeMat.HasProperty("_EmissionColor")) tubeColor = tubeMat.GetColor("_EmissionColor");
        coneMat = cone != null ? cone.material : null; if (coneMat != null) coneFull = coneMat.GetFloat("_Strength");
        if (buzz != null) buzzFull = buzz.volume;
        if (music != null) { musicFull = music.volume; music.volume = 0f; }
        if (eyeLight != null) eyeLight.enabled = false;
        if (morning != null) morning.SetActive(GameProgress.EndingSeen(GameProgress.EndingType.Escape) || GameProgress.EndingSeen(GameProgress.EndingType.Ghost) || GameProgress.EndingSeen(GameProgress.EndingType.HiddenTruth));
        foreach (Text t in menu.GetComponentsInChildren<Text>(true)) if (t.name == "Keys") Pad.Label(t, true);
        foreach (Text t in pressKey.GetComponentsInChildren<Text>(true)) Pad.Label(t);
        SetGroup(title, 0f); SetGroup(pressKey, 0f); SetGroup(menu, 0f);
        SetCurtain(1f);
        gaze = cam.transform.position;
        Sit();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ================================================================================================ opening
    IEnumerator Start()
    {
        if (music != null) music.Play();
        if (buzz != null) buzz.Play();
        yield return new WaitForSeconds(0.4f);
        SetCurtain(0f);
        // darkness ... the lamp catches: somebody is sitting there
        yield return new WaitForSeconds(0.7f);
        yield return Catch();
        if (!seenTitle)
        {
            StartCoroutine(Fade(title, 1f, 1.6f));
            yield return new WaitForSeconds(1.7f);
            Coroutine appear = StartCoroutine(Fade(pressKey, 1f, 0.8f));
            while (!AnyKey()) yield return null;
            UISound.Click();
            seenTitle = true;
            StopCoroutine(appear);      // a quick key press: the text must not go on appearing behind the menu
            StartCoroutine(Fade(pressKey, 0f, 0.25f));
        }
        else StartCoroutine(Fade(title, 1f, 0.9f));
        // the camera walks up to him while the menu appears
        StartCoroutine(Walk(3.2f));
        yield return Blink(1);
        Gesture("Sit Laugh", 6f); voice.Say(JokerVoice.Line.Chuckle);
        yield return new WaitForSeconds(0.9f);
        yield return Fade(menu, 1f, 0.8f);
        StartCoroutine(Show());
    }

    private static bool AnyKey() => Pad.AnyDown;

    private IEnumerator Walk(float time)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { view = Mathf.SmoothStep(0f, 1f, t); yield return null; }
        view = 1f;
    }

    // ================================================================================================ his evening
    private IEnumerator Show()
    {
        int trick = 0, act = 0;
        yield return new WaitForSeconds(4.5f);
        while (true)
        {
            for (float until = Time.time + Random.Range(17f, 26f); Time.time < until && !busy;)
            {
                yield return Pause(Random.Range(4f, 7f));
                if (busy) yield break;
                switch (act++ % 4)
                {
                    case 0: Gesture("Sit Laugh", 7.6f); voice.Say(JokerVoice.Line.Chuckle); yield return Pause(7.6f); break;
                    case 1: voice.Say(JokerVoice.Line.Whistle); yield return Pause(3f); break;
                    case 2: shakeHead = 1.8f; voice.Say(JokerVoice.Line.Chuckle); yield return Pause(2f); break;
                    case 3: voice.Say(JokerVoice.Line.Laugh); Gesture("Sit Laugh", 7.6f); yield return Pause(7.6f); break;
                }
            }
            if (busy) yield break;
            while (GameUI.IsMenuPanelOpen) yield return null;     // nobody is watching
            switch (trick++ % 7)
            {
                case 0: yield return Dance(); break;
                case 1: yield return BesideYou(); break;
                case 2: yield return FarAway(); break;
                case 3: yield return Mad(); break;
                case 4: yield return Dash(); break;
                case 5: yield return BehindChair(); break;
                case 6: yield return Alone(); break;
            }
            if (busy) yield break;
            yield return LampFails(0.7f, Sit);
        }
    }

    private IEnumerator Pause(float s) { for (float t = Time.time + s; Time.time < t && !busy;) yield return null; }

    /// <summary>The chair is empty. Far away, under the other lamp, somebody stands and looks at you.</summary>
    private IEnumerator FarAway()
    {
        yield return LampFails(1.1f, () => { farOn = true; Stand(farPlace.position, "Male Standing Pose", 0.4f); });
        yield return Pause(4.5f);
        Play("Wave", 0.4f, 1f);
        yield return Pause(3f);
        farOn = false;
        Play("Male Standing Pose", 0.3f, 0.4f);
        yield return Pause(1.2f);
    }

    /// <summary>He leans into the picture from the side.</summary>
    private IEnumerator BesideYou()
    {
        yield return LampFails(1.0f, () =>
        {
            Transform c = cam.transform;
            Vector3 f = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            Stand(new Vector3(c.position.x, 0f, c.position.z) + f * 1.0f + r * 0.62f, "Male Standing Pose", 0.35f);
            faceWeight = 1f;
        });
        if (busy) yield break;
        if (sfx != null && breathIn != null) sfx.PlayOneShot(breathIn, 0.55f);
        yield return Pause(1.1f);
        AudioClip c2 = voice.Named(Random.value < 0.5f ? "Joker_Toy_01" : "Joker_Menu_01");
        if (!busy) voice.Speak(c2, 1f);
        yield return Pause(c2 != null ? Mathf.Min(c2.length + 0.5f, 5f) : 2f);
    }

    /// <summary>Something runs across the corridor on all fours.</summary>
    private IEnumerator Dash()
    {
        yield return LampFails(0.9f, () => { farOn = true; joker.SetActive(false); });
        yield return Pause(2.6f);
        if (busy) yield break;
        joker.SetActive(true); seated = false;
        joker.transform.SetPositionAndRotation(dashFrom.position, Quaternion.LookRotation(dashTo.position - dashFrom.position));
        anim.SetFloat("RunGait", 2f); anim.SetFloat("Speed", 6f); anim.Play("Run", 0, 0f); anim.speed = 1.25f; stare = 0.25f;
        float way = Vector3.Distance(dashFrom.position, dashTo.position), step = 0f;
        for (float d = 0f; d < way && !busy; d += Time.deltaTime * 7.2f)
        {
            joker.transform.position = Vector3.Lerp(dashFrom.position, dashTo.position, d / way);
            if (d > step) { step = d + 1.1f; voice.Step(joker.transform.position, 0.9f); }
            yield return null;
        }
        if (busy) yield break;
        joker.SetActive(false);
        yield return Pause(1.5f);
        farOn = false;
        yield return Pause(1f);
    }

    /// <summary>In front of his chair he dances to the music box, faster and faster - and stops in the middle of a step and looks at you.</summary>
    private IEnumerator Dance()
    {
        yield return LampFails(0.9f, () => { ChairDown(); Stand(UnderLamp(), "Charleston", 0.9f); stare = 0.25f; });
        if (busy) yield break;
        AudioClip say = voice.Named("Joker_Dance_01"); if (say != null) voice.Speak(say, 1f);
        float pitch = music != null ? music.pitch : 1f;
        for (float t = 0f; t < 8.5f && !busy; t += Time.deltaTime) { float k = t / 8.5f; anim.speed = Mathf.Lerp(0.9f, 1.45f, k * k); if (music != null) music.pitch = pitch * Mathf.Lerp(1f, 1.22f, k * k); InTheLight(); yield return null; }
        if (music != null) music.pitch = pitch;
        if (busy) yield break;
        stare = 1f; Play("Male Standing Pose", 0.22f, 0.25f);          // ... and he has noticed you
        for (float t = 0f; t < 2.6f && !busy; t += Time.deltaTime) { InTheLight(); yield return null; }
    }

    // he needs the light for himself: the chair lies on its back behind him until he sits down again
    private Vector3 chairAt; private Quaternion chairTurn; private bool chairDown;
    private Vector3 UnderLamp() { Vector3 p = lampPivot.position; p.y = 0f; Vector3 c = cam.transform.position - p; c.y = 0f; return p + c.normalized * 0.12f; }
    // the dances walk about; slowly he is brought back below the lamp
    private void InTheLight()
    {
        Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips); if (hips == null) return;
        Vector3 d = UnderLamp() - hips.position; d.y = 0f; joker.transform.position += d * Mathf.Min(1f, Time.deltaTime * 1.1f);
    }
    private void ChairDown()
    {
        if (chair == null || chairDown) return;
        chairAt = chair.position; chairTurn = chair.rotation; chairDown = true;
        Vector3 away = chair.position - cam.transform.position; away.y = 0f; away.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, away);
        chair.SetPositionAndRotation(chairAt + away * 0.95f + side * 0.55f + Vector3.up * 0.20f, Quaternion.AngleAxis(38f, Vector3.up) * Quaternion.AngleAxis(-94f, side) * chairTurn);
    }
    private void ChairUp() { if (chair != null && chairDown) { chair.SetPositionAndRotation(chairAt, chairTurn); chairDown = false; } }

    /// <summary>He argues with somebody who is not there, and does not win.</summary>
    private IEnumerator Mad()
    {
        yield return LampFails(0.8f, () => { ChairDown(); Stand(UnderLamp(), "Crazy", 1f); stare = 0f; });
        if (busy) yield break;
        voice.Say(JokerVoice.Line.Laugh);
        for (float t = 0f; t < 9.4f && !busy; t += Time.deltaTime)
        {
            if (t < 5.2f && t + Time.deltaTime >= 5.2f) { Play("Sway", 0.6f, 0.9f); stare = 0.8f; }
            InTheLight(); yield return null;
        }
    }

    /// <summary>He stands behind the empty chair and offers it to you.</summary>
    private IEnumerator BehindChair()
    {
        yield return LampFails(0.9f, () => Stand(behindChair.position, "Male Standing Pose", 0.6f));
        yield return Pause(1.6f);
        Play("Bow", 0.3f, 1f);
        yield return Pause(3.4f);
        Play("Laugh Big", 0.3f, 1f); if (!busy) voice.Say(JokerVoice.Line.Laugh);
        yield return Pause(4.2f);
    }

    /// <summary>Nobody watches - he dances.</summary>
    private IEnumerator Alone()
    {
        yield return LampFails(0.9f, () => { farOn = true; Stand(farPlace.position, "Twist", 1f); stare = 0f; });
        yield return Pause(6.5f);
        stare = 1f; Play("Male Standing Pose", 0.25f, 0.3f);     // ... he has noticed you
        yield return Pause(2.2f);
        farOn = false;
        yield return Pause(0.6f);
    }

    // ================================================================================================ the player chooses
    /// <summary>The answer to START GAME / RESUME / QUIT; then 'go' is done. A click or key skips it.</summary>
    public void Answer(Choice what, Action go)
    {
        if (busy) return;
        busy = true;
        StopAllCoroutines();
        StartCoroutine(Answering(what, go));
    }

    private IEnumerator Answering(Choice what, Action go)
    {
        view = Mathf.Max(view, 0.01f);
        MenuBarController bar = menu.GetComponentInChildren<MenuBarController>(true);
        if (bar != null) bar.enabled = false;
        menu.interactable = false; menu.blocksRaycasts = false;
        StartCoroutine(Fade(menu, 0f, 0.35f)); StartCoroutine(Fade(title, 0f, 0.6f)); StartCoroutine(FadeMusic(0f, 1.6f));
        yield return null;                                                                       // (not the same click)
        IEnumerator scene = what == Choice.NewGame ? HeComes() : what == Choice.Resume ? Welcome() : Goodbye();
        yield return Run(scene);
        SetCurtain(1f);
        if (voice != null) voice.Hush();
        if (buzz != null) buzz.Stop();
        yield return null;
        go?.Invoke();
    }

    private IEnumerator Run(IEnumerator e)
    {
        // (own little runner, so that a key can stop the scene at any moment)
        System.Collections.Generic.Stack<IEnumerator> s = new System.Collections.Generic.Stack<IEnumerator>();
        s.Push(e);
        while (s.Count > 0)
        {
            if (AnyKey()) yield break;
            if (!s.Peek().MoveNext()) { s.Pop(); continue; }
            if (s.Peek().Current is IEnumerator inner) { s.Push(inner); continue; }
            yield return s.Peek().Current;
        }
    }

    private static IEnumerator Wait(float s) { for (float t = Time.time + s; Time.time < t;) yield return null; }

    private IEnumerator HeComes()
    {
        faceWeight = 0f;
        if (seated) { voice.Say(JokerVoice.Line.Chuckle, true); yield return Wait(0.7f); }
        if (sfx != null && crackle != null) sfx.PlayOneShot(crackle, 0.7f);
        dip = 0.2f; yield return Wait(0.07f); dip = 1f; yield return Wait(0.12f);
        power = 0f; farOn = false;
        joker.SetActive(false);
        yield return Wait(0.55f);
        dip = 1f; power = 0.8f; yield return Wait(0.22f);                                        // the chair is empty
        power = 0f;
        for (int i = 0; i < 6; i++)                                                              // he comes
        {
            if (sfx != null && heavySteps != null && heavySteps.Length > 0) sfx.PlayOneShot(heavySteps[Random.Range(0, heavySteps.Length)], 0.35f + 0.13f * i);
            yield return Wait(0.17f - 0.012f * i);
        }
        yield return Wait(0.32f);
        Transform c = cam.transform;
        Vector3 f = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized;
        joker.SetActive(true);
        Stand(new Vector3(c.position.x, 0f, c.position.z) + f * 0.85f, "Male Standing Pose", 1f);
        faceWeight = 2f; pinDistance = 0.95f;
        if (mouth != null) mouth.forced = 1f;
        if (sfx != null && sting != null) sfx.PlayOneShot(sting, 0.9f);
        if (eyeLight != null)
        {
            eyeLight.enabled = true; eyeLight.intensity = 0.36f;                                  // hard light from below, like the foot lights of a stage
            eyeLight.transform.position = c.position + c.forward * 0.12f + c.right * 0.2f - c.up * 0.3f;
        }
        for (float t = 0f; t < 0.75f; t += Time.deltaTime) { shakeHead = 1f; pinDistance = Mathf.Lerp(0.95f, 0.44f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.16f), 2f)) - 0.05f * t; yield return null; }
        if (eyeLight != null) eyeLight.enabled = false;
        SetCurtain(1f);
        yield return Wait(0.5f);
    }

    private IEnumerator Welcome()
    {
        if (!joker.activeSelf || !seated)
        {
            power = 0f; yield return Wait(0.35f);
            faceWeight = 0f; farOn = false; joker.SetActive(true); Sit();
            power = 1f;
        }
        AudioClip c = voice.Named("Joker_Menu_01");
        voice.Speak(c, 1f);
        yield return Wait(c != null ? c.length + 0.15f : 1.6f);
        if (sfx != null && crackle != null) sfx.PlayOneShot(crackle, 0.6f);
        dip = 0.15f; yield return Wait(0.08f); dip = 0.9f; yield return Wait(0.12f);
        power = 0f;
        yield return Wait(0.45f);
    }

    private IEnumerator Goodbye()
    {
        shakeHead = 1.6f;
        voice.Say(JokerVoice.Line.Chuckle, true);
        yield return Wait(1.25f);
        if (sfx != null && crackle != null) sfx.PlayOneShot(crackle, 0.6f);
        power = 0f;
        yield return Wait(0.5f);
    }

    // ================================================================================================ how he sits and stands
    private void Sit()
    {
        joker.SetActive(true); ChairUp();
        joker.transform.SetPositionAndRotation(seat.position + Vector3.up * 0.05f, seat.rotation);     // ON the board, not in it (his feet stay on the floor)
        if (feet != null) feet.Fresh();
        seated = true; stare = 1f; faceWeight = 0f; farOn = false;
        if (mouth != null) mouth.forced = -1f;
        anim.speed = 1f;
        anim.Play("Sit", 0, 0f);
        anim.Update(0f);
    }

    private void Stand(Vector3 at, string pose, float pace)
    {
        joker.SetActive(true);
        seated = false; stare = 1f;
        Vector3 to = cam.transform.position - at; to.y = 0f;
        joker.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to));
        anim.SetFloat("IdleGait", 0f); anim.SetFloat("Speed", 0f);
        anim.speed = pace;
        anim.Play(pose, 0, pose == "Twist" ? 0f : Random.value);
        anim.Update(0f);
    }

    private void Play(string state, float blend, float pace)
    {
        if (busy || !joker.activeSelf) return;
        anim.speed = pace;
        anim.CrossFadeInFixedTime(state, blend, 0, 0f);
    }

    private Coroutine gesture;
    private void Gesture(string state, float time)
    {
        if (busy || !seated || !joker.activeSelf) return;
        if (gesture != null) StopCoroutine(gesture);
        gesture = StartCoroutine(Gesturing(state, time));
    }

    private IEnumerator Gesturing(string state, float time)
    {
        anim.CrossFadeInFixedTime(state, 0.35f, 0, 0f);
        float end = Time.time + time;
        while (Time.time < end) { if (!seated || !joker.activeSelf) yield break; yield return null; }
        if (seated && joker.activeSelf) anim.CrossFadeInFixedTime("Sit", 0.4f, 0, 0f);
    }

    // ================================================================================================ the lamp
    /// <summary>The lamp trembles, dies, and burns again. 'change' happens in the dark.</summary>
    private IEnumerator LampFails(float dark, Action change)
    {
        if (busy) yield break;
        yield return Blink(2);
        if (busy) yield break;
        power = 0f;
        yield return Pause(dark * 0.5f);
        if (busy) yield break;
        faceWeight = 0f;
        change?.Invoke();
        if (busy) yield break;
        yield return Pause(dark * 0.5f);
        if (!busy) yield return Catch();
    }

    private IEnumerator Blink(int times)
    {
        if (sfx != null && crackle != null) sfx.PlayOneShot(crackle, 0.4f);
        for (int i = 0; i < times && !busy; i++)
        {
            dip = 0.05f; yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
            dip = 1f; yield return new WaitForSeconds(Random.Range(0.06f, 0.18f));
        }
    }

    private IEnumerator Catch()
    {
        power = 1f;
        dip = 0.35f; yield return new WaitForSeconds(0.06f);
        dip = 0f; yield return new WaitForSeconds(0.16f);
        dip = 0.6f; yield return new WaitForSeconds(0.05f);
        dip = 0.05f; yield return new WaitForSeconds(0.09f);
        dip = 1f; swing = 9f;
        if (sfx != null && crackle != null) sfx.PlayOneShot(crackle, 0.25f);
    }

    void Update()
    {
        // ------ lamp
        float t = Time.time;
        swing = Mathf.MoveTowards(swing, 4.2f, Time.deltaTime * 0.6f);
        if (lampPivot != null) lampPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.55f) * swing, 0f, Mathf.Sin(t * 1.19f + 1f) * swing * 0.55f);
        float tremble = 0.92f + 0.08f * Mathf.PerlinNoise(t * 11f, seed) - (Mathf.PerlinNoise(t * 2.3f, seed + 9f) > 0.83f ? 0.4f * Mathf.PerlinNoise(t * 31f, seed) : 0f);
        float l = power * dip * tremble;
        lamp.intensity = lampFull * l; lamp.enabled = l > 0.01f;
        if (lampGlow != null) lampGlow.intensity = glowFull * l;
        Bounce(l);
        if (bulbMat != null) bulbMat.SetColor("_EmissionColor", bulbColor * Mathf.Max(0.004f, l));
        if (coneMat != null) coneMat.SetFloat("_Strength", coneFull * l);
        if (dust != null) { ParticleSystem.MainModule m = dust.main; m.startColor = new Color(1f, 0.9f, 0.75f, 0.5f * l); }
        if (buzz != null) buzz.volume = buzzFull * l;
        float far = farOn ? (Mathf.PerlinNoise(t * 7f, seed + 40f) > 0.3f ? 1f : 0.15f) : 0f;
        if (farLamp != null) { farLamp.intensity = farFull * far; farLamp.enabled = far > 0f; }
        if (tubeMat != null) tubeMat.SetColor("_EmissionColor", tubeColor * Mathf.Max(0.003f, far * 0.5f));

        // ------ camera: a man with a camera on his shoulder; it follows the mouse a little
        Vector2 mouse = new Vector2(Input.mousePosition.x / Mathf.Max(1, Screen.width) * 2f - 1f, Input.mousePosition.y / Mathf.Max(1, Screen.height) * 2f - 1f);
        mouse = Vector2.ClampMagnitude(mouse, 1.4f);
        if ((mouse - lastMouse).sqrMagnitude > 0.00002f) mouseMoved = t;
        lastMouse = mouse;
        look = Vector2.Lerp(look, mouse * (busy ? 0f : view), 1f - Mathf.Exp(-2.2f * Time.deltaTime));
        aside = Mathf.Lerp(aside, GameUI.IsMenuPanelOpen && !busy ? 1f : 0f, 1f - Mathf.Exp(-3.2f * Time.unscaledDeltaTime));       // a window is open: he moves to the right of it
        float a = t * 0.33f, b = t * 0.9f;
        Vector3 hand = new Vector3(Mathf.PerlinNoise(a, seed) - 0.5f, Mathf.PerlinNoise(seed, a) - 0.5f, 0f) * 0.09f;
        Vector3 turn = new Vector3(Mathf.PerlinNoise(b, seed + 5f) - 0.5f, Mathf.PerlinNoise(seed + 5f, b) - 0.5f, (Mathf.PerlinNoise(b * 0.6f, seed + 8f) - 0.5f) * 1.2f) * 0.9f;
        Vector3 p = Vector3.Lerp(wideView.position, menuView.position, view);
        Quaternion q = Quaternion.Slerp(wideView.rotation, menuView.rotation, view);
        cam.transform.SetPositionAndRotation(p + q * hand + q * new Vector3(look.x * 0.10f, look.y * 0.05f, 0f), Quaternion.AngleAxis(-7.5f * aside, Vector3.up) * q * Quaternion.Euler(turn + new Vector3(-look.y * 1.3f, look.x * 2.0f, 0f)));

        // ------ title: the light behind the open door of the "I"
        float door = 0.72f + 0.28f * Mathf.PerlinNoise(t * 1.7f, seed + 3f) - (Mathf.PerlinNoise(t * 3.1f, seed + 60f) > 0.86f ? 0.45f : 0f);
        if (titleGlow != null) titleGlow.color = new Color(1f, 1f, 1f, door);
        if (titleDoor != null) { float d = 0.6f + 0.4f * door; titleDoor.color = new Color(d, d, d, 1f); }
        if (music != null && !busy) music.volume = Mathf.MoveTowards(music.volume, musicFull, Time.deltaTime * 0.18f);
        if (menu != null && !busy && menu.interactable) menu.alpha = Mathf.MoveTowards(menu.alpha, GameUI.IsMenuPanelOpen ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        if (title != null && !busy && menu.interactable) title.alpha = Mathf.MoveTowards(title.alpha, GameUI.IsMenuPanelOpen ? 0f : 1f, Time.unscaledDeltaTime * 4f);
    }

    private Vector2 look;

    // The bright floor below the lamp throws light back: without it the face of somebody who stands right under the lamp is a black hole.
    private Light bounce;
    private float bounced;
    private void Bounce(float l)
    {
        if (bounce == null)
        {
            bounce = new GameObject("Floor Bounce").AddComponent<Light>();
            bounce.transform.SetParent(transform, false);
            bounce.type = LightType.Spot; bounce.spotAngle = 74f; bounce.innerSpotAngle = 20f; bounce.shadows = LightShadows.None; bounce.range = 3.2f; bounce.color = new Color(1f, 0.80f, 0.56f);
        }
        bool stands = !busy && joker.activeSelf && !seated && !farOn && faceWeight <= 0f && head != null;
        bounced = Mathf.MoveTowards(bounced, stands ? 1f : 0f, Time.deltaTime * (stands ? 2.5f : 20f));
        bounce.enabled = bounced > 0.01f && l > 0.02f;
        if (!bounce.enabled) return;
        Vector3 to = cam.transform.position - head.position; to.y = 0f; to.Normalize();
        // (from the floor up into his face, not onto the floor itself)
        bounce.transform.position = head.position + Vector3.down * 0.85f + to * 0.85f + Vector3.Cross(Vector3.up, to) * 0.3f;
        bounce.transform.rotation = Quaternion.LookRotation(head.position - Vector3.up * 0.05f - bounce.transform.position);
        bounce.intensity = BounceFull * bounced * l;
    }
    private const float BounceFull = 4.2f;

    /// <summary>His head follows what you do: the pointer while it moves, otherwise he looks into your eyes.</summary>
    void LateUpdate()
    {
        if (head == null || !joker.activeSelf) return;
        feet.seated = seated; feet.hold = faceWeight > 0.01f;
        Vector3 eye = cam.transform.position, want = eye;
        if (Time.time - mouseMoved < 1.4f && !busy && faceWeight < 0.5f && !GameUI.IsMenuPanelOpen)
            want = cam.ScreenPointToRay(Input.mousePosition).GetPoint(2.4f);
        gaze = Vector3.Lerp(gaze, want, 1f - Mathf.Exp(-5f * Time.deltaTime));
        if (stare > 0f)
        {
            // (a pinned face looks from the place where it will be, not from where the animation left it)
            Vector3 to = faceWeight > 0f ? (eye + Vector3.up * (faceWeight > 1f ? 0.22f : 0.24f) - PinPoint()).normalized : (gaze - head.position).normalized;
            Quaternion turn = Quaternion.LookRotation(to) * Quaternion.Inverse(Quaternion.LookRotation(joker.transform.forward));
            AnimatorStateInfo s = anim.GetCurrentAnimatorStateInfo(0);
            float follow = stare * (s.IsName("Sit Laugh") || s.IsName("Laugh Big") || s.IsName("Bow") ? 0.35f : 1f);
            head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.RotateTowards(Quaternion.identity, turn, faceWeight > 0f ? 110f : 58f), follow) * head.rotation;
            float crooked = 9f + 6f * Mathf.Sin(Time.time * 0.37f + seed);
            if (faceWeight > 0f) crooked = 15f;
            shakeHead = Mathf.MoveTowards(shakeHead, 0f, Time.deltaTime);
            float no = Mathf.Sin(Time.time * (faceWeight > 1f ? 46f : 7.5f)) * Mathf.Clamp01(shakeHead) * (faceWeight > 1f ? 5f : 17f);
            head.rotation = Quaternion.AngleAxis(no, Vector3.up) * Quaternion.AngleAxis(crooked, to) * head.rotation;
        }
        if (faceWeight > 0f)
        {
            EnemyHorrorFX.PinFace(anim, head, PinPoint(), 1f);
            if (eyeLight != null && faceWeight <= 1f) eyeLight.enabled = power * dip > 0.3f;
        }
        else if (eyeLight != null && !busy) eyeLight.enabled = false;
    }

    private Vector3 PinPoint()
    {
        Transform c = cam.transform;
        return faceWeight > 1f ? c.position + c.forward * pinDistance + c.up * 0.11f * pinDistance : c.position + c.forward * 0.78f + c.right * (0.33f + 0.02f * Mathf.Sin(Time.time * 0.8f)) + c.up * 0.02f;
    }

    // ================================================================================================ little helpers
    private static void SetGroup(CanvasGroup g, float a)
    {
        if (g == null) return;
        g.alpha = a; g.interactable = a > 0.95f; g.blocksRaycasts = a > 0.95f;
    }

    private static IEnumerator Fade(CanvasGroup g, float to, float time)
    {
        if (g == null) yield break;
        float from = g.alpha;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time) { SetGroup(g, Mathf.Lerp(from, to, t)); yield return null; }
        SetGroup(g, to);
    }

    private IEnumerator FadeMusic(float to, float time)
    {
        if (music == null) yield break;
        float from = music.volume;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time) { music.volume = Mathf.Lerp(from, to, t); yield return null; }
        music.volume = to;
    }

    private void SetCurtain(float a) { if (curtain != null) { curtain.color = new Color(0f, 0f, 0f, a); curtain.enabled = a > 0f; } }
}
