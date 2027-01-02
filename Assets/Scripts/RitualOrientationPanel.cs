using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Builds unified VRitual WorldSpace sanctuary cards matching the Courtyard deep-teal
/// and antique-gold starburst design system (with procedural fallback if sprites are missing).
/// </summary>
public static class RitualOrientationPanel
{
    private static Sprite cachedPanelSprite;
    private static Sprite cachedButtonNormal;
    private static Sprite cachedButtonHighlight;
    private static Sprite cachedButtonPressed;
    private static bool themeLoaded;

    private static readonly Color InkWarmIvory = new Color32(255, 246, 220, 255);
    private static readonly Color BodyMistTeal = new Color32(215, 234, 229, 255);
    private static readonly Color AccentGold = new Color32(226, 189, 121, 255);

    private static void EnsureThemeSprites()
    {
        if (themeLoaded) return;
        themeLoaded = true;
        cachedPanelSprite = Resources.Load<Sprite>("UI/Theme/RitualOrientationPanel");
        cachedButtonNormal = Resources.Load<Sprite>("UI/Theme/Button_Normal");
        cachedButtonHighlight = Resources.Load<Sprite>("UI/Theme/Button_Highlight");
        cachedButtonPressed = Resources.Load<Sprite>("UI/Theme/Button_Pressed");
    }

    public static Sprite GetRoundedPanelSprite()
    {
        EnsureThemeSprites();
        if (cachedPanelSprite) return cachedPanelSprite;
        cachedPanelSprite = CreateRoundedBorderSprite(
            128, 128, 22, 3,
            new Color(0.051f, 0.176f, 0.204f, 0.94f),
            new Color(0.886f, 0.741f, 0.475f, 0.75f));
        return cachedPanelSprite;
    }

    public static Sprite GetRoundedButtonSprite()
    {
        EnsureThemeSprites();
        if (cachedButtonNormal) return cachedButtonNormal;
        cachedButtonNormal = CreateRoundedBorderSprite(
            128, 64, 16, 2,
            new Color(0.110f, 0.275f, 0.285f, 0.96f),
            new Color(0.886f, 0.741f, 0.475f, 0.85f));
        return cachedButtonNormal;
    }

    private static void ApplySlicedSprite(Image image, Sprite sprite, float targetWidth)
    {
        if (!image || !sprite) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.preserveAspect = false;
        if (targetWidth > 1f)
            image.pixelsPerUnitMultiplier = sprite.rect.width / targetWidth;
    }

    public static RectTransform Create(Transform parent, Camera camera, out TMP_Text title, out TMP_Text body, out Button next, out TMP_Text nextLabel)
    {
        EnsureThemeSprites();

        var go = new GameObject("OrientationPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(TrackedDeviceGraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 20;

        var rect = go.GetComponent<RectTransform>();
        const float panelW = 880f;
        const float panelH = 520f;
        rect.sizeDelta = new Vector2(panelW, panelH);
        rect.localScale = Vector3.one * 0.00118f;

        var bg = go.AddComponent<Image>();
        ApplySlicedSprite(bg, GetRoundedPanelSprite(), panelW);

        // Subtle antique-gold eyebrow badge at top
        var badge = Text(rect, "SpeakerBadge", new Vector2(0, 198), new Vector2(680, 36), 20);
        badge.text = "•  TRIBAL GUIDE  •";
        badge.color = AccentGold;
        badge.characterSpacing = 6f;

        // Delicate antique-gold divider rule (matching CourtyardPolishUI proportions)
        var rule = new GameObject("GoldRule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(rect, false);
        var rr = rule.GetComponent<RectTransform>();
        rr.sizeDelta = new Vector2(220, 2);
        rr.anchoredPosition = new Vector2(0, 166);
        var ruleImg = rule.GetComponent<Image>();
        ruleImg.color = AccentGold;
        ruleImg.raycastTarget = false;

        title = Text(rect, "Title", new Vector2(0, 102), new Vector2(720, 68), 42);
        title.fontStyle = FontStyles.Normal;
        title.color = InkWarmIvory;

        body = Text(rect, "Instructions", new Vector2(0, -14), new Vector2(700, 156), 29);
        body.color = BodyMistTeal;
        body.lineSpacing = 8f;

        const float btnW = 460f;
        const float btnH = 88f;
        var b = new GameObject("Continue", typeof(RectTransform), typeof(Image), typeof(Button));
        b.transform.SetParent(rect, false);
        var br = b.GetComponent<RectTransform>();
        br.sizeDelta = new Vector2(btnW, btnH);
        br.anchoredPosition = new Vector2(0, -156);
        var bImg = b.GetComponent<Image>();
        var btnNormal = GetRoundedButtonSprite();
        ApplySlicedSprite(bImg, btnNormal, btnW);

        next = b.GetComponent<Button>();
        next.targetGraphic = bImg;
        if (cachedButtonHighlight && cachedButtonPressed)
        {
            next.transition = Selectable.Transition.SpriteSwap;
            next.spriteState = new SpriteState
            {
                highlightedSprite = cachedButtonHighlight,
                selectedSprite = cachedButtonHighlight,
                pressedSprite = cachedButtonPressed,
                disabledSprite = btnNormal
            };
        }
        else
        {
            var cb = next.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.14f, 1.12f, 1.04f, 1f);
            cb.pressedColor = new Color(0.84f, 0.86f, 0.88f, 1f);
            next.colors = cb;
        }

        nextLabel = Text(br, "Label", Vector2.zero, new Vector2(360, 64), 29);
        nextLabel.fontStyle = FontStyles.Normal;
        nextLabel.color = InkWarmIvory;

        return rect;
    }

    public static void StyleRolePanel(SelectPanel panel)
    {
        if (!panel) return;
        EnsureThemeSprites();
        var rootImg = panel.GetComponent<Image>();
        if (rootImg)
        {
            float w = rootImg.rectTransform.rect.width > 1f ? rootImg.rectTransform.rect.width : 1000f;
            ApplySlicedSprite(rootImg, GetRoundedPanelSprite(), w);
        }
        foreach (var btn in new[] { panel.MaleBtn, panel.WomanBtn })
        {
            if (!btn) continue;
            var img = btn.GetComponent<Image>();
            // Preserve authored Boy/Girl figure silhouette sprites; only style untextured fallback buttons.
            if (img && img.sprite == null)
            {
                float bw = img.rectTransform.rect.width > 1f ? img.rectTransform.rect.width : 304f;
                ApplySlicedSprite(img, GetRoundedButtonSprite(), bw);
            }
            var tmp = btn.GetComponentInChildren<TMP_Text>(true);
            if (tmp)
            {
                tmp.color = InkWarmIvory;
                tmp.fontStyle = FontStyles.Normal;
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
