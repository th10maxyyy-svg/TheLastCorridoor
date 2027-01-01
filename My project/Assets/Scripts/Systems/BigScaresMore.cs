using System.Collections;
using UnityEngine;

/// <summary>The second half of the big scares (see BigScares): his hands, the ceiling, the door, the ball, the lie on the screen.</summary>
public partial class BigScares
{
    // ------------------------------------------------------------------ tools for his arms
    private static Transform Bone(JokerPhantom j, HumanBodyBones b) => j.Body.GetBoneTransform(b);

    private static void Arm(JokerPhantom j, bool left, Vector3 wrist, Vector3 fingers, Vector3 palm, Vector3 elbow, float weight = 1f) { JokerArms.Reach(j.Body, left, wrist, fingers, palm, elbow, weight); }
    private static void Fingers(JokerPhantom j, bool left, float bend) { for (int f = 1; f < 5; f++) JokerArms.Finger(j.Body, left, f, bend, (f - 2.4f) * 3f); }

    // ------------------------------------------------------------------ LIFT
    private Transform cabin;
    private float liftGaze;
    private int liftFrame;

    /// <summary>The player looks at the dead lift (called every frame by BrokenElevator). After a moment somebody looks back.</summary>
    public static void LooksIntoLift(Transform lift)
    {
        if (Playing || lift == null || Mathf.Abs(lift.position.y) > 1f) return;                 // only the one whose doors stand open
        BigScares b = FindAnyObjectByType<BigScares>();
        if (b == null || !b.awake) return;
        if (Time.frameCount - b.liftFrame > 12) b.liftGaze = 0f;
        b.liftFrame = Time.frameCount;
        b.liftGaze += Time.deltaTime;
        if (b.liftGaze < 0.5f || Time.time - LastEnd < 20f || !b.Left(Kind.Lift) || !b.Calm()) return;
        b.cabin = lift;
        b.Run(Kind.Lift, null);
    }

    /// <summary>The light in the cabin dies. When it is back somebody stands in the corner, his face to the wall. Dark again - and an eye is at the gap.</summary>
    private IEnumerator Lift()
    {
        happened = false;
        if (cabin == null) foreach (BrokenElevator e in FindObjectsByType<BrokenElevator>(FindObjectsSortMode.None)) if (Mathf.Abs(e.transform.position.y) < 1f) cabin = e.transform;
        if (cabin == null) yield break;
        Transform eye = Camera.main.transform;
        Vector3 inn = cabin.forward, side = cabin.right, lampAt = cabin.position + Vector3.up * 1.94f;
        Vector3 gap = cabin.position + side * 0.27f - inn * 1.70f;                               // between the two wings
        float ground = pc.transform.position.y - 1.0f;
        if (Physics.Raycast(gap - inn * 0.5f + Vector3.up, Vector3.down, out RaycastHit h, 2.5f, 1, QueryTriggerInteraction.Ignore)) ground = h.point.y;
        if (Vector3.Dot(eye.position - gap, inn) > -0.3f) yield break;
        happened = true;
        AudioClip bulb = Resources.Load<AudioClip>("HorrorAudio/TLC_Scare_Bulb");
        // --- the light
        PlayerFeel.SetTerror(0.35f);
        for (int i = 0; i < 3; i++) { Cabin(lampAt, false); yield return new WaitForSeconds(Random.Range(0.05f, 0.12f)); Cabin(lampAt, true); yield return new WaitForSeconds(Random.Range(0.06f, 0.2f)); }
        Cabin(lampAt, false);
        if (bulb != null) PlayAt(bulb, lampAt, 0.5f, 2f);
        yield return new WaitForSeconds(1.0f);
        // --- somebody is in there, with his back to the door
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null) yield break;
        Vector3 line = Flat(gap - eye.position).normalized, deep = gap + line * 1.75f;
        Vector3 local = new Vector3(Mathf.Clamp(Vector3.Dot(deep - cabin.position, side), -0.70f, 0.75f), 0f, Mathf.Clamp(Vector3.Dot(deep - cabin.position, inn), -0.6f, 0.75f));
        deep = cabin.position + side * local.x + inn * local.z; deep.y = ground;
        if (j.Feet != null) j.Feet.hold = true;
        if (j.Glow != null) j.Glow.intensity = 0f;
        j.Pose("Male Standing Pose", 0f, 0f);
        j.Stand(deep, deep + line);
        Say("Joker_Whistle_01", deep + Vector3.up * 1.6f, 0.55f);
        Cabin(lampAt, true);
        for (float t = 0f; t < 1.5f && Near(gap, 4.5f); t += Time.deltaTime) yield return null;
        Cabin(lampAt, false);
        if (bulb != null) PlayAt(bulb, lampAt, 0.4f, 2f);
        PlayerFeel.SetTerror(0.7f);
        float grip = 0f, tilt = 0f, push = 0f;
        Transform head = Bone(j, HumanBodyBones.Head);
        j.Own = () =>
        {
            Vector3 face = gap + inn * (0.13f - push) + Vector3.up * (Mathf.Clamp(eye.position.y - ground, 1.45f, 1.66f));
            Vector3 stand = gap + inn * (0.42f - push * 0.6f) + side * 0.02f; stand.y = ground;
            j.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(Flat(eye.position - stand).normalized));
            EnemyHorrorFX.LookStraight(j.Body, head, eye.position, tilt, 1f);
            // the fingers of one hand come round the edge of the door
            Vector3 edge = gap - side * 0.20f - inn * 0.03f + Vector3.up * 1.28f;
            Arm(j, false, edge + inn * 0.10f - Vector3.up * 0.06f, (-inn + Vector3.up * 0.35f).normalized, -side, (side * -0.5f - Vector3.up).normalized, grip);
            Fingers(j, false, 26f * grip);
            if (j.Glow != null && head != null)
            {
                j.Glow.range = 1.3f; j.Glow.color = new Color(1f, 0.80f, 0.62f); j.Glow.intensity = HorrorLights.Dark ? 0f : 0.62f;
                j.Glow.transform.position = head.position - inn * 0.34f - Vector3.up * 0.20f + side * 0.10f;
            }
        };
        yield return new WaitForSeconds(0.85f);
        // --- at the gap
        grip = 1f;
        Cabin(lampAt, true);
        PlayerFeel.Sound(Stab(), 0.75f);
        PlayerFeel.Shake(0.45f);
        PlayerFeel.Gasp();
        yield return new WaitForSeconds(0.35f);
        Say("Joker_Hide_02", j.Head, 0.95f);
        for (float t = 0f; t < 2.1f && Near(gap, 4.5f); t += Time.deltaTime) { tilt = Mathf.Lerp(0f, 19f, Mathf.SmoothStep(0f, 1f, t / 1.7f)); push = 0.05f * Mathf.SmoothStep(0f, 1f, t / 1.5f); yield return null; }
        // --- gone
        Cabin(lampAt, false);
        if (poundingClips != null && poundingClips.Length > 0) PlayAt(poundingClips[0], gap + Vector3.up, 1f, 3f);
        PlayerFeel.Shake(0.5f);
        j.Own = null;
        Destroy(j.gameObject);
        yield return new WaitForSeconds(0.9f);
        Cabin(lampAt, true);
        Say("Joker_Chuckle_02", lampAt + Vector3.up * 1.5f, 0.6f);
        yield return new WaitForSeconds(0.6f);
    }
    private MaterialPropertyBlock dead;
    private void Cabin(Vector3 lampAt, bool on)
    {
        if (on) HorrorLights.On(); else HorrorLights.Off(lampAt, 2.3f, false);
        // the tube itself
        foreach (MeshRenderer r in cabin.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.StartsWith("Neon")) continue;
            if (dead == null) { dead = new MaterialPropertyBlock(); dead.SetColor("_EmissionColor", Color.black); dead.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f)); }
            r.SetPropertyBlock(on ? null : dead);
        }
    }
    private bool Near(Vector3 p, float metres) => Vector3.Distance(Flat(pc.transform.position), Flat(p)) < metres && !pc.isCinematicPlaying && !pc.isDead;

    // ------------------------------------------------------------------ HANDS
    private readonly System.Collections.Generic.List<Material> own = new System.Collections.Generic.List<Material>();
    private IEnumerator Hands()
    {
        happened = false;
        foreach (Material m in own) if (m != null) Destroy(m);
        own.Clear();
        yield return new WaitForSeconds(Random.Range(0.5f, 1.4f));
        if (!Calm()) yield break;
        Transform eye = Camera.main.transform;
        Vector3 f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (!Floor(pc.transform.position - f * 0.6f, Vector3.zero, out Vector3 at)) yield break;
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null || j.Body == null) yield break;
        happened = true;
        bool again = SaveManager.instance != null && SaveManager.instance.HasFlag(Flag(Kind.Hands, 1));
        if (j.Feet != null) j.Feet.hold = true;
        j.Pose("Male Standing Pose", 0f, 0f);
        float closed = 0f, open = 0f;
        float floor = at.y;
        // dead skin, no rubber: so near to the eye his hands must not shine
        foreach (Renderer r in j.GetComponentsInChildren<Renderer>()) foreach (Material m in r.materials) { own.Add(m); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f); }
        j.Own = () =>
        {
            // he stands behind the player, wherever the player turns
            Vector3 g = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            Vector3 p = eye.position - g * 0.42f; p.y = floor + (eye.position.y - floor - 1.62f);
            j.transform.SetPositionAndRotation(p, Quaternion.LookRotation(g));
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0; float s = left ? -1f : 1f;
                float tremble = (Mathf.PerlinNoise(Time.time * 7f, i * 9f) - 0.5f) * 0.006f;
                // from the sides over the temples to the eyes; the fingers lie across the nose
                Vector3 cover = eye.position + eye.forward * (0.125f + 0.022f * i) + eye.right * s * (0.150f + 0.05f * open + tremble) - eye.up * (0.085f + 0.05f * open);
                Vector3 away = eye.position - eye.forward * 0.10f + eye.right * s * 0.42f - eye.up * 0.22f;
                Vector3 mid = eye.position + eye.forward * 0.13f + eye.right * s * 0.34f - eye.up * 0.10f;
                float k = closed;
                Vector3 w = Vector3.Lerp(Vector3.Lerp(away, mid, k), Vector3.Lerp(mid, cover, k), k);
                Arm(j, left, w, (-eye.right * s * (1f - 0.45f * open) + eye.up * (0.62f + 0.5f * open)).normalized, -eye.forward, (-eye.up + eye.right * s).normalized);
                Fingers(j, left, 2f + 5f * closed);
            }
            if (j.Glow != null) { j.Glow.transform.position = eye.position + eye.up * 0.20f + eye.right * 0.12f - eye.forward * 0.05f; j.Glow.range = 1.1f; j.Glow.color = new Color(1f, 0.86f, 0.76f); j.Glow.intensity = 0.75f * closed; }
        };
        // --- suddenly it is dark
        PlayerFeel.SetTerror(0.9f);
        pc.SlowFor(0.12f, 3.6f);
        for (float t = 0f; t < 0.24f; t += Time.deltaTime) { closed = Mathf.SmoothStep(0f, 1f, t / 0.24f); yield return null; }
        closed = 1f;
        PlayerFeel.Sound(ProcAudio.Thud, 0.35f);
        PlayerFeel.Gasp();
        PlayerFeel.Shake(0.6f);
        if (breath != null) PlayAt(breath, eye.position - eye.right * 0.25f - eye.forward * 0.1f, 0.9f, 1.5f);
        yield return new WaitForSeconds(0.55f);
        Say("Joker_Hide_03", eye.position + eye.right * 0.25f - eye.forward * 0.12f, 1f);         // "Shhh... don't move."
        for (float t = 0f; t < 2.3f; t += Time.deltaTime)
        {
            // the fingers open a crack - nothing to see - and close again
            open = 0.75f * Mathf.Clamp01(Mathf.Sin((t - 1.0f) * 2.6f)) * (t > 1.0f ? 1f : 0f);
            if (pc.isCinematicPlaying || pc.isDead || pc.isHidden) break;
            yield return null;
        }
        if (again && !pc.isCinematicPlaying && !pc.isDead)
        {
            // the second time: the hands go away - and there he is
            PlayerFeel.Blackout = 1f;
            yield return new WaitForSeconds(0.12f);
            j.Own = null;
            f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (Floor(pc.transform.position + f * 1.1f, eye.position, out at))
            {
                if (j.Feet != null) j.Feet.hold = false;
                if (j.Glow != null) { j.Glow.range = 2.4f; j.Glow.color = new Color(0.86f, 0.92f, 0.95f); }
                j.Stand(at, eye.position);
                yield return null;
                PlayerFeel.Blackout = 0f;
                yield return InTheFace(j, "Joker_Scare_01");
                yield break;
            }
            PlayerFeel.Blackout = 0f;
            Destroy(j.gameObject);
            yield break;
        }
        // the hands slip away. Nobody is there
        for (float t = 0f; t < 0.7f; t += Time.deltaTime) { closed = 1f - Mathf.SmoothStep(0f, 1f, t / 0.7f); open = t / 0.7f; yield return null; }
        Destroy(j.gameObject);
        PlayerFeel.SetTerror(0.5f);
        yield return new WaitForSeconds(1.3f);
        Say("Joker_Chuckle_01", eye.position - eye.forward * 6f, 0.8f);
        yield return new WaitForSeconds(1.5f);
    }

    // ------------------------------------------------------------------ CEILING
    private IEnumerator Ceiling()
    {
        happened = false;
        Transform eye = Camera.main.transform;
        Vector3 f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (!Roof(eye.position + f * 0.7f, out _)) yield break;
        happened = true;
        // something moves above the lamps
        AudioClip creak = Resources.Load<AudioClip>("HorrorAudio/TLC_Scare_DoorCreak");
        if (creak != null) PlayAt(creak, eye.position + Vector3.up * 1.6f + f * 1.2f, 0.55f, 2f);
        PlayerFeel.SetTerror(0.45f);
        yield return new WaitForSeconds(1.7f);
        yield return HorrorLights.Fail(pc.transform, 15f, null, 3, 0.1f);
        HorrorLights.Off(pc.transform.position, 15f, true);
        PlayerFeel.Blackout = 0.8f;
        yield return new WaitForSeconds(1.1f);
        f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        JokerPhantom j = !pc.isCinematicPlaying && !pc.isHidden && Roof(eye.position + f * 0.7f, out _) ? JokerPhantom.Create(null) : null;
        if (j == null || j.Body == null) { PlayerFeel.Blackout = 0f; HorrorLights.On(); yield break; }
        if (j.Feet != null) j.Feet.hold = true;
        j.Pose("Male Standing Pose", 0f, 0f);
        JokerFace face = j.GetComponent<JokerFace>();
        if (face != null) { face.moody = true; face.grin = 1f; }
        Transform head = Bone(j, HumanBodyBones.Head);
        float drop = 0.16f, near = 0.56f, sway = 0f;
        j.Own = () =>
        {
            Vector3 g = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            Vector3 to = eye.position + g * near + Vector3.up * drop + Vector3.Cross(Vector3.up, g) * Mathf.Sin(Time.time * 1.3f) * 0.03f * sway;
            // head down: his feet are somewhere up in the dark
            j.transform.rotation = Quaternion.LookRotation(-g) * Quaternion.Euler(0f, 0f, 180f);
            j.transform.position += to - head.position;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Transform u = Bone(j, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Vector3 hang = u.position - Vector3.up * 0.56f + g * 0.10f + Vector3.Cross(Vector3.up, g) * Mathf.Sin(Time.time * 1.7f + i) * 0.03f;
                Arm(j, left, hang, -Vector3.up, Vector3.Cross(Vector3.up, g) * (left ? -1f : 1f), -g);
            }
            EnemyHorrorFX.FaceToFace(j.Body, head, to, eye.position, 180f);
            if (j.Glow != null)
            {
                j.Glow.range = 2.4f;
                j.Glow.transform.position = eye.position + g * 0.12f + Vector3.up * 0.22f + Vector3.Cross(Vector3.up, g) * 0.16f;
                j.Glow.intensity = PlayerFeel.IsBlackout ? 0f : 0.7f;
            }
        };
        yield return null;
        PlayerFeel.Blackout = 0f;
        HorrorLights.On();
        PlayerFeel.Sound(Stab(), 1f);
        PlayerFeel.Shake(0.9f);
        PlayerFeel.Gasp();
        PlayerFeel.SetTerror(1f);
        pc.SlowFor(0.2f, 1.6f);
        Say("Joker_Toy_02", head.position, 1f);                                                    // "Boo."
        for (float t = 0f; t < 1.35f; t += Time.deltaTime)
        {
            drop = Mathf.Lerp(0.16f, 0.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.35f), 3f));
            near = Mathf.Lerp(0.56f, 0.43f, t / 1.35f); sway = Mathf.Clamp01(t);
            if (face != null) face.forced = t > 0.9f ? 1f : -1f;
            yield return null;
        }
        // he is pulled up again
        for (float t = 0f; t < 0.22f; t += Time.deltaTime) { drop = 14f * t * t / 0.22f; yield return null; }
        yield return HorrorLights.Fail(pc.transform, 15f, () => Destroy(j.gameObject), 1, 0.3f);
        yield return new WaitForSeconds(1.2f);
        Say("Joker_Chuckle_03", eye.position + Vector3.up * 1.8f, 0.8f);
        yield return new WaitForSeconds(1f);
    }

    /// <summary>There is a ceiling above, and room for him under it.</summary>
    private static bool Roof(Vector3 at, out float height)
    {
        height = 0f;
        if (Physics.CheckSphere(at, 0.22f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            foreach (Collider c in Physics.OverlapSphere(at, 0.22f, ~0, QueryTriggerInteraction.Ignore)) if (c.GetComponentInParent<PlayerController>() == null) return false;
        if (!Physics.SphereCast(at, 0.15f, Vector3.up, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore)) return false;
        height = h.distance;
        return height > 0.9f && height < 5.5f;
    }

    // ------------------------------------------------------------------ CLOSER
    /// <summary>
    /// The lamps go out again and again. Whenever they burn he stands nearer, caught in the middle of a step like on a photograph.
    /// Then nobody is there. And then he is.
    /// </summary>
    private IEnumerator Closer()
    {
        happened = false;
        Transform eye = Camera.main.transform;
        Vector3 f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized, me = pc.transform.position, side = Vector3.Cross(Vector3.up, f);
        float[] far = { 9f, 5.6f, 2.7f }; float[] aside = { 0.25f, -0.45f, 0.1f };
        Vector3[] at = new Vector3[3];
        for (int i = 0; i < 3; i++)
        {
            bool ok = false;
            for (float k = 1f; k > 0.79f && !ok; k -= 0.1f) ok = Floor(me + f * far[i] * k + side * aside[i], eye.position, out at[i]);
            if (!ok) yield break;
        }
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null || j.Body == null) yield break;
        happened = true;
        j.transform.position = at[0] - Vector3.up * 30f;
        string[] pose = { "Male Standing Pose", "Creep Walk", "Leap" }; float[] when = { 0.3f, 0.42f, 0.38f }, hold = { 1.15f, 0.8f, 0.5f };
        // one cold lamp for the picture, from where the player stands
        Light shot = new GameObject("Stage Light").AddComponent<Light>();
        shot.type = LightType.Spot; shot.spotAngle = 42f; shot.innerSpotAngle = 8f; shot.range = 16f; shot.color = new Color(0.93f, 0.98f, 0.92f); shot.shadows = LightShadows.None; shot.enabled = false;
        PlayerFeel.SetTerror(0.35f);
        pc.SlowFor(0.35f, 4.2f);
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            yield return HorrorLights.Fail(pc.transform, 16f, () =>
            {
                j.Stand(at[n], eye.position);
                j.Body.speed = 1f; j.Body.Play(pose[n], 0, when[n]); j.Body.Update(0f); j.Body.speed = 0f;
                if (j.Feet != null) j.Feet.Fresh();
                j.FaceTo(eye.position, 1000f);
            }, i == 0 ? 3 : 1, i == 0 ? 0.35f : 0.28f);
            Vector3 from = eye.position - Vector3.up * 0.35f + side * 0.35f;       // (from below: the light of a stage)
            shot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at[i] + Vector3.up * 1.2f - from));
            shot.intensity = 9f + 2.2f * (at[i] - from).sqrMagnitude * 0.35f; shot.enabled = true;
            PlayerFeel.Sound(ProcAudio.Bones, 0.35f + i * 0.2f);
            if (i == 0) { PlayerFeel.Gasp(); pc.LookAt(() => j != null ? j.Head : eye.position + eye.forward, 1.0f, 3f); }
            PlayerFeel.Shake(0.15f + 0.2f * i); PlayerFeel.SetTerror(0.45f + 0.2f * i);
            yield return new WaitForSeconds(hold[i]);
            shot.enabled = false;
        }
        // nobody. Only the own heart
        yield return HorrorLights.Fail(pc.transform, 16f, () => { j.transform.position = at[0] - Vector3.up * 30f; j.Body.speed = 1f; }, 1, 0.5f);
        PlayerFeel.SetTerror(0.5f);
        yield return new WaitForSeconds(2.3f);
        f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
        if (!pc.isHidden && !pc.isCinematicPlaying && Floor(me = pc.transform.position + f * 1.35f, eye.position, out Vector3 last))
        {
            j.Stand(last, eye.position);
            yield return InTheFace(j, "Joker_Scare_02");
        }
        else
        {
            Say("Joker_Chuckle_02", eye.position - eye.forward * 0.7f, 1f);
            PlayerFeel.Gasp();
        }
        if (j != null) Destroy(j.gameObject);
        Destroy(shot.gameObject);
    }

    // ------------------------------------------------------------------ DOOR SLAM
    private IEnumerator DoorSlam(DoorController door)
    {
        happened = false;
        if (door == null) yield break;
        Transform eye = Camera.main.transform;
        Collider dc = door.GetComponentInChildren<Collider>();
        if (dc == null) yield break;
        Vector3 mid = dc.bounds.center, through = Vector3.ProjectOnPlane(mid - pc.transform.position, Vector3.up);
        if (through.magnitude > 3.2f || through.magnitude < 0.2f) yield break;
        Vector3 n = Mathf.Abs(Vector3.Dot(door.transform.forward, through.normalized)) > Mathf.Abs(Vector3.Dot(door.transform.right, through.normalized)) ? door.transform.forward : door.transform.right;
        n = Vector3.ProjectOnPlane(n, Vector3.up).normalized * Mathf.Sign(Vector3.Dot(n, through));
        if (!Floor(new Vector3(mid.x, pc.transform.position.y, mid.z) + n * 1.12f, Vector3.zero, out Vector3 at)) yield break;
        JokerPhantom j = JokerPhantom.Create(null);
        if (j == null || j.Body == null) yield break;
        happened = true;
        HorrorLights.Off(at, 6f, false);
        j.Stand(at, eye.position);
        JokerFace face = j.GetComponent<JokerFace>();
        if (face != null) { face.moody = true; face.grin = 1f; }
        Transform head = Bone(j, HumanBodyBones.Head);
        float reach = 0f;
        j.Own = () =>
        {
            Vector3 d = Vector3.ProjectOnPlane(eye.position - j.transform.position, Vector3.up).normalized;
            EnemyHorrorFX.LookStraight(j.Body, head, eye.position, 14f);
            // his hand on the edge of the door
            Vector3 c = dc.bounds.center, side = Vector3.Cross(Vector3.up, d);
            bool left = Vector3.Dot(c - j.transform.position, side) < 0f;
            Arm(j, left, new Vector3(c.x, at.y + 1.25f, c.z) - n * Mathf.Sign(Vector3.Dot(n, d)) * 0.14f, Vector3.up, d, -Vector3.up, reach);
            if (j.Glow != null) { j.Glow.range = 1.5f; j.Glow.intensity = 0.75f; j.Glow.transform.position = head.position + d * 0.30f - Vector3.up * 0.18f + side * 0.12f; }
        };
        for (float t = 0f; t < 0.55f; t += Time.deltaTime) { reach = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.3f); j.FaceTo(eye.position, 1000f); yield return null; }
        Say("Joker_Chase_05", j.Head, 1f);                                                         // "WRONG WAY!"
        PlayerFeel.Sound(Stab(), 0.8f);
        PlayerFeel.Gasp();
        PlayerFeel.SetTerror(0.9f);
        yield return new WaitForSeconds(0.42f);
        door.SlamShut();
        yield return new WaitForSeconds(0.16f);
        PlayerFeel.Sound(ProcAudio.Thud, 1f);
        PlayerFeel.Shake(1f);
        AudioClip kick = Resources.Load<AudioClip>("HorrorAudio/TLC_DoorKick_01");
        if (kick != null) PlayAt(kick, mid, 1f, 3f);
        yield return new WaitForSeconds(0.5f);
        Destroy(j.gameObject);
        HorrorLights.On();
        PlayerFeel.SetTerror(0.4f);
        yield return new WaitForSeconds(0.7f);
        Say("Joker_Laugh_02", mid + n * 1.5f, 0.75f);
        yield return new WaitForSeconds(2.2f);
    }

    // ------------------------------------------------------------------ BALL
    private IEnumerator Ball()
    {
        happened = false;
        GameObject model = Resources.Load<GameObject>("JokerBall");
        if (model == null) yield break;
        Transform eye = Camera.main.transform;
        // a place ahead that he sees, with a free floor in between
        Vector3 f = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized, start = Vector3.zero; bool ok = false;
        for (int i = 0; i < 14 && !ok; i++)
        {
            Vector3 d = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * i * 2.2f, 0f) * f;
            float far = 10.5f - i * 0.25f;
            if (!Floor(pc.transform.position + d * far, eye.position, out start)) continue;
            Vector3 a = new Vector3(pc.transform.position.x, start.y + 0.2f, pc.transform.position.z) + d * 0.7f;
            ok = Mathf.Abs(start.y - (pc.transform.position.y - 1f)) < 0.35f && !Physics.SphereCast(a, 0.13f, d, out _, far - 0.9f, ~0, QueryTriggerInteraction.Ignore);
        }
        if (!ok) yield break;
        happened = true;
        const float r = 0.13f;
        GameObject ball = Instantiate(model, start + Vector3.up * (r + 0.9f), Random.rotation);
        HorrorLights.Off(start, 6.5f, false);
        Light gleam = new GameObject("Gleam").AddComponent<Light>();                             // a last bit of light goes with it
        gleam.type = LightType.Point; gleam.range = 1.9f; gleam.intensity = 0.30f; gleam.color = new Color(1f, 0.86f, 0.68f); gleam.shadows = LightShadows.None;
        PlayerFeel.SetTerror(0.35f);
        // it bounces out of the dark, then it rolls. Always towards him
        Vector3 at = start; float y = 0.9f, vy = 0f, speed = 3.4f;
        for (float t = 0f; t < 9f && ball != null; t += Time.deltaTime)
        {
            vy -= 9.8f * Time.deltaTime; y += vy * Time.deltaTime;
            if (y <= 0f) { y = 0f; if (vy < -0.7f) { PlayAt(ProcAudio.Thud, at, Mathf.Clamp01(-vy * 0.14f), 1.5f, 18f); vy = -vy * 0.55f; } else vy = 0f; }
            Vector3 to = Vector3.ProjectOnPlane(pc.transform.position - at, Vector3.up);
            float left = to.magnitude - 2.5f;                                                      // it stays lying where he can see it
            if (left < 0.03f) break;
            speed = Mathf.Min(speed, 0.35f + left * 0.95f);
            Vector3 go = to.normalized * Mathf.Min(left, speed * Time.deltaTime);
            at += go;
            ball.transform.position = new Vector3(at.x, start.y + r + y, at.z);
            gleam.transform.position = ball.transform.position + Vector3.up * 0.22f + Flat(eye.position - ball.transform.position).normalized * 0.55f;
            ball.transform.Rotate(Vector3.Cross(Vector3.up, go.normalized), go.magnitude / r * Mathf.Rad2Deg, Space.World);
            if (left < 0.12f) break;
            yield return null;
        }
        PlayerFeel.SetTerror(0.55f);
        yield return new WaitForSeconds(0.9f);
        Say("Joker_Chuckle_02", start + Vector3.up * 1.5f, 1f);
        yield return new WaitForSeconds(1.1f);
        // who has thrown it?
        JokerPhantom j = JokerPhantom.Create(null);
        if (j != null && j.Body != null)
        {
            j.Stand(start, eye.position);
            HorrorLights.On();
            j.Pose("Wave", 0f, 0.2f);
            Light spot = new GameObject("Ball Light").AddComponent<Light>();
            spot.type = LightType.Spot; spot.spotAngle = 52f; spot.range = 5f; spot.intensity = 11f; spot.color = new Color(1f, 0.86f, 0.62f); spot.shadows = LightShadows.None;
            spot.transform.SetPositionAndRotation(start + Vector3.up * 2.75f + (eye.position - start).normalized * 1.35f, Quaternion.LookRotation(Vector3.down + (start - eye.position).normalized * 0.62f));
            PlayerFeel.Sound(ProcAudio.Zap, 0.3f);
            PlayerFeel.Sound(Stab(), 0.45f);
            Say("Joker_Spotted_02", j.Head, 1f);                                                   // "Ohhh... hello, friend."
            for (float t = 0f; t < 4.2f; t += Time.deltaTime)
            {
                if (Vector3.Distance(Flat(pc.transform.position), Flat(start)) < 4.5f || pc.isCinematicPlaying || pc.isHidden) break;
                spot.intensity = Mathf.PerlinNoise(Time.time * 11f, 3f) < 0.2f ? 1.5f : 11f;
                yield return null;
            }
            yield return HorrorLights.Fail(pc.transform, 18f, () => { Destroy(j.gameObject); Destroy(spot.gameObject); }, 2, 0.35f);
        }
        else HorrorLights.On();
        Destroy(ball, 45f); Destroy(gleam.gameObject, 45f);
        yield return new WaitForSeconds(1f);
    }

    // ------------------------------------------------------------------ MESSAGE
    private static readonly string[] Lies = { "HE IS BEHIND YOU", "DON'T TURN AROUND", "HE CAN SEE YOU", "YOU WILL NEVER LEAVE" };
    private IEnumerator Message()
    {
        happened = true;
        int n = 0;
        while (n < Lies.Length - 1 && SaveManager.instance != null && SaveManager.instance.HasFlag(Flag(Kind.Message, n + 1))) n++;
        string text = Lies[n];
        const string noise = "#/%X&=+?\\";
        PlayerFeel.SetTerror(0.5f);
        PlayerFeel.Sound(ProcAudio.Zap, 0.25f);
        for (float t = 0f; t < 3.4f; t += 0.05f)
        {
            // letters fight for their place, then it stands there quite clearly, then it falls apart again
            float wild = t < 0.6f ? 1f - t / 0.6f : t > 2.8f ? (t - 2.8f) / 0.6f : 0f;
            char[] c = text.ToCharArray();
            for (int i = 0; i < c.Length; i++) if (c[i] != ' ' && Random.value < wild * 0.8f) c[i] = noise[Random.Range(0, noise.Length)];
            ObjectiveTracker.FalseText = new string(c);
            if (t < 0.65f && t + 0.05f >= 0.65f)
            {
                Transform eye = Camera.main.transform;
                if (breath != null) PlayAt(breath, eye.position - eye.forward * 0.7f, 0.9f, 1.6f);
                PlayerFeel.SetTerror(0.75f);
            }
            yield return new WaitForSeconds(0.05f);
        }
        ObjectiveTracker.FalseText = null;
    }
}
