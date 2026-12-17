using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only smoke checks invoke the real buttons and inspect the loaded scene.
internal static class RitualRoleSelectionValidation
{
    [MenuItem("Tools/VRitual/Validation/Choose Girl")]
    private static void Girl() => Choose(Gender.Woman);
    [MenuItem("Tools/VRitual/Validation/Choose Boy")]
    private static void Boy() => Choose(Gender.Male);

    private static void Choose(Gender expected)
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "Select")
        {
            Debug.LogError("[RoleSelectionTest] Start Play and wait for Select first.");
            return;
        }
        SelectPanel panel = Object.FindFirstObjectByType<SelectPanel>();
        if (panel == null || panel.MaleBtn == null || panel.WomanBtn == null)
        {
            Debug.LogError("[RoleSelectionTest] Missing panel or buttons.");
            return;
        }
        void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main") return;
            SceneManager.sceneLoaded -= Loaded;
            PublicAtribuite role = Object.FindFirstObjectByType<PublicAtribuite>();
            bool pass = role != null && RitualSession.HasSelection &&
                RitualSession.SelectedGender == expected && role.CurrentGender == expected &&
                role.PlayerMaleModel != null && role.PlayerWomanModel != null &&
                role.PlayerMaleModel.activeSelf == (expected == Gender.Male) &&
                role.PlayerWomanModel.activeSelf == (expected == Gender.Woman) &&
                !role.enableRuntimeSwitch;
            var player = Object.FindFirstObjectByType<PlayerController>();
            var body = role == null ? null : (expected == Gender.Male ? role.PlayerMaleModel : role.PlayerWomanModel);
            var animator = role == null ? null : (expected == Gender.Male ? role.PlayerMaleAnimator : role.PlayerWomanAnimator);
            bool bindingPass = player != null && body != null && animator != null &&
                player.playerVisualRoot == body.transform && player.playerAnimator == animator &&
                player.playerIK == animator.GetComponent<UniversalIKController>() && player.playerIK != null &&
                player.poseController != null && player.poseController.additionalAnimators.Length == 0;
            if (bindingPass)
            {
                var pose = new SerializedObject(player.poseController);
                bindingPass = pose.FindProperty("playerAnimator").objectReferenceValue == animator;
            }
            pass &= bindingPass;
            Debug.Log("[PlayerBodyTest] " + (bindingPass ? "PASS" : "FAIL") + " role=" + expected);
            string message = "[RoleSelectionTest] " + (pass ? "PASS" : "FAIL") +
                " role=" + expected + "; scene=" + scene.name +
                "; manager=" + (role != null ? role.CurrentGender.ToString() : "missing") +
                "; boysBody=" + (role != null && role.PlayerMaleModel != null && role.PlayerMaleModel.activeSelf) +
                "; girlsBody=" + (role != null && role.PlayerWomanModel != null && role.PlayerWomanModel.activeSelf);
            if (pass) Debug.Log(message); else Debug.LogError(message);
        }
        SceneManager.sceneLoaded += Loaded;
        if (expected == Gender.Woman) panel.WomanBtn.onClick.Invoke();
        else panel.MaleBtn.onClick.Invoke();
    }
}
