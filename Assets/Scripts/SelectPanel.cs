using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SelectPanel : MonoBehaviour
{
    public Button MaleBtn, WomanBtn;
    [SerializeField] private string ritualScenePath="Assets/Scenes/Main.unity";
    public string DestinationScenePath=>ritualScenePath;
    private bool isLoading;
    private LobbyOrientation orientation;
    private RectTransform loadProblemPanel;

    private void Awake()
    {
        if (MaleBtn == null || WomanBtn == null)
        {
            Debug.LogError("[RoleSelection] Both role buttons must be assigned.", this);
            return;
        }
        orientation = FindFirstObjectByType<LobbyOrientation>();
        SetLabel(WomanBtn, "Female role");
        SetLabel(MaleBtn, "Male role");
        if (orientation)
        {
            MaleBtn.gameObject.AddComponent<HapticRolePointer>();
            WomanBtn.gameObject.AddComponent<HapticRolePointer>();
        }
        MaleBtn.onClick.AddListener(ChooseBoy);
        WomanBtn.onClick.AddListener(ChooseGirl);
    }

    private void Update()
    {
        if (isLoading) return;
        bool ready = orientation ? orientation.CanChoose : RitualBodyCalibration.Calibrated;
        if (MaleBtn) MaleBtn.interactable = ready;
        if (WomanBtn) WomanBtn.interactable = ready;
    }

    private void ChooseBoy() => ChooseRole(Gender.Male);
    private void ChooseGirl() => ChooseRole(Gender.Woman);

    private void ChooseRole(Gender gender)
    {
        if (isLoading) return;
        if (orientation)
        {
            if (!orientation.CanChoose) return;
            var button = gender == Gender.Male ? MaleBtn : WomanBtn;
            orientation.ChooseRole(gender);
            button.GetComponent<HapticRolePointer>()?.Accepted();
            return;
        }
        if (!RitualBodyCalibration.Calibrated) return;
        if (!Application.CanStreamedLevelBeLoaded(ritualScenePath))
        {
            Debug.LogWarning("[RoleSelection] Destination scene is missing from Build Settings: " + ritualScenePath, this);
            ShowLoadProblem(canRetry: true);
            return;
        }
        isLoading = true;
        RitualSession.SelectRole(gender);
        MaleBtn.interactable = false;
        WomanBtn.interactable = false;
        Debug.Log("[RoleSelection] Selected " + gender + "; loading "+ritualScenePath+".");
        RitualEntryFade.Load(ritualScenePath, FindViewer(), ShowLoadProblem);
    }

    private Camera FindViewer()
    {
        var lobby = FindFirstObjectByType<LobbyOrientation>();
        return lobby && lobby.viewer ? lobby.viewer : Camera.main;
    }

    private void ShowLoadProblem(bool canRetry)
    {
        if (!this) return;
        if (loadProblemPanel) Destroy(loadProblemPanel.gameObject);
        if (canRetry) RitualSession.ClearRoleSelection();

        var viewer = FindViewer();
        if (!viewer)
        {
            isLoading = !canRetry;
            return;
        }

        isLoading = true;
        MaleBtn.interactable = WomanBtn.interactable = false;
        loadProblemPanel = RitualOrientationPanel.Create(transform, viewer, out var title, out var body,
            out var button, out var label);
        loadProblemPanel.name = "SceneLoadProblem";
        title.text = canRetry ? "The ritual scene could not load" : "The ritual scene is taking longer to load";
        body.text = canRetry ? "Return to role selection to try again."
            : "You can wait for it to open or exit the experience.";
        label.text = canRetry ? "Back to role selection" : "Exit";
        var forward = Vector3.ProjectOnPlane(viewer.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        loadProblemPanel.SetPositionAndRotation(viewer.transform.position + forward * 1.05f,
            Quaternion.LookRotation(forward));

        if (canRetry)
            button.onClick.AddListener(() =>
            {
                Destroy(loadProblemPanel.gameObject);
                loadProblemPanel = null;
                isLoading = false;
            });
        else
            button.onClick.AddListener(ExitExperience);
    }

    private static void ExitExperience()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void SetLabel(Button button, string value)
    {
        TMP_Text tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.text = value;
        else
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.text = value;
        }
    }

    private void OnDestroy()
    {
        if (MaleBtn != null) MaleBtn.onClick.RemoveListener(ChooseBoy);
        if (WomanBtn != null) WomanBtn.onClick.RemoveListener(ChooseGirl);
    }
}
