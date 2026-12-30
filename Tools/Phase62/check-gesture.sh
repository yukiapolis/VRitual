#!/bin/bash
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
src="$here/../../Assets/Scripts/RitualWashGesture.cs"
if [[ -f "$here/RitualWashGesture.cs" ]]; then src="$here/RitualWashGesture.cs"; fi
u="${UNITY_EDITOR_CONTENTS:-/Applications/Unity/Hub/Editor/6000.0.63f1/Unity.app/Contents}"
m="$u/MonoBleedingEdge/lib/mono/4.5"
e="$u/Managed/UnityEngine"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
"$u/NetCoreRuntime/dotnet" "$u/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -nostdlib \
    -r:"$m/mscorlib.dll" -r:"$m/System.dll" -r:"$m/System.Core.dll" \
    -r:"$m/Facades/netstandard.dll" -r:"$e/UnityEngine.CoreModule.dll" \
    -target:exe -out:"$work/replay.exe" "$src" "$here/WashGestureReplay.cs"
MONO_PATH="$e" "$u/MonoBleedingEdge/bin/mono" "$work/replay.exe"
