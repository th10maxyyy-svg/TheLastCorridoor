using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Button feel, the same hand as the main menu: bone-coloured letters; a dry stroke of blood is drawn behind the one under the mouse
/// (or the chosen tab / list entry), the letters turn white. It dips when pressed. Quiet hover and click sounds.
/// </summary>
public class TLCButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler
{
    public Text label;
    public Image stroke, mark;
    [Tooltip("The open tab / the chosen entry of a list")] public bool chosen;
    [Tooltip("Letters step to the right when chosen (lists)")] public float step;
    public Color normal = new Color(0.72f, 0.68f, 0.62f), hover = new Color(1f, 0.97f, 0.93f), disabled = new Color(0.36f, 0.34f, 0.32f);
    private Button button;
    private bool over, ready;
    private float glow, press;
    private Vector2 home;

    void Awake() { button = GetComponent<Button>(); }

    private bool Usable => button == null || button.interactable;

    public void OnPointerEnter(PointerEventData e) { over = true; if (Usable) UISound.Hover(); }
    public void OnPointerExit(PointerEventData e) { over = false; }
    public void OnPointerDown(PointerEventData e) { if (Usable) press = 1f; }
    public void OnPointerClick(PointerEventData e) { if (Usable && e.button == PointerEventData.InputButton.Left) { press = 1f; UISound.Click(); } }

    void OnEnable() { glow = chosen ? 1f : 0f; Draw(); }

    void OnDisable()
    {
        over = false; press = 0f;
        transform.localScale = Vector3.one;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        glow = Mathf.MoveTowards(glow, chosen || (over && Usable) ? 1f : 0f, dt * 7f);
        press = Mathf.MoveTowards(press, 0f, dt * 7f);
        Draw();
    }

    private void Draw()
    {
        float k = 1f - (1f - glow) * (1f - glow);
        float s = 1f - 0.03f * press;
        if (transform.localScale.x != s) transform.localScale = Vector3.one * s;
        if (label != null)
        {
            if (!ready) { ready = true; home = label.rectTransform.anchoredPosition; }
            Color c = !Usable ? disabled : Color.Lerp(normal, hover, k);
            if (label.color != c) label.color = c;
            Vector2 p = home + new Vector2(step * k, 0f);
            if (label.rectTransform.anchoredPosition != p) label.rectTransform.anchoredPosition = p;
        }
        if (stroke != null)
        {
            bool on = k > 0.001f;
            if (stroke.enabled != on) stroke.enabled = on;
            if (on)
            {
                stroke.fillAmount = stroke.type == Image.Type.Filled ? k : 1f;
                Color c = stroke.color; c.a = (over && Usable ? 0.75f : 0.55f) * k; stroke.color = c;
            }
        }
        if (mark != null)
        {
            bool on = k > 0.001f;
            if (mark.enabled != on) mark.enabled = on;
            if (on) mark.rectTransform.localScale = new Vector3(1f, k, 1f);
        }
    }
}
