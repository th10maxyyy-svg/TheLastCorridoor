using UnityEngine;

/// <summary>A menu panel fades in and its window settles into place when it opens (works while the game is paused). Added by UIPolish.</summary>
public class UIPanelFade : MonoBehaviour
{
    public RectTransform window;
    private CanvasGroup group;
    private float t = 1f;

    void OnEnable()
    {
        if (group == null && !TryGetComponent(out group)) group = gameObject.AddComponent<CanvasGroup>();
        t = 0f;
        Apply();
        UISound.Open();
    }

    void Update()
    {
        if (t >= 1f) return;
        t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.22f);
        Apply();
    }

    private void Apply()
    {
        float k = 1f - (1f - t) * (1f - t) * (1f - t);
        group.alpha = k;
        if (window != null) window.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, k);
    }
}
