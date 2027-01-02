#!/bin/bash
# Runs outside the Editor. Requires the project's existing ScriptAssemblies.
set -eu
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
u=/Applications/Unity/Hub/Editor/6000.0.63f1/Unity.app/Contents
m=$u/MonoBleedingEdge/lib/mono/4.5
e=$u/Managed/UnityEngine
csc(){ "$u/NetCoreRuntime/dotnet" "$u/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -nostdlib -r:$m/mscorlib.dll -r:$m/System.dll -r:$m/System.Core.dll -r:$m/Facades/netstandard.dll "$@"; }
csc -target:library -nowarn:0436 -r:Library/ScriptAssemblies/Assembly-CSharp.dll -r:Library/ScriptAssemblies/Unity.TextMeshPro.dll -r:Library/ScriptAssemblies/UnityEngine.UI.dll -r:$e/UnityEngine.UIModule.dll -out:"$work/seq20.dll" -define:ENABLE_INPUT_SYSTEM -r:$e/UnityEngine.CoreModule.dll -r:$e/UnityEngine.PhysicsModule.dll -r:$e/UnityEngine.XRModule.dll -r:$e/UnityEngine.InputLegacyModule.dll -r:$e/UnityEngine.AnimationModule.dll -r:$e/UnityEngine.AudioModule.dll -r:$e/UnityEngine.ParticleSystemModule.dll -r:$e/UnityEngine.TextRenderingModule.dll -r:$e/UnityEngine.IMGUIModule.dll -r:Library/ScriptAssemblies/Unity.InputSystem.dll -r:Library/ScriptAssemblies/Unity.XR.OpenXR.dll -r:Library/ScriptAssemblies/Unity.XR.Interaction.Toolkit.dll Assets/Scripts/{RitualXRInput,LobbySocial*,LobbyStar*,LobbyAttentionController,LobbyPlayerGestureDetector,LobbyGuideBehavior,LobbyGuideFlow,LobbyOrientation,SelectPanel,RitualSession,RitualOrientationPanel,LobbyVillagerChatter,LobbyProximityAmbientVoice,LobbyElderBehavior}.cs Assets/CourtyardMotion/CourtyardCast.cs -r:$e/UnityEditor.CoreModule.dll -r:Library/ScriptAssemblies/Assembly-CSharp-Editor.dll Assets/Editor/{RitualSimulatorWalkthrough,RitualPlayModeEntry}.cs
csc -target:exe -out:"$work/seq20test.exe" Assets/Scripts/{LobbySocialState,LobbyGuideFlow,LobbyStarSequence,LobbySocialCues,LobbyPlayerGestureDetector}.cs Tools/Phase4/EncounterReplay.cs
"$u/MonoBleedingEdge/bin/mono" "$work/seq20test.exe"
