#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
repo="$(cd ../.. && pwd)"
u="${UNITY_EDITOR_CONTENTS:-/Applications/Unity/Hub/Editor/6000.0.63f1/Unity.app/Contents}"
m="$u/MonoBleedingEdge/lib/mono/4.5"
e="$u/Managed/UnityEngine"
build="$(mktemp -d)"
trap 'rm -rf "$build"' EXIT
bash "$repo/Tools/Phase62/check-gesture.sh"
csc=("$u/NetCoreRuntime/dotnet" "$u/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -nostdlib -target:exe -r:"$m/mscorlib.dll" -r:"$m/System.dll" -r:"$m/System.Core.dll")
"${csc[@]}" -define:UNITY_STANDALONE_OSX -out:"$build/response.exe" "$repo/Assets/Scripts/RitualMealResponse.cs" "$repo/Assets/Scripts/RitualNutInteraction.cs" Fakes.cs Cases.cs
"$u/MonoBleedingEdge/bin/mono" "$build/response.exe"
# Isolate the same reach and sip functions the scene uses. No device requests.
python3 - "$repo/Assets/Scripts/RitualDrinkPreview.cs" "$build/Cup.cs" <<'PY'
import sys
from pathlib import Path as P
s=P(sys.argv[1]).read_text()
a=s.index('    struct Reach')
b=s.index('    bool HeadTracked',a)
c=s.index('    public void EvaluateDrinkingPose')
d=s.index('    public Vector3 CupPalmTarget',c)
P(sys.argv[2]).write_text('''using UnityEngine;
using System;
public class Probe {
    static class Time {public static float unscaledDeltaTime;}
    static class RitualWatchAgain {public static bool SuppressInput=false;}
    bool trackedWrist=false,Declined=false;
    float SipHold, LowerHold, sipHeight=.9f, pickupHeight=.6f,trackedSipHeight=.9f;
    string Stage;
    Vector3 PlayerLipOffset=>Vector3.zero;
    Vector3 TrackedCupCenter()=>Vector3.zero;
'''+s[a:b]+s[c:d]+P('CupReplay.cs.inc').read_text())
PY
"${csc[@]}" -r:"$m/Facades/netstandard.dll" -r:"$e/UnityEngine.CoreModule.dll" -out:"$build/cup.exe" "$build/Cup.cs"
MONO_PATH="$e" "$u/MonoBleedingEdge/bin/mono" "$build/cup.exe"
