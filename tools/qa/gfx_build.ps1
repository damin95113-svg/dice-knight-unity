# 그래픽 스레드: RulesTest → 빌드 → QA 캡처 (인자: 캡처 폴더 이름, -qaonly 목록, 추가 인자)
param([string]$Name, [string]$Only, [string]$Extra = "")
$U = "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe"
Set-Location (Split-Path (Split-Path $PSScriptRoot))
& $U -batchmode -quit -projectPath . -executeMethod RulesTest.Run -logFile test.log | Out-Null
$code = $LASTEXITCODE
"TEST exit $code"; Select-String -Path test.log -Pattern "error CS|RULES (OK|FAILED)" | Select-Object -Last 4 | % Line
if ($code -ne 0) { exit 1 }
& $U -batchmode -quit -projectPath . -executeMethod BuildTools.BuildWin -logFile build.log | Out-Null
$code = $LASTEXITCODE
"BUILD exit $code"; Select-String -Path build.log -Pattern "error CS|Shader error" | Select-Object -First 8 | % Line
if ($code -ne 0) { exit 1 }
$d = Join-Path (Get-Location) "qa_shots\$Name"
$p = Start-Process Build\DiceKnight.exe -ArgumentList "-autoshot `"$d`" -qaonly $Only $Extra -screen-width 1280 -screen-height 720 -screen-fullscreen 0" -PassThru
$p.WaitForExit(900000) | Out-Null
"SHOTS " + (Get-ChildItem $d -Filter *.png).Count
