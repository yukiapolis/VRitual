using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CourtyardPolishUIBinding
{
    const string UIRoot = "Assets/Lobby/Phase5/Polished/UI/";

    static Sprite Read(string name, Vector4 border)
    {
        var path = UIRoot + name + ".png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite || sprite.border != border || sprite.pixelsPerUnit != 100f)
            throw new InvalidOperationException("Verify Sprite (Single), 100 PPU and border on " + path);
        return sprite;
    }

    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            scene.path != "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity")
            throw new InvalidOperationException("Apply the skin only in the courtyard in Edit Mode.");
        var lobby = scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<LobbyOrientation>(true)).Single();
        var select = lobby.rolePanel.GetComponentInChildren<SelectPanel>(true);
        if (!select || select.gameObject.scene != scene || !select.MaleBtn || !select.WomanBtn ||
            select.MaleBtn.transform.parent != select.WomanBtn.transform.parent ||
            !select.MaleBtn.transform.parent.GetComponent<HorizontalLayoutGroup>() ||
            !select.transform.Find("Header") || !select.transform.Find("Top"))
            throw new InvalidOperationException("Unexpected courtyard role panel layout.");

        var outer = Vector4.one * 168f;
        var inner = new Vector4(96, 52, 96, 52);
        var plate = Read("SelectPanel", outer);
        var card = Read("RitualOrientationPanel", outer);
        var normal = Read("Button_Normal", inner);
        var focus = Read("Button_Highlight", inner);
        var pressed = Read("Button_Pressed", inner);
        var star = Read("Role_Star", Vector4.zero);
        var ripple = Read("Role_Ripple", Vector4.zero);

        var skin = lobby.GetComponent<CourtyardPolishUI>();
        if (!skin) skin = lobby.gameObject.AddComponent<CourtyardPolishUI>();
        skin.selectPanel = plate;
        skin.orientationPanel = card;
        skin.normal = normal;
        skin.highlight = focus;
        skin.pressed = pressed;
        skin.star = star;
        skin.ripple = ripple;
        skin.PrepareRolePanel(select);
        EditorUtility.SetDirty(skin);
        EditorSceneManager.MarkSceneDirty(scene);
    }
}
