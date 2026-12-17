using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class RitualEntryFade : MonoBehaviour
{
    const float DistancePastNearPlane = .025f;
    const float FadeOutSeconds = .35f;
    const float FadeInSeconds = 1f;
    const float PlacementTimeoutSeconds = 8f;
    const float SceneLoadTimeoutSeconds = 20f;
    Canvas overlay;
    Image black;
    Camera viewer;
    string destinationPath;
    bool destinationLoaded;

    public static void Load(string scenePath, Camera source, Action<bool> onLoadProblem)
    {
        var root = new GameObject("RitualEntryFade", typeof(RectTransform), typeof(Canvas));
        DontDestroyOnLoad(root);
        var fade = root.AddComponent<RitualEntryFade>();
        fade.overlay = root.GetComponent<Canvas>();
        fade.overlay.renderMode = RenderMode.WorldSpace;
        fade.overlay.sortingOrder = short.MaxValue;
        ((RectTransform)root.transform).sizeDelta = Vector2.one;
        fade.black = root.AddComponent<Image>();
        fade.black.raycastTarget = false;
        fade.SetOpacity(0f);
        fade.Bind(source);
        fade.destinationPath = scenePath;
        fade.StartCoroutine(fade.ChangeScene(onLoadProblem));
    }

    IEnumerator ChangeScene(Action<bool> onLoadProblem)
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        yield return FadeTo(1f);

        var operation = TryStartSceneLoad();
        if (operation != null)
        {
            float deadline = Time.realtimeSinceStartup + SceneLoadTimeoutSeconds;
            while (!operation.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (!operation.isDone)
            {
                // Leave the pending operation alone and prevent a second scene load.
                onLoadProblem?.Invoke(false);
                yield return FadeTo(0f, stopWhenDestinationLoads: true);
                yield return operation;
            }
        }

        if (!destinationLoaded)
        {
            onLoadProblem?.Invoke(true);
            yield return FadeTo(0f);
            Destroy(gameObject);
            yield break;
        }

        var arrival = FindFirstObjectByType<RitualArrivalPlacement>();
        float placementDeadline = Time.realtimeSinceStartup + PlacementTimeoutSeconds;
        while (arrival && !arrival.StandingPlacementReady && arrival.Failure == null
            && !arrival.WaitingForStandingCalibration)
        {
            if (!arrival.isActiveAndEnabled || Time.realtimeSinceStartup >= placementDeadline)
            {
                arrival.FailPlacement("The entry scene could not align the player's body.");
                break;
            }
            yield return null;
        }
        yield return FadeTo(0f);
        Destroy(gameObject);
    }

    AsyncOperation TryStartSceneLoad()
    {
        try
        {
            return SceneManager.LoadSceneAsync(destinationPath, LoadSceneMode.Single);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[EntryFade] " + exception.Message, this);
            return null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != destinationPath) return;
        destinationLoaded = true;
        SetOpacity(1f);
        var player = FindFirstObjectByType<PlayerController>();
        Bind(player && player.controlledCamera ? player.controlledCamera.GetComponent<Camera>() : Camera.main);
    }

    void Bind(Camera camera)
    {
        viewer = camera ? camera : FindFirstObjectByType<Camera>();
        overlay.worldCamera = viewer;
        LateUpdate();
    }

    void LateUpdate()
    {
        if (!viewer) return;
        float distance = viewer.nearClipPlane + DistancePastNearPlane;
        var view = viewer.transform;
        transform.SetPositionAndRotation(view.position + view.forward * distance, view.rotation);
        // Keep the plane wide enough to cover both eye frusta, including asymmetric projections.
        transform.localScale = Vector3.one * distance * 10f;
    }

    IEnumerator FadeTo(float target, bool stopWhenDestinationLoads = false)
    {
        float start = black.color.a;
        float duration = target > start ? FadeOutSeconds : FadeInSeconds;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            if (stopWhenDestinationLoads && destinationLoaded) yield break;
            SetOpacity(Mathf.SmoothStep(start, target, elapsed / duration));
            yield return null;
        }
        if (!stopWhenDestinationLoads || !destinationLoaded) SetOpacity(target);
    }

    void SetOpacity(float alpha) => black.color = new Color(0f, 0f, 0f, alpha);

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;
}
