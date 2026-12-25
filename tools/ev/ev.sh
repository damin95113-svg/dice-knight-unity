#!/usr/bin/env bash
# 기댓값 밸런스 도구: 빌드 후 실행. 사용 (프로젝트 루트에서, 자세한 설명은 tools/ev/README.md):
#   bash tools/ev/ev.sh all --fast                  # 층별 피해 + 시너지 + 배치 효과 + 체력 예산 → tools/ev/out/report.md, ev.json
#   bash tools/ev/ev.sh floors --ch knight,monk     # 층별 피해·몹별 처치 턴·방어·체력 예산만
#   bash tools/ev/ev.sh suggest --fast              # 목표 피해에 맞는 표 수정안 찾기 (적용하지 않음) → out/suggest.json, suggest.sh
#   bash tools/ev/ev.sh floors --set curve.ActHeal=0 --set "curve.AtkFixMul[2]=1.3" --hp 50   # 가정(what-if)만 바꿔 다시 재기
# 게임 표(balance.json)·규칙 코드는 건드리지 않는다. PC에 .NET SDK가 없으면 Unity에 든 dotnet + Roslyn(csc)으로 직접 컴파일한다 (tools/qa/qa.sh와 같은 방식).
set -eu
export MSYS_NO_PATHCONV=1
cd "$(dirname "$0")"
OUT="${DKEV_BUILD:-${TEMP:-/tmp}/dkev_build}"; mkdir -p "$OUT"
ED="${UNITY_EDITOR_DATA:-C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Data}"
if [ -z "${DKEV_CSC:-}" ] && command -v dotnet >/dev/null && [ -n "$(dotnet --list-sdks 2>/dev/null)" ]; then
  DN=dotnet
  dotnet build DkEv.csproj -c Release -nologo -v q -o "$OUT" >"$OUT/build.txt" 2>&1 || { grep -E "error" "$OUT/build.txt" | sort -u; exit 1; }
else
  DN="${DKEV_DOTNET:-$ED/DotNetSdk/dotnet.exe}"
  FW=$(ls -d "$ED/DotNetSdk/shared/Microsoft.NETCore.App/"*/ | tail -1)
  CSC=$(ls "$ED"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll | tail -1)
  REFS=$(for f in "$FW"*.dll; do case "$(basename "$f")" in Microsoft.VisualBasic*|mscorlib.dll|netstandard.dll|System.Private.*) ;; *) printf -- '-r:"%s"\n' "$f";; esac; done)
  { echo "-nologo -optimize+ -langversion:latest -nowarn:CS0414,CS0169,CS0649,CS0219,CS0162,CS8632 -target:exe -out:\"$OUT/DkEv.dll\""; echo "-r:\"${FW}netstandard.dll\""; echo "-r:\"${FW}mscorlib.dll\""; echo "-r:\"${FW}System.Private.CoreLib.dll\""; echo "$REFS"; for f in ../../Assets/Scripts/Core/*.cs src/*.cs; do echo "\"$f\""; done; } > "$OUT/ev.rsp"
  "$DN" exec "$CSC" "@$OUT/ev.rsp" >"$OUT/build.txt" 2>&1 || { grep -E "error" "$OUT/build.txt"; exit 1; }
  V=$(basename "$FW"); printf '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' "$V" > "$OUT/DkEv.runtimeconfig.json"
fi
cd ../..
"$DN" "$OUT/DkEv.dll" "$@"
