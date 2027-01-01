using UnityEngine;
using UnityEngine.UI;

/// <summary>A text that slowly breathes (PRESS ANY KEY).</summary>
public class MenuBreath : MonoBehaviour
{
    private Text text;
    void Awake() { text = GetComponent<Text>(); }
    void Update() { Color c = text.color; c.a = 0.45f + 0.35f * Mathf.Sin(Time.unscaledTime * 2.4f); text.color = c; }
}
