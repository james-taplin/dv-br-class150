#!/bin/bash
# Builds and checks the Class 150. Run from Git Bash:  tools/class150.sh <step> [arguments]
#
#   build <new folder>      build both cars in Unity, run its own checks and export (ten to twenty minutes)
#   check <build folder>    every check on the exported file
#   drive <build folder>    drive the built cars on the game's own simulation library
#   helper <folder>         compile the small helper DLL (runtime/) into a folder
#   test                    test the helper without the game
#   package <build folder>  make build/DVRT_Class150_<version>.zip, ready to install
#
# Set CLASS150_UNITY and CLASS150_GAME if yours are not in the usual places. Nothing here touches the game's folders.
# Needs Unity 2019.4.40f1 with CCL's CarCreator in the project, Python with UnityPy and numpy, and the installed game with
# Unity Mod Manager and Custom Car Loader.
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"; PROJECT="$HERE/UnityProject"; win() { cygpath -w "$1"; }
UNITY="${CLASS150_UNITY:-/c/Program Files/Unity/Hub/Editor/2019.4.40f1/Editor/Unity.exe}"; GAME="${CLASS150_GAME:-/c/Program Files (x86)/Steam/steamapps/common/Derail Valley}"
export CLASS150_GAME="$(cygpath -m "$GAME")"; CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe; step="$1"; shift

unity_()   # method, log: runs it, shows errors and fails if Unity did
{
    "$UNITY" -batchmode -projectPath "$(win "$PROJECT")" -executeMethod "$1" -logFile "$(win "$2")"; local code=$?
    grep -a "error CS\|Exception" "$2" | sort -u | head -20; return $code
}
helper_()  # folder
{
    local m="$GAME/DerailValley_Data/Managed" refs=() r; mkdir -p "$1"
    for r in Assembly-CSharp UnityEngine UnityEngine.CoreModule DV.ThingTypes DV.Utils DV.UI DV.RailTrack DV.PointSet net.smkd.vector3d DV.Telemetry DV.Common UnityModManager/UnityModManager UnityModManager/0Harmony; do refs+=("-reference:$(win "$m/$r.dll")"); done
    "$CSC" -nologo -target:library -optimize+ "-out:$(win "$1/DVRTClass150.dll")" "${refs[@]}" "$(win "$HERE/runtime/Main.cs")" "$(win "$HERE/runtime/CabRuntimeFixes.cs")" "$(win "$HERE/runtime/PassengerJobLengths.cs")" "$(win "$HERE/runtime/TunnelCoupling.cs")"
}

case "$step" in
build)   [ -n "$1" ] && [ ! -e "$1" ] || { echo "give a new folder"; exit 1; }; [ -d "$PROJECT/Assets/CarCreator" ] || { echo "import CCL's CarCreator into UnityProject first"; exit 1; }
         mkdir -p "$1"; out="$(realpath "$1")"; export CLASS150_BUILD_OUT="$(cygpath -m "$out")" CLASS150_WORK="$(cygpath -m "$out/work")"
         unity_ Class150Build.Run "$out/unity.log"; code=$?; grep -a "PASS\|Exception" "$out/build_report.txt"; cat "$out/result.json"; echo; exit $code ;;
check)   out="$(cygpath -m "$(realpath "$1")")"; b="$out/dvrt_class150/ccl_bundle"; mkdir -p "$out/checks"; cd "$HERE/checks" || exit 1; pids=(); names=(bundle dry fittings tunnels inside details); bad=0
         python bundle.py "$b" "$out/checks" > "$out/checks/bundle.log" 2>&1 & pids+=($!); python dry.py "$b" "$out/checks" > "$out/checks/dry.log" 2>&1 & pids+=($!); python fittings.py "$b" "$out/checks/fittings.json" > "$out/checks/fittings.log" 2>&1 & pids+=($!)
         python tunnels.py "$b" "$out/checks/tunnels.json" > "$out/checks/tunnels.log" 2>&1 & pids+=($!); python inside.py "$b" "$out/checks/inside.json" > "$out/checks/inside.log" 2>&1 & pids+=($!); python details.py "$b" "$out/checks/details.json" > "$out/checks/details.log" 2>&1 & pids+=($!)
         for i in 0 1 2 3 4 5; do if wait "${pids[$i]}"; then echo "PASS ${names[$i]}"; else echo "FAIL ${names[$i]}, see $out/checks/${names[$i]}.log"; bad=1; fi; done; exit $bad ;;
drive)   out="$(realpath "$1")"; mkdir -p "$out/drive"; CLASS150_DRIVE_OUT="$(cygpath -m "$out/drive")" unity_ Class150DriveProbe.RunFromCommandLine "$out/drive/unity.log"; code=$?; [ $code = 0 ] && echo "PASS drive" || echo "FAIL drive"; exit $code ;;
helper)  helper_ "$1" ;;
test)    t="$HERE/build/test"; mkdir -p "$t"; "$CSC" -nologo -target:exe "-out:$(win "$t/RadioSpawnTests.exe")" "$(win "$HERE/runtime/Main.cs")" "$(win "$HERE/runtime/tests/GameApiStubs.cs")" "$(win "$HERE/runtime/tests/RadioSpawnTests.cs")" && "$t/RadioSpawnTests.exe" || exit 1
         h="$GAME/DerailValley_Data/Managed/UnityModManager/0Harmony.dll"; cp "$h" "$t/" || exit 1
         for n in PassengerJobLengths TunnelCoupling; do "$CSC" -nologo -target:exe "-out:$(win "$t/${n}Tests.exe")" "-reference:$(win "$h")" "$(win "$HERE/runtime/$n.cs")" "$(win "$HERE/runtime/tests/${n}Tests.cs")" && "$t/${n}Tests.exe" || exit 1; done ;;
package) out="$(realpath "$1")"; grep -q '"exported":true' "$out/result.json" || { echo "that build did not finish"; exit 1; }
         helper_ "$HERE/build/helper" && python "$(win "$HERE/tools/package.py")" "$(win "$out")" ;;
*)       sed -n '2,14p' "${BASH_SOURCE[0]}"; exit 1 ;;
esac
