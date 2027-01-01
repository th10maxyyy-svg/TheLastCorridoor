using UnityEngine;

/// <summary>
/// The player seen from OUTSIDE (Resources/PlayerDouble.prefab, made by PlayerDoubleSetup). He is alive: he breathes, trembles when he
/// is afraid, and - most important - his head does what the player does with the mouse ('mirror' = the player's camera).
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerDouble : MonoBehaviour
{
    public Animator Anim { get; private set; }
    /// <summary>His head turns like this one.</summary>
    [System.NonSerialized] public Transform mirror;
    /// <summary>For pictures through his own eyes.</summary>
    [System.NonSerialized] public bool headless;
    /// <summary>0 calm ... 1 full of fear.</summary>
    [System.NonSerialized] public float fear;
    /// <summary>His head hangs down (fainted).</summary>
    [System.NonSerialized] public float limp;

    private Transform head, neck, chest, spine, armL, armR;
    private Quaternion turn = Quaternion.identity;
    private float breath, seed;

    public Transform Head => head;
    public Vector3 Eyes => head == null ? transform.position + Vector3.up * 1.3f : head.position + transform.up * 0.085f + transform.forward * 0.10f;
    public Vector3 Shoulder(bool left) => Anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;

    public static PlayerDouble Make(Vector3 floor, Quaternion facing, string pose)
    {
        GameObject prefab = Resources.Load<GameObject>("PlayerDouble");
        if (prefab == null) return null;
        GameObject g = Instantiate(prefab, floor, facing);
        g.name = "Player Double";
        PlayerDouble d = g.AddComponent<PlayerDouble>();
        d.Anim = g.GetComponent<Animator>();
        d.head = d.Anim.GetBoneTransform(HumanBodyBones.Head); d.neck = d.Anim.GetBoneTransform(HumanBodyBones.Neck);
        d.chest = d.Anim.GetBoneTransform(HumanBodyBones.UpperChest); d.spine = d.Anim.GetBoneTransform(HumanBodyBones.Spine);
        d.armL = d.Anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); d.armR = d.Anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        d.seed = Random.Range(0f, 50f);
        d.Anim.Play(pose, 0, 0f);
        d.Anim.Update(0f);
        return d;
    }

    /// <summary>Only cameras that look at this layer see him.</summary>
    public void Layer(int layer) { foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

    void LateUpdate()
    {
        if (head == null) return;
        // breathing: chest and shoulders lift, faster with fear
        breath += Time.deltaTime * Mathf.Lerp(1.5f, 4.6f, fear);
        float b = Mathf.Sin(breath), deep = Mathf.Lerp(1.4f, 2.6f, fear);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(-b * deep * 0.5f, transform.right) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis(-b * deep, transform.right) * chest.rotation;
        if (armL != null) armL.rotation = Quaternion.AngleAxis(b * deep * 0.8f, transform.right) * armL.rotation;
        if (armR != null) armR.rotation = Quaternion.AngleAxis(b * deep * 0.8f, transform.right) * armR.rotation;

        Quaternion want = Quaternion.identity;
        if (mirror != null) want = Quaternion.Inverse(transform.rotation) * mirror.rotation;
        if (limp > 0f) want = Quaternion.Slerp(want, Quaternion.Euler(48f, 8f, 14f), limp);
        want = Quaternion.RotateTowards(Quaternion.identity, want, 78f);
        turn = Quaternion.Slerp(turn, want, 1f - Mathf.Exp(-11f * Time.deltaTime));
        float t = Time.time * 13f, shake = fear * 1.3f;
        Quaternion tremble = Quaternion.Euler((Mathf.PerlinNoise(t, seed) - 0.5f) * shake, (Mathf.PerlinNoise(seed, t) - 0.5f) * shake, 0f);
        Quaternion part = Quaternion.Slerp(Quaternion.identity, turn, 0.4f), rest = Quaternion.Slerp(Quaternion.identity, turn, 0.6f);
        if (neck != null) neck.rotation = transform.rotation * part * Quaternion.Inverse(transform.rotation) * neck.rotation;
        head.rotation = transform.rotation * rest * tremble * Quaternion.Inverse(transform.rotation) * head.rotation;
        head.localScale = headless ? Vector3.zero : Vector3.one;
    }
}
