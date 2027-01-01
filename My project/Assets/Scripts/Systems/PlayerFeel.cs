using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>What hurt the player. Decides the screen effect of the hit and which death scene plays.</summary>
public enum DamageKind { Generic, Clown, Electric, Gas, Glass, Scare }

/// <summary>
/// PLAYER FEEL - what the player's body and eyes do, on top of the normal controls:
///   CAMERA  shake and kick on hits, landing dip, slight lean when strafing, breathing while standing still
///   EYES    fear (clown near), pain, low health, gas and electricity through post-processing (vignette, colour
///           fringes, grain, colour loss, lens wobble) and closing eyes for the death scenes
///   HEART   an audible heart beat in time with the HUD heart monitor
/// The camera offset only exists while the picture is being rendered and is taken off again right after it, so it can
/// never disturb aiming, interaction, hiding or any cinematic. Strength follows SETTINGS > Effects (0 = no camera motion).
/// Created automatically in the game level by GameUI.
/// </summary>
public class PlayerFeel : MonoBehaviour
{
    public static PlayerFeel Instance { get; private set; }

    private PlayerController player;
    private PlayerStats stats;
    private CharacterController body;
    private Camera cam;
    private AudioSource heart, fx;

    // camera
    private float trauma;
    private Vector3 kick;               // pitch, yaw, roll in degrees
    private float dip, lean, airTime;
    private Vector3 savedPos;
    private Quaternion savedRot;
    private bool applied;

    // eyes
    private VolumeProfile profile;
    private Vignette vignette;
    private ChromaticAberration chroma;
    private FilmGrain grain;
    private ColorAdjustments color;
    private LensDistortion lens;
    private float pain, shock, shockUntil, gas, gasTarget, electricNear, electricNearTarget;
    private float eyesClosed, flash;

    private float beat;

    // the joker plays with the player (JokerTorment): everything trembles
    private float terror, terrorTarget, nextGasp;
    private AudioClip[] gasps;
    /// <summary>How terrified the player is right now (0 - 1): hands, camera, breath and heart follow it.</summary>
    public static float Terror => Instance != null ? Instance.terror : 0f;
    public static void SetTerror(float v) { if (Instance != null) Instance.terrorTarget = Mathf.Clamp01(v); }
    /// <summary>1 = nothing can be seen (the lamps have failed).</summary>
    public static bool IsBlackout => Instance != null && Instance.blackout > 0.5f;
    public static float Blackout { set { if (Instance != null) Instance.blackout = Mathf.Clamp01(value); } }
    private float blackout;
    /// <summary>He gasps for air (not more often than every few seconds).</summary>
    public static void Gasp()
    {
        PlayerFeel f = Instance;
        if (f == null || Time.time < f.nextGasp) return;
        if (f.gasps == null) f.gasps = new[] { Resources.Load<AudioClip>("HorrorAudio/TLC_Gasp_01"), Resources.Load<AudioClip>("HorrorAudio/TLC_Gasp_02") };
        AudioClip c = f.gasps[Random.Range(0, 2)];
        if (c == null) return;
        f.nextGasp = Time.time + c.length + 2f;
        f.fx.PlayOneShot(c, 0.85f);
    }

    void Awake()
    {
        Instance = this;
        DeathScenes.ResetState();

        GameObject go = new GameObject("TLC_FeelVolume");
        go.transform.SetParent(transform, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 2000f;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        vignette = profile.Add<Vignette>(false);
        chroma = profile.Add<ChromaticAberration>(false);
        grain = profile.Add<FilmGrain>(false);
        color = profile.Add<ColorAdjustments>(false);
        lens = profile.Add<LensDistortion>(false);
        grain.type.Override(FilmGrainLookup.Medium2);
        volume.sharedProfile = profile;

        heart = gameObject.AddComponent<AudioSource>();
        heart.spatialBlend = 0f; heart.playOnAwake = false; heart.priority = 30;
        fx = gameObject.AddComponent<AudioSource>();
        fx.spatialBlend = 0f; fx.playOnAwake = false; fx.priority = 20;
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        RenderPipelineManager.endCameraRendering += AfterRender;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        RenderPipelineManager.endCameraRendering -= AfterRender;
        TakeOffOffset();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (profile != null) Destroy(profile);
    }

    // ------------------------------------------------------------------ what other scripts call
    /// <summary>The player was hurt. 'source' = where it came from (the head is thrown away from it); may be null.</summary>
    public static void Hit(DamageKind kind, float amount, Transform source)
    {
        PlayerFeel f = Instance;
        if (f == null) return;
        switch (kind)
        {
            case DamageKind.Gas:
                f.pain = Mathf.Max(f.pain, 0.35f);
                f.trauma = Mathf.Max(f.trauma, 0.25f);
                f.kick += new Vector3(5f, 0f, Random.Range(-2f, 2f));            // a cough
                break;
            case DamageKind.Electric:
                Electrocute(0.9f);
                break;
            case DamageKind.Glass:
                f.pain = Mathf.Max(f.pain, 0.6f);
                f.trauma = Mathf.Max(f.trauma, 0.4f);
                f.kick += new Vector3(6f, 0f, Random.value < 0.5f ? -5f : 5f);   // the leg gives way
                break;
            case DamageKind.Scare:                                               // (the scare shakes the camera itself)
                f.pain = Mathf.Max(f.pain, 0.7f);
                break;
            default:
                f.pain = 1f;
                f.trauma = Mathf.Max(f.trauma, Mathf.Clamp(amount / 35f, 0.45f, 0.9f));
                float side = Random.value < 0.5f ? -1f : 1f, back = 1f;
                if (source != null && f.cam != null)
                {
                    Vector3 l = f.cam.transform.InverseTransformDirection(source.position - f.cam.transform.position).normalized;
                    if (Mathf.Abs(l.x) > 0.2f) side = -Mathf.Sign(l.x);
                    back = l.z >= 0f ? -1f : 1f;
                }
                f.kick += new Vector3(7f * back, 9f * side, -8f * side);
                break;
        }
    }

    public static void Shake(float amount)
    {
        if (Instance != null) Instance.trauma = Mathf.Clamp01(Mathf.Max(Instance.trauma, amount));
    }

    /// <summary>Electric shock: the picture flickers and the body cramps for a moment.</summary>
    public static void Electrocute(float seconds)
    {
        if (Instance == null) return;
        Instance.shockUntil = Time.time + seconds;
        Instance.trauma = Mathf.Max(Instance.trauma, 0.75f);
        Instance.fx.PlayOneShot(ProcAudio.Zap, 0.8f);
    }

    /// <summary>How much gas the player has breathed in (0 = none, 1 = about to pass out).</summary>
    public static void SetGas(float v) { if (Instance != null) Instance.gasTarget = Mathf.Clamp01(v); }

    /// <summary>Standing close to live electricity (0..1) - it can be felt before it hurts.</summary>
    public static void SetElectricNear(float v) { if (Instance != null) Instance.electricNearTarget = Mathf.Clamp01(v); }

    // used by DeathScenes
    public static float Eyes
    {
        get => Instance != null ? Instance.eyesClosed : 0f;
        set { if (Instance != null) Instance.eyesClosed = Mathf.Clamp01(value); }
    }
    public static float Flash { set { if (Instance != null) Instance.flash = Mathf.Max(0f, value); } }
    public static void Sound(AudioClip c, float v = 1f) { if (Instance != null && c != null) Instance.fx.PlayOneShot(c, v); }

    /// <summary>Everything back to normal (before an ending cinematic uses the camera).</summary>
    public static void ResetAll()
    {
        PlayerFeel f = Instance;
        if (f == null) return;
        f.trauma = f.pain = f.shock = f.gas = f.gasTarget = f.eyesClosed = f.flash = f.dip = f.lean = 0f;
        f.electricNear = f.electricNearTarget = f.shockUntil = 0f;
        f.terror = f.terrorTarget = f.blackout = 0f;
        f.kick = Vector3.zero;
        f.ApplyEyes(0f, 1f, 0f);
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            stats = player.GetComponent<PlayerStats>();
            body = player.GetComponent<CharacterController>();
            cam = player.GetComponentInChildren<Camera>();
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool quiet = player.isCinematicPlaying || player.IsWakingUp || ConsumedEndingCinematic.IsPlaying || GameUI.IsSummaryOpen;
        bool dead = player.isDead;
        bool free = !quiet && !dead && !player.isHidden && player.enabled;

        trauma = Mathf.MoveTowards(trauma, 0f, dt * 1.1f);
        kick = Vector3.Lerp(kick, Vector3.zero, 1f - Mathf.Exp(-7f * dt));
        pain = Mathf.MoveTowards(pain, 0f, dt * 0.55f);
        shock = Time.time < shockUntil ? 1f : Mathf.MoveTowards(shock, 0f, dt * 2f);
        gas = Mathf.MoveTowards(gas, gasTarget, dt * 0.35f);
        electricNear = Mathf.MoveTowards(electricNear, dead || quiet ? 0f : electricNearTarget, dt * 2f);

        // landing and leaning
        if (free && body != null && body.enabled)
        {
            if (!body.isGrounded) airTime += dt;
            else
            {
                if (airTime > 0.35f) { dip = Mathf.Clamp(airTime * 0.16f, 0.05f, 0.16f); trauma = Mathf.Max(trauma, 0.2f); }
                airTime = 0f;
            }
            lean = Mathf.Lerp(lean, -Pad.Axis("Horizontal") * 1.3f, 1f - Mathf.Exp(-6f * dt));
        }
        else { airTime = 0f; lean = Mathf.Lerp(lean, 0f, 1f - Mathf.Exp(-6f * dt)); }
        dip = Mathf.Lerp(dip, 0f, 1f - Mathf.Exp(-8f * dt));

        terror = Mathf.MoveTowards(terror, quiet || dead ? 0f : terrorTarget, dt * (terrorTarget > terror ? 2.5f : 0.3f));
        if (terror > 0.8f) Gasp();
        float fear = quiet || dead ? 0f : Mathf.Max(TLCHud.Danger, terror);
        float hp = stats != null ? Mathf.Clamp01(stats.GetHealth() / Mathf.Max(1f, stats.MaxHealth)) : 1f;
        ApplyEyes(fear, quiet || dead ? 1f : hp, quiet ? 0f : 1f);
        HeartBeat(fear, hp, quiet || dead, dt);
    }

    private float pulse;
    /// <summary>The motors of the controller: x = the heavy one (heart, blows), y = the light one (current, pain).</summary>
    public static Vector2 Rumble
    {
        get
        {
            PlayerFeel f = Instance;
            if (f == null) return Vector2.zero;
            float k = GameSettings.EffectsIntensity;
            return new Vector2(Mathf.Clamp01(f.trauma * f.trauma * 0.9f + f.pulse * 0.45f) * k, Mathf.Clamp01(f.shock * 0.8f + f.pain * 0.35f + f.trauma * f.trauma * 0.35f + f.electricNear * 0.15f) * k);
        }
    }

    private void HeartBeat(float fear, float hp, bool silent, float dt)
    {
        pulse = Mathf.MoveTowards(pulse, 0f, dt * 5f);
        float loud = silent ? 0f : Mathf.Max(Mathf.InverseLerp(0.15f, 0.9f, fear), hp < 0.35f ? 0.5f : 0f);
        if (loud <= 0.01f) { beat = 0.5f; return; }
        beat += dt * TLCHud.Bpm / 60f;
        if (beat >= 1f) { beat -= 1f; heart.PlayOneShot(ProcAudio.Heart, 0.15f + 0.6f * loud); pulse = loud; }
    }

    private void ApplyEyes(float fear, float hp, float on)
    {
        float k = GameSettings.EffectsIntensity;
        float low = Mathf.InverseLerp(0.4f, 0f, hp);
        float strobe = shock > 0f ? shock * Mathf.PerlinNoise(Time.time * 34f, 0.5f) : 0f;
        float p = pain * on, g = gas * on, e = electricNear * on;

        vignette.intensity.Override(Mathf.Clamp01(0.3f + 0.16f * fear + 0.16f * p + 0.14f * low + 0.24f * g + eyesClosed * 0.5f));
        vignette.smoothness.Override(Mathf.Lerp(0.45f, 0.65f, Mathf.Clamp01(fear + p + low + g + eyesClosed)));
        chroma.intensity.Override(Mathf.Clamp01((0.35f * fear * fear + 0.7f * p + 0.75f * g + strobe + 0.3f * e) * k));
        grain.intensity.Override(Mathf.Clamp01(0.16f + (0.30f * fear + 0.25f * low + 0.3f * g + 0.5f * shock + 0.35f * e) * Mathf.Max(0.3f, k)));
        color.saturation.Override(Mathf.Clamp(-14f - 22f * fear - 40f * low - 35f * g - 50f * shock, -100f, 0f));
        float wobble = Mathf.Sin(Time.time * 0.9f) * 0.28f * g;
        lens.intensity.Override(Mathf.Clamp((wobble - 0.18f * p * p) * k, -0.6f, 0.6f));
        lens.scale.Override(1f + 0.06f * g * k);

        // exposure is only taken over while something needs it - otherwise the Brightness setting and the scene decide
        float expo = flash + strobe * 0.9f * k - 14f * eyesClosed * eyesClosed * eyesClosed - 14f * blackout;
        if (Mathf.Abs(expo) > 0.01f) color.postExposure.Override(GameSettings.SceneExposure + GameSettings.Brightness + expo);
        else color.postExposure.overrideState = false;
    }

    // ------------------------------------------------------------------ camera offset, only while rendering
    private void BeforeRender(ScriptableRenderContext ctx, Camera c)
    {
        if (cam == null || c != cam || applied || Time.deltaTime <= 0f) return;
        float k = GameSettings.EffectsIntensity;
        float s = trauma * trauma * k, t = Time.time * 24f, e = electricNear * 0.25f * k;
        Vector3 rot = new Vector3(N(t, 1f) * 5.5f * s + N(t, 4f) * e, N(t, 2f) * 5.5f * s + N(t, 5f) * e, N(t, 3f) * 8f * s + lean * k) + kick * k;
        Vector3 pos = new Vector3(N(t, 6f), N(t, 7f), 0f) * 0.06f * s + Vector3.down * dip * k;
        if (player != null && player.enabled && !player.isDead && !player.isCinematicPlaying && !player.IsWakingUp && !player.isHidden && player.GetCurrentSpeed() < 0.2f)
            rot.x += Mathf.Sin(Time.time * 1.5f) * 0.22f * k;         // breathing
        if (terror > 0.02f)
        {
            // the whole body shivers: fast and small, in waves
            float w = terror * (0.6f + 0.4f * Mathf.Sin(Time.time * 2.3f)) * Mathf.Max(0.35f, k), q = Time.time * 13f;
            rot += new Vector3(N(q, 8f) * 0.75f, N(q, 9f) * 0.6f, N(q, 10f) * 0.9f) * w;
            pos += new Vector3(N(q, 11f), N(q, 12f), 0f) * 0.004f * w;
        }
        if (gas > 0f)
        {
            rot.z += Mathf.Sin(Time.time * 0.8f) * 5f * gas * k;
            rot.y += Mathf.Sin(Time.time * 0.55f) * 3f * gas * k;
        }
        if (rot.sqrMagnitude < 1e-6f && pos.sqrMagnitude < 1e-8f) return;

        Transform tr = cam.transform;
        savedPos = tr.localPosition;
        savedRot = tr.localRotation;
        applied = true;
        tr.localRotation = savedRot * Quaternion.Euler(rot);
        tr.localPosition = savedPos + pos;
    }

    private void AfterRender(ScriptableRenderContext ctx, Camera c) { if (c == cam) TakeOffOffset(); }

    private void TakeOffOffset()
    {
        if (!applied) return;
        applied = false;
        if (cam != null) { cam.transform.localPosition = savedPos; cam.transform.localRotation = savedRot; }
    }

    private static float N(float t, float seed) => Mathf.PerlinNoise(t, seed * 17.3f) * 2f - 1f;
}
