# One-shot web build: sync the clean worktree to a ref, build WebGL in batch mode,
# make data.js, and drop everything in <worktree>\Build\Out (+ stamp.json with timings).
#   powershell -ExecutionPolicy Bypass -File tools\webbuild.ps1                 # test build of the current branch
#   powershell -ExecutionPolicy Bypass -File tools\webbuild.ps1 -Ref main -Release
# -Release keeps the normal (runtime-speed) code settings; default is the fast test profile.
# ASCII only: Windows PowerShell 5 reads scripts without BOM as ANSI.
param(
  [string]$Ref = "",
  [switch]$Release,
  [switch]$CopyToProject,
  [string]$Worktree = "C:\Users\User\Documents\dk-webbuild",
  [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe"
)
$ErrorActionPreference = "Stop"
$proj = Split-Path $PSScriptRoot -Parent
$out = Join-Path $Worktree "Build\Out"
$log = Join-Path $Worktree "Build\webbuild.log"
$t = @{}; $all = [Diagnostics.Stopwatch]::StartNew(); $sw = [Diagnostics.Stopwatch]::StartNew()
function Lap($name) { $script:t[$name] = [math]::Round($script:sw.Elapsed.TotalSeconds, 1); $script:sw.Restart(); Write-Host ("[webbuild] {0} {1}s" -f $name, $script:t[$name]) }
function GitW { & git -C $Worktree @args; if ($LASTEXITCODE -ne 0) { throw "git $args failed" } }
$stamp = [ordered]@{ ok = $false; ref = ""; commit = ""; subject = ""; mode = $(if ($Release) { "release" } else { "fast" }); started = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss"); seconds = $t; error = "" }
New-Item -ItemType Directory -Force -Path (Join-Path $out "Build") | Out-Null
function WriteStamp { $script:stamp.total = [math]::Round($script:all.Elapsed.TotalSeconds, 1); ($script:stamp | ConvertTo-Json -Depth 4) | Set-Content -Encoding UTF8 (Join-Path $out "stamp.json") }

try {
  # 1. sync the worktree (it shares .git with the main project, so local commits are visible too)
  if (-not $Ref) { $Ref = (& git -C $proj rev-parse --abbrev-ref HEAD).Trim() }
  & git -C $Worktree fetch origin --quiet 2>$null
  $local = (& git -C $Worktree rev-parse --verify --quiet "$Ref^{commit}" 2>$null)
  $remote = (& git -C $Worktree rev-parse --verify --quiet "origin/$Ref^{commit}" 2>$null)
  $sha = $local
  if ($remote -and (-not $local)) { $sha = $remote }
  elseif ($remote -and $local -and ($remote -ne $local)) {
    & git -C $Worktree merge-base --is-ancestor $local $remote; if ($LASTEXITCODE -eq 0) { $sha = $remote }
  }
  if (-not $sha) { throw "ref not found: $Ref" }
  GitW reset --hard -q
  GitW clean -fdq          # untracked only; ignored Library/ and Build/ stay (warm cache)
  GitW checkout --detach -q $sha
  $stamp.ref = $Ref; $stamp.commit = (& git -C $Worktree rev-parse --short HEAD).Trim(); $stamp.subject = (& git -C $Worktree log -1 --format=%s).Trim()
  Lap "sync"

  # 2. balance table -> Balance.g.cs (BuildWeb aborts with BALANCE STALE otherwise)
  $py = Get-Command python -ErrorAction SilentlyContinue; if (-not $py) { $py = Get-Command py -ErrorAction SilentlyContinue }
  if ($py -and (Test-Path (Join-Path $Worktree "tools\bal.py"))) { Push-Location $Worktree; & $py.Source tools\bal.py gen | Out-Null; Pop-Location }
  Lap "balance"

  # 3. Unity batch build
  if (Test-Path (Join-Path $Worktree "Temp\UnityLockfile")) {
    try { [IO.File]::Open((Join-Path $Worktree "Temp\UnityLockfile"), 'Open', 'ReadWrite', 'None').Close() } catch { throw "worktree is open in another Unity" }
  }
  $uargs = @("-batchmode", "-quit", "-projectPath", "`"$Worktree`"", "-executeMethod", "BuildTools.BuildWebAuto", "-logFile", "`"$log`"")
  if (-not $Release) { $uargs += "-dkFast" }
  $p = Start-Process -FilePath $Unity -ArgumentList $uargs -Wait -PassThru -WindowStyle Hidden
  Lap "unity"
  if ($p.ExitCode -ne 0) {
    $tail = (Get-Content $log -Tail 400 | Select-String -Pattern "error|STALE|licen" | Select-Object -Last 8 | ForEach-Object { $_.Line }) -join "`n"
    throw "unity exit $($p.ExitCode): $tail"
  }

  # 4. data.js: gzip + base64 of Web.data (artifact host will not serve .data); index.html awaits DK_DATA_READY
  $src = Join-Path $Worktree "Build\Web\Build"
  $raw = [IO.File]::ReadAllBytes((Join-Path $src "Web.data"))
  $ms = New-Object IO.MemoryStream; $gz = New-Object IO.Compression.GZipStream($ms, [IO.Compression.CompressionLevel]::Optimal)
  $gz.Write($raw, 0, $raw.Length); $gz.Close()
  $b64 = [Convert]::ToBase64String($ms.ToArray())
  $js = '{const s=atob("' + $b64 + '"),a=new Uint8Array(s.length);for(let i=0;i<s.length;i++)a[i]=s.charCodeAt(i);' +
        'window.DK_DATA_READY=new Response(new Blob([a]).stream().pipeThrough(new DecompressionStream("gzip"))).blob().then(b=>window.DK_DATA_URL=URL.createObjectURL(b));}'
  [IO.File]::WriteAllText((Join-Path $out "Build\data.js"), $js, [Text.Encoding]::ASCII)
  foreach ($f in "Web.wasm", "Web.framework.js", "Web.loader.js") { Copy-Item (Join-Path $src $f) (Join-Path $out "Build\$f") -Force }
  # banks.js: FMOD banks as base64 (public artifact links do not serve .bank files); index.html maps StreamingAssets/*.bank to blobs
  $banks = [ordered]@{}
  foreach ($b in Get-ChildItem (Join-Path $Worktree "Build\Web\StreamingAssets") -Filter *.bank -ErrorAction SilentlyContinue) { $banks[$b.Name] = [Convert]::ToBase64String([IO.File]::ReadAllBytes($b.FullName)) }
  [IO.File]::WriteAllText((Join-Path $out "Build\banks.js"), "window.DK_BANKS=" + ($banks | ConvertTo-Json -Compress) + ";", [Text.Encoding]::ASCII)
  Lap "datajs"

  $info = "window.DK_STAMP=" + (@{ commit = $stamp.commit; subject = $stamp.subject; built = (Get-Date).ToString("MM-dd HH:mm"); mode = $stamp.mode } | ConvertTo-Json -Compress) + ";"
  [IO.File]::WriteAllText((Join-Path $out "Build\stamp.js"), $info, (New-Object Text.UTF8Encoding $false))
  $stamp.files = [ordered]@{}
  foreach ($f in Get-ChildItem (Join-Path $out "Build") -File) { $stamp.files[$f.Name] = [ordered]@{ bytes = $f.Length; sha = (Get-FileHash $f.FullName -Algorithm SHA256).Hash.Substring(0, 16) } }
  $stamp.dataRawBytes = $raw.Length
  $stamp.ok = $true
  if ($CopyToProject) { foreach ($f in "Web.wasm", "Web.framework.js", "Web.loader.js", "Web.data") { Copy-Item (Join-Path $src $f) (Join-Path $proj "Build\Web\Build\$f") -Force -ErrorAction SilentlyContinue } }
}
catch { $stamp.error = "$_"; Write-Host "[webbuild] FAILED: $_" }
finally { WriteStamp; Write-Host ("[webbuild] done ok={0} total={1}s commit={2}" -f $stamp.ok, $stamp.total, $stamp.commit) }
if (-not $stamp.ok) { exit 1 }
