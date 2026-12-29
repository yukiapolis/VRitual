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
assemblies=Library/ScriptAssemblies
input=$assemblies/Unity.InputSystem.dll
session=Assets/Scripts/RitualSession.cs
# Avoid blocking the Unity owner on iCloud downloads. Only use cached inputs for offline checks.
if [[ $(stat -f %Sf "$input") = *dataless* ]]; then
    for cached in Library/Bee/artifacts/*E.dag/Unity.InputSystem.dll; do
        if [[ -f "$cached" && $(stat -f %z "$cached") = $(stat -f %z "$input") ]]; then
            input=$cached
            echo "Input System reference from $input"
            break
        fi
    done
fi
if [[ $(stat -f %Sf "$session") = *dataless* ]]; then
    git show "HEAD:$session" > "$work/RitualSession.cs"
    session="$work/RitualSession.cs"
    echo "RitualSession reference from HEAD"
fi
csc -target:library -nowarn:0436 -out:"$work/phase5.dll" -define:ENABLE_INPUT_SYSTEM,UNITY_EDITOR \
    -r:$assemblies/Assembly-CSharp{,-Editor}.dll -r:"$input" \
    -r:$assemblies/{Unity.TextMeshPro,UnityEngine.UI,Unity.XR.OpenXR,Unity.XR.Interaction.Toolkit,Unity.XR.CoreUtils}.dll \
    -r:$e/UnityEngine.{Core,Physics,XR,InputLegacy,Animation,Audio,ParticleSystem,TextRendering,IMGUI,UI,Input,ImageConversion}Module.dll \
    -r:$e/UnityEditor.CoreModule.dll "$session" \
    Assets/Scripts/{RitualOrientationPanel,LobbyOrientationPanel,LobbyMirrorFlow,LobbyPlanarMirror,LobbySocial*,LobbyStar*}.cs \
    Assets/Scripts/{LobbyGuideBehavior,LobbyGuideFlow,LobbyOrientation,SelectPanel}.cs \
    Assets/Scripts/{LobbyVillagerChatter,LobbyProximityAmbientVoice,LobbyElderBehavior}.cs \
    Assets/Editor/{RitualPlayModeEntry,RitualSimulatorWalkthrough,Phase5CourtyardAcceptance}.cs
csc -target:exe -out:"$work/replay.exe" Assets/Scripts/{LobbyMirrorFlow,LobbyStarSequence,LobbySocialState}.cs Tools/Phase5/Replay.cs
"$u/MonoBleedingEdge/bin/mono" "$work/replay.exe"
