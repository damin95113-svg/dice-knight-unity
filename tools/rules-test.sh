#!/usr/bin/env bash
# 규칙 테스트를 복제 프로젝트에서 돌린다 (본 프로젝트가 다른 Unity/작업 중이어도 됨).
# 사용: bash tools/rules-test.sh [봇 판 수]   환경변수 DK_FACES=333 DK_CHAR=storm 로 봇 구성
set -u
cd "$(dirname "$0")/.."
R="${DK_RULES_DIR:-C:/Users/User/AppData/Local/Temp/claude/s/511776444937/scratchpad/dk-rules}"
mkdir -p "$R/Assets/Scripts/Editor" "$R/Assets/Scripts/View" "$R/tools"; cp -r ProjectSettings Packages "$R/"
rm -rf "$R/Assets/Scripts/Core"; cp -r Assets/Scripts/Core "$R/Assets/Scripts/"; cp Assets/Scripts/Editor/RulesTest*.cs "$R/Assets/Scripts/Editor/"; cp Assets/Scripts/View/Meta.cs "$R/Assets/Scripts/View/"; cp tools/parity_js.txt "$R/tools/"
DK_BOT="${1:-60}" "/c/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Unity.exe" -batchmode -quit -nographics -projectPath "$R" -executeMethod RulesTest.Run -logFile "$R/test.log"
echo "EXIT $?"; grep -E "RULE|PARITY|parity m|BOT|SWEEP|TUT|error CS" "$R/test.log" | head -60
