using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Builds starry-sky sanctuary WorldSpace dialogue bubbles & themed cards with procedural
/// 9-slice rounded corners and delicate warm-gold borders (no ugly hard-edged boxes!).
/// </summary>
public static class RitualOrientationPanel
{
    private static Sprite cachedPanelSprite;
    private static Sprite cachedButtonSprite;

    public static Sprite GetRoundedPanelSprite()
    {
        if (cachedPanelSprite) return cachedPanelSprite;
        cachedPanelSprite = CreateRoundedBorderSprite(
            128, 128, 22, 3,
            new Color(0.055f, 0.072f, 0.135f, 0.90f),
            new Color(0.91f, 0.79f, 0.53f, 0.52f));
        return cachedPanelSprite;
    }

    public static Sprite GetRoundedButtonSprite()
    {
        if (cachedButtonSprite) return cachedButtonSprite;
        cachedButtonSprite = CreateRoundedBorderSprite(
            128, 64, 16, 2,
            new Color(0.14f, 0.24f, 0.34f, 0.96f),
            new Color(0.93f, 0.81f, 0.54f, 0.78f));
        return cachedButtonSprite;
    }

    public static RectTransform Create(Transform parent, Camera camera, out TMP_Text title, out TMP_Text body, out Button next, out TMP_Text nextLabel)
    {
        var go = new GameObject("OrientationPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(TrackedDeviceGraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 20;

        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(880, 520);
        rect.localScale = Vector3.one * 0.00125f;

        var bg = go.AddComponent<Image>();
        bg.sprite = GetRoundedPanelSprite();
        bg.type = Image.Type.Sliced;
        bg.color = Color.white;

        // Subtle warm-gold speaker badge at top
        var badge = Text(rect, "SpeakerBadge", new Vector2(0, 212), new Vector2(760, 36), 21);
        badge.text = "•  TRIBAL GUIDE  •";
        badge.color = new Color(0.93f, 0.81f, 0.54f, 0.95f);
        badge.characterSpacing = 6f;

        // Delicate gold divider rule
        var rule = new GameObject("GoldRule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(rect, false);
        var rr = rule.GetComponent<RectTransform>();
        rr.sizeDelta = new Vector2(540, 2);
        rr.anchoredPosition = new Vector2(0, 184);
        rule.GetComponent<Image>().color = new Color(0.91f, 0.79f, 0.53f, 0.35f);

        title = Text(rect, "Title", new Vector2(0, 134), new Vector2(780, 68), 38);
        title.fontStyle = FontStyles.Bold;
        title.color = new Color(0.97f, 0.96f, 0.94f, 1f);

        body = Text(rect, "Instructions", new Vector2(0, -12), new Vector2(760, 200), 29);
        body.color = new Color(0.86f, 0.89f, 0.96f, 0.96f);
        body.lineSpacing = 8f;

        var b = new GameObject("Continue", typeof(RectTransform), typeof(Image), typeof(Button));
        b.transform.SetParent(rect, false);
        var br = b.GetComponent<RectTransform>();
        br.sizeDelta = new Vector2(540, 76);
        br.anchoredPosition = new Vector2(0, -182);
        var bImg = b.GetComponent<Image>();
        bImg.sprite = GetRoundedButtonSprite();
        bImg.type = Image.Type.Sliced;
        bImg.color = Color.white;

        next = b.GetComponent<Button>();
        var cb = next.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.15f, 1.12f, 1.04f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.86f, 1f);
        next.colors = cb;

        nextLabel = Text(br, "Label", Vector2.zero, new Vector2(500, 64), 28);
        nextLabel.fontStyle = FontStyles.Bold;
        nextLabel.color = new Color(0.98f, 0.94f, 0.84f, 1f);

        return rect;
    }

    public static void StyleRolePanel(SelectPanel panel)
    {
        if (!panel) return;
        var rootImg = panel.GetComponent<Image>();
        if (rootImg)
        {
            rootImg.sprite = GetRoundedPanelSprite();
            rootImg.type = Image.Type.Sliced;
            rootImg.color = Color.white;
        }
        foreach (var btn in new[] { panel.MaleBtn, panel.WomanBtn })
        {
            if (!btn) continue;
            var img = btn.GetComponent<Image>();
            // Preserve authored Boy/Girl figure silhouette sprites; only style untextured fallback buttons.
            if (img && img.sprite == null)
            {
                img.sprite = GetRoundedButtonSprite();
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            var tmp = btn.GetComponentInChildren<TMP_Text>(true);
            if (tmp)
            {
                tmp.color = new Color(0.98f, 0.94f, 0.84f, 1f);
                tmp.fontStyle = FontStyles.Bold;
            }
        }
    }

    private static TMP_Text Text(Transform parent, string name, Vector2 at, Vector2 size, float font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.rectTransform.sizeDelta = size;
        t.rectTransform.anchoredPosition = at;
        t.fontSize = font;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    private static Sprite CreateRoundedBorderSprite(int w, int h, int radius, int border, Color fill, Color stroke)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[w * h];
        float r = radius;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                Color c = Color.clear;
                if (dist <= r + 0.5f)
                {
                    float aa = Mathf.Clamp01(r + 0.5f - dist);
                    bool isBorder = dist >= r - border;
                    c = isBorder ? stroke : fill;
                    c.a *= aa;
                }
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        int pad = radius + 2;
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(pad, pad, pad, pad));
    }
}
