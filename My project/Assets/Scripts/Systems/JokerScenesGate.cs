using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// THE MAIN GATE - the last scene of the game (started by EscapeCinematicManager, which then shows THE END).
///   1  I push the gate. A line of daylight. Then a long grey hand slams it shut beside my face. "No, no, NO..."
///   2  I turn my head: his face. "Nobody leaves... BEFORE THE END!" - he throws me back into the hall
///   3  he comes strolling, the gate behind him. "You stay here now. Forever..." - and the gate opens a crack
///   4  the morning breaks in. He burns, screams into my face, flees on all fours past me; the lamps die behind him
///   5  silence. I get up and walk into the light. A music box. One lamp, far away: he bows. The show is over
/// </summary>
public static partial class JokerScenes
{
    public static IEnumerator Gate(GateStage stage, EnemyAI who, PlayerController pc, System.Action<float> white)
    {
        if (stage == null || !Begin(who, pc)) yield break;
        stage.Use(true);
        Vector3 into = stage.transform.forward, right = stage.transform.right;      // 'right' = my LEFT while I face the gate
        float floor = stage.transform.position.y;
        float breath = 1f, shake = 0f, view = 62f, bobbing = 0f, walked = 0f;
        Vector3 camAt = stage.At(0.55f, 0f, 1.66f); Quaternion camRot = Quaternion.LookRotation(-into);

        // the lamps of the hall, the nearest first
        List<Light> lamps = new List<Light>(); List<float> power = new List<float>();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            Vector3 r = l.transform.position - stage.transform.position;
            float deep = Vector3.Dot(r, into);
            if (l.enabled && l.type == LightType.Point && l != key && l != moon && l != stage.fill && deep > 0.5f && deep < 20f && Mathf.Abs(Vector3.Dot(r, right)) < 6f) lamps.Add(l);
        }
        lamps.Sort((a, b) => Vector3.Dot(a.transform.position, into).CompareTo(Vector3.Dot(b.transform.position, into)));
        foreach (Light l in lamps) power.Add(l.intensity);
        void Hall(int i, float k) { if (i >= 0 && i < lamps.Count) lamps[i].intensity = power[i] * k; }

        System.Action eyes = () =>
        {
            float n = Time.time;
            Vector3 sway = new Vector3(Noise(n * 1.1f, 3f), Noise(n * 1.3f, 9f), 0f) * 0.008f + Vector3.up * Mathf.Sin(n * (1.5f + breath)) * 0.006f * breath;
            Vector3 rattle = new Vector3(Noise(n * 17f, 1f), Noise(n * 19f, 5f), Noise(n * 16f, 8f)) * 0.03f * shake;
            Vector3 steps = Vector3.up * -Mathf.Abs(Mathf.Sin(walked * 4.4f)) * 0.045f * bobbing + cam.right * Mathf.Sin(walked * 4.4f) * 0.02f * bobbing;
            cam.position = camAt + sway + rattle + steps;
            cam.rotation = camRot * Quaternion.Euler(Noise(n * 0.9f, 4f) * 0.7f + Noise(n * 21f, 2f) * 2.4f * shake, Noise(n * 0.8f, 6f) * 0.7f + Noise(n * 18f, 3f) * 2.4f * shake, Noise(n * 14f, 1f) * 2f * shake + Mathf.Sin(walked * 4.4f) * 1.1f * bobbing);
            camera.fieldOfView = view;
        };

        // ================================================================ 1. my hands on the gate
        Part = 11;
        anim.Play("Male Standing Pose", 0, 0f); anim.SetFloat("Speed", 0f);
        Place(stage.At(9f, 0f, 0f), -into);
        PlayerFeel.Eyes = 1f;
        body = PlayerDouble.Make(stage.At(0.68f, 0f, 0f), Quaternion.LookRotation(-into), "Strangled");
        if (body == null) { stage.Use(false); End(); yield break; }
        body.Anim.speed = 0f; body.headless = true; body.fear = 0.4f; body.mirror = null;
        PlayerDouble me = body;
        Vector3 pushL = stage.leafRight.InverseTransformPoint(stage.At(0.10f, 0.20f, 1.30f)), pushR = stage.leafLeft.InverseTransformPoint(stage.At(0.10f, -0.20f, 1.26f));
        float hands = 1f, slam = 0f; Vector3 palm = stage.At(0.085f, -0.21f, 1.72f);
        Transform hu = anim.GetBoneTransform(HumanBodyBones.RightUpperArm), hl = anim.GetBoneTransform(HumanBodyBones.RightLowerArm), hm = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        bool toFace = false; float come = 0f; Vector3 peek = Vector3.zero; float near = 0.44f, tilt = 0f; Vector3 beside = (-right * 0.90f + into * 0.44f).normalized;
        rig.late = () =>
        {
            if (hands > 0.01f)
                for (int i = 0; i < 2; i++)
                {
                    bool left = i == 0;
                    Transform u = me.Anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), l = me.Anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    Transform h = me.Anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), m = me.Anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                    Vector3 to = left ? stage.leafRight.TransformPoint(pushL) : stage.leafLeft.TransformPoint(pushR);
                    JokerFeet.Bend(u, l, h, Vector3.Lerp(h.position, to, hands), -Vector3.up);
                    h.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(m.position - h.position, Vector3.up - into * 0.15f), hands) * h.rotation;
                }
            eyes();
            if (toFace) EnemyHorrorFX.FaceToFace(anim, head, Vector3.Lerp(cam.position + peek, cam.position + beside * near + Vector3.up * 0.06f, come), cam.position, tilt);
            if (slam > 0.01f)
            {
                if (!toFace)                                                       // he stands as near as his arm needs
                {
                    Vector3 reach = palm - hu.position; float arm = (Vector3.Distance(hu.position, hl.position) + Vector3.Distance(hl.position, handR.position)) * 0.96f;
                    if (reach.magnitude > arm) { Vector3 step = Vector3.ProjectOnPlane(reach, Vector3.up); e.position += step.normalized * Mathf.Min(0.6f, reach.magnitude - arm); }
                }
                JokerFeet.Bend(hu, hl, handR, Vector3.Lerp(handR.position, palm, slam), -Vector3.up - right);
                handR.rotation = Quaternion.FromToRotation(hm.position - handR.position, Vector3.up * 0.95f + right * 0.3f) * handR.rotation;
            }
            Vector3 toMe = cam.position - head.position;
            key.transform.position = head.position + toMe * 0.55f - Vector3.up * 0.16f - into * 0.28f;
        };
        Sound("TLC_Scare_DoorCreak", 0.5f);
        float angle = 0f;
        for (float t = 0f; t < 4.3f && !Skip(); t += Time.deltaTime)
        {
            PlayerFeel.Eyes = Mathf.Clamp01(1f - t / 0.9f);
            // it is heavy: a push, a rest, a push
            float push = Mathf.Max(0f, Mathf.Sin((t - 0.7f) * 2.3f));
            if (t > 0.7f) angle = Mathf.Min(11f, angle + push * 5.4f * Time.deltaTime);
            stage.Swing(angle);
            camAt = stage.At(0.55f - 0.10f * Smooth(0.8f, 4f, t), 0f, 1.66f);
            camRot = Quaternion.LookRotation(-into) * Quaternion.Euler(4f - 3f * Smooth(1f, 3f, t), 0f, push * 1.2f);
            view = Mathf.Lerp(62f, 55f, Smooth(1f, 4f, t));
            shake = 0.12f * push;
            if (t > 3.1f) for (int i = 0; i < lamps.Count; i++) Hall(i, t > 3.1f + 0.22f * (lamps.Count - i) ? 0.1f : 1f);     // behind me it gets dark
            yield return null;
        }

        // ---- the hand
        Vector3 behind = stage.At(0.74f, -0.36f, 0f);      // (one arm's length from the gate)
        Place(behind, -into);
        if (fx != null) { fx.stareAt = null; fx.bend = 6f; }
        anim.speed = 0.4f;
        for (float t = 0f; t < 0.09f && !Skip(); t += Time.deltaTime) { slam = t / 0.09f; stage.Swing(Mathf.Lerp(angle, 0f, t / 0.09f)); yield return null; }
        slam = 1f; stage.Swing(0f);
        Sound("TLC_DoorKick_02", 1f); Sound("TLC_Sting_03", 0.8f); PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(1f);
        key.range = 2.4f; key.intensity = 0.2f;
        shake = 1f; body.fear = 1f;
        for (float t = 0f; t < 1.25f && !Skip(); t += Time.deltaTime)
        {
            hands = 1f - Smooth(0.02f, 0.28f, t);                                  // I pull my hands back
            shake = Mathf.Lerp(1f, 0.1f, t / 0.5f); breath = Mathf.Lerp(0f, 2.4f, t);
            camRot = Quaternion.Slerp(camRot, Look(camAt, palm - Vector3.up * 0.06f + right * 0.05f, 0f), 1f - Mathf.Exp(-9f * Time.deltaTime));
            view = Mathf.Lerp(55f, 50f, t);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Gasp, 0.7f);

        // ================================================================ 2. his face
        Part = 12;
        AudioClip gate = voice != null ? voice.Named("Joker_End_Gate") : null;       // "No, no, NO! Nobody leaves... {4.1} BEFORE THE END!"
        if (!Skip() && voice != null) voice.Speak(gate, 1f);
        peek = head.position - cam.position;
        toFace = true;
        if (feet != null) feet.hold = true;
        if (fx != null) fx.bend = 0f;
        if (face != null) { face.moody = true; face.grin = 0.15f; face.anger = 0.6f; }
        Vector3 stood = e.position - Vector3.up * lift, stands = camAt + beside * 0.86f - Vector3.up * (camAt.y - floor); Vector3 faced = e.forward;
        for (float t = 0f; t < 5.35f && !Skip(); t += Time.deltaTime)
        {
            float turned = Smooth(0.55f, 1.45f, t);
            come = Smooth(0f, 0.6f, t);                                             // he leans back out of the corner of my eye
            Place(Vector3.Lerp(stood, stands, come), Vector3.Slerp(faced, -beside, come));
            Vector3 see = Vector3.Slerp(palm - camAt, beside * near, turned);
            camRot = Quaternion.Slerp(camRot, Look(camAt, camAt + see, 4f * turned), 1f - Mathf.Exp(-9f * Time.deltaTime));
            hands = 0f;
            float rage = Smooth(4.0f, 4.25f, t);
            near = Mathf.Lerp(0.46f, 0.40f, Smooth(1.5f, 3.8f, t)) - 0.07f * rage;
            tilt = 10f * Smooth(2f, 3.4f, t) * (1f - rage);
            if (face != null) { face.grin = Mathf.Lerp(0.15f, 0.8f, Smooth(2.2f, 3.4f, t)) * (1f - rage); face.anger = Mathf.Max(0.4f, rage); }
            shake = 0.08f + 0.6f * rage;
            key.intensity = 0.42f + 0.25f * rage;
            view = Mathf.Lerp(50f, 56f, turned);
            yield return null;
        }

        // ---- thrown through the hall
        Part = 13;
        toFace = false; slam = 0f; hands = 0f;
        if (feet != null) { feet.hold = false; feet.Fresh(); }
        key.intensity = 0f;
        PlayerFeel.Sound(ProcAudio.Gasp, 1f); Sound("TLC_Sting_04", 0.7f);
        anim.speed = 1.4f; anim.CrossFadeInFixedTime("Arms Back", 0.08f, 0, 0.1f);
        Place(stage.At(0.95f, -0.1f, 0f), into);
        if (fx != null) fx.stareAt = cam;
        me.gameObject.SetActive(false);
        Vector3 fly = camAt, land = stage.At(5.5f, 0.05f, 0.62f); Quaternion q0 = camRot;
        for (float t = 0f; t < 0.62f && !Skip(); t += Time.deltaTime)
        {
            float k = t / 0.62f;
            camAt = Vector3.Lerp(fly, land, k) + Vector3.up * 0.55f * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.4f);
            camRot = Quaternion.Slerp(q0, Look(camAt, stage.At(0.95f, 0f, 1.5f), 32f * Mathf.Sin(k * 3f)), Mathf.Min(1f, k * 2.5f));
            view = 66f; shake = 0.7f;
            for (int i = 0; i < lamps.Count; i++) Hall(i, 1f);
            yield return null;
        }
        PlayerFeel.Sound(ProcAudio.Thud); PlayerFeel.Shake(1f); PlayerFeel.Eyes = 1f;

        // ================================================================ 3. the host
        Part = 14;
        me.gameObject.SetActive(true);
        me.transform.SetPositionAndRotation(stage.At(5.0f, 0f, 0f), Quaternion.LookRotation(-into));
        me.Anim.speed = 0f; me.Anim.Play("Crawl Back", 0, 0f); me.fear = 0.8f;
        float crawl = 0f, crawlRun = 0f, look = 1.35f; Vector3 meAt = me.transform.position;
        Vector3 focus = Vector3.zero; bool onHim = true;
        Quaternion aim = Quaternion.LookRotation(-into);
        float at = 0.95f, lean = 0f;
        anim.speed = 1f;
        System.Action sitting = () =>
        {
            me.transform.position = meAt;
            camAt = Vector3.Lerp(camAt, me.Head.position + Vector3.up * 0.10f + into * 0.02f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            if (onHim) focus = head.position - Vector3.up * 0.22f;
            aim = Quaternion.Slerp(aim, Look(camAt, focus, 3f), 1f - Mathf.Exp(-6f * Time.deltaTime));
            camRot = aim;
            eyes();
        };
        camAt = me.Head.position + Vector3.up * 0.10f;
        rig.late = sitting;
        AudioClip stay = voice != null ? voice.Named("Joker_End_Stay") : null;       // "Shhh... no more running. {2.8} You stay here now. {4.7} Forever... and ever."
        bool spoke = false, walks = false, creaked = false;
        JokerTalk talk = enemy.GetComponent<JokerTalk>();
        if (talk != null) talk.inScene = true;
        if (face != null) { face.grin = 0.9f; face.anger = 0f; }
        anim.CrossFadeInFixedTime("Male Standing Pose", 0.3f);
        for (float t = 0f; t < 6.5f && !Skip(); t += Time.deltaTime)
        {
            PlayerFeel.Eyes = t < 0.25f ? 1f : Mathf.Clamp01(1f - (t - 0.25f) / 0.6f);
            shake = 0.12f; breath = 2.4f; view = Mathf.Lerp(62f, 50f, Smooth(1f, 6f, t));
            if (!spoke && t > 0.7f) { spoke = true; if (voice != null) voice.Speak(stay, 1f); }
            // he takes his time
            bool walk = t > 1.3f && at < 3.55f;
            if (walk != walks) { walks = walk; if (fx != null) fx.stepsInScene = walk; anim.SetFloat("WalkGait", 0f); anim.SetFloat("Speed", walk ? 1.2f : 0f); anim.CrossFadeInFixedTime(walk ? "Walking" : "Male Standing Pose", 0.3f); }
            if (walk) at += 1.0f * Smooth(1.3f, 1.8f, t) * Time.deltaTime;
            lean = 24f * Smooth(4.2f, 5.2f, t) * (1f - Smooth(5.75f, 6.0f, t));
            if (fx != null) fx.bend = lean;
            Place(stage.At(at, 0f, 0f), into);
            moon.color = new Color(0.80f, 0.88f, 1f); moon.range = 4.5f; moon.intensity = 2.2f * Smooth(0.3f, 1.2f, t);
            moon.transform.position = stage.At(at + 1.25f, 0.55f, 2.35f);
            // I push myself away from him
            crawl = Smooth(1.2f, 1.7f, t) * (1f - Smooth(4.6f, 5f, t));
            me.Anim.speed = 0.8f * crawl; crawlRun += 0.26f * crawl * Time.deltaTime; meAt = stage.At(5.0f + crawlRun, 0f, 0f);
            // the lock is open: the wind moves the gate
            if (t > 4.9f)
            {
                if (!creaked) { creaked = true; Sound("TLC_Scare_DoorCreak", 0.9f); }
                stage.Swing(9f * Smooth(4.9f, 6.3f, t));
            }
            if (t > 5.75f)
            {
                if (voice != null && voice.Speaking) voice.Hush();
                if (talk != null) talk.inScene = false;
                if (face != null) { face.grin = 0f; face.anger = 0f; }
                stage.Burn(head, true);
                if (fx != null) fx.stareAt = stage.daylight.transform;            // what was that?
            }
            yield return null;
        }
        PlayerFeel.Eyes = 0f;

        // ================================================================ 4. the morning
        Part = 15;
        if (fx != null) { fx.stepsInScene = false; fx.bend = 0f; fx.stareAt = null; }
        Sound("biww-fire-burst-flame-sound-effect-561958", 0.9f); Sound("Joker_BurnShriek", 1f); Sound("Joker_Sizzle", 0.8f); Sound("TLC_DoorKick_01", 0.6f);
        anim.speed = 1f; anim.CrossFadeInFixedTime("Light Hit", 0.1f);
        if (face != null) { face.forced = 1f; face.anger = 0.3f; }
        PlayerFeel.Shake(0.8f);
        bool agony = false, screamed = false;
        float fixedStep = Time.fixedDeltaTime;
        for (float t = 0f, real = 0f; t < 2.35f && !Skip(); t += Time.deltaTime, real += Time.unscaledDeltaTime)
        {
            // for a moment time stands still
            Time.timeScale = real < 0.75f ? 0.35f : Mathf.Lerp(0.35f, 1f, (real - 0.75f) / 0.5f);
            stage.Swing(Mathf.Lerp(9f, 104f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.75f), 3f)));
            white(0.55f * Mathf.Clamp01(1f - real / 0.7f));
            stage.Burn(anim.GetBoneTransform(HumanBodyBones.Chest), true);
            moon.intensity = 0f;
            key.color = new Color(1f, 0.5f, 0.16f); key.range = 2.6f; key.intensity = 1.1f + 0.7f * Noise(t * 14f, 2f);
            key.transform.position = head.position + into * 0.55f - Vector3.up * 0.35f;
            if (!screamed && t > 0.6f) { screamed = true; Sound("Joker_BurnScream", 0.9f); Sound("Joker_BurnFire", 0.5f); }
            if (!agony && t > 0.95f) { agony = true; anim.CrossFadeInFixedTime("Agony", 0.25f); }
            at += 0.42f * Smooth(0.2f, 0.8f, t) * Time.deltaTime;
            Place(stage.At(at, 0f, 0f), into);
            shake = 0.35f; view = Mathf.Lerp(50f, 57f, Smooth(0f, 1f, t));
            yield return null;
        }
        Time.timeScale = 1f; Time.fixedDeltaTime = fixedStep;
        white(0f);

        // once more into my face, then on all fours past me
        Part = 16;
        Sound("Joker_FleeHiss", 1f);
        anim.speed = 1.1f; anim.SetFloat("RunGait", 2f); anim.SetFloat("Speed", 6f); anim.CrossFadeInFixedTime("Run", 0.12f);
        if (fx != null) fx.stareAt = cam;
        float side = 0f, beat = 0f, pace = 2.6f; bool wailed = false; int dead = 0;
        for (float t = 0f; t < 3.3f && !Skip(); t += Time.deltaTime)
        {
            float mine = Vector3.Dot(camAt - stage.transform.position, into);
            pace = Mathf.Lerp(2.6f, 7.2f, Smooth(0.25f, 0.7f, t));
            at += pace * Time.deltaTime;
            side = Mathf.Lerp(0f, 0.95f, Smooth(mine - 1.5f, mine - 0.35f, at)) + 2.4f * Smooth(mine + 1.5f, mine + 6f, at);     // (round the statue)
            Vector3 was = e.position, next = stage.At(at, side, 0f);
            Place(next, Vector3.ProjectOnPlane(next - was, Vector3.up).sqrMagnitude > 0.00001f ? next - was : into);
            if (at > mine - 0.2f && fx != null) fx.stareAt = null;
            onHim = false;
            focus = Vector3.Lerp(head.position, e.position, 0.5f);
            shake = 0.3f + 0.6f * Mathf.Exp(-Mathf.Abs(at - mine)); view = Mathf.Lerp(57f, 48f, Smooth(0.9f, 2.4f, t));
            stage.Burn(anim.GetBoneTransform(HumanBodyBones.Chest), t < 1.6f);
            key.transform.position = head.position + Vector3.up * 0.3f; key.intensity = Mathf.Lerp(1.4f, 0.3f, t / 2f);
            if (t > beat) { beat = t + 0.12f; if (voice != null) voice.Step(e.position - Vector3.up * lift, 1f); }
            if (!wailed && t > 0.65f) { wailed = true; Sound("Joker_FleeCry", 0.95f); }
            // the lamps die where he has been
            for (int i = 0; i < lamps.Count; i++)
                if (Vector3.Dot(lamps[i].transform.position - stage.transform.position, into) < at - 0.5f && at > mine) { if (i >= dead) { dead = i + 1; PlayerFeel.Sound(ProcAudio.Zap, 0.2f); } Hall(i, 0f); }
            if (at > 17f) { for (int i = 0; i < lamps.Count; i++) Hall(i, 0f); Show(false); key.intensity = 0f; }
            stage.Swing(104f);
            yield return null;
        }
        for (int i = 0; i < lamps.Count; i++) Hall(i, 0f);
        Show(false); key.intensity = 0f; stage.Burn(null, false);
        if (face != null) { face.forced = -1f; face.grin = 1f; face.anger = 0f; }
        Sound("Joker_FleeGroan", 0.35f);

        // ================================================================ 5. the light
        Part = 17;
        breath = 1.6f; shake = 0f;
        Quaternion from = camRot; Vector3 low = camAt;
        me.gameObject.SetActive(false);
        rig.late = () => eyes();
        Vector3 up = stage.At(5.2f, 0f, 1.64f);
        Quaternion toLight = Quaternion.LookRotation(stage.At(0f, 0f, 1.5f) - up);
        for (float t = 0f; t < 3.9f && !Skip(); t += Time.deltaTime)              // I look round, I get up
        {
            camRot = Quaternion.Slerp(from, toLight, Smooth(0.9f, 2.4f, t)) * Quaternion.Euler(0f, 0f, 7f * Mathf.Sin(Smooth(1.8f, 3.8f, t) * Mathf.PI));
            camAt = Vector3.Lerp(low, up, Smooth(1.9f, 3.8f, t));
            view = Mathf.Lerp(48f, 58f, Smooth(0.9f, 2.4f, t));
            stage.Swing(104f);
            yield return null;
        }
        AudioSource box = rig.gameObject.AddComponent<AudioSource>();
        box.clip = Resources.Load<AudioClip>("HorrorAudio/TLC_Menu_MusicBox_01"); box.volume = 0f; box.spatialBlend = 0f;
        const float stop = 2.2f;
        for (float t = 0f; t < 3.4f && !Skip(); t += Time.deltaTime)              // I walk
        {
            float v = Smooth(0f, 0.6f, t) * (1f - Smooth(2.8f, 3.4f, t));
            walked += v * Time.deltaTime; bobbing = v; breath = 1.2f;
            camAt = stage.At(Mathf.Max(stop, 5.2f - walked * 1.0f), 0f, 1.64f);
            view = Mathf.Lerp(58f, 54f, t / 3.4f);
            stage.Swing(104f);
            yield return null;
        }
        bobbing = 0f;
        // ---- a music box. I should not look back
        Part = 18;
        Place(stage.At(9.4f, 0f, 0f), -into);
        if (feet != null) feet.Fresh();
        anim.speed = 0.5f; anim.SetFloat("Speed", 0f); anim.SetFloat("IdleGait", 0f); anim.Play("Male Standing Pose", 0, 0f);
        if (box.clip != null && !Skip()) box.Play();
        Quaternion light0 = camRot, dark = Quaternion.LookRotation(stage.At(9.4f, 0f, 1.25f) - camAt);
        moon.color = new Color(1f, 0.9f, 0.72f); moon.range = 5f; moon.transform.position = stage.At(7.7f, 0.5f, 2.35f);
        for (float t = 0f; t < 6.1f && !Skip(); t += Time.deltaTime)
        {
            box.volume = 0.55f * Smooth(0f, 1.2f, t);
            float turned = Smooth(0.9f, 2.0f, t) * (1f - Smooth(5.1f, 6.1f, t));
            stage.bright = 1f - 0.86f * turned;                                     // the eyes get used to the dark
            camRot = Quaternion.Slerp(light0, dark, turned);
            view = Mathf.Lerp(54f, 20f, Smooth(2.0f, 3.6f, t) * (1f - Smooth(5.1f, 5.7f, t)));
            bool on = t > 2.15f && t < 4.95f && !(t > 2.25f && t < 2.32f) && !(t > 4.7f && t < 4.78f);
            if (t > 2.15f && t - Time.deltaTime <= 2.15f) { Show(true); PlayerFeel.Sound(ProcAudio.Zap, 0.3f); }
            if (t >= 4.95f) Show(false);
            moon.intensity = on ? 3.4f : 0f;
            if (fx != null) { fx.bend = 68f * Smooth(2.9f, 3.7f, t) * (1f - Smooth(4.3f, 4.8f, t)); fx.stareAt = t < 2.8f || t > 4.4f ? cam : null; }      // he bows
            stage.Swing(104f);
            yield return null;
        }
        Show(false); moon.intensity = 0f; stage.bright = 1f;

        // ---- out
        Part = 19;
        for (float t = 0f; t < 2.4f && !Skip(); t += Time.deltaTime)
        {
            float v = Smooth(0f, 0.5f, t);
            walked += v * Time.deltaTime; bobbing = v;
            camAt = stage.At(stop - v * t * 1.1f, 0f, 1.64f);
            view = Mathf.Lerp(54f, 44f, t / 2.4f);
            white(Smooth(0.5f, 2.2f, t)); box.volume = 0.55f * (1f - 0.5f * t / 2.4f);
            stage.Swing(104f);
            yield return null;
        }
        white(1f);
        rig.late = null; box.Stop();
        Time.timeScale = 1f; Time.fixedDeltaTime = fixedStep;
        for (int i = 0; i < lamps.Count; i++) if (lamps[i] != null) lamps[i].intensity = power[i];
        Show(true);
        stage.Use(false);
        End();
    }

    private static void Show(bool on) { foreach (SkinnedMeshRenderer r in enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.enabled = on; }
}
