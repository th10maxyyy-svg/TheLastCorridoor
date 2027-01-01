using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// HE IS MAD. What he does when he thinks nobody is watching:
///   FEAST    he kneels over somebody he has opened, and eats. When he notices the player the chewing stops, his head turns round like an
///            owl's: "It is rude to stare..." Then he gets up - for the next course - or he is gone, and what he has left lies there
///   WALTZ    he dances with somebody who has no legs any more: "You are so light tonight, doctor."
///   CORNER   he stands with his face to the wall, sways and sings to himself. Whoever comes near hears him stop
///   HAUL     he pulls a dead man across the corridor by the feet, humming. The trail stays
/// </summary>
public partial class JokerTorment
{
    private static readonly Play[] MadFirst = { Play.Feast, Play.Ride, Play.Haul, Play.Corner, Play.Waltz };
    /// <summary>How often he has shown himself.</summary>
    public int Shown { get; private set; }

    private readonly List<GameObject> leftovers = new List<GameObject>();
    private GameObject prop;
    private AudioSource madLoop;
    private System.Action late;

    // ------------------------------------------------------------------ things
    private static GameObject Gore(string name, Vector3 at, Quaternion q)
    {
        GameObject p = Resources.Load<GameObject>("Gore/" + name);
        return p != null ? Instantiate(p, at, q) : null;
    }

    private static Vector3 OnFloor(Vector3 p)
    {
        // (his own body and the player are no floor)
        float best = float.MaxValue; Vector3 r = p;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.9f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (h.distance < best && h.normal.y > 0.5f && h.collider.GetComponentInParent<EnemyAI>() == null && h.collider.GetComponentInParent<PlayerController>() == null && h.collider.GetComponentInParent<EnemyAI>() == null) { best = h.distance; r = h.point; }
        return r;
    }

    /// <summary>It stays there. Only the newest few are kept; an old one goes when nobody looks.</summary>
    private void Leave(GameObject g)
    {
        if (g == null) return;
        leftovers.Add(g);
        leftovers.RemoveAll(x => x == null);
        while (leftovers.Count > 6)
        {
            GameObject old = leftovers.Find(x => x != g && (Camera.main == null || !SeenFloor(x.transform.position)));
            if (old == null) break;
            leftovers.Remove(old); Destroy(old);
        }
    }

    private void Loop(string clip, float volume, float far)
    {
        if (madLoop == null)
        {
            madLoop = new GameObject("Joker Mad Loop").AddComponent<AudioSource>();
            madLoop.playOnAwake = false; madLoop.loop = true; madLoop.spatialBlend = 1f; madLoop.dopplerLevel = 0f; madLoop.rolloffMode = AudioRolloffMode.Linear; madLoop.minDistance = 1.2f;
        }
        madLoop.clip = Resources.Load<AudioClip>("HorrorAudio/" + clip); madLoop.maxDistance = far; madLoop.volume = volume;
        madLoop.transform.position = transform.position; madLoop.Play();
    }

    /// <summary>However it ended (also by the taser).</summary>
    private void MadEnd()
    {
        late = null; DropHeart();
        if (riding) { riding = false; JokerFeet jf = GetComponent<JokerFeet>(); if (jf != null) { jf.enabled = true; jf.Fresh(); } if (body != null) body.Rest(0.25f); }
        if (!agent.updatePosition) OffTheTable();
        if (madLoop != null) madLoop.Stop();
        if (prop != null)
        {
            // the partner falls down, the dead stay
            if (prop.name == "Partner") { prop.transform.SetPositionAndRotation(OnFloor(prop.transform.position), Quaternion.Euler(82f, prop.transform.eulerAngles.y, 0f)); }
            Leave(prop); prop = null;
        }
    }

    private Animator Anim => ai.enemyAnimator;
    private Transform Bone(HumanBodyBones b) => Anim.GetBoneTransform(b);
    private static readonly int StateFeed = Animator.StringToHash("Feed");

    /// <summary>After everything else that moves him (called by MadLast).</summary>
    [DefaultExecutionOrder(172)]
    private class MadLast : MonoBehaviour { public JokerTorment of; void LateUpdate() { if (of != null) of.late?.Invoke(); } }
    private void Late(System.Action a)
    {
        if (GetComponent<MadLast>() == null) gameObject.AddComponent<MadLast>().of = this;
        late = a;
    }

    /// <summary>The player has seen enough or comes too near.</summary>
    private bool Noticed(float near, float seconds, ref float watched)
    {
        if (Dist() < near) return true;
        if (Looks(0.86f) && Seen(transform.position)) watched += Time.deltaTime;
        return watched > seconds;
    }

    // ------------------------------------------------------------------ FEAST
    private IEnumerator Feast()
    {
        if (!Scene(out _, out Vector3 v, out _)) { ai.LeaveTorment(false, 0f); yield break; }
        Vector3 toMe = Flat(pc.transform.position - v).normalized, across = Vector3.Cross(Vector3.up, toMe) * (Random.value < 0.5f ? 1f : -1f);
        // one sees him from the side: his mouth in it, and later his whole face. The dead man's head hangs towards the player
        Vector3 fwd = (across - toMe * 0.10f).normalized;
        Vector3 floor = OnFloor(v);
        Quaternion lies = Quaternion.LookRotation(Quaternion.Euler(0f, 90f, 0f) * fwd * (Vector3.Dot(Quaternion.Euler(0f, 90f, 0f) * fwd, toMe) > 0f ? -1f : 1f));
        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            prop = Gore("Corpse_Open", floor, lies);
            GameObject pool = Gore("Blood_Pool", floor + Vector3.up * 0.006f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            GameObject bones = Gore(Random.value < 0.5f ? "Bones_Fresh" : "Bones_Old", OnFloor(v + across * 1.0f - toMe * 0.5f), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (prop != null) { if (pool != null) pool.transform.SetParent(prop.transform, true); if (bones != null) bones.transform.SetParent(prop.transform, true); }
            agent.Warp(v - fwd * 0.62f); Stand();
            transform.rotation = Quaternion.LookRotation(fwd);
            if (fx != null) { fx.owl = 0f; fx.owlLift = 34f; }
            if (body != null) body.Do("Feed", 0.02f, 0.3f);
            Spot(true);
            Loop("TLC_Eat_Flesh", 1f, 26f);
            ai.Voice.Hush();
        }, 3, 0.35f);
        PlayerFeel.SetTerror(0.35f);
        float watched = 0f, away = 0f;
        for (float t = 0f; t < 34f && !Noticed(3.9f, 7f, ref watched) && away < 9f; t += Time.deltaTime)
        {
            away = Looks(0.2f) ? 0f : away + Time.deltaTime;
            if (fx != null) fx.gesturePace = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 1.1f, 2f);      // greedy, then slowly again
            yield return null;
        }
        if (away >= 9f) { ai.LeaveTorment(false, 0f); yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 1, 0.3f); if (mind != null) mind.GoBackstage(10f); yield break; }

        yield return HeadComesUp(16f);
        bool boring = Random.value < 0.4f;
        float say = Speak(boring ? "Joker_Eat_03" : "Joker_Eat_01");
        for (float t = 0f; t < say + 0.25f && Dist() > 1.9f; t += Time.deltaTime) { if (fx != null) fx.owlTilt = Mathf.Lerp(16f, -20f, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(1f, say))); yield return null; }

        if (Random.value < 0.55f && PathLength() > 0f)
        {
            // the next course
            if (fx != null) fx.gesturePace = 1f;
            Speak("Joker_Eat_02");
            if (body != null) body.Do("Turn And Stand", 0.3f);
            for (float t = 0f; t < 0.85f; t += Time.deltaTime) { if (fx != null) fx.owl = 1f; yield return null; }
            if (fx != null) fx.owl = -1f;
            if (body != null) { body.Rest(0.25f); body.Use(JokerBody.Run.AllFours, 3.4f + 2.6f); }
            // he really has one for the guest
            offered = Gore("Heart", Bone(HumanBodyBones.RightHand).position, Quaternion.identity); offer = 0f;
            pc.LookAt(Face, 1.6f, 2.4f);
            Late(Offer);
            yield return Hold(3.4f);
            DropHeart();
            Leave(prop); prop = null;
            Spot(false);
            pc.Adrenaline(adrenaline);
            ai.LeaveTorment(true, 1.5f);
            yield break;
        }
        yield return HorrorLights.Fail(pc.transform, 22f, () => { Vanish(); if (fx != null) fx.owl = -1f; }, 3, 0.45f);
        yield return new WaitForSeconds(0.6f);
        Speak("Joker_Chuckle_02");
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    private GameObject offered;
    private float offer;

    /// <summary>The open hand, held out to the guest, and in it...</summary>
    private void Offer()
    {
        if (offered == null || Anim == null) return;
        offer = Mathf.MoveTowards(offer, 1f, Time.deltaTime / 0.8f);
        float k = Mathf.SmoothStep(0f, 1f, offer);
        Vector3 u = Bone(HumanBodyBones.RightUpperArm).position, to = Flat(pc.transform.position - transform.position).normalized;
        Vector3 wrist = u + to * 0.40f - Vector3.up * (0.20f - 0.015f * Mathf.Sin(Time.time * 2.1f)) - transform.right * 0.06f;
        JokerArms.Reach(Anim, false, wrist, to + Vector3.up * 0.12f, Vector3.up, -Vector3.up + transform.right * 0.45f, k);
        for (int f = 1; f < 5; f++) JokerArms.Finger(Anim, false, f, 24f, 0f, k);
        if (!JokerArms.Hand(Anim, false, out Vector3 along, out Vector3 inside)) return;
        // it still beats now and then
        float beat = Mathf.Repeat(Time.time * 0.9f, 1f), b = 1f + 0.07f * Mathf.Exp(-Mathf.Pow((beat - 0.12f) * 16f, 2f)) + 0.05f * Mathf.Exp(-Mathf.Pow((beat - 0.34f) * 16f, 2f));
        offered.transform.localScale = new Vector3(b, 2f - b, b);
        offered.transform.SetPositionAndRotation(Bone(HumanBodyBones.RightHand).position + along * 0.085f + inside * 0.062f, Quaternion.LookRotation(along, Vector3.Cross(inside, along)) * Quaternion.Euler(12f, 0f, 14f));
    }

    private void DropHeart()
    {
        if (offered == null) return;
        GameObject h = offered; offered = null; if (late == Offer) late = null;
        if (isActiveAndEnabled && gameObject.activeInHierarchy) StartCoroutine(Falls(h.transform, 0.045f));
        else h.transform.SetPositionAndRotation(OnFloor(h.transform.position) + Vector3.up * 0.045f, Quaternion.Euler(96f, h.transform.eulerAngles.y + 40f, 0f));   // he was taken away: it must not hang in the air
        Leave(h);
    }

    private static IEnumerator Falls(Transform p, float rest)
    {
        Vector3 from = p.position, to = OnFloor(p.position) + Vector3.up * rest; Quaternion a = p.rotation, b = Quaternion.Euler(96f, p.eulerAngles.y + 40f, 0f);
        float fall = Mathf.Sqrt(2f * Mathf.Max(0.05f, from.y - to.y) / 9.8f);
        for (float t = 0f; t < fall && p != null; t += Time.deltaTime) { float k = t / fall; p.SetPositionAndRotation(Vector3.Lerp(from, to, k * k), Quaternion.Slerp(a, b, k)); yield return null; }
        if (p != null) { p.SetPositionAndRotation(to, b); PlayerFeel.Sound(ProcAudio.Thud, 0.25f); }
    }

    // ------------------------------------------------------------------ DINNER
    /// <summary>The corpse on the table and the guests around it (set by JokerDinner before it begins).</summary>
    [System.NonSerialized] public Transform dish, guests;
    [System.NonSerialized] public Vector3 exit;

    /// <summary>
    /// Once, in the dining room: the player has just taken the key from the end of the table. The candles shrink, and on the other end of the
    /// same table somebody crouches over the main course. After his little speech it is dark again - he is gone, and all the guests have turned round.
    /// </summary>
    private IEnumerator Dinner()
    {
        if (dish == null) { ai.LeaveTorment(false, 0f); yield break; }
        Vector3 to = Flat(pc.transform.position - dish.position).normalized;
        Vector3 side = Vector3.Dot(to, Vector3.forward) > 0f ? Vector3.forward : Vector3.back;
        PlayerFeel.SetTerror(0.35f);
        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            Stand();
            agent.updatePosition = false;                                    // the table is no floor of his
            transform.SetPositionAndRotation(dish.position - side * 0.60f + Vector3.up * agent.baseOffset, Quaternion.LookRotation(side));
            if (fx != null) { fx.owl = 0f; fx.owlLift = 40f; }
            if (body != null) body.Do("Feed", 0.02f, 0.3f);
            Loop("TLC_Eat_Flesh", 1f, 26f);
            ai.Voice.Hush();
            Spot(true);
        }, 5, 0.45f);
        float seen = 0f;
        for (float t = 0f; t < 16f && seen < 1.8f && Dist() > 2.9f; t += Time.deltaTime)
        {
            if (Looks(0.88f)) seen += Time.deltaTime;
            else if (t > 3.5f && seen <= 0f) { seen = 0.01f; pc.LookAt(Face, 1.6f, 2.2f); }      // what is that noise?
            if (fx != null) fx.gesturePace = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 1.1f, 2f);
            yield return null;
        }
        yield return HeadComesUp(16f);
        float say = Speak("Joker_Eat_01");
        for (float t = 0f; t < say + 0.2f && Dist() > 2.2f; t += Time.deltaTime) { if (fx != null) fx.owlTilt = Mathf.Lerp(16f, -20f, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(1f, say))); yield return null; }
        offered = Gore("Heart", Bone(HumanBodyBones.RightHand).position, Quaternion.identity); offer = 0f; Late(Offer);
        say = Speak("Joker_Eat_02");
        pc.LookAt(Face, 1.6f, 2.4f);
        for (float t = 0f; t < say + 0.5f && Dist() > 2.2f; t += Time.deltaTime) { if (fx != null) fx.owlTilt = Mathf.Lerp(-20f, 8f, t / Mathf.Max(1f, say)); yield return null; }

        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            DropHeart(); Spot(false);
            OffTheTable(); Vanish();
            if (Dist() < 14f && NavMesh.SamplePosition(exit, out NavMeshHit out1, 3f, NavMesh.AllAreas)) { agent.Warp(out1.position); Stand(); }     // (no way out: doors are no obstacle for him)
            if (fx != null) fx.owl = -1f;
            PlayerFeel.Sound(ProcAudio.Bones, 0.9f);                         // (what moves there?)
            if (guests != null)
                foreach (Transform g in guests)
                {
                    if (!g.name.StartsWith("Skeleton")) continue;
                    Vector3 d = Flat(pc.transform.position - g.position); if (d.sqrMagnitude < 0.1f) continue;
                    g.rotation = Quaternion.RotateTowards(g.rotation, Quaternion.LookRotation(d), 105f);
                }
        }, 4, 0.9f);
        PlayerFeel.SetTerror(0.8f);
        yield return new WaitForSeconds(1.5f);
        AudioClip laugh = ai.Voice.Named("Joker_Laugh_02");
        if (laugh != null) { AudioSource.PlayClipAtPoint(laugh, dish.position + Vector3.up, 0.9f); Subtitles.ForClip(laugh); }
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    /// <summary>The chewing stops. A second of silence. Then only the head comes round.</summary>
    private IEnumerator HeadComesUp(float tilt)
    {
        for (float t = 0f; t < 0.35f; t += Time.deltaTime) { if (madLoop != null) madLoop.volume = 1f - t / 0.35f; if (fx != null) fx.gesturePace = Mathf.Lerp(1f, 0.02f, t / 0.35f); yield return null; }
        if (madLoop != null) madLoop.Stop();
        PlayerFeel.SetTerror(0.65f);
        yield return new WaitForSeconds(1.15f);
        PlayerFeel.Sound(ProcAudio.Neck, 0.8f);
        pc.LookAt(Face, 2.6f, 3.2f);                                       // one cannot look away
        for (float t = 0f; t < 1.5f; t += Time.deltaTime) { if (fx != null) { fx.owl = Mathf.Clamp01(t / 1.4f); fx.owlTilt = tilt; } yield return null; }
        if (fx != null) fx.owl = 1f;
    }

    private void OffTheTable()
    {
        agent.updatePosition = true;
        if (NavMesh.SamplePosition(transform.position - Vector3.up * agent.baseOffset, out NavMeshHit h, 4f, NavMesh.AllAreas)) agent.Warp(h.position);
    }

    // ------------------------------------------------------------------ WALTZ
    private IEnumerator Waltz()
    {
        if (!Scene(out _, out Vector3 v, out _)) { ai.LeaveTorment(false, 0f); yield break; }
        float turn = Random.Range(0f, 360f), pace = 0f;
        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            agent.Warp(v); Stand();
            prop = Gore("Skeleton_Partner", transform.position, transform.rotation); if (prop != null) prop.name = "Partner";
            if (body != null) body.Do("Sway", 0.02f);
            if (fx != null) fx.owl = 0f;
            Spot(true);
            Late(Embrace);
            ai.Voice.Hush();
        }, 3, 0.35f);
        Speak("Joker_Dance_01");
        PlayerFeel.SetTerror(0.3f);
        float watched = 0f, said = 7.2f; bool second = false;
        Vector3 middle = v;
        for (float t = 0f; t < 22f && !Noticed(3.6f, 11f, ref watched); t += Time.deltaTime)
        {
            // one, two, three: he turns on every first beat, on a small circle
            pace = Mathf.MoveTowards(pace, 1f, Time.deltaTime);
            float beat = Mathf.Repeat(t / 1.9f, 1f), push = 0.35f + 1.3f * Mathf.Pow(Mathf.Sin(beat * Mathf.PI), 2f);
            turn += 62f * push * pace * Time.deltaTime;
            Vector3 at = middle + Quaternion.Euler(0f, turn * 0.6f, 0f) * Vector3.forward * 0.42f;
            if (NavMesh.SamplePosition(at, out NavMeshHit h, 0.4f, NavMesh.AllAreas)) agent.Move(Vector3.ClampMagnitude(Flat(h.position - transform.position), 0.75f * Time.deltaTime));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, turn, 0f), 1f - Mathf.Exp(-5f * Time.deltaTime));
            if (!second && t > said) { second = true; Speak("Joker_Dance_02"); }
            yield return null;
        }
        // somebody is watching. He stops in the middle of a step
        if (fx != null) fx.gesturePace = 0.05f;
        ai.Voice.Hush();
        PlayerFeel.SetTerror(0.6f);
        yield return new WaitForSeconds(0.9f);
        PlayerFeel.Sound(ProcAudio.Neck, 0.8f);
        pc.LookAt(Face, 2f, 3f);
        for (float t = 0f; t < 1.1f; t += Time.deltaTime) { if (fx != null) { fx.owl = Mathf.Clamp01(t); fx.owlTilt = -18f; } yield return null; }
        // he lets go: bones on tiles
        if (prop != null)
        {
            Transform p = prop.transform; Late(null); prop = null;
            StartCoroutine(Collapse(p));
        }
        Speak("Joker_Laugh_03");
        if (fx != null) { fx.gesturePace = 1f; }
        yield return new WaitForSeconds(0.7f);
        if (fx != null) fx.owl = -1f;
        if (Random.value < 0.5f)
        {
            if (body != null) body.Do("Bow", 0.3f);
            yield return Hold(2.3f);
            yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 3, 0.4f);
        }
        else yield return RunOff(JokerBody.Run.Silly, 6.4f, "Joker_Laugh_01");
        Spot(false);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    /// <summary>Her right hand in his left one, his right arm round her back.</summary>
    private void Embrace()
    {
        if (prop == null || Anim == null) return;
        Transform chest = Bone(HumanBodyBones.UpperChest) != null ? Bone(HumanBodyBones.UpperChest) : Bone(HumanBodyBones.Chest);
        Vector3 f = transform.forward, r = transform.right;
        float swing = Mathf.Sin(Time.time * 3.3f);
        Vector3 hip = chest.position + f * 0.36f - Vector3.up * (0.34f + 0.012f * swing) + r * 0.05f;
        prop.transform.SetPositionAndRotation(hip, Quaternion.LookRotation(-f) * Quaternion.Euler(-7f, 0f, 5f * swing));
        float arm = JokerArms.Length(Anim, true);
        // (she looks at him: her right side is his left one)
        Vector3 hers = prop.transform.TransformPoint(new Vector3(0.62f, 0.66f, 0.10f));
        Vector3 left = Bone(HumanBodyBones.LeftUpperArm).position, d = Vector3.ClampMagnitude(hers - left, arm * 0.94f);
        JokerArms.Reach(Anim, true, left + d, -r * 0.6f + f * 0.4f + Vector3.up * 0.5f, f, -Vector3.up);
        JokerArms.Reach(Anim, false, hip + Vector3.up * 0.42f - f * -0.13f + r * 0.02f, -r, -f, r - Vector3.up * 0.4f);
    }

    private static IEnumerator Collapse(Transform p)
    {
        Vector3 from = p.position, to = OnFloor(p.position); Quaternion a = p.rotation, b = Quaternion.LookRotation(p.forward) * Quaternion.Euler(84f, 0f, 24f);
        float fall = Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y - to.y) / 9.8f);
        for (float t = 0f; t < fall && p != null; t += Time.deltaTime) { float k = t / fall; p.SetPositionAndRotation(Vector3.Lerp(from, to + Vector3.up * 0.10f, k * k), Quaternion.Slerp(a, b, k * k)); yield return null; }
        if (p == null) yield break;
        p.SetPositionAndRotation(to + Vector3.up * 0.10f, b);
        PlayerFeel.Sound(ProcAudio.Bones, 0.8f);
    }

    // ------------------------------------------------------------------ CORNER
    private IEnumerator Corner()
    {
        if (!Wall(out Vector3 v, out Vector3 into)) { yield return DanceAlone(); yield break; }
        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            agent.Warp(v); Stand();
            transform.rotation = Quaternion.LookRotation(into);
            if (body != null) body.Do("Sway", 0.02f);
            if (fx != null) { fx.owl = 0f; fx.bend = 9f; }
            Spot(true);
            ai.Voice.Hush();
        }, 3, 0.35f);
        PlayerFeel.SetTerror(0.3f);
        Speak("Joker_Sway_01");
        float watched = 0f, next = 9f;
        for (float t = 0f; t < 24f && !Noticed(2.9f, 12f, ref watched); t += Time.deltaTime)
        {
            if (t > next) { next = t + 14.5f; Speak("Joker_Sway_01b"); }
            yield return null;
        }
        // in the middle of a word
        ai.Voice.Hush();
        if (fx != null) fx.gesturePace = 0.03f;
        PlayerFeel.SetTerror(0.75f);
        yield return new WaitForSeconds(1.3f);
        PlayerFeel.Sound(ProcAudio.Neck, 1f);
        pc.LookAt(Face, 1.4f, 4f);
        for (float t = 0f; t < 0.75f; t += Time.deltaTime) { if (fx != null) { fx.owl = Mathf.Clamp01(t / 0.7f); fx.owlTilt = 26f; } yield return null; }
        Speak("Joker_Toy_02");                                          // "Boo."
        yield return new WaitForSeconds(0.65f);
        if (PathLength() > 0f && Dist() < 9f)
        {
            yield return HorrorLights.Fail(pc.transform, 20f, () => { Spot(false); if (fx != null) { fx.owl = -1f; fx.bend = 0f; fx.gesturePace = 1f; } Place(faceDistance, 0); }, 1, 0.35f);
            InTheFace("Joker_Scare_02");
            yield return Hold(1.15f);
            yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 1, 0.3f);
        }
        else yield return HorrorLights.Fail(pc.transform, 20f, Vanish, 2, 0.4f);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(12f);
    }

    /// <summary>A place the player sees, close to a wall.</summary>
    private bool Wall(out Vector3 v, out Vector3 into)
    {
        v = into = Vector3.zero;
        for (int k = 0; k < 4; k++)
        {
            if (!Scene(out _, out Vector3 s, out _)) return false;
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                if (!Physics.Raycast(OnFloor(s) + Vector3.up * 1.5f, d, out RaycastHit h, 4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.1f || h.collider.GetComponentInParent<DoorController>() != null) continue;
                if (Vector3.Angle(-h.normal, d) > 12f || !Physics.Raycast(OnFloor(s) + Vector3.up * 0.5f, d, h.distance + 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!NavMesh.SamplePosition(h.point + h.normal * 0.55f - Vector3.up * 1.5f, out NavMeshHit n, 0.35f, NavMesh.AllAreas) || !SeenFloor(n.position)) continue;
                v = n.position; into = -h.normal; return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ HAUL
    private IEnumerator Haul()
    {
        Vector3 a = Vector3.zero, v = a, b = a; bool room = false;
        for (int k = 0; k < 7 && !room; k++) { room = (k < 5 ? Scene(out _, out v, out _, 4.4f, 6.8f) : Scene(out _, out v, out _)) && Across(v, out a, out b); if (!room) yield return null; }
        if (!room) { yield return DanceAlone(); yield break; }
        List<Vector3> way = new List<Vector3>();
        if (Way(a, v) > 0f) way.AddRange(path.corners);
        if (Way(v, b) > 0f) for (int i = 1; i < path.corners.Length; i++) way.Add(path.corners[i]);
        if (way.Count < 3) { ai.LeaveTorment(false, 0f); yield break; }
        Vector3 dir = Flat(way[1] - way[0]).normalized; float along = 0f, total = 0f;
        for (int i = 1; i < way.Count; i++) total += Vector3.Distance(way[i - 1], way[i]);
        Trail trail = Trail.Begin(OnFloor(a));
        yield return HorrorLights.Fail(pc.transform, 22f, () =>
        {
            agent.Warp(a); Stand();
            transform.rotation = Quaternion.LookRotation(-dir);              // he goes backwards and pulls
            prop = Gore("Corpse_Haul", OnFloor(a) - dir * 1.0f, Quaternion.LookRotation(dir));
            if (fx != null) { fx.owl = 0f; fx.stepsInScene = true; }
            if (body != null) body.Do("Drag", 0.02f);
            Loop("Body_Drag", 0.9f, 24f);
            Spot(true);
            Late(Pulls);
        }, 3, 0.35f);
        Speak("Joker_Whistle_01b");
        PlayerFeel.SetTerror(0.3f);
        const float pace = 0.95f; float watched = 0f; bool stopped = false;
        while (along < total)
        {
            // jerk by jerk: such a man is heavy
            float jerk = 0.45f + 0.75f * Mathf.Max(0f, Mathf.Sin(Time.time * 3.6f));
            along += pace * jerk * Time.deltaTime;
            float rest = along; Vector3 p = way[way.Count - 1], d = dir;
            for (int i = 1; i < way.Count; i++) { float l = Vector3.Distance(way[i - 1], way[i]); if (rest <= l) { p = Vector3.Lerp(way[i - 1], way[i], rest / Mathf.Max(0.01f, l)); d = Flat(way[i] - way[i - 1]).normalized; break; } rest -= l; }
            agent.Move(Vector3.ClampMagnitude(Flat(p - transform.position), 2.5f * Time.deltaTime));
            if (d.sqrMagnitude > 0.5f) dir = Vector3.Slerp(dir, d, 1f - Mathf.Exp(-4f * Time.deltaTime)).normalized;
            transform.rotation = Quaternion.LookRotation(-dir);
            if (madLoop != null) { madLoop.transform.position = transform.position; madLoop.volume = 0.25f + 0.65f * jerk; }
            if (prop != null) trail.Add(prop.transform.position);
            // he goes on with his work, but whoever stands next to him feels his eyes
            if (stopped && fx != null) { fx.owlTilt = 10f; fx.owl = Mathf.MoveTowards(Mathf.Max(0f, fx.owl), Dist() < 4f ? 0.9f : 0f, Time.deltaTime * 0.9f); }
            if (!stopped && Noticed(3.3f, 3.5f, ref watched) && along > total * 0.38f)
            {
                stopped = true;
                // caught. He looks up, a finger on his lips...
                if (madLoop != null) madLoop.volume = 0f;
                if (fx != null) fx.gesturePace = 0.03f;
                ai.Voice.Hush();
                yield return new WaitForSeconds(0.5f);
                for (float t = 0f; t < 0.8f; t += Time.deltaTime) { if (fx != null) { fx.owl = Mathf.Clamp01(t / 0.75f); fx.owlTilt = 14f; } yield return null; }
                Speak("Joker_Hide_01");
                yield return new WaitForSeconds(2.2f);
                if (Dist() < 2.6f && PathLength() > 0f)
                {
                    Leave(prop); prop = null; late = null;
                    if (fx != null) { fx.owl = -1f; fx.gesturePace = 1f; fx.stepsInScene = false; }
                    if (body != null) body.Rest(0.25f);
                    Spot(false);
                    ai.LeaveTorment(true, 1f);
                    yield break;
                }
                for (float t = 0f; t < 0.5f; t += Time.deltaTime) { if (fx != null) fx.owl = 1f - Mathf.Clamp01(t / 0.45f); yield return null; }
                if (fx != null) { fx.owl = 0f; fx.gesturePace = 1f; }
                Speak("Joker_Chuckle_01");
            }
            yield return null;
        }
        Leave(prop); prop = null;
        if (SeenFloor(OnFloor(transform.position))) yield return HorrorLights.Fail(pc.transform, 22f, () => { late = null; Vanish(); }, 2, 0.35f);
        else Vanish();
        Spot(false);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(9f);
    }

    // ------------------------------------------------------------------ RIDE
    private bool riding;
    private const float SeatHeight = 0.62f, SeatBack = 0.0f;      // (his hips above the floor, and behind the middle of the chair)

    /// <summary>
    /// He has found a wheelchair. Laughing he rolls through the picture, his face turned to the player all the way.
    /// A crash in the dark, silence - and then the chair comes back. Alone.
    /// </summary>
    private IEnumerator Ride()
    {
        Vector3 a = Vector3.zero, v = a, b = a; bool room = false;
        for (int k = 0; k < 8 && !room; k++) { room = Scene(out a, out v, out b, k < 6 ? 4.2f : 6.5f, k < 6 ? 7.5f : 11f) && Vector3.Distance(a, b) > 3.5f; if (!room) yield return null; }
        List<Vector3> way = new List<Vector3>(); float half = 0f;
        if (room && Way(a, v) > 0f) { way.AddRange(path.corners); for (int i = 1; i < way.Count; i++) half += Vector3.Distance(way[i - 1], way[i]); }
        if (way.Count > 1 && Way(v, b) > 0f) for (int i = 1; i < path.corners.Length; i++) way.Add(path.corners[i]);
        prop = way.Count > 2 ? Gore("WheelChair", OnFloor(a), Quaternion.LookRotation(Flat(way[1] - way[0]))) : null;
        if (prop == null) { yield return Dash(); yield break; }
        float total = 0f; for (int i = 1; i < way.Count; i++) total += Vector3.Distance(way[i - 1], way[i]);

        agent.Warp(a); Stand();
        Vector3 dir = Flat(way[1] - way[0]).normalized;
        transform.rotation = Quaternion.LookRotation(dir);
        riding = true;
        JokerFeet jf = GetComponent<JokerFeet>(); if (jf != null) jf.enabled = false;
        if (fx != null) { fx.stepsInScene = true; fx.owl = 0f; }
        if (body != null) body.Do("Sit Laugh", 0.02f);
        Loop("TLC_Gurney_Loop", 0.9f, 28f);
        Late(Rolls);
        Spot(true);
        yield return new WaitForSeconds(0.5f);                          // (first only the wheels and the laughter)
        Speak("Joker_Laugh_02");
        bool seen = false; float along = 0f, speed = 0f;
        while (along < total)
        {
            float push = 0.82f + 0.3f * Mathf.Max(0f, Mathf.Sin(Time.time * 2.7f));
            speed = Mathf.MoveTowards(speed, 3.1f * push, Time.deltaTime * 4f);
            along += speed * Time.deltaTime;
            Along(way, along, out Vector3 p, out Vector3 d);
            agent.Move(Vector3.ClampMagnitude(Flat(p - transform.position), 5f * Time.deltaTime));
            if (d.sqrMagnitude > 0.5f) dir = Vector3.Slerp(dir, d, 1f - Mathf.Exp(-6f * Time.deltaTime)).normalized;
            transform.rotation = Quaternion.LookRotation(dir);
            if (madLoop != null) { madLoop.transform.position = transform.position; madLoop.pitch = 0.8f + speed * 0.1f; }
            bool look = Seen(transform.position);
            if (fx != null) { fx.owlTilt = 14f * Mathf.Sin(Time.time * 2.1f); fx.owl = Mathf.MoveTowards(Mathf.Max(0f, fx.owl), look ? 0.95f : 0f, Time.deltaTime * 2.2f); }
            if (!seen && look && Looks(0.7f)) { seen = true; Stab(0.5f); PlayerFeel.SetTerror(0.5f); PlayerFeel.Gasp(); }
            if (Dist() < 1.1f) PlayerFeel.Shake(0.25f);
            yield return null;
        }

        // out of sight: crash. Silence.
        GameObject chair = prop; prop = null; late = null;
        Vector3 end = chair.transform.position;
        if (madLoop != null) { madLoop.Stop(); madLoop.pitch = 1f; }
        foreach (string n in new[] { "TLC_DoorKick_01", "TLC_Tray_Stop" }) { AudioClip c = Resources.Load<AudioClip>("HorrorAudio/" + n); if (c != null) AudioSource.PlayClipAtPoint(c, end + Vector3.up * 0.6f, 1f); }
        PlayerFeel.Shake(0.3f); PlayerFeel.SetTerror(0.25f);
        ai.Voice.Hush();
        Spot(false);
        leftovers.Add(chair);
        riding = false; if (jf != null) { jf.enabled = true; jf.Fresh(); } if (body != null) body.Rest(0.05f);
        Vanish();
        yield return new WaitForSeconds(2.1f);
        // the chair comes back
        Loop("TLC_Gurney_Loop", 0.55f, 22f);
        float until = Mathf.Max(0.5f, half - 0.4f);
        for (speed = 1.5f; along > until && speed > 0.05f && chair != null;)
        {
            speed = Mathf.Min(1.5f, Mathf.Sqrt(Mathf.Max(0f, (along - until) * 1.1f)));
            along -= speed * Time.deltaTime;
            Along(way, along, out Vector3 p, out Vector3 d);
            if (Vector3.Distance(Flat(p), Flat(pc.transform.position)) < 1.2f) break;
            chair.transform.position = OnFloor(p);
            if (d.sqrMagnitude > 0.5f) chair.transform.rotation = Quaternion.Slerp(chair.transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-3f * Time.deltaTime));
            if (madLoop != null) { madLoop.transform.position = chair.transform.position; madLoop.pitch = 0.55f + speed * 0.2f; madLoop.volume = 0.15f + speed * 0.4f; }
            yield return null;
        }
        if (madLoop != null) { madLoop.Stop(); madLoop.pitch = 1f; }
        if (chair != null) { leftovers.Remove(chair); Leave(chair); chair.AddComponent<RollingChair>(); }
        yield return new WaitForSeconds(0.9f);
        ai.LeaveTorment(false, 0f);
        if (mind != null) mind.GoBackstage(10f);
    }

    private static void Along(List<Vector3> way, float rest, out Vector3 p, out Vector3 d)
    {
        p = way[way.Count - 1]; d = Flat(way[way.Count - 1] - way[way.Count - 2]).normalized;
        for (int i = 1; i < way.Count; i++)
        {
            float l = Vector3.Distance(way[i - 1], way[i]);
            if (rest <= l) { p = Vector3.Lerp(way[i - 1], way[i], rest / Mathf.Max(0.01f, l)); d = Flat(way[i] - way[i - 1]).normalized; return; }
            rest -= l;
        }
    }

    /// <summary>He sits in it: the chair stands on the floor, his hips are on the seat.</summary>
    private void Rolls()
    {
        if (prop == null || Anim == null) return;
        Transform hips = Bone(HumanBodyBones.Hips);
        Vector3 floor = OnFloor(transform.position);
        hips.position = new Vector3(transform.position.x, floor.y + SeatHeight, transform.position.z) - transform.forward * SeatBack;
        prop.transform.SetPositionAndRotation(floor, transform.rotation);
    }

    /// <summary>A way that crosses the player's picture through this point, as long as possible.</summary>
    private bool Across(Vector3 v, out Vector3 a, out Vector3 b)
    {
        a = b = v;
        List<Vector3> all = new List<Vector3>(); List<float> far = new List<float>();
        for (int i = 0; i < 40 && all.Count < 14; i++)
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(3f, 8.5f);
            if (!NavMesh.SamplePosition(v + new Vector3(r.x, 0f, r.y), out NavMeshHit q, 0.8f, NavMesh.AllAreas) || Vector3.Distance(q.position, pc.transform.position) < 3.9f || !ai.CanPatrolTo(q.position)) continue;
            float w = Way(q.position, v);
            if (w > 2f && w < 12f) { all.Add(q.position); far.Add(w); }
        }
        Vector3 see = Flat(v - pc.transform.position).normalized; float best = 0f;
        for (int i = 0; i < all.Count; i++) for (int k = 0; k < all.Count; k++)
            {
                Vector3 x = Flat(all[i] - v).normalized, y = Flat(all[k] - v).normalized;
                if (Vector3.Dot(x, y) > -0.55f) continue;                   // (nearly a straight line)
                float s = (far[i] + far[k]) * (1.2f - Mathf.Abs(Vector3.Dot(x, see))) + (SeenFloor(all[k]) ? 0f : 5f);
                if (s > best) { best = s; a = all[i]; b = all[k]; }
            }
        return best > 0f;
    }

    /// <summary>Both ankles in his hands; the body follows like a rope.</summary>
    private void Pulls()
    {
        if (prop == null || Anim == null) return;
        Vector3 hands = (Bone(HumanBodyBones.LeftHand).position + Bone(HumanBodyBones.RightHand).position) * 0.5f, back = transform.forward;
        Vector3 at = prop.transform.position;
        Vector3 feet = Flat(hands) + back * 0.08f; float y = OnFloor(at).y;
        Vector3 d = Flat(feet - at); if (d.sqrMagnitude < 0.01f) d = -back;
        d.Normalize();
        const float reach = 0.98f;                                          // from the middle of the body to his ankles
        prop.transform.position = new Vector3(feet.x - d.x * reach, y, feet.z - d.z * reach);
        prop.transform.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0f, 3f * Mathf.Sin(Time.time * 3.6f), 0f);
        for (int s = 0; s < 2; s++)
        {
            bool left = s == 0; float o = left ? -1f : 1f;
            Vector3 ankle = prop.transform.TransformPoint(new Vector3(-o * 0.09f, 0.34f, reach - 0.02f));      // (he lies face to face with him)
            Vector3 u = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
            Vector3 w = u + Vector3.ClampMagnitude(ankle - u, JokerArms.Length(Anim, left) * 0.97f);
            JokerArms.Reach(Anim, left, w, back * 0.5f - Vector3.up, transform.right * -o, transform.right * o - Vector3.up * 0.3f - back * 0.5f);
            for (int f = 1; f < 5; f++) JokerArms.Finger(Anim, left, f, 55f, 0f);
        }
    }

    /// <summary>What a bleeding man leaves behind on the tiles.</summary>
    private class Trail : MonoBehaviour
    {
        private Mesh mesh; private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); private readonly List<Vector2> uv = new List<Vector2>(); private readonly List<int> t = new List<int>();
        private Vector3 last; private float run;
        public static Trail Begin(Vector3 at)
        {
            Trail r = new GameObject("Blood Trail").AddComponent<Trail>();
            r.mesh = new Mesh(); r.gameObject.AddComponent<MeshFilter>().sharedMesh = r.mesh;
            MeshRenderer m = r.gameObject.AddComponent<MeshRenderer>(); m.sharedMaterial = Resources.Load<Material>("Gore/TLC_Blood_Trail"); m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.last = at; return r;
        }
        public void Add(Vector3 at)
        {
            Vector3 d = at - last; d.y = 0f; if (d.magnitude < 0.12f) return;
            run += d.magnitude; Vector3 side = Vector3.Cross(Vector3.up, d.normalized) * 0.24f;
            v.Add(at - side + Vector3.up * 0.007f); v.Add(at + side + Vector3.up * 0.007f); n.Add(Vector3.up); n.Add(Vector3.up); uv.Add(new Vector2(0f, run)); uv.Add(new Vector2(1f, run));
            int k = v.Count; if (k >= 4) t.AddRange(new[] { k - 4, k - 2, k - 3, k - 3, k - 2, k - 1 });
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); last = at;
        }
    }
}

/// <summary>The empty wheelchair: whoever walks into it pushes it away. It never blocks a door or a corridor.</summary>
public class RollingChair : MonoBehaviour
{
    private static PlayerController pc; private static EnemyAI joker;
    private float speed; private Vector3 dir; private AudioSource wheels;

    void Update()
    {
        if (pc == null) { pc = FindAnyObjectByType<PlayerController>(); if (pc == null) return; }
        Vector3 d = transform.position - pc.transform.position; float up = Mathf.Abs(d.y + 1f); d.y = 0f;
        if (d.sqrMagnitude < 0.56f && up < 1f) { dir = d.sqrMagnitude > 0.001f ? d.normalized : pc.transform.forward; speed = Mathf.Max(speed, Mathf.Clamp(pc.GetCurrentSpeed() * 1.05f, 0.6f, 4f)); }
        // he does not walk through it either: it gets a kick
        if (joker == null) joker = FindAnyObjectByType<EnemyAI>();
        if (joker != null)
        {
            Vector3 j = transform.position - joker.transform.position; float jy = Mathf.Abs(j.y); j.y = 0f;
            if (j.sqrMagnitude < 0.72f && jy < 1f) { dir = (j.normalized + joker.transform.right * (Vector3.Dot(j, joker.transform.right) >= 0f ? 0.8f : -0.8f)).normalized; speed = Mathf.Max(speed, 1.7f); }
        }
        if (speed <= 0.02f) { if (wheels != null && wheels.isPlaying) wheels.Stop(); return; }
        speed = Mathf.MoveTowards(speed, 0f, Time.deltaTime * 1.9f);
        if (wheels == null)
        {
            wheels = gameObject.AddComponent<AudioSource>();
            wheels.clip = Resources.Load<AudioClip>("HorrorAudio/TLC_Gurney_Loop"); wheels.loop = true; wheels.spatialBlend = 1f; wheels.dopplerLevel = 0f; wheels.rolloffMode = AudioRolloffMode.Linear; wheels.minDistance = 1f; wheels.maxDistance = 14f;
        }
        if (!wheels.isPlaying) wheels.Play();
        wheels.volume = Mathf.Clamp01(speed * 0.28f); wheels.pitch = 0.6f + speed * 0.14f;
        float way = speed * Time.deltaTime;
        if (Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.28f, dir, out RaycastHit h, way + 0.15f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<PlayerController>() == null)
        {
            // along the wall
            Vector3 along = Vector3.ProjectOnPlane(dir, h.normal); along.y = 0f;
            if (along.sqrMagnitude < 0.05f) { speed = 0f; return; }
            dir = along.normalized; speed *= 0.7f;
            return;
        }
        Vector3 to = transform.position + dir * way;
        if (!UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit n, 0.5f, UnityEngine.AI.NavMesh.AllAreas) || Mathf.Abs(n.position.y - to.y) > 0.15f) { speed = 0f; return; }   // (not down the stairs)
        transform.position = to;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Vector3.Dot(transform.forward, dir) >= 0f ? dir : -dir), 1f - Mathf.Exp(-speed * Time.deltaTime * 1.4f));
    }
}
