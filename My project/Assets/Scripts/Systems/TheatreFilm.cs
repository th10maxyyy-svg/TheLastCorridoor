using System.Collections;
using UnityEngine;

/// <summary>
/// The film show in the first room (scene object "Intro Theatre"). The projector plays three films (VideoPlaylist); when the second
/// one begins somebody stands next to the screen. The LAST film is not a recording: it shows this room, now, in one long movement of
/// the camera, without a cut. The player sees himself on his chair - turn the mouse and the man on the screen turns his head - and he
/// sees who is dancing behind him. When he looks round in the real room there is NOBODY (the clown and the double live on a layer that
/// only the film camera sees). Then the picture melts into light, and this time he is really there.
/// Everything it uses (film camera, lights, beam, places) is a normal object under "Intro Theatre" in the Hierarchy.
/// </summary>
[DefaultExecutionOrder(60)]
public class TheatreFilm : MonoBehaviour
{
    [Header("Projector and screen")]
    [Tooltip("The screen (ProjectorCloth) with the material TLC_OldFilm")]
    public Renderer cloth;
    [Tooltip("Light of the projector in the dusty air")]
    public Renderer beam;
    [Tooltip("Light that the bright screen throws into the room")]
    public Light screenGlow;
    [Tooltip("Light that comes out of the projector's housing")]
    public Light projectorLeak;
    [Tooltip("Moonlight of the Day Room: off while the film runs")]
    public GameObject moonlight;
    public AudioSource motor;

    [Header("The last reel: this room, now")]
    [Tooltip("The camera behind the player that films the last reel")]
    public Camera filmCamera;
    public Light filmLamp;
    public RenderTexture filmPicture;

    [Header("The player's place")]
    [Tooltip("The chair he wakes up on (its seat; blue arrow = towards the screen)")]
    public Transform seat;
    [Tooltip("The chair itself: it lies on the floor when he wakes up")]
    public Transform chair;

    [Header("The clown's places (feet on the floor)")]
    public Transform besideScreen;
    public Transform walkFrom;
    public Transform besidePlayer;

    [Header("His words")]
    public AudioClip whisper;      // "Did you like the film? The next one is about you. Now hide. I will count to ten."
    public AudioClip counting;     // "One... two... three..."

    /// <summary>Where the player's eyes are drawn to right now, and how strongly (0 = the screen).</summary>
    public float LookAside { get; private set; }
    public Vector3 AsidePoint { get; private set; }
    public Vector3 ScreenCentre => cloth != null ? cloth.bounds.center : transform.position;

    /// <summary>0-1: the picture draws him in / how freely he may turn his head.</summary>
    public float Pull { get; private set; }
    public float FreeLook { get; private set; }

    /// <summary>Only the film camera sees this layer.</summary>
    private const int FilmLayer = 30;
    private PlayerDouble man;
    private PlayerController player;
    private Camera eyes;
    private JokerFace face;
    private JokerFeet feet;
    private Transform head;
    private bool pinned;
    private Transform gaze;             // whom he looks into the eyes, face to face
    private float tilt;
    private Vector3 pin;                // where his face is held
    private float gain = 1f, hand;      // brighter film; his hand on the shoulder

    private EnemyAI clown;
    private EnemyHorrorFX fx;
    private Animator anim;
    private UnityEngine.AI.NavMeshAgent agent;
    private Vector3 homePos; private Quaternion homeRot;
    private bool clownWasActive, clownBorrowed;
    private float lift;
    private Material film;
    private float lamp = 1f, leader, leaderTo, glowBase, leakBase;
    private bool live;
    private float take = -1f;           // seconds of the last film's camera movement (-1 = it stands)
    private Light danceLamp;            // the pool of light he dances in: only the film camera sees it
    private static readonly int LeaderId = Shader.PropertyToID("_Leader"), BurnId = Shader.PropertyToID("_Burn"),
                                BrightId = Shader.PropertyToID("_Brightness"), MainTex = Shader.PropertyToID("_MainTex");

    void Awake()
    {
        if (IntroState.skipIntro) { gameObject.SetActive(false); return; }
        if (cloth != null) film = cloth.material;
        if (screenGlow != null) glowBase = screenGlow.intensity;
        if (projectorLeak != null) leakBase = projectorLeak.intensity;
        if (filmCamera != null) filmCamera.enabled = false;
        if (filmLamp != null) filmLamp.enabled = false;
        if (moonlight != null) moonlight.SetActive(false);
        leader = leaderTo = 1f;
        if (film != null) film.SetFloat(LeaderId, 1f);
    }

    void OnEnable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += FilmLight;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += FilmLightOff;
    }
    void OnDisable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= FilmLight;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= FilmLightOff;
        if (moonlight != null) moonlight.SetActive(true);
    }
    // the lamps of the film shine only in the film: in the real room everything stays dark
    private void FilmLight(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam)
    {
        if (!live || cam != filmCamera) return;
        if (filmLamp != null) filmLamp.enabled = true;
        if (danceLamp != null) danceLamp.enabled = true;
    }
    private void FilmLightOff(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam)
    {
        if (!live || cam != filmCamera) return;
        if (filmLamp != null) filmLamp.enabled = false;
        if (danceLamp != null) danceLamp.enabled = false;
    }

    /// <summary>The picture melts into the light of the empty lamp (1) or comes out of it (0).</summary>
    public void Leader(float v) { leaderTo = v; }
    /// <summary>How long that takes.</summary>
    public const float Melt = 0.55f;

    void Update()
    {
        if (leader != leaderTo)
        {
            leader = Mathf.MoveTowards(leader, leaderTo, Time.deltaTime / Melt);
            if (film != null) film.SetFloat(LeaderId, leader);
        }
        float flicker = 0.94f + 0.12f * Mathf.PerlinNoise(Time.time * 2.6f, 0.3f);
        float picture = Mathf.Lerp(0.5f + 0.35f * Mathf.PerlinNoise(Time.time * 1.1f, 4.1f), 0.06f, leader);
        if (screenGlow != null) screenGlow.intensity = glowBase * flicker * picture * lamp;
        if (projectorLeak != null) projectorLeak.intensity = leakBase * flicker * lamp;
        if (film != null) film.SetFloat(BrightId, lamp * gain);
        if (beam != null) beam.enabled = lamp > 0.05f;

        // the last film runs exactly as smoothly as the game
        if (filmCamera != null)
        {
            filmCamera.enabled = live;
            if (live && take >= 0f) { take += Time.deltaTime; FilmMoves(take); }
        }
    }

    // ------------------------------------------------------------------ between two films
    /// <summary>While the screen is dark somebody has come. The next picture throws its light on him: he sways next to the screen.</summary>
    public void SomebodyIsThere()
    {
        if (besideScreen == null || !Borrow()) return;
        // a black shape before the bright picture, at its edge
        Vector3 at = Vector3.Lerp(besideScreen.position, new Vector3(ScreenCentre.x, besideScreen.position.y, ScreenCentre.z), 0.5f); at.z += 0.45f;
        Place(at, Eye() - at);
        Pose("Sway", 0f);
        if (fx != null) fx.stareAt = EyeTransform();
        if (feet == null) feet = clown.GetComponent<JokerFeet>();
        if (feet != null) feet.Fresh();
    }

    /// <summary>In the next dark moment he is gone again.</summary>
    public void NobodyIsThere() { if (!live) GiveBack(); }

    // ------------------------------------------------------------------ the player on his chair
    /// <summary>He wakes up sitting: his eyes are the eyes of a real, breathing body on the chair.</summary>
    public void SitDown(PlayerController pc, Camera cam)
    {
        if (pc == null || cam == null || seat == null || man != null) return;
        man = PlayerDouble.Make(seat.position, seat.rotation, "Sit");
        if (man == null) return;
        player = pc; eyes = cam;
        pc.SetBodyVisible(false);
        man.mirror = cam.transform;
        cam.transform.position = man.Eyes;
        man.headless = true;
    }

    // ------------------------------------------------------------------ the last reel
    private Vector3 F => seat.forward;
    private Vector3 L => -seat.right;
    private Vector3 At(float forward, float left, float up) => seat.position + F * forward + L * left + Vector3.up * up;

    // The last film is ONE movement: from behind the chair, round his left side, to his face. (seconds; camera and what it looks at,
    // in steps forward / left / up from the seat; angle of view)
    private static readonly float[][] Way =
    {
        new[] {  0.0f,  -2.45f, -0.30f, 1.80f,   1.20f, 0.00f, 1.34f,  46f },
        new[] {  2.4f,  -2.00f,  0.30f, 1.68f,   0.95f, 0.00f, 1.30f,  46f },
        new[] {  4.7f,  -0.55f,  1.45f, 1.42f,   0.02f, 0.10f, 1.20f,  46f },
        new[] {  6.6f,   0.95f,  1.22f, 1.26f,  -0.55f, 0.22f, 1.15f,  47f },
        new[] {  8.3f,   1.48f,  0.62f, 1.20f,  -0.70f, 0.24f, 1.14f,  45f },
        new[] { 10.2f,   1.40f, -0.22f, 1.22f,  -0.25f, 0.14f, 1.17f,  41f },
        new[] { 12.2f,   1.12f, -0.08f, 1.24f,   0.00f, 0.13f, 1.24f,  34f },
    };
    private void FilmMoves(float time)
    {
        int n = Way.Length, i = 0;
        while (i < n - 2 && time > Way[i + 1][0]) i++;
        float[] k0 = Way[Mathf.Max(0, i - 1)], k1 = Way[i], k2 = Way[i + 1], k3 = Way[Mathf.Min(n - 1, i + 2)];
        float len = k2[0] - k1[0], u = Mathf.Clamp01((time - k1[0]) / len);
        // through all the places without stopping at one of them
        float At1(int c)
        {
            float m1 = i == 0 ? 0f : (k2[c] - k0[c]) / (k2[0] - k0[0]) * len, m2 = i + 2 >= n ? 0f : (k3[c] - k1[c]) / (k3[0] - k1[0]) * len;
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * k1[c] + (u3 - 2f * u2 + u) * m1 + (3f * u2 - 2f * u3) * k2[c] + (u3 - u2) * m2;
        }
        Vector3 from = At(At1(1), At1(2), At1(3)), to = At(At1(4), At1(5), At1(6));
        // carried by a hand
        float w = Time.time * 0.45f;
        from += new Vector3(Mathf.PerlinNoise(w, 1f) - 0.5f, Mathf.PerlinNoise(w, 5f) - 0.5f, Mathf.PerlinNoise(w, 9f) - 0.5f) * 0.035f;
        filmCamera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        filmCamera.fieldOfView = At1(7);
        if (filmLamp != null)
        {
            float low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9.4f, 12f, time));          // at the end the light comes from below
            Vector3 lampAt = Vector3.Lerp(At(1.95f, 1.55f, 2.15f), At(1.5f, -0.55f, 1.05f), low);
            filmLamp.transform.SetPositionAndRotation(lampAt, Quaternion.LookRotation(At(0f, 0.12f, 1.15f) - lampAt));
            filmLamp.intensity = Mathf.Lerp(5.2f, 3.0f, low);
        }
    }

    private void Show(bool on) { foreach (Renderer r in clown.GetComponentsInChildren<Renderer>(true)) if (r is SkinnedMeshRenderer) r.enabled = on; }
    private void ClownLayer(int layer) { foreach (Renderer r in clown.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = layer; }

    public IEnumerator LastReel(System.Func<bool> skip)
    {
        if (seat == null || filmCamera == null || !Borrow()) yield break;
        if (man == null) { PlayerController pc = FindAnyObjectByType<PlayerController>(); SitDown(pc, Camera.main); }
        if (man == null) yield break;
        face = clown.GetComponent<JokerFace>(); feet = clown.GetComponent<JokerFeet>();
        head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
        JokerVoice voice = clown.Voice;

        // the man on the chair and the clown belong to the film now; in the room there is nobody
        man.Layer(FilmLayer); ClownLayer(FilmLayer);
        eyes.cullingMask &= ~(1 << FilmLayer);
        Show(false);
        if (fx != null) { fx.stareAt = null; fx.bend = 0f; }
        StartCoroutine(DrawIn());

        Leader(1f);
        yield return Wait(Melt + 0.45f, skip);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        cloth.GetPropertyBlock(block);
        block.SetTexture(MainTex, filmPicture);
        cloth.SetPropertyBlock(block);
        man.headless = false; man.fear = 0.25f;
        if (danceLamp == null)
        {
            danceLamp = new GameObject("Film Dance Light").AddComponent<Light>();
            danceLamp.transform.SetParent(transform, false);
            danceLamp.type = LightType.Spot; danceLamp.spotAngle = 62f; danceLamp.innerSpotAngle = 26f; danceLamp.range = 6f;
            danceLamp.color = new Color(1f, 0.80f, 0.56f); danceLamp.intensity = 22f; danceLamp.shadows = LightShadows.None;
        }
        danceLamp.enabled = false;
        danceLamp.transform.SetPositionAndRotation(Spot(2.9f) + F * 1.7f + L * 0.5f, Quaternion.LookRotation(Spot(0.8f) - (Spot(2.9f) + F * 1.7f + L * 0.5f)));
        live = true; gain = 1.4f;
        take = 0f; FilmMoves(0f);
        yield return Wait(0.1f, skip);
        Leader(0f);
        FreeLook = 1f;

        // 1. a room, a man on a chair who watches a film. He moves his head when I do. The camera sets off, round him
        while (take < 4.0f && !skip()) yield return null;

        // 2. behind him, far back in the room, somebody dances in a pool of light. No sound
        Show(true);
        Place(Spot(0f), F); Pose("Charleston", 0f);
        if (feet != null) feet.Fresh();
        if (fx != null) fx.stareAt = null;
        if (face != null) { face.grin = 0.9f; face.moody = true; }
        bool stopped = false;
        while (take < 9.75f && !skip())
        {
            man.fear = Mathf.SmoothStep(0.25f, 0.7f, (take - 6f) / 3f);
            Turn(filmCamera.transform.position - clown.transform.position, 2.5f);
            if (!stopped && take > 8.35f)
            {
                // he has seen the camera: from one moment to the next he stands still and looks at me
                stopped = true;
                Pose("Male Standing Pose", 0.35f);
                if (fx != null) fx.stareAt = filmCamera.transform;
                PlayerFeel.Sound(ProcAudio.Heart, 0.8f);
            }
            yield return null;
        }

        // 3. the man's head goes past in front of him - and there is nobody any more. The floor creaks behind the chair
        Show(false);
        if (!skip() && voice != null) { voice.Step(At(-0.9f, 0.7f, 0.05f), 0.9f); PlayerFeel.Sound(ProcAudio.Heart, 0.8f); }
        while (take < 11.2f && !skip()) yield return null;

        // 4. the man's face. Behind his shoulder a head comes up, slowly, as high as his ear
        Show(true);
        Place(At(-0.62f, 0.42f, 0f), F); Pose("Male Standing Pose", 0f);
        if (feet != null) feet.Fresh();
        pinned = true; pin = Beside(-0.62f);
        if (fx != null) { fx.bend = 34f; fx.stareAt = filmCamera.transform; }
        if (face != null) { face.grin = 0.1f; face.moody = true; face.anger = 0.3f; }
        man.fear = 1f;
        PlayerFeel.Sound(ProcAudio.Gasp, 0.6f);
        for (float t = 0f; t < 3.0f && !skip(); t += Time.deltaTime)
        {
            pin = Beside(Mathf.Lerp(-0.62f, 0.02f, Mathf.SmoothStep(0f, 1f, t / 2.3f)));
            hand = Mathf.SmoothStep(0f, 1f, (t - 1.0f) / 1.3f);
            if (face != null) face.grin = Mathf.SmoothStep(0.1f, 1f, (t - 2.1f) / 0.8f);
            yield return null;
        }

        // 5. he whispers into the ear. "...is about you": the picture melts into light, only the lamp is left on the screen
        float length = 9f; bool here = false, winked = false;
        if (voice != null && whisper != null && !skip()) { voice.Speak(whisper, 1f); length = whisper.length; }
        for (float t = 0f; t < length + 0.55f && !skip(); t += Time.deltaTime)
        {
            float burn = Mathf.Clamp01((t - 2.9f) / 1.9f);
            if (film != null) film.SetFloat(BurnId, burn);
            if (!here)
            {
                pin = Beside(0.02f + 0.006f * Mathf.Sin(t * 2.1f));
                if (fx != null) fx.stareAt = t < 1.9f ? man.Head : filmCamera.transform;       // to him ... and then to YOU
                if (!winked && t > 2.35f && face != null) { winked = true; face.Wink(); }
                if (burn >= 1f)
                {
                    // the film is over. Now he is really here
                    here = true; live = false; take = -1f;
                    man.Layer(FilmLayer); ClownLayer(0);
                    if (fx != null) { fx.stareAt = eyes.transform; fx.bend = 0f; }
                    gaze = eyes.transform; tilt = 0f;
                    hand = 0f;
                    if (filmLamp != null)
                    {
                        filmLamp.enabled = true;
                        filmLamp.transform.position = eyes.transform.position + F * 1.7f - L * 0.3f + Vector3.up * 0.35f;
                        filmLamp.intensity = 2.6f;
                    }
                }
            }
            if (here)
            {
                float near = Mathf.SmoothStep(0.52f, 0.36f, (t - 5.6f) / 2.2f);
                Vector3 side = (L * 0.94f + F * 0.34f).normalized;
                pin = eyes.transform.position + side * near + Vector3.up * 0.075f;
                Place(eyes.transform.position + side * (near + 0.45f), -side);           // face to face, not in profile
                AsidePoint = pin - Vector3.up * 0.065f;
                LookAside = Mathf.SmoothStep(0f, 1f, (t - 4.75f) / 0.7f);         // "Now, hide."
                if (filmLamp != null) filmLamp.transform.rotation = Quaternion.LookRotation(pin - filmLamp.transform.position);
                tilt = Mathf.SmoothStep(0f, 17f, (t - 6.2f) / 1.6f);              // slowly, like a dog that listens
                if (face != null) face.grin = 1f;
            }
            yield return null;
        }
    }

    /// <summary>The place where he dances: between the lamps, far behind the chair.</summary>
    private Vector3 Spot(float up) => At(-3.35f, 0.55f, up);
    private Vector3 Beside(float up) => man.Head.position + L * 0.235f - F * 0.03f + Vector3.up * (0.09f + up);

    private IEnumerator DrawIn()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 5f) { Pull = Mathf.SmoothStep(0f, 1f, t); yield return null; }
        Pull = 1f;
    }

    /// <summary>Darkness. Then the lamp burns once more, for a blink of the eye.</summary>
    public IEnumerator OnceMore()
    {
        if (!clownBorrowed || clown == null || eyes == null || !pinned) yield break;
        yield return new WaitForSeconds(0.55f);
        if (face != null) { face.forced = 1f; face.anger = 1f; }
        if (fx != null) { fx.stareAt = eyes.transform; fx.bend = 0f; }
        gaze = eyes.transform; tilt = -9f;
        Vector3 dir = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up).normalized;
        pin = eyes.transform.position + dir * 0.33f + Vector3.up * 0.055f;
        Place(eyes.transform.position + dir * 0.8f, -dir);
        if (clown.Voice != null) clown.Voice.Speak(clown.Voice.Named("Joker_Scare_01"), 1f);
        yield return new WaitForSeconds(0.06f);
        if (filmLamp != null)
        {
            filmLamp.enabled = true; filmLamp.intensity = 1.1f;
            filmLamp.transform.position = eyes.transform.position - Vector3.up * 0.42f + Vector3.Cross(Vector3.up, dir) * 0.25f + dir * 0.02f;
        }
        PlayerFeel.Shake(1f);
        for (float t = 0f; t < 0.42f; t += Time.deltaTime)
        {
            if (filmLamp != null)
            {
                filmLamp.transform.rotation = Quaternion.LookRotation(pin - filmLamp.transform.position);
                filmLamp.enabled = Mathf.Repeat(t, 0.11f) < 0.075f;
            }
            pin = eyes.transform.position + dir * Mathf.Lerp(0.36f, 0.25f, t / 0.42f) + Vector3.up * 0.055f + Random.insideUnitSphere * 0.008f;
            yield return null;
        }
        if (filmLamp != null) filmLamp.enabled = false;
        pinned = false;
        if (feet != null) feet.hold = false;
        if (face != null) face.forced = -1f;
    }

    void LateUpdate()
    {
        if (!clownBorrowed || clown == null) return;
        if (feet != null) feet.hold = pinned;
        if (!pinned || head == null) return;
        if (gaze != null) EnemyHorrorFX.FaceToFace(anim, head, pin, gaze.position, tilt);
        else EnemyHorrorFX.PinFace(anim, head, pin, 1f);
        // long fingers come over the man's shoulder
        if (hand > 0.01f && man != null)
        {
            Transform u = anim.GetBoneTransform(HumanBodyBones.RightUpperArm), f = anim.GetBoneTransform(HumanBodyBones.RightLowerArm), h = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Transform m = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Vector3 to = Vector3.Lerp(h.position, man.Shoulder(false) + Vector3.up * 0.085f - F * 0.05f, hand);
            JokerFeet.Bend(u, f, h, to, clown.transform.right);
            if (m != null) h.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(m.position - h.position, F * 0.8f - Vector3.up * 0.6f), hand) * h.rotation;
        }
    }

    /// <summary>The lamp bursts, the motor runs down.</summary>
    public IEnumerator LampOut()
    {
        live = false;
        lamp = 0f;
        if (filmLamp != null) filmLamp.enabled = false;
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            if (motor != null) motor.pitch = Mathf.Lerp(1f, 0.05f, t / 1.6f);
            yield return null;
        }
        if (motor != null) motor.Stop();
    }

    /// <summary>On the black screen: he counts and walks away.</summary>
    public IEnumerator CountInTheDark(float seconds)
    {
        if (!clownBorrowed || clown == null) yield break;
        Vector3 from = besidePlayer.position, away = walkFrom.position;
        pinned = false;
        if (feet != null) feet.hold = false;
        if (fx != null) { fx.bend = 0f; fx.stareAt = null; }
        Pose("Male Standing Pose");
        Place(from, away - from);
        if (clown.Voice != null && counting != null) clown.Voice.Speak(counting, 0.9f);
        yield return Walk(from, away, Vector3.Distance(from, away) / Mathf.Max(1f, seconds), () => false);
        GiveBack();
    }

    /// <summary>The room as the game needs it: film camera off, clown asleep in his old place, the player's head hidden again.</summary>
    public void Finish()
    {
        live = false; take = -1f; LookAside = 0f; lamp = 0f; Pull = FreeLook = 0f; pinned = false; gaze = null;
        if (man != null) { Destroy(man.gameObject); man = null; }
        if (player != null) player.SetBodyVisible(true);
        if (eyes != null) eyes.cullingMask |= 1 << FilmLayer;
        // the chair he fell from
        if (chair != null)
        {
            chair.SetParent(null, true);
            chair.SetPositionAndRotation(chair.position + L * 0.25f + Vector3.up * 0.24f, chair.rotation * Quaternion.Euler(0f, 24f, 90f));
        }
        if (filmCamera != null) filmCamera.enabled = false;
        if (filmPicture != null) filmPicture.Release();
        FirstPersonBody body = FindAnyObjectByType<FirstPersonBody>();
        if (body != null) body.enabled = true;
        else foreach (FirstPersonBody f in FindObjectsByType<FirstPersonBody>(FindObjectsInactive.Include)) f.enabled = true;
        GiveBack();
        gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ the clown as an actor
    private bool Borrow()
    {
        if (clownBorrowed) return true;
        if (clown == null) clown = FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        if (clown == null) return false;
        clownWasActive = clown.gameObject.activeSelf;
        homePos = clown.transform.position; homeRot = clown.transform.rotation;
        clown.gameObject.SetActive(true);
        clown.enabled = false;                                  // no thinking, he only acts
        fx = clown.GetComponent<EnemyHorrorFX>();
        if (fx != null) fx.enabled = true;
        agent = clown.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) { lift = agent.baseOffset; agent.enabled = false; }
        anim = clown.enemyAnimator;
        if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; anim.speed = 1f; }
        clownBorrowed = true;
        return true;
    }

    private void GiveBack()
    {
        if (!clownBorrowed) return;
        clownBorrowed = false;
        if (clown == null) return;
        if (clown.Voice != null) clown.Voice.Hush();
        if (fx != null) { fx.bend = 0f; fx.stareAt = null; fx.stepsInScene = false; }
        if (face != null) { face.grin = -1f; face.moody = false; face.forced = -1f; }
        if (feet != null) feet.hold = false;
        ClownLayer(0); Show(true);
        if (anim != null) anim.speed = 1f;
        clown.gameObject.SetActive(false);
        clown.transform.SetPositionAndRotation(homePos, homeRot);
        if (agent != null) agent.enabled = true;
        clown.enabled = true;
        if (clownWasActive) clown.gameObject.SetActive(true);
    }

    private void Place(Vector3 floor, Vector3 facing)
    {
        facing.y = 0f;
        clown.transform.position = floor + Vector3.up * lift;
        if (facing.sqrMagnitude > 0.001f) clown.transform.rotation = Quaternion.LookRotation(facing);
        clown.KeepGrounded();
    }

    private void Turn(Vector3 facing, float speed)
    {
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.001f)
            clown.transform.rotation = Quaternion.Slerp(clown.transform.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-speed * Time.deltaTime));
        clown.KeepGrounded();
    }

    private void Pose(string state, float blend = 0.25f)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        anim.SetFloat("Speed", state == "Walking" ? 1f : 0f);
        anim.speed = 1f;
        if (blend <= 0f) anim.Play(state, 0, 0.1f); else anim.CrossFadeInFixedTime(state, blend);
    }

    private IEnumerator Walk(Vector3 from, Vector3 to, float speed, System.Func<bool> skip)
    {
        Pose("Walking");
        if (anim != null) anim.speed = Mathf.Clamp(speed / 1.25f, 0.5f, 1.3f);      // his walk covers 1.25 m a second
        if (fx != null) fx.stepsInScene = true;
        float length = Mathf.Max(0.3f, Vector3.Distance(from, to) / speed);
        for (float t = 0f; t < length && !skip(); t += Time.deltaTime)
        {
            clown.transform.position = Vector3.Lerp(from, to, t / length) + Vector3.up * lift;
            Turn(to - from, 6f);
            yield return null;
        }
        if (fx != null) fx.stepsInScene = false;
        if (anim != null) anim.speed = 1f;
    }

    private static IEnumerator Wait(float seconds, System.Func<bool> skip)
    {
        for (float t = 0f; t < seconds && !skip(); t += Time.deltaTime) yield return null;
    }

    private static Transform EyeTransform() => Camera.main != null ? Camera.main.transform : null;
    private static Vector3 Eye() { Transform e = EyeTransform(); return e != null ? e.position : Vector3.zero; }
}
