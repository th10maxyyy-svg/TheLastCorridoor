using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Runs a scene's own last word on the bones and the camera, after the animation, the feet and the head have been set.</summary>
[DefaultExecutionOrder(170)]
public class SceneRig : MonoBehaviour
{
    public System.Action late;
    void LateUpdate() { late?.Invoke(); }
}

/// <summary>
/// THE CLOWN WAKES UP (the guard room) and takes the player down into the basement.
///   1  the door opens by itself. In the lamp light a body lies in its blood
///   2  the lamp blinks: it sits, and it looks at me. "There is my little guest... you are shaking"
///   3  the lamp dies. Bare feet and hands on the floor, very fast. The lamp comes back: he is in front of my face
///   4  on my back in the hall, his face above mine. "I could end it now. But where is the fun in that?"
///   5  he has my leg and pulls me, heave by heave, backwards into the dark room; I see my own body slide
///   6  the stairs, in darkness. The basement corridor: he strolls, my ankle in one hand, humming, and looks back once
///   7  thrown down. A door, a key, a chuckle that goes away
/// The places are three empty objects under the ambush manager (Wake Body, Drag Lane From, Drag Lane To).
/// Used by CinematicAmbush (1-4) and PlayerController.DragToBasementSequence (5-7).
/// </summary>
public static partial class JokerScenes
{
    private static EnemyAI enemy;
    private static Transform e, cam, head, handL, handR;
    private static Animator anim;
    private static EnemyHorrorFX fx;
    private static JokerFace face;
    private static JokerFeet feet;
    private static JokerVoice voice;
    private static NavMeshAgent agent;
    private static Camera camera;
    private static PlayerDouble body;
    private static SceneRig rig;
    private static Light key, moon;
    private static Vector3 home;
    private static float fov, lift;
    private static CameraClearFlags clear; private static Color back;
    private static bool begun;

    /// <summary>Which part is on (for tests).</summary>
    public static int Part { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { begun = false; Part = 0; body = null; rig = null; key = moon = null; }

    // ------------------------------------------------------------------ set up and give back
    private static bool Begin(EnemyAI who, PlayerController pc)
    {
        if (begun) return true;
        enemy = who; camera = pc.GetComponentInChildren<Camera>();
        if (enemy == null || camera == null || enemy.enemyAnimator == null || !enemy.enemyAnimator.isHuman) return false;
        e = enemy.transform; cam = camera.transform; anim = enemy.enemyAnimator;
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        handL = anim.GetBoneTransform(HumanBodyBones.LeftHand); handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
        fx = enemy.GetComponent<EnemyHorrorFX>(); face = enemy.GetComponent<JokerFace>(); feet = enemy.GetComponent<JokerFeet>();
        voice = enemy.Voice; agent = enemy.GetComponent<NavMeshAgent>();
        lift = agent != null ? agent.baseOffset : 1f;
        home = e.position;
        fov = camera.fieldOfView; clear = camera.clearFlags; back = camera.backgroundColor;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;     // past a wall there is black, never sky
        enemy.BeginKillScene();
        if (agent != null) agent.enabled = false;
        enemy.enabled = false;
        anim.speed = 1f;
        rig = new GameObject("[Joker Scene]").AddComponent<SceneRig>();
        key = NewLight("Key", new Color(0.86f, 0.9f, 1f), 2.2f);
        moon = NewLight("Moon", new Color(0.5f, 0.66f, 1f), 6.5f);
        begun = true;
        return true;
    }

    private static Light NewLight(string name, Color c, float range)
    {
        Light l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(rig.transform, false);
        l.type = LightType.Point; l.color = c; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
        return l;
    }

    private static void End()
    {
        if (!begun) return;
        begun = false; Part = 0;
        PlayerFeel.Eyes = 1f;
        if (fx != null) { fx.stareAt = null; fx.bend = 0f; fx.stepsInScene = false; }
        if (face != null) { face.grin = -1f; face.moody = false; face.forced = -1f; face.anger = 0f; }
        if (feet != null) { feet.hold = false; feet.weight = 1f; feet.freePace = false; feet.Fresh(); }
        if (voice != null) voice.Hush();
        JokerTalk hands = enemy.GetComponent<JokerTalk>();
        if (hands != null) hands.inScene = false;
        anim.speed = 1f; anim.SetFloat("Speed", 0f); anim.Play("Male Standing Pose", 0, 0f);
        if (body != null) Object.Destroy(body.gameObject);
        if (rig != null) Object.Destroy(rig.gameObject);
        body = null; rig = null;
        camera.fieldOfView = fov; camera.clearFlags = clear; camera.backgroundColor = back;
        // he walks the ground floor again
        e.position = home;
        if (NavMesh.SamplePosition(home, out NavMeshHit hit, 4f, NavMesh.AllAreas)) e.position = hit.position + Vector3.up * lift;
        if (agent != null) agent.enabled = true;
        enemy.enabled = true;
        enemy.ForcePatrol();
    }

    // ------------------------------------------------------------------ small tools
    private static float Floor(Vector3 at)
    {
        float best = at.y;
        bool any = false;
        foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 0.9f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.normal.y < 0.6f || h.collider is CharacterController || h.transform.IsChildOf(e)) continue;
            if (!any || h.point.y > best) { best = h.point.y; any = true; }
        }
        return best;
    }

    private static void Place(Vector3 floor, Vector3 facing)
    {
        facing.y = 0f;
        e.position = floor + Vector3.up * lift;
        if (facing.sqrMagnitude > 0.0001f) e.rotation = Quaternion.LookRotation(facing);
        enemy.KeepGrounded();
    }

    private static Quaternion Look(Vector3 from, Vector3 at, float roll)
    {
        Vector3 d = at - from;
        return (d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : cam.rotation) * Quaternion.Euler(0f, 0f, roll);
    }

    private static float Noise(float x, float y) { return (Mathf.PerlinNoise(x, y) - 0.5f) * 2f; }
    private static void Sound(string name, float v = 1f) { AudioClip c = Resources.Load<AudioClip>("HorrorAudio/" + name); if (c != null) PlayerFeel.Sound(c, v); }
    private static bool Skip() { return FilmSkip.Ask(); }
    private static float Smooth(float a, float b, float t) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)); }

    // ------------------------------------------------------------------ 1-4: he wakes up
    public static IEnumerator WakeUp(EnemyAI who, PlayerController pc, DoorController door, Transform bodyPlace)
    {
        if (bodyPlace == null || !Begin(who, pc)) yield break;
        Part = 1;
        Vector3 doorAt = door != null ? door.transform.position : pc.transform.position + pc.transform.forward;
        if (door != null) { Collider c = door.GetComponentInChildren<Collider>(); if (c != null) doorAt = c.bounds.center; }
        Vector3 lie = bodyPlace.position, way = Vector3.ProjectOnPlane(doorAt - lie, Vector3.up).normalized;     // from him to the door and out
        float ground = lie.y;
        doorAt.y = ground;

        // the lamp of the room
        Light lamp = null; float near = 3.4f;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(l.transform.position, lie + Vector3.up * 2f);
            if (l != key && l != moon && l.enabled && l.type == LightType.Point && l.range > 3f && d < near) { near = d; lamp = l; }
        }
        float full = lamp != null ? lamp.intensity : 0f, glow = 0.8f;
        void Lamp(float k) { glow = k; if (lamp != null) lamp.intensity = full * k; }
        moon.transform.position = lie - way * 2.6f + Vector3.up * 1.9f;
        moon.intensity = 0.55f;

        // he lies on his back, his feet towards the door
        feet.weight = 0f;
        Place(lie, way);
        anim.Play("Rise Up", 0, 0.012f); anim.speed = 0f;
        if (face != null) { face.moody = true; face.grin = 0f; face.lids = 1f; }
        if (door != null) door.OpenForCinematic();
        Sound("TLC_Scare_DoorCreak", 0.9f);

        Vector3 c0 = cam.position; Quaternion q0 = cam.rotation;
        Vector3 stand = doorAt + way * 0.75f + Vector3.up * 1.66f;
        Vector3 camAt = c0, lookAt = lie + Vector3.up * 0.25f; float roll = 0f, shake = 0f, view = fov;
        Quaternion camRot = q0;
        float aim = 0f, headTilt = 0f;                  // his face follows me, whatever his body does
        rig.late = () =>
        {
            float n = Time.time;
            cam.position = camAt + new Vector3(Noise(n * 1.1f, 3f), Noise(n * 1.3f, 9f), 0f) * 0.012f + new Vector3(Noise(n * 17f, 1f), Noise(n * 19f, 5f), Noise(n * 16f, 8f)) * 0.03f * shake;
            cam.rotation = camRot * Quaternion.Euler(Noise(n * 0.9f, 4f) * 0.6f + Noise(n * 21f, 2f) * 2.4f * shake, Noise(n * 0.8f, 6f) * 0.6f + Noise(n * 18f, 3f) * 2.4f * shake, Noise(n * 14f, 1f) * 2f * shake);
            camera.fieldOfView = view;
            if (aim > 0f) EnemyHorrorFX.LookStraight(anim, head, cam.position, headTilt, aim);
        };

        // 1. in the light lies a body
        float twitch = 0f;
        for (float t = 0f; t < 3.3f && !Skip(); t += Time.deltaTime)
        {
            float k = Smooth(0f, 2.3f, t);
            camAt = Vector3.Lerp(c0, stand, k);
            camRot = Quaternion.Slerp(q0, Look(camAt, lookAt, 0f), Smooth(0f, 1.2f, t));
            view = Mathf.Lerp(fov, 47f, Smooth(0.6f, 3.2f, t));
            // a finger, a shoulder: was that ...?
            if (t > 2.2f) twitch = Mathf.Max(0f, Mathf.Sin((t - 2.2f) * 26f)) * (t < 2.45f || t > 2.95f ? 1f : 0f);
            anim.Play("Rise Up", 0, 0.012f + 0.022f * twitch);
            Lamp(0.75f + 0.1f * Noise(t * 9f, 2f));
            yield return null;
        }

        // 2. the lamp blinks: he sits, he looks at me
        Part = 2;
        PlayerFeel.Sound(ProcAudio.Zap, 0.25f);
        Lamp(0f); moon.intensity = 0f;
        yield return Hold(0.34f);
        if (face != null) { face.lids = -1f; face.grin = 0.1f; face.anger = 0.2f; }
        const float sit = 0.303f;                       // (exactly at 0.300 the clip turns his shin round)
        anim.Play("Rise Up", 0, sit);
        aim = 1f; headTilt = 0f;
        Lamp(1.25f); moon.intensity = 0.35f;
        Sound("TLC_Sting_02", 0.7f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.5f); PlayerFeel.Shake(0.35f);
        void OnFace(float power)                        // the lamp above finds his face
        {
            Vector3 f = Vector3.ProjectOnPlane(cam.position - head.position, Vector3.up).normalized;
            key.transform.position = head.position + f * 0.75f + Vector3.up * 0.55f + Vector3.Cross(Vector3.up, f) * 0.3f; key.intensity = power * Mathf.Min(1f, glow);
        }
        void Watch(float speed) { camRot = Quaternion.Slerp(camRot, Look(camAt, head.position - Vector3.up * 0.02f, 0f), 1f - Mathf.Exp(-speed * Time.deltaTime)); }
        for (float t = 0f; t < 1.5f && !Skip(); t += Time.deltaTime)          // nobody moves
        {
            Watch(7f); OnFace(1.2f);
            view = Mathf.Lerp(view, 17f, 1f - Mathf.Exp(-2.6f * Time.deltaTime));
            Lamp(1.2f + 0.08f * Noise(t * 13f, 2f));
            if (face != null) face.grin = 0.1f + 0.5f * Smooth(0.9f, 1.5f, t);
            yield return null;
        }
        AudioClip hello = voice != null ? voice.Named("Joker_Toy_01") : null;     // "There is my little guest... {2.8} you are shaking."
        if (!Skip() && voice != null) voice.Speak(hello, 1f);
        for (float t = 0f; t < 2.62f && !Skip(); t += Time.deltaTime)
        {
            Watch(5f); OnFace(1.2f);
            headTilt = 14f * Smooth(0.3f, 2f, t);
            anim.Play("Rise Up", 0, sit + 0.012f * Smooth(0f, 2.6f, t));
            Lamp(t > 1.52f && t < 1.58f ? 0.1f : 1.2f + 0.08f * Noise(t * 13f, 2f));
            yield return null;
        }
        // the lamp blinks. He stands, much nearer. I have not seen him get up
        PlayerFeel.Sound(ProcAudio.Zap, 0.25f);
        Lamp(0f); moon.intensity = 0f; key.intensity = 0f;
        Vector3 nearer = lie + way * 1.15f;
        feet.weight = 1f; feet.freePace = false; feet.Fresh();
        anim.speed = 0.25f; anim.SetFloat("Speed", 0f); anim.SetFloat("IdleGait", 0f); anim.Play("Male Standing Pose", 0, 0.1f);
        Place(nearer, way);
        JokerTalk hisHands = enemy.GetComponent<JokerTalk>();
        if (hisHands != null) hisHands.inScene = true;                                                  // "...you are shaking": he points at me
        yield return Hold(0.2f);
        headTilt = -27f; view = 30f;
        Lamp(1.2f); moon.intensity = 0.35f;
        camRot = Look(camAt, head.position - Vector3.up * 0.12f, 0f);
        PlayerFeel.Shake(0.5f); Sound("TLC_Sting_01", 0.55f);
        for (float t = 0f; t < 1.75f && !Skip(); t += Time.deltaTime)
        {
            Place(nearer, way);
            camAt = Vector3.Lerp(stand, stand + way * 0.35f, Smooth(0.2f, 1.7f, t));         // I step back
            Watch(5f); OnFace(0.75f);
            view = Mathf.Lerp(30f, 34f, Smooth(0f, 1.7f, t));
            if (face != null) face.grin = 1f;
            Lamp((t > 1.1f && t < 1.17f) || (t > 1.3f && t < 1.36f) ? 0.08f : 1.2f);
            yield return null;
        }

        // 3. darkness. Only his hands and feet
        if (hisHands != null) hisHands.inScene = false;
        Part = 3;
        PlayerFeel.Sound(ProcAudio.Zap, 0.35f);
        Lamp(0f); moon.intensity = 0.05f;
        if (voice != null) voice.Hush();
        if (fx != null) fx.stareAt = null;
        feet.weight = 1f; feet.freePace = false; feet.Fresh();
        anim.speed = 1f; anim.SetFloat("RunGait", 2f); anim.SetFloat("Speed", 6f); anim.Play("Run", 0, 0f);
        aim = 0f; key.intensity = 0f;
        Vector3 from = nearer, to = doorAt - way * 0.35f;
        float beat = 0f, dist = Vector3.Distance(from, to);
        const float dark = 0.95f;
        bool lit = false;
        for (float t = 0f; t < dark + 0.36f && !Skip(); t += Time.deltaTime)
        {
            float k = t < dark ? 0.72f * Mathf.Pow(t / dark, 1.6f) : Mathf.Lerp(0.72f, 1f, (t - dark) / 0.36f);
            Place(Vector3.Lerp(from, to, k), way);
            if (t > 0.18f && t > beat) { beat = t + 0.105f; if (voice != null) voice.Step(Vector3.Lerp(from, to, k), 1f); }
            shake = 0.25f * t;
            if (t >= dark)
            {
                if (!lit)
                {
                    lit = true;
                    if (fx != null) fx.stareAt = cam;
                    if (face != null) { face.forced = 0.95f; face.anger = 1f; }
                    if (voice != null) voice.Speak(voice.Named("Joker_Scare_01"), 1f);
                    Sound("TLC_Sting_04", 1f);
                    moon.intensity = 0.4f;
                }
                Lamp(Mathf.Repeat(t, 0.09f) < 0.06f ? 1.5f : 0.1f);
                key.transform.position = camAt - way * 0.35f - Vector3.up * 0.25f; key.intensity = 0.8f;
                camRot = Quaternion.Slerp(camRot, Look(camAt, head.position, 0f), 1f - Mathf.Exp(-22f * Time.deltaTime));
                view = 58f;
            }
            yield return null;
        }

        // ... and he is on me: backwards, down
        Vector3 fallFrom = camAt, floorCam = doorAt + way * 2.35f; floorCam.y = Floor(floorCam) + 0.17f;
        Quaternion qf = camRot;
        Vector3 jump = e.position; jump.y = ground;
        shake = 1f;
        Vector3 pin = Vector3.zero;
        for (float t = 0f; t < 0.42f && !Skip(); t += Time.deltaTime)
        {
            float k = t / 0.42f;
            camAt = Vector3.Lerp(fallFrom, floorCam, k * k) + Vector3.up * 0.12f * Mathf.Sin(k * Mathf.PI);
            Place(Vector3.Lerp(jump, floorCam - way * 0.75f, Mathf.Min(1f, k * 1.15f)), way);
            camRot = Quaternion.Slerp(qf, Look(camAt, head.position, 9f), Mathf.Min(1f, k * 3f));
            key.transform.position = camAt - way * 0.2f + Vector3.Cross(Vector3.up, way) * 0.3f; key.intensity = 0.8f;
            Lamp(0.4f);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(1f); PlayerFeel.Eyes = 1f;
        camAt = floorCam; shake = 0f;

        // 4. his face above mine
        Part = 4;
        if (face != null) { face.forced = -1f; face.grin = 0.2f; face.anger = 0.35f; }
        if (fx != null) { fx.stareAt = cam; fx.bend = 20f; }
        feet.hold = true;
        anim.speed = 0.12f;
        Lamp(0.15f); moon.intensity = 0f;
        Quaternion lying = Quaternion.LookRotation(Vector3.up * 0.93f - way * 0.37f, way);     // on my back, my feet towards the door
        camRot = lying; view = 56f;
        Place(floorCam - way * 0.72f, way);
        float tilt = 0f, close = 0.52f;
        System.Action camera1 = rig.late;
        rig.late = () =>
        {
            camera1();
            pin = camAt + lying * Vector3.forward * close + lying * Vector3.up * (0.055f + (0.52f - close) * 0.35f);
            EnemyHorrorFX.FaceToFace(anim, head, pin, cam.position, tilt);
            Vector3 side = lying * Vector3.right;
            key.transform.position = camAt + side * 0.34f + lying * Vector3.forward * 0.12f - lying * Vector3.up * 0.12f;
        };
        key.intensity = 0.55f;
        yield return Hold(0.75f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.7f);
        AudioClip fun = voice != null ? voice.Named("Joker_Toy_03") : null;
        float talk = fun != null ? fun.length : 4.5f; bool said = false;
        for (float t = 0f; t < 0.9f + talk && !Skip(); t += Time.deltaTime)
        {
            PlayerFeel.Eyes = t < 0.5f ? Mathf.Lerp(1f, 0.1f, t / 0.5f) : 0f;
            if (!said && t > 0.9f) { said = true; if (voice != null) voice.Speak(fun, 1f); }
            float s = t - 0.9f;                                                       // "I could end it now. | But where is the fun in that?"
            tilt = Mathf.Lerp(-6f, 0f, Smooth(0f, 0.8f, t)) + 15f * Smooth(1.6f, 2.6f, s);
            close = Mathf.Lerp(0.52f, 0.44f, Smooth(0f, 1.6f, s)) - 0.04f * Smooth(3f, talk, s);
            if (face != null) face.grin = s < 1.6f ? 0.1f : Smooth(2.6f, 3.8f, s);
            key.intensity = 0.55f + 0.04f * Noise(t * 6f, 4f);
            view = Mathf.Lerp(56f, 48f, Smooth(0f, talk, s));
            yield return null;
        }
        // one blow with the forehead
        for (float t = 0f; t < 0.26f && !Skip(); t += Time.deltaTime)
        {
            float k = t / 0.26f;
            close = k < 0.6f ? Mathf.Lerp(0.36f, 0.62f, k / 0.6f) : Mathf.Lerp(0.62f, 0.12f, (k - 0.6f) / 0.4f);
            yield return null;
        }
        PlayerFeel.Eyes = 1f; PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(1f);
        key.intensity = 0f; feet.hold = false;
        rig.late = null;
        if (lamp != null) lamp.intensity = full;
        // for the pulling: where my body lies and where he pulls it
        lyingAt = floorCam; pullWay = -way;
        roomLamp = lamp; roomFull = full;
    }

    private static Vector3 lyingAt, pullWay;
    private static Light roomLamp; private static float roomFull;

    private static IEnumerator Hold(float seconds) { for (float t = 0f; t < seconds && !Skip(); t += Time.deltaTime) yield return null; }

    // ------------------------------------------------------------------ 5-7: he takes me down
    public static IEnumerator DragAway(EnemyAI who, PlayerController pc, Transform laneFrom, Transform laneTo)
    {
        if (!Begin(who, pc)) yield break;
        Part = 5;
        PlayerFeel.Eyes = 1f;
        if (pullWay.sqrMagnitude < 0.1f) { pullWay = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up).normalized; lyingAt = pc.transform.position - pullWay * 0.4f; lyingAt.y = Floor(lyingAt) + 0.17f; }
        AudioSource drag = rig.gameObject.AddComponent<AudioSource>();
        drag.clip = Resources.Load<AudioClip>("HorrorAudio/Body_Drag"); drag.loop = true; drag.volume = 0f; drag.spatialBlend = 0f;
        if (drag.clip != null) drag.Play();

        // ---- 5. heave by heave
        Vector3 way = pullWay;
        float floor = lyingAt.y - 0.17f;
        Vector3 hips = lyingAt + way * 0.62f; hips.y = floor;
        body = PlayerDouble.Make(hips, Quaternion.LookRotation(way), "Rise Up");
        if (body == null) { End(); yield break; }
        body.Anim.speed = 0f; body.headless = true; body.fear = 0.7f;
        Transform hip = body.Anim.GetBoneTransform(HumanBodyBones.Hips);
        Transform th = body.Anim.GetBoneTransform(HumanBodyBones.RightUpperLeg), kn = body.Anim.GetBoneTransform(HumanBodyBones.RightLowerLeg), an = body.Anim.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform ch = body.Anim.GetBoneTransform(HumanBodyBones.Chest);
        float leg = Vector3.Distance(th.position, kn.position) + Vector3.Distance(kn.position, an.position);
        Vector3 at = hips + way * 1.12f;
        float bump = 0f, look = 0f, sway = 0f, turn = 0f; bool oneHand = false;
        Vector3 ankle = at;
        Vector3 side = Vector3.Cross(Vector3.up, way);

        if (feet != null) { feet.hold = false; feet.weight = 1f; feet.freePace = true; feet.Fresh(); }
        if (fx != null) { fx.stareAt = cam; fx.bend = 30f; fx.stepsInScene = false; }
        if (face != null) { face.grin = 0.8f; face.anger = 0.1f; face.moody = true; }
        anim.SetFloat("Speed", 0f); anim.Play("Drag", 0, 0f); anim.speed = 1.25f;
        Place(at, -way);

        rig.late = () =>
        {
            // my ankle is in his hands
            if (oneHand)
            {
                ankle = at - way * 0.34f + side * 0.22f; ankle.y = floor + 0.80f + 0.025f * Mathf.Sin(sway * 2f);
                Transform u = anim.GetBoneTransform(HumanBodyBones.RightUpperArm), f = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                JokerFeet.Bend(u, f, handR, ankle + Vector3.up * 0.05f, -way);
            }
            else
            {
                Vector3 mid = (handL.position + handR.position) * 0.5f;
                ankle = mid; ankle.y = Mathf.Min(mid.y, floor + 0.74f);
                Vector3 r = e.right * 0.055f;
                JokerFeet.Bend(anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), anim.GetBoneTransform(HumanBodyBones.LeftLowerArm), handL, ankle - r + Vector3.up * 0.05f - way * 0.02f, -e.right);
                JokerFeet.Bend(anim.GetBoneTransform(HumanBodyBones.RightUpperArm), anim.GetBoneTransform(HumanBodyBones.RightLowerArm), handR, ankle + r - Vector3.up * 0.02f + way * 0.02f, e.right);
            }
            if (turn > 0.01f) EnemyHorrorFX.LookStraight(anim, head, cam.position, -14f * turn, turn);
            // my body hangs on the leg like on a rope
            Vector3 d = hips - ankle; d.y = 0f;
            float reach = Mathf.Sqrt(Mathf.Max(0.05f, leg * leg * 0.955f - (ankle.y - floor - 0.12f) * (ankle.y - floor - 0.12f)));
            if (d.magnitude > reach) { Vector3 h = ankle + d.normalized * reach; hips = new Vector3(h.x, floor, h.z); }
            Vector3 dir = Vector3.ProjectOnPlane(ankle - hips, Vector3.up);
            if (dir.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Mathf.Sin(sway) * 5f), 1f - Mathf.Exp(-7f * Time.deltaTime));
            Vector3 root = body.transform.position - (hip.position - hips); root.y = floor + bump * 0.02f;
            body.transform.position = root;
            JokerFeet.Bend(th, kn, an, ankle, Vector3.Cross(dir, Vector3.up));
            // the eyes: my own head on the floor, looking along my body
            Vector3 eye = body.Head.position + Vector3.up * (0.135f + 0.02f * bump) - body.transform.forward * 0.03f;
            eye.y = Mathf.Max(eye.y, floor + 0.2f);
            cam.position = eye;
            Vector3 target = Vector3.Lerp(ankle, head.position, look);
            cam.rotation = Quaternion.Slerp(cam.rotation, Look(eye, target, 7f + 5f * Mathf.Sin(sway * 0.7f)) * Quaternion.Euler(-2.2f * bump, 0f, 0f), 1f - Mathf.Exp(-9f * Time.deltaTime));
            key.transform.position = oneHand ? Vector3.Lerp(head.position, eye, 0.38f) + side * 0.22f + Vector3.up * 0.3f : Vector3.Lerp(head.position, eye, 0.2f) + side * 0.4f + Vector3.up * 0.32f;
        };
        cam.rotation = Look(body.Head.position + Vector3.up * 0.14f, e.position + Vector3.up * 0.3f, 7f);
        camera.fieldOfView = 64f;
        key.range = 1.5f; key.intensity = 0.4f;
        if (voice != null) voice.Speak(voice.Named("Joker_Whistle_01"), 1f);
        yield return Hold(0.5f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.55f);

        const float length = 5.6f;
        for (float t = 0f; t < length && !Skip(); t += Time.deltaTime)
        {
            // the clip: he steps back and pulls between 0.22 and 0.88 of each heave
            float p = Mathf.Repeat(anim.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            float pull = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01((p - 0.2f) / 0.68f) * Mathf.PI)), 0.8f);
            at += way * pull * 0.66f * Time.deltaTime;
            Place(at, -way);
            bump = Mathf.Lerp(bump, pull, 1f - Mathf.Exp(-10f * Time.deltaTime));
            sway += Time.deltaTime * (0.6f + 2.4f * pull);
            look = 0.62f + 0.25f * Mathf.Sin(t * 0.9f);
            drag.volume = 0.15f + 0.75f * pull;
            PlayerFeel.Shake(0.10f * pull);
            // eyes: open slowly, close, open ... and close
            float eyes = t < 0.8f ? Mathf.Lerp(1f, 0.15f, t / 0.8f) : t < 2.3f ? 0.08f : t < 2.75f ? 0.08f + 0.92f * Mathf.Sin((t - 2.3f) / 0.45f * Mathf.PI) : 0.05f;
            PlayerFeel.Eyes = t > length - 0.9f ? Mathf.Max(eyes, Mathf.InverseLerp(length - 0.9f, length - 0.1f, t)) : eyes;
            if (roomLamp != null) roomLamp.intensity = roomFull * (Mathf.PerlinNoise(t * 11f, 2f) > 0.52f ? 0.5f : 0.05f);
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        if (roomLamp != null) roomLamp.intensity = roomFull;

        // ---- 6. down the stairs, step by step
        Part = 6;
        drag.volume = 0.3f;
        for (int i = 0; i < 4 && !Skip(); i++)
        {
            yield return Hold(0.30f + 0.05f * (i % 2));
            PlayerFeel.Sound(ProcAudio.Thud, 0.75f - 0.1f * i); PlayerFeel.Shake(0.4f);
        }
        if (laneFrom != null && laneTo != null && !Skip())
        {
            way = Vector3.ProjectOnPlane(laneTo.position - laneFrom.position, Vector3.up).normalized; side = Vector3.Cross(Vector3.up, way);
            at = laneFrom.position; e.position = at + Vector3.up; floor = Floor(at); at.y = floor;
            float lane = Vector3.Distance(laneFrom.position, laneTo.position);
            hips = at - way * 1.15f; hips.y = floor;
            body.transform.rotation = Quaternion.LookRotation(way);
            // old lamps under the ceiling: he goes from light to light
            Light[] row = new Light[3];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = NewLight("Corridor Lamp", new Color(1f, 0.86f, 0.62f), 4.6f);
                row[i].transform.position = at + way * (1.2f + 2.6f * i) + Vector3.up * 2.25f + side * 0.3f;
            }
            oneHand = true; bump = 0f; look = 0.75f;
            if (fx != null) { fx.stareAt = null; fx.bend = 10f; fx.stepsInScene = true; }
            if (feet != null) { feet.freePace = false; feet.Fresh(); }
            anim.speed = 1f; anim.SetFloat("WalkGait", 0f); anim.SetFloat("Speed", 1.2f); anim.Play("Walking", 0, 0f);
            Place(at, way);
            cam.rotation = Look(hips - way * 0.5f + Vector3.up * 0.2f, at + Vector3.up * 1.2f, 6f);
            key.intensity = 0f;
            if (voice != null && !voice.Speaking) voice.Speak(voice.Named("Joker_Whistle_01b"), 0.9f);
            float walk = 1.12f; const float time = 7.4f; bool still = false, chuckled = false;
            for (float t = 0f; t < time && !Skip(); t += Time.deltaTime)
            {
                // he stops humming, stops walking, and looks over his shoulder: are you still there?
                float stop = Smooth(2.3f, 2.65f, t) * (1f - Smooth(5.1f, 5.5f, t));
                turn = Smooth(2.75f, 3.35f, t) * (1f - Smooth(4.75f, 5.2f, t));
                bool halt = stop > 0.5f;
                if (halt != still)
                {
                    still = halt;
                    anim.SetFloat("Speed", halt ? 0f : 1.2f);
                    anim.CrossFadeInFixedTime(halt ? "Male Standing Pose" : "Walking", 0.3f);
                    if (halt && voice != null) voice.Hush();
                    if (fx != null) fx.stepsInScene = !halt;
                }
                at += way * Mathf.Min(1f, lane) * walk * Smooth(0f, 0.5f, t) * (1f - stop) * Time.deltaTime;
                Place(at, Quaternion.Euler(0f, 108f * turn, 0f) * way);
                sway += Time.deltaTime * 2.6f * (1f - stop);
                bump = Mathf.Abs(Mathf.Sin(t * 5.3f)) * 0.55f * (1f - stop);
                look = 0.8f + 0.2f * turn;
                camera.fieldOfView = 64f - 20f * turn;
                drag.volume = (0.45f + 0.25f * bump) * (1f - stop);
                key.intensity = 0.55f * turn;
                if (face != null) face.grin = Mathf.Max(0.15f, Smooth(3.4f, 4f, t) * (1f - Smooth(5.2f, 5.5f, t)));
                if (t > 4.05f && !chuckled) { chuckled = true; if (face != null) face.Wink(0.5f); if (voice != null) voice.Speak(voice.Named("Joker_Chuckle_02b"), 0.9f); }
                for (int i = 0; i < row.Length; i++) row[i].intensity = 1.25f * (Mathf.PerlinNoise(t * 7f, i * 9f) > 0.3f ? 1f : 0.15f);
                float eyes = t < 0.7f ? Mathf.Lerp(1f, 0.12f, t / 0.7f) : t > 1.7f && t < 2.1f ? Mathf.Sin((t - 1.7f) / 0.4f * Mathf.PI) : 0.06f;
                PlayerFeel.Eyes = t > time - 1f ? Mathf.Max(eyes, Mathf.InverseLerp(time - 1f, time - 0.1f, t)) : eyes;
                yield return null;
            }
        }

        // ---- 7. thrown down; the door, the key
        Part = 7;
        PlayerFeel.Eyes = 1f;
        rig.late = null; key.intensity = 0f; drag.Stop();
        if (voice != null) voice.Hush();
        if (!Skip())
        {
            yield return Hold(0.35f);
            PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(0.7f);
            yield return Hold(0.6f);
            Sound("TLC_DoorKick_01", 0.8f);
            yield return Hold(0.55f);
            PlayerFeel.Sound(ProcAudio.Keys, 0.8f);
            if (voice != null) { e.position = cam.position + way * 5f; voice.Speak(voice.Named("Joker_Chuckle_02"), 0.8f); }
            yield return Hold(1.5f);
        }
        End();
    }
}
