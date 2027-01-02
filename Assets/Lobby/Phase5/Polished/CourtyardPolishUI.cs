using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// LobbyOrientation creates a single, reusable panel in Start. Dress that instance
// after creation and leave all of its visibility, placement, text and input to it.
[DefaultExecutionOrder(110), DisallowMultipleComponent, RequireComponent(typeof(LobbyOrientation))]
public sealed class CourtyardPolishUI : MonoBehaviour
{
    public Sprite selectPanel, orientationPanel, normal, highlight, pressed, star, ripple;

    static readonly Color Ink = new Color32(255, 246, 220, 255);
    static readonly Color Rule = new Color32(226, 189, 121, 255);

    LobbyOrientation lobby;
    float firstPoseTime = -1f;

    Button action;
    bool showingAction;

    void Start()
    {
        lobby = GetComponent<LobbyOrientation>();
        var select = lobby.rolePanel.GetComponentInChildren<SelectPanel>(true);
        var card = transform.Find("OrientationPanel") as RectTransform;
        if (!select || !card || !selectPanel || !orientationPanel || !normal ||
            !highlight || !pressed || !star || !ripple)
        {
            Debug.LogError("[CourtyardPolishUI] Incomplete courtyard UI binding.", this);
            return;
        }

        // The original startup skin assigns a temporary sprite and label tint.
        PanelImage(select.GetComponent<Image>(), selectPanel);
        RoleLabel(select.MaleBtn);
        RoleLabel(select.WomanBtn);

        PanelImage(card.GetComponent<Image>(), orientationPanel);
        Divider(card.Find("GoldRule"));
        Typography(card.Find("Title").GetComponent<TMP_Text>(), 44, Ink);
        var body = card.Find("Instructions").GetComponent<TMP_Text>();
        Typography(body, 30, new Color32(215, 234, 229, 255));
        body.lineSpacing = 8;
        action = card.Find("Continue").GetComponent<Button>();
        StyleButton(action, 468, 94);
        var label = action.GetComponentInChildren<TMP_Text>(true);
        Frame(label.rectTransform, 374, 74, 0);
        Typography(label, 29, Ink);
        Reflow(action.gameObject.activeSelf);
    }

    // The existing controller toggles the same Continue button for help-only cards.
    void LateUpdate()
    {
        if (action && action.gameObject.activeSelf != showingAction) Reflow(!showingAction);
    }

    // The XR provider can replace the default camera height after LateUpdate.
    // Correct only the first substantial change at startup. Never follow the head.
    void OnEnable() => RenderPipelineManager.beginCameraRendering += SetInitialHeight;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= SetInitialHeight;

    void SetInitialHeight(ScriptableRenderContext _, Camera camera)
    {
        if (!lobby || camera != lobby.viewer || !lobby.rolePanel) return;
        if (firstPoseTime >= 0f && (!lobby.CanChoose || Time.unscaledTime - firstPoseTime > .6f))
        {
            RenderPipelineManager.beginCameraRendering -= SetInitialHeight;
            return;
        }
        if (!lobby.CanChoose) return;
        if (firstPoseTime < 0f) firstPoseTime = Time.unscaledTime;
        var panel = lobby.rolePanel.transform;
        var center = panel.position;
        float target = camera.transform.position.y - .14f;
        if (Mathf.Abs(center.y - target) < .10f) return;
        center.y = target;
        panel.position = center;
        RenderPipelineManager.beginCameraRendering -= SetInitialHeight;
    }

    void Reflow(bool withAction)
    {
        showingAction = withAction;
        var card = action.transform.parent;
        Frame((RectTransform)card.Find("Title"), 712, 68, withAction ? 118 : 76);
        Frame((RectTransform)card.Find("GoldRule"), 176, 2, withAction ? 185 : 150);
        Frame((RectTransform)card.Find("Instructions"), 710, 154, withAction ? 0 : -38);
        Frame((RectTransform)card.Find("Continue"), 468, 94, -148);
    }

    static void Frame(RectTransform rect, float width, float height, float y)
    {
        rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0, y);
    }

    static void Divider(Transform rule)
    {
        var image = rule.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = Rule;
    }

    static void Typography(TMP_Text text, float size, Color color)
    {
        text.fontStyle = FontStyles.Normal;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
    }

    static void PanelImage(Image image, Sprite sprite)
    {
        image.sprite = sprite;
        image.color = Color.white;
        image.type = Image.Type.Sliced;
        image.preserveAspect = false;
        // Keep the original corner proportions in this canvas' local units.
        image.pixelsPerUnitMultiplier = sprite.rect.width / image.rectTransform.rect.width;
    }

    void StyleButton(Button button, float width, float height)
    {
        var image = button.GetComponent<Image>();
        image.rectTransform.sizeDelta = new Vector2(width, height);
        PanelImage(image, normal);
        image.raycastTarget = true;
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = highlight,
            selectedSprite = highlight,
            pressedSprite = pressed,
            disabledSprite = normal
        };
    }

    static void RoleLabel(Button button)
    {
        var label = button.GetComponentInChildren<TMP_Text>(true);
        Frame(label.rectTransform, 244, 62, 0);
        Typography(label, 31, Ink);
    }

#if UNITY_EDITOR
    // Serialized on the courtyard instance, without replacing the original two
    // Buttons or adding click listeners. Header and labels keep the authored copy.
    public void PrepareRolePanel(SelectPanel panel)
    {
        Frame((RectTransform)panel.transform, 1000, 666.667f, 0);
        PanelImage(panel.GetComponent<Image>(), selectPanel);
        var title = panel.transform.Find("Header").GetComponent<TMP_Text>();
        Frame(title.rectTransform, 768, 78, 177);
        Typography(title, 51, Ink);
        var rule = panel.transform.Find("Top");
        Frame((RectTransform)rule, 182, 2, 242);
        Divider(rule);

        var group = panel.MaleBtn.transform.parent.GetComponent<HorizontalLayoutGroup>();
        Frame((RectTransform)group.transform, 1000, 76, -200);
        group.childAlignment = TextAnchor.MiddleCenter;
        group.childForceExpandWidth = group.childForceExpandHeight = false;
        group.childControlWidth = group.childControlHeight = false;
        group.spacing = 78;
        PrepareRole(panel.MaleBtn, star);
        PrepareRole(panel.WomanBtn, ripple);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
    }

    void PrepareRole(Button button, Sprite icon)
    {
        StyleButton(button, 304, 76);
        RoleLabel(button);
        var existing = button.transform.Find("RoleIcon");
        var picture = existing ? existing.GetComponent<Image>() :
            new GameObject("RoleIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        picture.gameObject.layer = button.gameObject.layer;
        picture.transform.SetParent(button.transform, false);
        Frame(picture.rectTransform, 246, 246, 184);
        picture.sprite = icon;
        picture.preserveAspect = true;
        picture.color = Color.white;
        // The emblem is part of the same selectable for XR hover and clicks.
        picture.raycastTarget = true;
    }
#endif
}
