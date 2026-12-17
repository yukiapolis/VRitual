using UnityEditor;using UnityEngine;using UnityEngine.InputSystem;using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Editor-only, one-time initialization of untouched Simulator defaults. Hardware is never modified.
[InitializeOnLoad]public static class LobbySimulatorRestPose
{
 static bool done;
 static LobbySimulatorRestPose(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode)done=false;};}
 static void Tick(){if(done||!Application.isPlaying)return;var body=Object.FindFirstObjectByType<LobbyPlayerBody>();if(!body||!body.Ready)return;var sim=Object.FindFirstObjectByType<XRDeviceSimulator>();if(!sim)return;var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var field=sim.GetType().GetField("m_HMDState",flags);var head=(XRSimulatedHMDState)field.GetValue(sim);
 foreach(var left in new[]{true,false}){var f=sim.GetType().GetField(left?"m_LeftControllerState":"m_RightControllerState",flags);var state=(XRSimulatedControllerState)f.GetValue(sim);var initial=new Vector3(left?-.1f:.1f,-.05f,.3f);if(Vector3.Distance(state.devicePosition-head.centerEyePosition,initial)<.08f){state.devicePosition=head.centerEyePosition+new Vector3(left?-.23f:.23f,-.45f,.25f);f.SetValue(sim,state);}}
 done=true;
 }
}
