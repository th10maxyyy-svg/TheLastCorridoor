using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A RAT: comes out of the dark, runs along the wall through the picture, stops, sniffs, flees when the player or his light is close.
/// It appears and disappears only where the player cannot see it. The body is one small mesh that is bent here every frame
/// (spine, four legs, tail) - no asset and no animator needed. Used by AsylumLife.
/// </summary>
public class AsylumRat : MonoBehaviour
{
    public bool Running { get; private set; }

    private AsylumLife life;
    private MeshRenderer body;
    private Mesh mesh;
    private Vector3[] rest, now;
    private float[] legPhase;        // -1 = body, -2 = tail, otherwise the phase of the leg
    private readonly List<Vector3> way = new List<Vector3>();
    private int step;
    private float speed, stopUntil, nextStop, stride, moving, born;
    private Vector3 heading;
    private static Material fur;

    public static AsylumRat Create(Transform parent, AsylumLife life)
    {
        GameObject g = new GameObject("Rat", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        AsylumRat r = g.AddComponent<AsylumRat>();
        r.life = life;
        r.Build();
        return r;
    }

    // ------------------------------------------------------------------------------------------ the animal (length 0.21 m + tail)
    private void Build()
    {
        List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); List<float> leg = new List<float>(); List<Vector2> uv = new List<Vector2>();
        // spine from the tail (z < 0) to the nose: z, height of the middle, half width, half height
        float[,] ring = { { -0.112f, .032f, .004f, .004f }, { -0.106f, .034f, .016f, .017f }, { -0.090f, .038f, .027f, .028f }, { -0.066f, .043f, .034f, .036f }, { -0.036f, .046f, .036f, .039f }, { -0.006f, .045f, .033f, .036f },
                          { 0.020f, .042f, .027f, .030f }, { 0.040f, .041f, .021f, .024f }, { 0.056f, .042f, .020f, .022f }, { 0.072f, .041f, .017f, .018f }, { 0.087f, .038f, .011f, .012f }, { 0.099f, .035f, .006f, .007f }, { 0.104f, .034f, .002f, .002f } };
        const int side = 14;
        Tube(v, t, uv, leg, ring, side, -1f);
        // tail
        float[,] tail = new float[12, 4];
        for (int i = 0; i < 12; i++) { float k = i / 11f; tail[i, 0] = -0.300f + 0.196f * k; tail[i, 1] = Mathf.Lerp(0.006f, 0.030f, k * k); tail[i, 2] = tail[i, 3] = Mathf.Lerp(0.0011f, 0.0052f, k); }
        Tube(v, t, uv, leg, tail, 6, -2f);
        // ears and eyes
        for (int s = -1; s <= 1; s += 2)
        {
            Ball(v, t, uv, leg, new Vector3(s * 0.0155f, 0.0635f, 0.050f), new Vector3(0.0085f, 0.0095f, 0.0030f), 8, -1f);
            Ball(v, t, uv, leg, new Vector3(s * 0.0142f, 0.0470f, 0.0745f), Vector3.one * 0.0030f, 6, -1f);
        }
        // legs: thigh + foot, fronts and backs move against each other
        for (int s = -1; s <= 1; s += 2)
            for (int f = 0; f < 2; f++)
            {
                float z = f == 0 ? 0.030f : -0.068f, phase = (f == 0 ? 0f : 2.2f) + (s > 0 ? 0.55f : 0f);
                Ball(v, t, uv, leg, new Vector3(s * (f == 0 ? 0.021f : 0.029f), f == 0 ? 0.023f : 0.026f, z), f == 0 ? new Vector3(0.008f, 0.021f, 0.010f) : new Vector3(0.012f, 0.025f, 0.020f), 8, phase + 0.001f);
                Ball(v, t, uv, leg, new Vector3(s * (f == 0 ? 0.023f : 0.031f), 0.0045f, z + 0.010f), new Vector3(0.0052f, 0.0042f, f == 0 ? 0.012f : 0.018f), 6, phase + 0.001f);
            }
        rest = v.ToArray(); now = v.ToArray(); legPhase = leg.ToArray();
        mesh = new Mesh { name = "Rat" };
        mesh.MarkDynamic();
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
        mesh.bounds = new Bounds(new Vector3(0f, 0.05f, -0.05f), new Vector3(0.4f, 0.3f, 0.7f));
        GetComponent<MeshFilter>().sharedMesh = mesh;
        body = GetComponent<MeshRenderer>();
        if (fur == null) fur = Resources.Load<Material>("Life/TLC_Rat");
        body.sharedMaterial = fur;
        body.enabled = false;
    }

    private static void Tube(List<Vector3> v, List<int> t, List<Vector2> uv, List<float> leg, float[,] r, int side, float kind)
    {
        int rows = r.GetLength(0), b = v.Count;
        for (int i = 0; i < rows; i++)
            for (int k = 0; k <= side; k++)
            {
                float a = k * Mathf.PI * 2f / side;
                float flat = Mathf.Sin(a) < 0f ? 0.82f : 1f;      // the belly is flatter than the back
                v.Add(new Vector3(Mathf.Cos(a) * r[i, 2], r[i, 1] + Mathf.Sin(a) * r[i, 3] * flat, r[i, 0]));
                uv.Add(new Vector2(k / (float)side, i / (float)(rows - 1))); leg.Add(kind);
            }
        for (int i = 0; i < rows - 1; i++)
            for (int k = 0; k < side; k++)
            {
                int p = b + i * (side + 1) + k, q = p + side + 1;
                t.Add(p); t.Add(p + 1); t.Add(q); t.Add(p + 1); t.Add(q + 1); t.Add(q);
            }
    }

    private static void Ball(List<Vector3> v, List<int> t, List<Vector2> uv, List<float> leg, Vector3 c, Vector3 s, int side, float kind)
    {
        int b = v.Count, rows = side / 2 + 1;
        for (int i = 0; i < rows; i++)
            for (int k = 0; k <= side; k++)
            {
                float a = k * Mathf.PI * 2f / side, e = Mathf.PI * i / (rows - 1);
                v.Add(c + Vector3.Scale(s, new Vector3(Mathf.Cos(a) * Mathf.Sin(e), Mathf.Cos(e), Mathf.Sin(a) * Mathf.Sin(e))));
                uv.Add(new Vector2(k / (float)side, i / (float)(rows - 1))); leg.Add(kind);
            }
        for (int i = 0; i < rows - 1; i++)
            for (int k = 0; k < side; k++)
            {
                int p = b + i * (side + 1) + k, q = p + side + 1;
                t.Add(p); t.Add(p + 1); t.Add(q); t.Add(p + 1); t.Add(q + 1); t.Add(q);
            }
    }

    private void Bend()
    {
        float g = stride, k = moving, breath = Mathf.Sin(Time.time * 11f) * 0.0007f, sniff = (1f - k) * Mathf.Sin(Time.time * 17f) * 0.0016f;
        for (int i = 0; i < rest.Length; i++)
        {
            Vector3 p = rest[i];
            float kind = legPhase[i];
            if (kind >= 0f)
            {   // gallop: the foot swings forward and lifts
                float s = Mathf.Sin(g + kind), c = Mathf.Cos(g + kind);
                float low = Mathf.Clamp01(1f - p.y / 0.05f);
                p.z += s * 0.026f * low * k; p.y += Mathf.Max(0f, c) * 0.013f * low * k;
            }
            else if (kind < -1.5f)
            {   // the tail follows in waves
                float a = Mathf.InverseLerp(-0.104f, -0.300f, p.z);
                p.x += Mathf.Sin(g * 0.5f - a * 4.2f) * 0.030f * a * (0.35f + 0.65f * k) + Mathf.Sin(Time.time * 1.3f - a * 2f) * 0.014f * a * (1f - k);
                p.y += Mathf.Max(0f, Mathf.Sin(g - a * 3f)) * 0.010f * a * k;
            }
            else
            {   // the back rounds and stretches with every jump
                float z = p.z / 0.1f;
                p.y += (Mathf.Sin(g + 0.8f) * 0.008f * (1f - z * z) + Mathf.Sin(g) * 0.004f * z) * k + breath * (p.y > 0.04f ? 1f : 0f);
                if (p.z > 0.045f) p.y += sniff + (1f - k) * 0.010f * Mathf.InverseLerp(0.045f, 0.1f, p.z);
            }
            now[i] = p;
        }
        mesh.SetVertices(now);
    }

    // ------------------------------------------------------------------------------------------ the way through the picture
    /// <summary>Looks for a place in the dark and a way along a wall that crosses the picture. False: nothing suitable here.</summary>
    public bool TryRun(Vector3 player, Transform eye)
    {
        Vector3 f = eye.forward; f.y = 0f; f.Normalize();
        for (int n = 0; n < 10; n++)
        {
            float dist = Random.Range(4.5f, 10f), side = Random.value < 0.5f ? -1f : 1f;
            Vector3 right = new Vector3(f.z, 0f, -f.x);
            if (!Wall(player + f * dist + right * side * Random.Range(2f, 6f), out Vector3 a) || !Wall(player + f * Random.Range(4f, 10f) - right * side * Random.Range(1f, 6f), out Vector3 b)) continue;
            if (life.Seen(a + Vector3.up * 0.05f) || (a - player).sqrMagnitude < 9f || (a - b).sqrMagnitude < 5f) continue;
            if (!Way(a, b)) continue;
            // the way has to come into the light once
            bool seen = false;
            for (int i = 1; i < way.Count && !seen; i++) seen = life.Seen(way[i] + Vector3.up * 0.05f) || life.Seen((way[i] + way[i - 1]) * 0.5f + Vector3.up * 0.05f);
            if (!seen) continue;
            transform.position = way[0];
            heading = (way[1] - way[0]).normalized;
            speed = Random.Range(2.1f, 2.9f); step = 1; stopUntil = 0f; moving = 1f; born = Time.time;
            nextStop = Time.time + Random.Range(0.5f, 1.4f);
            Running = true; body.enabled = true;
            return true;
        }
        return false;
    }

    /// <summary>The nearest wall, a hand's width in front of it.</summary>
    private static bool Wall(Vector3 at, out Vector3 p)
    {
        p = at;
        if (!NavMesh.SamplePosition(at + Vector3.up * 0.3f, out NavMeshHit h, 1.5f, NavMesh.AllAreas) || !NavMesh.FindClosestEdge(h.position, out NavMeshHit e, NavMesh.AllAreas)) return false;
        Vector3 back = h.position - e.position; back.y = 0f;
        p = e.position;
        Vector3 to = -back.normalized;
        if (to.sqrMagnitude > 0.1f && Physics.Raycast(p + Vector3.up * 0.06f, to, out RaycastHit w, 0.7f, ~0, QueryTriggerInteraction.Ignore)) p = w.point - to * 0.09f;
        return Ground(ref p);
    }

    private static bool Ground(ref Vector3 p)
    {
        if (!Physics.Raycast(new Vector3(p.x, p.y + 0.35f, p.z), Vector3.down, out RaycastHit g, 0.9f, ~0, QueryTriggerInteraction.Ignore)) return false;
        p.y = g.point.y; return g.normal.y > 0.7f;
    }

    private NavMeshPath path;
    private bool Way(Vector3 a, Vector3 b)
    {
        if (path == null) path = new NavMeshPath();
        if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 0.8f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 0.8f, NavMesh.AllAreas)) return false;
        if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        Vector3[] c = path.corners;
        float len = 0f;
        for (int i = 1; i < c.Length; i++) { len += Vector3.Distance(c[i], c[i - 1]); if (Mathf.Abs(c[i].y - c[0].y) > 0.4f) return false; }   // rats do not take the stairs
        if (len > 16f || c.Length < 2) return false;
        way.Clear(); way.Add(a);
        for (int i = 1; i < c.Length - 1; i++) way.Add(c[i]);
        way.Add(b);
        return true;
    }

    void Update()
    {
        if (!Running) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Camera cam = Camera.main;
        Vector3 me = transform.position, eye = cam != null ? cam.transform.position : me;
        float near = (new Vector3(eye.x, me.y, eye.z) - me).magnitude;
        bool afraid = near < 3.2f;

        bool sit = Time.time < stopUntil && !afraid;
        if (!sit && !afraid && Time.time >= nextStop && step < way.Count) { stopUntil = Time.time + Random.Range(0.5f, 1.7f); nextStop = stopUntil + Random.Range(0.8f, 2.4f); }
        moving = Mathf.MoveTowards(moving, sit ? 0f : 1f, dt * 7f);

        if (moving > 0.01f && step < way.Count)
        {
            Vector3 to = way[step] - me; to.y = 0f;
            float v = speed * moving * (afraid ? 1.45f : 1f);
            if (to.magnitude < 0.12f) step++;
            else
            {
                heading = Vector3.RotateTowards(heading, to.normalized, dt * 9f, 1f);
                Vector3 p = me + (Vector3.Dot(heading, to.normalized) > 0.2f ? heading : to.normalized) * Mathf.Min(v * dt, to.magnitude);
                if (Ground(ref p)) me = Vector3.Lerp(new Vector3(p.x, me.y, p.z), p, dt * 20f); else step = way.Count;
                stride += v * dt * 42f;
            }
        }
        transform.position = me;
        if (heading.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.z)), dt * 14f);
        Bend();

        bool seen = life.Seen(me + Vector3.up * 0.05f);
        if (step >= way.Count)
        {
            if (!seen) { End(); return; }
            // still in the light at the end of the way: on along the wall, away from him
            Vector3 away = me - eye; away.y = 0f; away = away.normalized;
            for (int n = 0; n < 8; n++)
                if (Wall(me + Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * away * Random.Range(2.5f, 7f), out Vector3 b) && (b - me).sqrMagnitude > 2f && Way(me, b)) { step = 1; break; }
            if (step >= way.Count) { stopUntil = Time.time + 0.4f; moving = Mathf.Min(moving, 0.3f); }
        }
        if (!seen && (near > 13f || Time.time > born + 14f)) End();
    }

    private void End() { Running = false; body.enabled = false; }
}
