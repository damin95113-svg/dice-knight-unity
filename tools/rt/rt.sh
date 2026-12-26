#!/usr/bin/env bash
# 클라우드(Unity 없는 곳)에서 RulesTest 돌리기: bash tools/rt/rt.sh [봇 판 수, 기본 6]
#   Core + Editor/RulesTest*.cs + View/Meta.cs 를 .NET SDK 로 컴파일하고, Unity 쪽은 Stub.cs 가 흉내 낸다.
#   Tutorial.cs 는 화면 코드라 대본 데이터 부분("스크립트 데이터" ~ "상태" 주석 사이)만 잘라 쓴다.
#   끝줄이 "RULES OK" 면 통과. PC의 진짜 Unity RulesTest(tools/rules-test.sh)를 대신하지는 않는다: View 컴파일은 못 본다.
set -eu
cd "$(dirname "$0")"
OUT="${DKRT_BUILD:-${TMPDIR:-/tmp}/dkrt_build}"; mkdir -p "$OUT/gen"
{ echo "using System; using System.Collections.Generic; using DiceKnight;"; echo "namespace DiceKnight { public class Tutorial {"
  awk '/── 스크립트 데이터/{on=1} /── 상태 ──/{on=0} on' ../../Assets/Scripts/View/Tutorial.cs; echo "} }"; } > "$OUT/gen/TutorialData.cs"
dotnet build DkRt.csproj -c Release -nologo -v q -o "$OUT/bin" -p:RtGen="$OUT/gen" >"$OUT/build.txt" 2>&1 || { grep -E "error" "$OUT/build.txt" | sort -u | head -40; exit 1; }
cd ../..
DK_BOT="${1:-6}" dotnet "$OUT/bin/DkRt.dll"
