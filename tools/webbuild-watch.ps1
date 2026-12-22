# Run by the scheduled task every 2 minutes. Builds only when a request file exists:
#   <worktree>\Build\Inbox\request.json   {"ref":"claude/project-thread-lekrey","release":false}
# Cloud threads drop that file through folder access, so no Remote Control session is needed.
# The result lands in <worktree>\Build\Out (stamp.json says ok / commit / timings).
param([string]$Worktree = "C:\Users\User\Documents\dk-webbuild")
$inbox = Join-Path $Worktree "Build\Inbox"; $req = Join-Path $inbox "request.json"
if (-not (Test-Path $req)) { exit 0 }
$lock = Join-Path $inbox "building.lock"
if (Test-Path $lock) { if (((Get-Date) - (Get-Item $lock).LastWriteTime).TotalMinutes -lt 30) { exit 0 } }
Set-Content $lock (Get-Date)
try {
  $r = Get-Content $req -Raw | ConvertFrom-Json
  Move-Item $req (Join-Path $inbox "last-request.json") -Force
  $a = @{ Worktree = $Worktree }; if ($r.ref) { $a.Ref = $r.ref }; if ($r.release) { $a.Release = $true }
  & (Join-Path $PSScriptRoot "webbuild.ps1") @a *> (Join-Path $inbox "last-run.txt")
}
finally { Remove-Item $lock -Force -ErrorAction SilentlyContinue }
