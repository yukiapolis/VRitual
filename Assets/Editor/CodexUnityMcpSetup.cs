// Editor-only connection setup; does not modify scenes or runtime behaviour.
using UnityEditor;
using UnityEngine;
using MCPForUnity.Editor.Services;

[InitializeOnLoad]
internal static class CodexUnityMcpSetup
{
    private const string SessionKey = "VRitual.CodexUnityMcp.Configured";
    static CodexUnityMcpSetup()
    {
        if (!SessionState.GetBool(SessionKey, false))
            EditorApplication.delayCall += Connect;
    }

    [MenuItem("Tools/Codex/Connect Unity MCP")]
    private static async void Connect()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Connect;
            return;
        }
        try
        {
            EditorPrefs.SetBool("MCPForUnity.UseHttpTransport", true);
            EditorPrefs.SetString("MCPForUnity.HttpTransportScope", "local");
            EditorPrefs.SetString("MCPForUnity.HttpUrl", "http://127.0.0.1:8080");
            EditorPrefs.SetString("MCPForUnity.UvxPath", "/opt/homebrew/bin/uvx");
            bool connected = await MCPServiceLocator.Bridge.StartAsync();
            SessionState.SetBool(SessionKey, connected);
            Debug.Log("[Codex Unity MCP] Connection " + (connected ? "ready." : "not ready; use Tools/Codex/Connect Unity MCP to retry."));
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Codex Unity MCP] " + ex.Message);
        }
    }
}
