#!/usr/bin/env bash
# QA 자동 플레이: 빌드 후 실행. 사용 (프로젝트 루트에서):
#   bash tools/qa/qa.sh --seeds 1-40 --ch knight --trace       # 런 40개 → tools/qa/out/
#   bash tools/qa/qa.sh --seeds 1-8 --audit 0.1                # 효율 감사(오라클 대비 %) 포함, 느림
#   bash tools/qa/qa.sh --fast --seeds 1-100 --ch all          # 빠른 설정
#   bash tools/qa/qa.sh --seeds 7 --one                        # 한 런 최대한 빨리 (2턴 앞보기 + 프로세스 4개로 한 런)
#   bash tools/qa/qa.sh --seeds 1-8 --depth 1                  # 예전 한 턴 앞보기 (비교용)
#   python tools/qa/review.py tools/qa/out                     # 리뷰 리포트 (out/report.md)
# PC에 .NET SDK가 없으면 Unity에 든 dotnet + Roslyn(csc)으로 직접 컴파일한다 (compile-check.sh와 같은 방식).
set -eu
export MSYS_NO_PATHCONV=1
cd "$(dirname "$0")"
OUT="${DKQA_BUILD:-${TEMP:-/tmp}/dkqa_build}"; mkdir -p "$OUT"
ED="${UNITY_EDITOR_DATA:-C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Data}"
if [ -z "${DKQA_CSC:-}" ] && command -v dotnet >/dev/null && [ -n "$(dotnet --list-sdks 2>/dev/null)" ]; then
  DN=dotnet
  dotnet build DkQa.csproj -c Release -nologo -v q -o "$OUT" >"$OUT/build.txt" 2>&1 || { grep -E "error" "$OUT/build.txt" | sort -u; exit 1; }
else
  DN="${DKQA_DOTNET:-$ED/DotNetSdk/dotnet.exe}"
  FW=$(ls -d "$ED/DotNetSdk/shared/Microsoft.NETCore.App/"*/ | tail -1)
  CSC=$(ls "$ED"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll | tail -1)
  REFS=$(for f in "$FW"*.dll; do case "$(basename "$f")" in Microsoft.VisualBasic*|mscorlib.dll|netstandard.dll|System.Private.*) ;; *) printf -- '-r:"%s"\n' "$f";; esac; done)
  { echo "-nologo -optimize+ -langversion:latest -nowarn:CS0414,CS0169,CS0649,CS0219,CS0162,CS8632 -target:exe -out:\"$OUT/DkQa.dll\""; echo "-r:\"${FW}netstandard.dll\""; echo "-r:\"${FW}mscorlib.dll\""; echo "-r:\"${FW}System.Private.CoreLib.dll\""; echo "$REFS"; for f in ../../Assets/Scripts/Core/*.cs src/*.cs; do echo "\"$f\""; done; } > "$OUT/qa.rsp"
  "$DN" exec "$CSC" "@$OUT/qa.rsp" >"$OUT/build.txt" 2>&1 || { grep -E "error" "$OUT/build.txt"; exit 1; }
  V=$(basename "$FW"); printf '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' "$V" > "$OUT/DkQa.runtimeconfig.json"
  cp relic_weights.json "$OUT/"
fi
cd ../..
"$DN" "$OUT/DkQa.dll" "$@"
