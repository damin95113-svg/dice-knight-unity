#!/usr/bin/env bash
# Unity 에디터 없이 Assembly-CSharp 를 Unity 6000.6.7f1 Roslyn 으로 컴파일해 C# 에러만 확인한다.
# 사용: bash tools/compile-check.sh   (프로젝트 루트에서). 에러가 없으면 "OK", 있으면 에러 줄을 출력하고 exit 1.
# Unity 가 한 번 컴파일해 둔 Library/Bee/*/Assembly-CSharp.rsp 의 참조 목록을 쓰고, 없어진 소스는 빼고, 출력은 임시 폴더로.
# 새 .cs 파일을 추가했다면 Unity 가 한 번 임포트해 rsp 가 갱신돼야 그 파일까지 검사된다.
set -u
export MSYS_NO_PATHCONV=1
cd "$(dirname "$0")/.."
ED="C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Data"
RSP=$(ls -t Library/Bee/artifacts/*/Assembly-CSharp.rsp 2>/dev/null | head -1)
[ -z "$RSP" ] && { echo "Assembly-CSharp.rsp 없음: Unity 로 프로젝트를 한 번 열어야 함"; exit 2; }
OUT="${TEMP:-/tmp}/diceknight_compile"; mkdir -p "$OUT"
node tools/compile-check-rsp.js "$RSP" "$OUT" >/dev/null
"$ED/DotNetSdk/dotnet.exe" exec "$ED/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" "@$OUT/ac.rsp" > "$OUT/csc.txt" 2>&1
if grep -q "error" "$OUT/csc.txt"; then grep "error" "$OUT/csc.txt"; exit 1; fi
echo "OK ($(grep -c warning "$OUT/csc.txt") warnings)"
