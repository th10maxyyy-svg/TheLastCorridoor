using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// DEATH SCENES - every cause of death looks different (first person, 3 - 7 seconds):
///   Clown     1st life  DRAG     : he knocks the player down and drags him away by the leg
///             2nd life  HEADBUTT : he takes the player's face in his hands and rams his head into it
///                    or CHOKE    : he lifts the player by the throat, and this time he does not let go (every other time)
///             3rd life  FINISH   : he bends down to the player on the floor and strikes - cut to black
///   Electric  the body cramps, the picture flickers, then it drops
///   Gas       knees, swaying, the eyes fall shut
///   other     the player collapses, the head hits the floor
/// The respawn / game over screens wait for IsPlaying. Started by PlayerController.
/// </summary>
public static class DeathScenes
{
    public static bool IsPlaying { get; private set; }
    /// <summary>The last death was the clown's work.</summary>
    public static bool KilledByClown { get; private set; }
    private static float startedAt;

    public static void ResetState() { IsPlaying = false; }

    /// <summary>Waits until the death scene is over (never longer than 20 s, whatever happens).</summary>
    public static IEnumerator WaitUntilDone()
    {
        yield return null;
        while (IsPlaying && Time.time - startedAt < 20f) yield return null;
    }

    public static IEnumerator Play(PlayerController pc, Camera cam, DamageKind kind, Transform source)
    {
        IsPlaying = true;
        startedAt = Time.time;
        Subtitles.Clear();
        FilmSkip.Hurry(() => IsPlaying);
        EnemyAI enemy = source != null ? source.GetComponentInParent<EnemyAI>() : null;
        KilledByClown = kind == DamageKind.Clown;
        if (kind == DamageKind.Clown && enemy != null && enemy.enemyAnimator != null) yield return Clown(pc, cam, enemy);
        else if (kind == DamageKind.Electric) yield return Electric(cam);
        else if (kind == DamageKind.Gas) yield return Gas(cam);
        else yield return Collapse(cam, 0.55f);
        IsPlaying = false;
    }

    // ------------------------------------------------------------------ the clown
    private enum ClownKill { Drag, Headbutt, Finish, Choke }

    /// <summary>Everything the three clown scenes share: him, the camera, the light on his face, the way out of walls.</summary>
    private class Stage
    {
        public PlayerController pc; public Camera camera; public Transform cam;
        public EnemyAI enemy; public Transform e; public Animator anim; public Transform head, handL, handR;
        public EnemyHorrorFX fx; public JokerFace face; public JokerVoice voice;
        public Light key;
        public Vector3 dir;          // from him to the player (flat)
        public Vector3 eye;          // where the player's eyes were: always free of walls
        public Vector3 stand;        // where he stands
        public float floorY, fov;

        public Vector3 Face => head != null ? head.position + Vector3.up * 0.045f + head.forward * 0.09f : e.position + Vector3.up * 0.75f;

        public void Place(Vector3 at, Quaternion rot)
        {
            e.SetPositionAndRotation(at, rot);
            enemy.KeepGrounded();
            Vector3 f = Vector3.ProjectOnPlane(cam.position - Face, Vector3.up).normalized;
            key.transform.position = Face + f * 0.55f + Vector3.up * 0.3f + Vector3.Cross(Vector3.up, f) * 0.45f;
        }

        /// <summary>The wanted camera place, pulled back in front of the first wall between the free point and it.</summary>
        public Vector3 Free(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from; float len = d.magnitude;
            if (len < 0.01f) return to;
            float best = len;
            foreach (RaycastHit h in Physics.SphereCastAll(from, 0.14f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance <= 0f || h.distance >= best || h.transform.IsChildOf(pc.transform) || h.transform.IsChildOf(e)) continue;
                best = h.distance;
            }
            return from + d / len * best;
        }
    }

    /// <summary>
    /// He never kills the same way twice. The scene fits the life that is lost:
    ///   1st  DRAG      he knocks the player down, "not yet...", takes a leg and drags him off (the player wakes up in the basement)
    ///   2nd  HEADBUTT  he takes the player's face in both hands, "look at me!", and rams his head into it
    ///     or CHOKE     he lifts the player by the throat, "smile for me", until the heart stops
    ///   3rd  FINISH    on the floor, he squats down, "hush now... the show is over", and closes the player's eyes with his hand
    /// </summary>
    private static ClownKill PickKill()
    {
        int lives = SaveManager.instance != null ? SaveManager.instance.currentSaveData.lives : 0;   // still the number before this death
        if (lives >= 3) return ClownKill.Drag;
        if (lives == 2)
        {
            int turn = PlayerPrefs.GetInt("TLC_SecondKill", 0);      // the next game shows the other one
            PlayerPrefs.SetInt("TLC_SecondKill", 1 - turn);
            return turn == 0 ? ClownKill.Headbutt : ClownKill.Choke;
        }
        if (lives == 1) return ClownKill.Finish;
        return (ClownKill)Random.Range(0, 4);
    }

    private static IEnumerator Clown(PlayerController pc, Camera camera, EnemyAI enemy)
    {
        ClownKill kill = PickKill();
        Stage s = new Stage { pc = pc, camera = camera, cam = camera.transform, enemy = enemy, e = enemy.transform, anim = enemy.enemyAnimator };
        s.voice = enemy.Voice; s.fx = enemy.GetComponent<EnemyHorrorFX>(); s.face = enemy.GetComponent<JokerFace>();
        if (s.anim.isHuman)
        {
            s.head = s.anim.GetBoneTransform(HumanBodyBones.Head);
            s.handL = s.anim.GetBoneTransform(HumanBodyBones.LeftHand);
            s.handR = s.anim.GetBoneTransform(HumanBodyBones.RightHand);
        }
        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
        s.fov = camera.fieldOfView;
        CameraClearFlags clear = camera.clearFlags; Color back = camera.backgroundColor;
        camera.clearFlags = CameraClearFlags.SolidColor;   // whatever the camera sees past a wall is black, never sky
        camera.backgroundColor = Color.black;
        pc.SetBodyVisible(false);
        enemy.BeginKillScene();
        if (agent != null) agent.enabled = false;
        enemy.enabled = false;
        s.anim.speed = 1f;

        Vector3 toPlayer = pc.transform.position - s.e.position; toPlayer.y = 0f;
        s.dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : s.e.forward;
        s.floorY = FloorUnder(pc.transform);
        s.eye = s.cam.position;
        float standY = s.floorY + Mathf.Max(0.9f, agent != null ? agent.baseOffset : 1f);
        s.stand = new Vector3(pc.transform.position.x, Mathf.Abs(standY - s.e.position.y) < 0.6f ? s.e.position.y : standY, pc.transform.position.z) - s.dir * Mathf.Min(toPlayer.magnitude, 0.95f);

        // a little cold light on his face, so he is never just a shadow
        GameObject lg = new GameObject("KillLight");
        s.key = lg.AddComponent<Light>();
        s.key.type = LightType.Point; s.key.range = 1.7f; s.key.intensity = 0.55f; s.key.color = new Color(1f, 0.94f, 0.87f); s.key.shadows = LightShadows.None;

        PlayerFeel.Shake(0.9f);
        PlayerFeel.Sound(ProcAudio.Gasp, 0.9f);
        if (kill == ClownKill.Headbutt) yield return Headbutt(s);
        else if (kill == ClownKill.Finish) yield return Finish(s);
        else if (kill == ClownKill.Choke) yield return Choke(s);
        else yield return Drag(s);

        // hand everything back (behind closed eyes)
        PlayerFeel.Eyes = 1f;
        if (s.fx != null) { s.fx.stareAt = null; s.fx.bend = 0f; s.fx.stepsInScene = false; }
        if (s.face != null) s.face.forced = -1f;
        camera.fieldOfView = s.fov;
        camera.clearFlags = clear; camera.backgroundColor = back;
        s.anim.speed = 1f;
        Object.Destroy(lg);
        if (agent != null && NavMesh.SamplePosition(s.e.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            s.e.position = hit.position + Vector3.up * agent.baseOffset;
            agent.enabled = true;
        }
        enemy.enabled = true;
    }

    // ---------------------------------------------------------------- 1st death: he drags the player away
    private static IEnumerator Drag(Stage s)
    {
        Vector3 from = s.e.position; Quaternion rot0 = s.e.rotation, face = Quaternion.LookRotation(s.dir);
        Vector3 c0 = s.cam.position; Quaternion q0 = s.cam.rotation;
        Vector3 floorCam = new Vector3(s.pc.transform.position.x, s.floorY + 0.24f, s.pc.transform.position.z);
        floorCam = s.Free(floorCam, floorCam + s.dir * 0.55f);
        Vector3 stand = s.stand - s.dir * 0.25f;
        if (s.fx != null) s.fx.stareAt = s.cam;

        // the blow: backwards onto the floor
        Anim(s.anim, "Male Standing Pose", 0.35f);
        for (float t = 0f; t < 0.48f; t += Time.deltaTime)
        {
            float k = t / 0.48f;
            s.Place(Vector3.Lerp(from, stand, Mathf.SmoothStep(0f, 1f, k)), Quaternion.Slerp(rot0, face, k * 2f));
            s.cam.position = Vector3.Lerp(c0, floorCam, k * k);
            s.cam.rotation = Quaternion.Slerp(q0, Look(floorCam, s.Face, 14f), Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(1f); PlayerFeel.Eyes = 0.95f;

        // he stands over him and thinks about it
        if (s.voice != null) s.voice.Speak(s.voice.Named("Joker_Life_2"));
        for (float t = 0f; t < 2.1f; t += Time.deltaTime)
        {
            s.Place(stand, face);
            if (s.fx != null) s.fx.bend = Mathf.SmoothStep(0f, 34f, (t - 0.3f) / 1.2f);
            PlayerFeel.Eyes = t < 0.7f ? Mathf.Lerp(0.95f, 0.12f, t / 0.7f) : t > 1.75f ? Mathf.Lerp(0.05f, 0.8f, (t - 1.75f) / 0.35f) : 0.05f;
            s.cam.position = floorCam + Vector3.up * Mathf.Sin(t * 4f) * 0.008f;
            s.cam.rotation = Quaternion.Slerp(s.cam.rotation, Look(floorCam, s.Face, 14f), 1f - Mathf.Exp(-6f * Time.deltaTime));
            yield return null;
        }

        // the way out: the longest free path, first choice is where he came from
        Vector3 way = -s.dir; float bestWay = 0f;
        for (int i = 0; i < 9; i++)
        {
            // only away from the player: he must never walk over him
            Vector3 d = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 20f, 0f) * -s.dir;
            Vector3 o = new Vector3(stand.x, s.floorY + 0.6f, stand.z);
            float free = 5f;
            foreach (RaycastHit h in Physics.SphereCastAll(o, 0.22f, d, 5f, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance > 0f && !h.transform.IsChildOf(s.pc.transform) && !h.transform.IsChildOf(s.e)) free = Mathf.Min(free, h.distance);
            float score = free * (i == 0 ? 1.25f : 1f);
            if (score > bestWay) { bestWay = score; way = d; }
        }

        // he walks off with the leg in his hand; the back of the head bumps over the floor
        AudioSource drag = Loop(Resources.Load<AudioClip>("HorrorAudio/Body_Drag"), 0.75f);
        if (s.fx != null) { s.fx.bend = 0f; s.fx.stepsInScene = true; }
        Anim(s.anim, "Walking", 0.3f);
        s.anim.speed = 0.95f;
        const float pace = 1.15f, rope = 1.85f;
        float length = Mathf.Clamp((bestWay - 0.55f) / pace + 0.35f, 1.1f, 3.7f);   // a small room: the eyes close sooner, he never walks on the spot
        Vector3 at = stand, headAt = floorCam;
        float walked = 0f;
        for (float t = 0f; t < length; t += Time.deltaTime)
        {
            float v = pace * Mathf.SmoothStep(0f, 1f, t / 0.6f);
            if (walked + 0.55f < bestWay) { at += way * v * Time.deltaTime; walked += v * Time.deltaTime; }
            else s.anim.speed = 0.15f;
            // the player hangs behind him like on a rope
            Vector3 back = headAt - at; back.y = 0f;
            if (back.magnitude > rope) headAt = new Vector3(at.x, headAt.y, at.z) + back.normalized * rope;
            s.Place(at, Quaternion.Slerp(s.e.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-7f * Time.deltaTime)));
            if (s.fx != null) s.fx.stareAt = t > 1.1f && t < 2.5f ? s.cam : null;   // he looks back over his shoulder
            float pull = Mathf.Abs(Mathf.Sin(t * 5.2f));
            s.cam.position = headAt + Vector3.up * (0.012f + 0.02f * pull);
            Quaternion q = Look(s.cam.position, s.e.position + Vector3.up * 0.45f, 10f + Mathf.Sin(t * 2.6f) * 5f);
            s.cam.rotation = Quaternion.Slerp(s.cam.rotation, q, 1f - Mathf.Exp(-5f * Time.deltaTime));
            PlayerFeel.Shake(0.16f * pull);
            // three heavy blinks, then nothing
            float eyes = t < 0.45f ? Mathf.Lerp(0.8f, 0.1f, t / 0.45f) : 0.1f + 0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((t - 0.45f) * 2.35f)), 10f);
            PlayerFeel.Eyes = t > length - 0.8f ? Mathf.Max(eyes, Mathf.InverseLerp(length - 0.8f, length - 0.1f, t)) : eyes;
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        if (drag != null) Object.Destroy(drag.gameObject);
    }

    // ---------------------------------------------------------------- 2nd death: face to face
    private static IEnumerator Headbutt(Stage s)
    {
        Vector3 from = s.e.position; Quaternion rot0 = s.e.rotation, face = Quaternion.LookRotation(s.dir);
        Vector3 c0 = s.cam.position; Quaternion q0 = s.cam.rotation;
        Vector3 stand = s.stand + s.dir * 0.33f;     // close: his hands reach the face
        if (s.fx != null) s.fx.stareAt = s.cam;
        // between his hands, never closer to his face than this
        Vector3 Held()
        {
            Vector3 mid = s.handL != null ? (s.handL.position + s.handR.position) * 0.5f + s.dir * 0.06f : s.Face + s.dir * 0.45f;
            Vector3 f = mid - s.Face; f.y *= 0.35f;
            if (f.magnitude < 0.36f) f = (f.sqrMagnitude > 0.001f ? f.normalized : s.dir) * 0.36f;
            return s.Free(s.eye, s.Face + f);
        }

        // he grabs the head with both hands
        if (s.anim.HasState(0, Animator.StringToHash("Grab"))) s.anim.CrossFadeInFixedTime("Grab", 0.12f, 0, 0.25f);
        s.anim.speed = 1.35f;
        const float holdAt = 0.74f, hitAt = 1.42f;   // seconds in the clip
        float clip = 0.25f;
        while (clip < holdAt)
        {
            clip += Time.deltaTime * 1.35f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, holdAt, clip));
            s.Place(Vector3.Lerp(from, stand, Mathf.Min(1f, k * 1.6f)), Quaternion.Slerp(rot0, face, k * 2f));
            s.cam.position = Vector3.Lerp(c0, Held(), k);
            s.cam.rotation = Quaternion.Slerp(q0, Look(s.cam.position, s.Face, 4f), k);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.UiKnock, 0.7f);
        PlayerFeel.Shake(0.7f);

        // "Look at me. Look at me!" - there is nowhere else to look
        s.anim.speed = 0.03f;
        AudioClip line = s.voice != null ? s.voice.Named("Joker_Kill_03") : null;
        if (line != null) s.voice.Speak(line);
        float hold = line != null ? line.length - 0.1f : 2.2f;
        for (float t = 0f; t < hold; t += Time.deltaTime)
        {
            float k = t / hold;
            s.Place(stand, face);
            PlayerFeel.Shake(Mathf.Lerp(0.22f, 0.5f, k));
            Vector3 held = Held() - s.dir * 0.05f * k;
            s.cam.position = Vector3.Lerp(s.cam.position, held, 1f - Mathf.Exp(-12f * Time.deltaTime));
            s.cam.rotation = Quaternion.Slerp(s.cam.rotation, Look(s.cam.position, s.Face, Mathf.Sin(t * 2.3f) * 6f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            s.camera.fieldOfView = Mathf.Lerp(s.fov, s.fov * 0.82f, k);
            yield return null;
        }

        // the head goes back... and comes down
        s.anim.speed = 1.1f;
        if (s.fx != null) s.fx.stareAt = null;
        while (clip < hitAt)
        {
            clip += Time.deltaTime * 1.1f;
            s.Place(stand, face);
            if (clip > 1.15f && s.face != null) s.face.forced = 1f;
            s.cam.rotation = Quaternion.Slerp(s.cam.rotation, Look(s.cam.position, s.Face, 0f), 1f - Mathf.Exp(-14f * Time.deltaTime));
            yield return null;
        }
        PlayerFeel.Eyes = 1f; PlayerFeel.Shake(1f);
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Sound(ProcAudio.UiKnock);
        yield return new WaitForSeconds(0.55f);

        // on the floor, on one side; the picture comes back once more
        Vector3 floorCam = new Vector3(s.pc.transform.position.x, s.floorY + 0.2f, s.pc.transform.position.z);
        floorCam = s.Free(floorCam, floorCam + s.dir * 0.6f);
        s.anim.speed = 1f;
        if (s.face != null) s.face.forced = -1f;
        Anim(s.anim, "Male Standing Pose", 0.2f);
        stand = s.stand - s.dir * 0.2f;
        s.camera.fieldOfView = s.fov;
        if (s.fx != null) s.fx.stareAt = s.cam;
        PlayerFeel.Sound(ProcAudio.Thud, 0.7f);
        bool laughed = false;
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            s.Place(stand, face);
            if (s.fx != null) s.fx.bend = Mathf.SmoothStep(0f, 22f, (t - 0.4f) / 1.4f);
            if (!laughed && t > 0.5f) { laughed = true; if (s.voice != null) s.voice.Say(JokerVoice.Line.Chuckle, true); }
            s.cam.SetPositionAndRotation(floorCam, Look(floorCam, Vector3.Lerp(s.e.position, s.Face, 0.75f), 62f));
            PlayerFeel.Eyes = t < 0.8f ? Mathf.Lerp(1f, 0.25f, t / 0.8f) : Mathf.Lerp(0.25f, 1f, (t - 0.8f) / 1.5f);
            yield return null;
        }
    }

    // ---------------------------------------------------------------- 2nd death, the other one: the hand does not let go
    private static IEnumerator Choke(Stage s)
    {
        Vector3 from = s.e.position; Quaternion rot0 = s.e.rotation, face = Quaternion.LookRotation(s.dir);
        Vector3 c0 = s.cam.position; Quaternion q0 = s.cam.rotation;
        Vector3 stand = new Vector3(s.pc.transform.position.x, s.stand.y, s.pc.transform.position.z) - s.dir * 0.8f;
        Vector3 side = Vector3.Cross(Vector3.up, s.dir);
        if (s.fx != null) s.fx.stareAt = s.cam;
        if (s.anim.HasState(0, Animator.StringToHash("Choke Lift"))) s.anim.CrossFadeInFixedTime("Choke Lift", 0.1f, 0, 1f);
        PlayerFeel.Gasp();

        const float hang = 4.7f;
        float beat = 0.55f; int beats = 0; bool said = false;
        for (float t = 0f; t < hang; t += Time.deltaTime)
        {
            float lift = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.75f), fade = Mathf.InverseLerp(1.2f, hang, t);
            s.anim.speed = t < 0.32f ? 1f : 0.2f;                    // the arm stays stretched out
            s.Place(Vector3.Lerp(from, stand, t / 0.2f), Quaternion.Slerp(rot0, face, t / 0.2f));
            Vector3 held = s.handL != null ? Hand(s).position + Vector3.up * 0.27f + s.dir * 0.1f - s.e.right * 0.12f : c0 + Vector3.up * 0.4f;
            held = s.Free(c0, held);
            // the feet kick in the air, weaker and weaker
            float kick = lift * (1f - fade * 0.9f);
            held += side * Mathf.Sin(t * 6.2f) * 0.04f * kick + Vector3.up * Mathf.Sin(t * 10f) * 0.014f * kick;
            s.cam.position = Vector3.Lerp(c0, held, lift);
            float hangHead = Mathf.Sin(t * 4.6f) * 5f * kick + 13f * fade;                                   // at the end the head falls to one side
            s.cam.rotation = Quaternion.Slerp(q0, Look(s.cam.position, s.Face - Vector3.up * 0.08f, hangHead), Mathf.SmoothStep(0f, 1f, t / 0.4f));
            s.camera.fieldOfView = Mathf.Lerp(s.fov, s.fov * 0.55f, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 3.6f));
            if (!said && t > 0.75f) { said = true; if (s.voice != null) s.voice.Speak(s.voice.Named("Joker_Kill_01")); }
            if (s.face != null && t > 2.4f) s.face.forced = Mathf.InverseLerp(2.4f, 3.2f, t) * 0.7f;         // he smiles, slowly
            // the heart: first racing, then slower, then not at all
            if (t > beat) { PlayerFeel.Sound(ProcAudio.Heart, Mathf.Lerp(1f, 0.45f, fade)); beats++; beat = t + Mathf.Lerp(0.38f, 1.05f, fade); }
            float pulse = Mathf.Clamp01(1f - (beat - t) * 1.4f);
            PlayerFeel.Eyes = Mathf.Clamp01(0.12f * lift + 0.42f * fade * fade * fade + 0.14f * pulse * lift * fade + Mathf.InverseLerp(hang - 0.7f, hang - 0.1f, t));
            PlayerFeel.Shake(0.22f * kick);
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        if (s.face != null) s.face.forced = -1f;
        yield return new WaitForSeconds(0.55f);

        // the hand opens. The last thing he sees: bare feet that walk away
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(0.8f);
        Vector3 floorCam = new Vector3(s.pc.transform.position.x, s.floorY + 0.16f, s.pc.transform.position.z);
        floorCam = s.Free(floorCam, floorCam + s.dir * 0.45f);
        s.camera.fieldOfView = s.fov * 0.8f;
        if (s.fx != null) { s.fx.stareAt = null; s.fx.stepsInScene = true; }
        s.anim.speed = 0.8f;
        Anim(s.anim, "Walking", 0.05f);
        float way = 2.2f;
        foreach (RaycastHit h in Physics.SphereCastAll(new Vector3(stand.x, s.floorY + 0.6f, stand.z), 0.22f, -s.dir, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (h.distance > 0f && !h.transform.IsChildOf(s.pc.transform) && !h.transform.IsChildOf(s.e)) way = Mathf.Min(way, Mathf.Max(0f, h.distance - 0.3f));
        for (float t = 0f; t < 1.75f; t += Time.deltaTime)
        {
            float walked = Mathf.Min(way, 0.95f * t);
            if (walked >= way) s.anim.speed = 0.1f;
            s.Place(stand - s.dir * walked, Quaternion.LookRotation(-s.dir));
            s.key.transform.position = new Vector3(s.e.position.x, s.floorY + 0.75f, s.e.position.z) + s.dir * 0.65f + side * 0.35f;      // a little light on his feet
            s.key.intensity = 0.3f; s.key.range = 2.2f;
            s.cam.SetPositionAndRotation(floorCam, Look(floorCam, new Vector3(s.e.position.x, s.floorY + 0.32f, s.e.position.z), 74f));
            PlayerFeel.Eyes = t < 0.5f ? Mathf.Lerp(1f, 0.1f, t / 0.5f) : Mathf.Lerp(0.1f, 1f, (t - 0.8f) / 0.9f);
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        s.anim.speed = 1f;
    }

    /// <summary>The hand that is higher up: the one that holds the player.</summary>
    private static Transform Hand(Stage s) { return s.handL.position.y > s.handR.position.y ? s.handL : s.handR; }

    // ---------------------------------------------------------------- 3rd death: the end
    /// <summary>
    /// No blow. The legs give way, I lie on my back. He squats down next to me, he has all the time in the world: "Hush now... the show
    /// is over." Then his hand comes over my face and closes my eyes, as one does it with the dead.
    /// </summary>
    private static IEnumerator Finish(Stage s)
    {
        float E(float from, float to, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x)); }
        Vector3 p0 = s.e.position; Quaternion rot0 = s.e.rotation, face = Quaternion.LookRotation(s.dir);
        Vector3 c0 = s.cam.position; Quaternion q0 = s.cam.rotation;
        Vector3 floorCam = new Vector3(s.pc.transform.position.x, s.floorY + 0.24f, s.pc.transform.position.z);
        floorCam = s.Free(floorCam, floorCam + s.dir * 0.45f);
        Vector3 side = Vector3.Cross(Vector3.up, s.dir);
        Vector3 stand = new Vector3(floorCam.x, s.stand.y, floorCam.z) - s.dir * 0.92f;
        JokerFeet feet = s.e.GetComponent<JokerFeet>();
        if (s.fx != null) { s.fx.stareAt = null; s.fx.stepsInScene = false; }
        float lean = 0f, look = 0f, hand = 0f, sweep = 0f, breath = 0f;
        SceneRig rig = new GameObject("[Last Breath]").AddComponent<SceneRig>();
        rig.late = () =>
        {
            Vector3 eye = s.cam.position, ahead = s.cam.forward, up = s.cam.up;
            // his face above mine, a little to one side, the head askew
            if (feet != null) feet.hold = lean > 0.01f;
            Vector3 at = floorCam - s.dir * 0.34f + side * 0.05f + Vector3.up * (0.60f + breath);
            if (lean > 0.001f) EnemyHorrorFX.PinFace(s.anim, s.head, at, lean);
            if (look > 0.001f) EnemyHorrorFX.LookStraight(s.anim, s.head, eye, 9f + 4f * Mathf.Sin(Time.time * 0.8f), look);
            if (lean > 0.001f) EnemyHorrorFX.PinFace(s.anim, s.head, at, lean);
            if (hand > 0.001f)
            {
                // the palm comes from above and goes down over the eyes
                Vector3 wrist = eye + ahead * Mathf.Lerp(0.27f, 0.125f, sweep) + up * Mathf.Lerp(0.06f, -0.12f, sweep) + s.cam.right * -0.035f;
                JokerArms.Reach(s.anim, false, wrist, (up - ahead * 0.12f).normalized, -ahead, (s.anim.transform.right * 0.8f - Vector3.up * 0.7f).normalized, hand);
                for (int f = 1; f < 5; f++) JokerArms.Finger(s.anim, false, f, Mathf.Lerp(20f, 7f, sweep), (f - 2.5f) * 5f, hand);
            }
            Vector3 toMe = Vector3.ProjectOnPlane(eye - s.head.position, Vector3.up).normalized;
            s.key.transform.position = Vector3.Lerp(s.head.position + toMe * 0.38f + Vector3.up * 0.16f + side * 0.34f, eye + Vector3.up * 0.05f + side * 0.30f, 0.45f * lean);
        };

        // ---- the legs give way: first the knees, then the back of the head on the tiles
        Anim(s.anim, "Male Standing Pose", 0.35f);
        s.anim.speed = 1f;
        PlayerFeel.Sound(ProcAudio.Gasp, 0.8f);
        Vector3 knees = Vector3.Lerp(c0, new Vector3(floorCam.x, s.floorY + 0.92f, floorCam.z), 0.8f);
        const float down = 1.15f; bool knelt = false;
        for (float t = 0f; t < down; t += Time.deltaTime)
        {
            float k = t / down, a = E(0f, 0.5f, k), b = Mathf.Pow(Mathf.InverseLerp(0.42f, 1f, k), 2f);
            s.Place(Vector3.Lerp(p0, stand, E(0f, 1f, k)), Quaternion.Slerp(rot0, face, E(0f, 0.5f, k)));
            s.cam.position = Vector3.Lerp(Vector3.Lerp(c0, knees, a), floorCam, b);
            Quaternion sink = Look(s.cam.position, s.Face - Vector3.up * 0.35f, -7f), lie = Look(floorCam, s.Face, 8f);
            s.cam.rotation = Quaternion.Slerp(Quaternion.Slerp(q0, sink, a), lie, E(0.45f, 1f, k));
            look = E(0.3f, 1f, k);
            if (!knelt && k > 0.46f) { knelt = true; PlayerFeel.Sound(ProcAudio.Thud, 0.45f); PlayerFeel.Shake(0.3f); }
            PlayerFeel.Eyes = 0.35f * E(0.75f, 1f, k);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(0.7f);

        // ---- he squats down, he looks at me like at a toy that is broken
        Anim(s.anim, "Squat", 0.9f);
        AudioClip line = s.voice != null ? s.voice.Named("Joker_Kill_02") : null;
        float talk = line != null ? line.length : 2.8f;
        const float speaks = 1.0f;
        bool spoke = false;
        float hush = speaks + talk * 0.62f, whole = hush + 1.95f;
        float beat = 0f;
        for (float t = 0f; t < whole; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            s.Place(stand, face);
            if (!spoke && t >= speaks) { spoke = true; if (line != null) s.voice.Speak(line); }
            lean = E(0.25f, 1.5f, t);
            breath = Mathf.Sin(t * 1.9f) * 0.008f;
            hand = E(hush - 0.35f, hush + 0.75f, t);
            sweep = E(hush + 0.55f, hush + 1.55f, t);
            // I blink, I cannot keep them open; then his hand does it
            float open = Mathf.Lerp(0.35f, 0.06f, E(0f, 0.6f, t)) + 0.5f * Mathf.Max(0f, 1f - Mathf.Abs(t - speaks - 0.7f) / 0.16f);
            PlayerFeel.Eyes = Mathf.Max(Mathf.Clamp01(open), E(hush + 0.75f, hush + 1.6f, t));
            beat -= dt;
            if (beat <= 0f) { beat = Mathf.Lerp(0.75f, 1.6f, t / whole); PlayerFeel.Sound(ProcAudio.Heart, Mathf.Lerp(0.85f, 0.35f, t / whole)); }
            if (s.face != null) s.face.grin = 0.15f + 0.6f * E(speaks + 0.6f, speaks + 1.8f, t);
            s.key.intensity = Mathf.Lerp(0.55f, 0.95f, lean);
            s.cam.position = floorCam + Vector3.up * Mathf.Sin(t * 3.1f) * 0.006f;
            s.cam.rotation = Quaternion.Slerp(s.cam.rotation, Look(floorCam, s.Face, Mathf.Lerp(8f, 3f, E(0f, 2f, t))), 1f - Mathf.Exp(-5f * dt));
            s.camera.fieldOfView = Mathf.Lerp(s.fov, s.fov * 0.86f, E(0.2f, hush, t));
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        if (s.face != null) s.face.grin = -1f;
        if (feet != null) feet.hold = false;
        Object.Destroy(rig.gameObject);
        PlayerFeel.Sound(ProcAudio.Heart, 0.3f);              // one more. And then no more
        yield return new WaitForSeconds(0.9f);
    }

    private static AudioSource Loop(AudioClip clip, float volume)
    {
        if (clip == null) return null;
        AudioSource a = new GameObject("DeathSceneSound").AddComponent<AudioSource>();
        a.clip = clip; a.loop = true; a.volume = volume; a.spatialBlend = 0f; a.priority = 15;
        a.Play();
        return a;
    }

    // ------------------------------------------------------------------ traps
    private static IEnumerator Electric(Camera camera)
    {
        Transform cam = camera.transform;
        Vector3 p0 = cam.localPosition; Quaternion r0 = cam.localRotation;
        PlayerFeel.Electrocute(1.5f);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            PlayerFeel.Shake(1f);
            float jerk = Mathf.PerlinNoise(t * 16f, 3f) - 0.5f;
            cam.localPosition = p0 + Vector3.down * 0.35f * Mathf.SmoothStep(0f, 1f, t / 1.5f);
            cam.localRotation = r0 * Quaternion.Euler(-14f * (t / 1.5f) + jerk * 12f, jerk * 10f, jerk * 16f);   // the neck arches back
            yield return null;
        }
        yield return Collapse(camera, 0.4f);
    }

    private static IEnumerator Gas(Camera camera)
    {
        Transform cam = camera.transform;
        Vector3 p0 = cam.localPosition; Quaternion r0 = cam.localRotation;
        PlayerFeel.SetGas(1f);
        PlayerFeel.Sound(ProcAudio.Gasp);
        Vector3 knees = new Vector3(p0.x, Mathf.Min(p0.y, 0.1f), p0.z);
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);       // drops to his knees, then fights to stay up
            cam.localPosition = Vector3.Lerp(p0, knees, k) + Vector3.up * Mathf.Sin(t * 3.2f) * 0.03f * k;
            cam.localRotation = Quaternion.Slerp(r0, Quaternion.Euler(28f, 0f, Mathf.Sin(t * 1.7f) * 14f), k);
            PlayerFeel.Eyes = Mathf.Clamp01((0.15f + 0.45f * (t / 2.6f) + 0.35f * Mathf.Max(0f, Mathf.Sin(t * 2.6f))) * k);   // heavy eyelids
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Gasp, 0.6f);
        yield return Collapse(camera, 0.7f);
    }

    /// <summary>The legs give way: sideways to the floor, the head bounces once, the eyes close.</summary>
    private static IEnumerator Collapse(Camera camera, float fall)
    {
        Transform cam = camera.transform;
        Vector3 p0 = cam.localPosition; Quaternion r0 = cam.localRotation;
        float eyes0 = PlayerFeel.Eyes;
        PlayerController pc = camera.GetComponentInParent<PlayerController>();
        Vector3 down = new Vector3(0f, -0.8f, 0.35f);      // just above the floor (the player's pivot is 1 m up)
        if (pc != null && cam.parent != null)
            down.y = cam.parent.InverseTransformPoint(new Vector3(pc.transform.position.x, FloorUnder(pc.transform) + 0.2f, pc.transform.position.z)).y;
        if (pc != null) pc.SetBodyVisible(false);          // the camera is on the floor: never look through his own chest
        Quaternion lie = Quaternion.Euler(-10f, 0f, 75f);
        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            float k = t / fall; k *= k;
            cam.localPosition = Vector3.Lerp(p0, down, k);
            cam.localRotation = Quaternion.Slerp(r0, lie, k);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud);
        PlayerFeel.Shake(0.8f);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            float bounce = Mathf.Abs(Mathf.Sin(t * 11f)) * 0.07f * Mathf.Exp(-t * 7f);
            cam.localPosition = down + Vector3.up * bounce;
            cam.localRotation = lie * Quaternion.Euler(0f, 0f, bounce * 60f);
            PlayerFeel.Eyes = Mathf.Max(Mathf.Lerp(eyes0, 0.1f, t / 0.3f), Mathf.InverseLerp(0.3f, 1.5f, t));
            yield return null;
        }
        PlayerFeel.Eyes = 1f;
        yield return HeCame(camera, pc);
    }

    /// <summary>
    /// "You do not get to die without him." The eyes open once more: he stands over the player. Then it is dark.
    /// (A double of him. When the real one is near or there is no room, nothing is shown.)
    /// </summary>
    private static IEnumerator HeCame(Camera camera, PlayerController pc)
    {
        Transform cam = camera.transform;
        EnemyAI enemy = Object.FindAnyObjectByType<EnemyAI>(FindObjectsInactive.Include);
        if (enemy == null || pc == null || (enemy.isActiveAndEnabled && Vector3.Distance(enemy.transform.position, cam.position) < 9f)) yield break;
        float floor = FloorUnder(pc.transform);
        Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, at = Vector3.zero; bool room = false;
        foreach (float turn in new[] { 0f, 14f, -14f })
            foreach (float d in new[] { 1.5f, 1.2f, 0.95f })
            {
                if (room) break;
                at = new Vector3(cam.position.x, floor, cam.position.z) + Quaternion.Euler(0f, turn, 0f) * f * d;
                if (!NavMesh.SamplePosition(at, out NavMeshHit h, 0.5f, NavMesh.AllAreas) || Vector3.ProjectOnPlane(h.position - at, Vector3.up).magnitude > 0.2f) continue;
                room = true;
                foreach (RaycastHit x in Physics.SphereCastAll(at + Vector3.up * 0.35f, 0.16f, Vector3.up, 1.3f, ~0, QueryTriggerInteraction.Ignore)) if (!x.transform.IsChildOf(pc.transform)) room = false;
                if (room && Physics.Linecast(cam.position, at + Vector3.up * 0.5f, out RaycastHit w, ~0, QueryTriggerInteraction.Ignore) && !w.transform.IsChildOf(pc.transform)) room = false;
            }
        JokerPhantom j = room ? JokerPhantom.Create(null) : null;
        if (j == null) yield break;
        j.Stand(at, cam.position);
        j.Pose("Male Standing Pose", 0f, 0.4f);
        Light key = new GameObject("KillLight").AddComponent<Light>();
        key.type = LightType.Point; key.range = 3.8f; key.intensity = 1.3f; key.color = new Color(1f, 0.93f, 0.84f); key.shadows = LightShadows.None;
        key.transform.position = cam.position + f * 0.45f + Vector3.up * 1.2f;
        AudioClip step = Resources.Load<AudioClip>("HorrorAudio/TLC_Scare_Singing");
        // dark. He comes nearer, humming
        AudioSource hum = step != null ? new GameObject("He comes").AddComponent<AudioSource>() : null;
        if (hum != null) { hum.clip = step; hum.spatialBlend = 0f; hum.volume = 0f; hum.Play(); }
        for (float t = 0f; t < 1.3f; t += Time.deltaTime) { if (hum != null) hum.volume = 0.5f * t / 1.3f; yield return null; }
        for (float t = 0f; t < 0.7f; t += Time.deltaTime) { PlayerFeel.Eyes = Mathf.Lerp(1f, 0.3f, Mathf.SmoothStep(0f, 1f, t / 0.7f)); if (hum != null) hum.volume = 0.5f * (1f - t / 0.7f); yield return null; }
        float say = 1.6f;
        AudioClip line = enemy.Voice != null ? enemy.Voice.Named("Joker_Life_2") : null;
        if (line != null) { PlayerFeel.Sound(line, 1f); Subtitles.ForClip(line); say = Mathf.Min(3.2f, line.length); JokerFace face = j.GetComponent<JokerFace>(); if (face != null) { face.moody = true; face.grin = 1f; } }
        Quaternion lie = cam.localRotation;
        for (float t = 0f; t < say; t += Time.deltaTime)
        {
            cam.localRotation = Quaternion.Slerp(lie, Quaternion.Euler(-9f, 0f, 0f) * lie, Mathf.SmoothStep(0f, 1f, t / say));        // the eyes go up to his face
            PlayerFeel.Eyes = 0.3f + 0.16f * Mathf.Max(0f, Mathf.Sin(t * 3.1f));
            yield return null;
        }
        for (float t = 0f; t < 0.6f; t += Time.deltaTime) { PlayerFeel.Eyes = Mathf.Lerp(0.3f, 1f, t / 0.6f); yield return null; }
        PlayerFeel.Eyes = 1f;
        if (hum != null) Object.Destroy(hum.gameObject);
        Object.Destroy(key.gameObject); Object.Destroy(j.gameObject);
    }

    // ------------------------------------------------------------------ helpers
    private static void Anim(Animator a, string state, float fade)
    {
        if (a == null || a.runtimeAnimatorController == null || !a.isActiveAndEnabled) return;
        a.SetFloat("Speed", 0f);
        if (a.HasState(0, Animator.StringToHash(state))) a.CrossFadeInFixedTime(state, fade, 0);
        else Debug.LogWarning("DeathScenes: the clown has no animation state '" + state + "'");
    }

    private static Quaternion Look(Vector3 from, Vector3 at, float roll)
    {
        Vector3 d = at - from;
        return Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward) * Quaternion.Euler(0f, 0f, roll);
    }

    private static float FloorUnder(Transform player)
    {
        float best = player.position.y - 1f, bestD = 99f;
        foreach (RaycastHit h in Physics.RaycastAll(player.position + Vector3.up * 0.3f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(player) || h.transform.GetComponentInParent<EnemyAI>() != null || h.distance >= bestD) continue;
            best = h.point.y; bestD = h.distance;
        }
        return best;
    }
}
