using UnityEngine;
using UnityEngine.UI;

/// <summary>A quiet row: a breath of light on black with a thin mark on the left; blood red behind it when it is highlighted.</summary>
public class TLCCard : MonoBehaviour
{
    public Image background, stripe;
    public Image[] lines;

    public void Set(bool hi)
    {
        if (background != null) background.color = hi ? TLCUIFactory.CardHi : TLCUIFactory.CardBg;
        if (stripe != null) stripe.color = hi ? new Color(0.86f, 0.14f, 0.10f, 1f) : new Color(1f, 1f, 1f, 0.03f);
        if (lines != null) foreach (Image l in lines) if (l != null) l.color = new Color(1f, 1f, 1f, hi ? 0.02f : 0.008f);
    }
}
