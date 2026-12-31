# check.ps1 — the IMPROVE-DEVX lane's one-command feedback loop (D3)
#
# Run:  pwsh tools/check.ps1            # the full seven-step loop
#       pwsh tools/check.ps1 -Fast      # skip `core` (the slow step); still runs `web`
#       pwsh tools/check.ps1 -Only tsc  # a single step
#       pwsh tools/check.ps1 -Only docs,devx
#
# The known-red ledger (R5): tools/known-reds.json lists every known failing
# test id with its first-red commit and owner lane; a failing test id NOT in the
# ledger is printed as "new". The ledger only annotates output — it never changes
# the exit code (that is a later unit's decision). The first-red commits were
# proved against the 19b31b0f baseline worktree on 2026-12-24 (R5).
#
# The loop is a *runner*, not a gate (D3 / ADR 0307): it runs the seven steps
# in order, times each, and prints a summary table (step | seconds |
# PASS|FAIL|SKIPPED | why). It exits 1 if any step FAILs, 0 otherwise. A
# missing tool is a FAIL with its install line (E6: the sandbox silently
# skipped gates before — a missing tool must never become a silent skip).
#
# The steps match .github/workflows/ci.yml's step names (Test Web, Test Core,
# the docs/code/devx gate jobs, and the ux/society ratchet steps — HD2):
#   build  — dotnet build Kumunita.slnx -c Debug
#   tsc    — npm --prefix src/Kumunita.Web run build; then the compiled-JS
#            drift check (git diff --exit-code -- src/Kumunita.Web/wwwroot/js)
#   web    — dotnet exec tests/Kumunita.Web.Tests/…/Kumunita.Web.Tests.dll
#   core   — dotnet exec tests/Kumunita.Core.Tests/…/Kumunita.Core.Tests.dll
#   docs   — pwsh tools/docs/docs-check.ps1 + improve-check.ps1 (DX13)
#   code   — pwsh tools/code/code-check.ps1
#   devx   — pwsh tools/devx/devx-check.ps1
#   ux     — python3 tools/ux/ux-measure.py --check (the UX ratchet; HD2)
#   society — python3 tools/society/society-measure.py --check (HD2)
#
# A full run is ~3-4 min (the `core` suite is the slow step, ~170-205 s).
# Run it in the background, or use -Fast / -Only for a quick signal.
#
# Style: matches tools/docs/docs-check.ps1 — $ErrorActionPreference = "Stop",
# Set-StrictMode -Version Latest, Find-RepoRoot walking up to Kumunita.slnx,
# [OK]/[FAIL] colour coding, exit 0/1.

[CmdletBinding()]
param(
  [switch]$Fast,
  [string]$Only,
  [switch]$Doctor
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

# --- repo root -----------------------------------------------------------------
function Find-RepoRoot {
  $dir = (Get-Location).Path
  while ($dir -and $dir.Length -gt 0) {
    if (Test-Path (Join-Path $dir 'Kumunita.slnx')) { return $dir }
    $parent = Split-Path $dir -Parent
    if (-not $parent -or $parent -eq $dir) { break }
    $dir = $parent
  }
  $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
  for ($i = 0; $i -lt 5 -and $scriptDir; $i++) {
    if (Test-Path (Join-Path $scriptDir 'Kumunita.slnx')) { return $scriptDir }
    $parent = Split-Path $scriptDir -Parent
    if (-not $parent -or $parent -eq $scriptDir) { break }
    $scriptDir = $parent
  }
  throw "could not find repo root (Kumunita.slnx) walking up from $(Get-Location)"
}
$repo = Find-RepoRoot

# --- tool availability (E6: a missing tool = FAIL with the install line, never a skip)
$installHints = @{
  dotnet = '.NET 10 SDK (10.0.400 per global.json) — https://dotnet.microsoft.com/download/dotnet/10.0'
  node   = 'Node.js — https://nodejs.org/  (this repo uses v24; npm ships with it)'
  npm    = 'npm ships with Node.js — https://nodejs.org/'
  git    = 'git — e.g. `sudo apt install git` on this sandbox'
  pwsh   = "PowerShell 7 from Microsoft's apt repo — see claude/agent-sandbox-setup.md step 3"
  python3 = 'Python 3 — e.g. `sudo apt install python3` on this sandbox (the ux/society ratchet steps, HD2)'
}
function Tool-Ensure([string]$name) {
  if (Get-Command $name -CommandType Application -ErrorAction SilentlyContinue) { return $true }
  Write-Host "[FAIL] tool : $name is not on PATH" -ForegroundColor Red
  Write-Host "       install: $($installHints[$name])"
  return $false
}

# --- -Doctor self-check (DX11) — a mode, not a step: exits before the step loop -------
# Verifies the prerequisites a full `check.ps1` run depends on (D3). Each check
# prints OK (green) or a single-line FAIL with the fix. Reuses Tool-Ensure and
# $installHints above. The plan flags the Ryuk/socket check as unverified — it is
# *detected* by a real container start (alpine), not assumed.
$doctorFailed = [System.Collections.Generic.List[string]]::new()
function Doc-Check([string]$label, [bool]$ok, [string]$fix = '') {
  if ($ok) { Write-Host "  [OK]  $label" -ForegroundColor Green }
  else { Write-Host "  [FAIL]  $label" -ForegroundColor Red; if ($fix) { Write-Host "        $fix" }; $doctorFailed.Add($label) }
}
function Doc-Probe-ContainerStart {
  $cid = ''; $ok = $false
  $eapPrev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
  $name = "dx11-$([guid]::NewGuid().ToString('n').Substring(0,8))"
  try {
    $cid = (& docker create --name $name alpine:3.20 echo ok 2>&1 | Out-String).Trim()
    if ($cid.Length -lt 12) { return $false }
    $null = & docker start $cid 2>&1; $ok = ($LASTEXITCODE -eq 0)
  } finally {
    if ($cid.Length -ge 12) { $null = & docker rm -f $cid 2>&1 }
    $ErrorActionPreference = $eapPrev
  }
  return $ok
}
if ($Doctor) {
  Write-Host "check.ps1 -Doctor — environment self-check (DX11)" -ForegroundColor Cyan
  Write-Host "  repo : $repo"
  Write-Host ""
  Write-Host " 1. dotnet pin" -ForegroundColor Cyan
  $pin = ''; if ((Test-Path global.json) -and [regex]::IsMatch((Get-Content global.json -Raw), '"version"\s*:\s*"\d+\.\d+\.\d+"')) { $pin = [regex]::Match((Get-Content global.json -Raw), '"version"\s*:\s*"(\d+\.\d+\.\d+)"').Groups[1].Value }
  $v   = (dotnet --version 2>&1 | Select-Object -First 1).Trim()
  Doc-Check "dotnet $v == global.json pin $pin" ($pin -ne '' -and $v -eq $pin) "install .NET 10 SDK 10.0.400 — $($installHints.dotnet)"
  Write-Host ""
  Write-Host " 2. node / pwsh / git" -ForegroundColor Cyan
  Doc-Check "node on PATH" (Tool-Ensure 'node') "install Node.js — $($installHints.node)"
  Doc-Check "pwsh on PATH" (Tool-Ensure 'pwsh') "install PowerShell 7 — $($installHints.pwsh)"
  Doc-Check "git on PATH"  (Tool-Ensure 'git')  "install git — $($installHints.git)"
  Write-Host ""
  Write-Host " 3. Docker reachable" -ForegroundColor Cyan
  $dockerOk = Tool-Ensure 'docker'
  $dockerRoot = ''; $dockerInfoOk = $false
  if ($dockerOk) { $eapPrev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'; $dockerRoot = (& docker info --format '{{.DockerRootDir}}' 2>&1 | Out-String).Trim(); $dockerInfoOk = ($LASTEXITCODE -eq 0); $ErrorActionPreference = $eapPrev }
  $rootless = ($dockerRoot -ne '' -and $dockerRoot -notmatch '^/var/lib/docker$')
  $sockOk = $true
  if ($rootless) {
    $xrt      = $env:XDG_RUNTIME_DIR
    $expected = if ($xrt) { "unix://$xrt/docker.sock" } else { 'unix://$XDG_RUNTIME_DIR/docker.sock' }
    $sockOk   = ($env:DOCKER_HOST -eq $expected) -or ($xrt -and (Test-Path (Join-Path $xrt 'docker.sock')))
  }
  $dockerReach = ($dockerOk -and $dockerInfoOk -and $sockOk)
  Doc-Check "docker reachable$(if ($rootless) { ' (rootless)' })" $dockerReach "check DOCKER_HOST points at unix://`$XDG_RUNTIME_DIR/docker.sock (rootless)"
  Write-Host ""
  Write-Host " 4. Testcontainers (real container start)" -ForegroundColor Cyan
  $tcOk = if ($dockerReach) { (Doc-Probe-ContainerStart) } else { $false }
  Doc-Check "a real container starts via the Docker socket" $tcOk 'set TESTCONTAINERS_RYUK_DISABLED=true and TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock'
  Write-Host ""
  Write-Host " 5. shallow clone" -ForegroundColor Cyan
  $baseRef = if ($env:CODE_BASELINE_BASE) { $env:CODE_BASELINE_BASE } else { 'origin/development' }
  $shallow = ((git rev-parse --is-shallow-repository 2>&1 | Out-String).Trim() -eq 'true')
  $baseRefOk = -not ($shallow -and -not (& git rev-parse --verify -q $baseRef 2>$null | Out-String).Trim())
  Doc-Check "not a shallow clone (base ref $baseRef present)" $baseRefOk 'run: git fetch --depth 50 origin development   (bounded — not an unbounded unshallow)'
  Write-Host ""
  if ($doctorFailed.Count -eq 0) { Write-Host "doctor: ALL CHECKS OK — the environment is ready for `check.ps1`." -ForegroundColor Green; exit 0 }
  else { Write-Host "doctor: $($doctorFailed.Count) CHECK(S) FAILED: $($doctorFailed -join '; ')" -ForegroundColor Red; exit 1 }
}

# --- step selection ----------------------------------------------------------------
# HD2 (IMPROVE-SOCIETY round 5): `ux` and `society` are steps of the one loop —
# a tracked count raised past its baseline FAILS check.ps1 (the ratchet is enforced
# locally, mirroring CI). -Fast skips `core` only; the ratchet steps always run.
$validSteps = @('build','tsc','web','core','docs','code','devx','ux','society')
$selected = $validSteps
if ($Only) {
  $reqd = @($Only -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
  if ($reqd.Count -eq 0) { $reqd = @($validSteps) }
  $unknown = @($reqd | Where-Object { $validSteps -notcontains $_ })
  if ($unknown.Count -gt 0) {
    Write-Host "[FAIL] args : unknown step(s) in -Only: $($unknown -join ', ') (valid: $($validSteps -join ', '))" -ForegroundColor Red
    exit 1
  }
  $selected = @($validSteps | Where-Object { $reqd -contains $_ })
}

# --- results ---------------------------------------------------------------------
$results = [System.Collections.Generic.List[object]]::new()
foreach ($s in $validSteps) {
  $results.Add([PSCustomObject]@{ name = $s; status = 'PENDING'; secs = 0; why = ''; log = ''; tools = @(); cmd = $null })
}
function Get-Result([string]$name) { return @($results | Where-Object { $_.name -eq $name })[0] }

# --- the known-red ledger (R5) ------------------------------------------------------
# `tools/known-reds.json` lists every known failing test id with its first-red
# commit and owner lane. A failing test id NOT in the ledger is printed as "new".
# The ledger only ANNOTATES output — it does not change the exit semantics above
# (a failing step still FAILs; that decision belongs to a later unit). A missing
# or unparseable ledger is itself reported (the E6 shape: never a silent skip).
$ledgerPath = Join-Path $repo 'tools/known-reds.json'
$ledgerReds = @{}
$ledgerShapes = @{}
$ledgerError = ''
if (-not (Test-Path $ledgerPath)) {
  $ledgerError = 'tools/known-reds.json is missing — every red below is unannotated'
} else {
  try {
    $ledger = Get-Content $ledgerPath -Raw | ConvertFrom-Json
    foreach ($e in @($ledger.reds)) { $ledgerReds[$e.id] = $e }
    # G15 (item 2): read the stepShapes PSCustomObject directly. The earlier
    # `@(... | ForEach-Object { $_.Value })` wrapped it in a one-element array, so
    # `$stepShapes.PSObject.Properties` iterated the ARRAY's type properties
    # (LongLength, Length, ...) and $ledgerShapes never gained docs/code/devx
    # keys — the gate steps got no annotation at all.
    $stepShapes = $ledger.PSObject.Properties['stepShapes'].Value
    if ($stepShapes) {
      foreach ($prop in $stepShapes.PSObject.Properties) {
        if ($prop.Name -eq 'comment') { continue }
        $ledgerShapes[$prop.Name] = @($prop.Value)
      }
    }
  } catch {
    $ledgerError = "tools/known-reds.json failed to parse: $($_.Exception.Message)"
  }
}
function Write-NewRedLine([string]$label, [string]$detail = '') {
  Write-Host "  [new]  $label$(if ($detail) { " — $detail" })" -ForegroundColor Yellow
}
function Show-KnownRedAnnotation {
  if ($ledgerError) { Write-Host "  [ledger] $ledgerError" -ForegroundColor Yellow; return }
  Write-Host "  known-red ledger: $($ledgerReds.Count) entr$(if ($ledgerReds.Count -eq 1) {'y'} else {'ies'}) (tools/known-reds.json)" -ForegroundColor DarkGray
}
# Print every failing test id in a failing step's captured output, annotated as
# "known" (in the ledger, with its first-red commit) or "new". xunit v3 prints
# `    <fully-qualified> [FAIL]` for a failing test, and `    <display name> [FAIL]`
# for a test whose DisplayName is custom — both shapes are matched.
function Show-RedAnnotation([PSCustomObject]$r) {
  $clean = [regex]::Replace($r.log, "\x1b\[[0-9;]*m", '')
  $lines = @($clean -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '\[FAIL\]$' })
  if ($lines.Count -eq 0) { return }
  $seen = @{}
  foreach ($line in $lines) {
    $label = $line -replace ' \[FAIL\]$', ''
    if ($seen.ContainsKey($label)) { continue }
    $seen[$label] = $true
    if ($ledgerError) { Write-NewRedLine $label; continue }
    $entry = $null
    foreach ($key in $ledgerReds.Keys) { if ($label.Contains($key) -or $key.Contains($label)) { $entry = $ledgerReds[$key]; break } }
    if (-not $entry) {
      # xunit prints the custom DisplayName for tests that set one; the ledger's
      # id is the method name. Map display names via the ledger's `display` field.
      foreach ($key in $ledgerReds.Keys) { if ($ledgerReds[$key].PSObject.Properties['display'] -and $label -like "*$($ledgerReds[$key].display)*") { $entry = $ledgerReds[$key]; break } }
    }
    if ($entry) {
      Write-Host "  [known]  $label — first red $($entry.firstRed), owner: $($entry.ownerLane)" -ForegroundColor DarkGray
    } else {
      Write-NewRedLine $label
    }
  }
}
# For the gate-script steps (docs/code/devx), classify EACH reported failure
# line against the ledger's stepShapes (G15 item 2: the annotation must be
# reliable for every reported failure shape, not just the step's last `why`
# line — gate steps emit a multi-line failure list). A failure line that
# matches a known shape is [known] (pre-existing; first-red/owner in
# tools/known-reds.json stepShapes); one that matches NO known shape is
# [new] (a lane-introduced regression the annotation must name). Failure
# lines are `[FAIL] …` (docs-check/devx-check) or `- …` (code-check); other
# lines (summaries, warnings) are not failure lines and are not classified.
function Show-ShapeAnnotation([PSCustomObject]$r) {
  if ($ledgerError -or -not $ledgerShapes.ContainsKey($r.name)) { return }
  $shapes = $ledgerShapes[$r.name]
  $clean = [regex]::Replace($r.log, "\x1b\[[0-9;]*m", '')
  # A failure UNIT is a `[FAIL]` line for docs/devx (the `- ` lines under a
  # [FAIL] are that gate's details, e.g. the archive-frozen file list — not
  # separate failures) and a `- ` line for code (code-check's violation list).
  if ($r.name -eq 'code') { $isFailLine = { param($l) $l -match '^-\s' } }
  else { $isFailLine = { param($l) $l -match '^\[FAIL\]' } }
  # code-check repeats one category per item (17× "grew past baseline: …");
  # the category is the text before the first ':' ("grew past baseline").
  # docs/devx `[FAIL]` lines are already one-per-gate; use the line as-is.
  $categories = [System.Collections.Generic.List[string]]::new()
  foreach ($line in @($clean -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 })) {
    if (-not (& $isFailLine $line)) { continue }
    $cat = if ($r.name -eq 'code') { (@($line -split ':')[0]).Trim() } else { $line }
    if (-not $categories.Contains($cat)) { $categories.Add($cat) }
  }
  if ($categories.Count -eq 0) { return }
  $knownCount = 0
  $newCats = [System.Collections.Generic.List[string]]::new()
  foreach ($cat in $categories) {
    $isKnown = $false
    foreach ($shape in $shapes) {
      if ($cat -like "*$($shape.shape)*") { $isKnown = $true; break }
    }
    if ($isKnown) { $knownCount++ } else { $newCats.Add($cat) }
  }
  if ($knownCount -gt 0) {
    Write-Host "  [known]  $($r.name): $knownCount failure category(ies) match a known shape (pre-existing; first-red/owner in tools/known-reds.json)" -ForegroundColor DarkGray
  }
  foreach ($nc in $newCats) { Write-NewRedLine "$($r.name) failure: $nc" }
}

# --- step execution ----------------------------------------------------------------
function Invoke-Step([PSCustomObject]$r) {
  foreach ($t in $r.tools) {
    if (-not (Tool-Ensure $t)) { $r.status = 'FAIL'; $r.why = "missing tool: $t — $($installHints[$t])"; return }
  }
  $eapPrev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
  $sw = [System.Diagnostics.Stopwatch]::StartNew(); $output = ''; $exitCode = 0; $threw = $false
  try {
    $output = & $r.cmd 2>&1 | Out-String
    $exitCode = $LASTEXITCODE
  } catch {
    $threw = $true; $exitCode = 1
    if ($output) { $output = "$output`n" }
    $output += $_.Exception.Message
  }
  $sw.Stop()
  $r.secs = [math]::Round($sw.Elapsed.TotalSeconds, 1)
  $r.log = $output
  $ErrorActionPreference = $eapPrev
  # The table's `why` is the step's own last line, stripped of ANSI colour
  # codes (xunit's summary ends in a colour-reset, which would otherwise
  # show as literal "[0m" in a plain-text table).
  $clean = [regex]::Replace($output, "\x1b\[[0-9;]*m", '')
  $last = @($clean -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 } | Select-Object -Last 1)
  if ($exitCode -eq 0 -and -not $threw) { $r.status = 'PASS'; $r.why = if ($last) { $last[0] } else { '' } }
  else { $r.status = 'FAIL'; $r.why = if ($last) { $last[0] } else { "exit code $exitCode" } }
}

# --- declare the steps (name, tools, command) --------------------------------------
# `build` is the precondition for `web` and `core` (they dotnet-exec the built dlls).
# If you -Only a step that depends on `build` without running it first, the dll may
# be missing and that step will FAIL with a clear reason — run `build` first.
(Get-Result 'build').tools = @('dotnet')
(Get-Result 'build').cmd = { dotnet build Kumunita.slnx -c Debug }
(Get-Result 'tsc').tools = @('npm','git')
(Get-Result 'tsc').cmd = {
  npm --prefix src/Kumunita.Web run build
  git diff --exit-code -- src/Kumunita.Web/wwwroot/js
}
(Get-Result 'web').tools = @('dotnet')
(Get-Result 'web').cmd = { dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll }
(Get-Result 'core').tools = @('dotnet')
(Get-Result 'core').cmd = { dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll }
(Get-Result 'docs').tools = @('pwsh')
# DX13 (ADR 0307 D9): run both docs-family gates; FAIL if either is non-zero.
# NB: set $LASTEXITCODE (not `exit`) — `exit` inside a `&`-invoked scriptblock
# would terminate check.ps1 before the summary table prints (DX13 gotcha).
(Get-Result 'docs').cmd = {
  pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/docs-check.ps1; $d = $LASTEXITCODE
  pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/improve-check.ps1; $i = $LASTEXITCODE
  if ($d -ne 0 -or $i -ne 0) { $LASTEXITCODE = 1 }
}
(Get-Result 'code').tools = @('pwsh','dotnet')
(Get-Result 'code').cmd = { pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/code/code-check.ps1 }
(Get-Result 'devx').tools = @('pwsh')
(Get-Result 'devx').cmd = { pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/devx/devx-check.ps1 }
# HD2 — the UX ratchet step: ux-measure.py --check exits non-zero when a tracked
# count exceeds its baseline (tools/ux/ux-baseline.json).
(Get-Result 'ux').tools = @('python3')
(Get-Result 'ux').cmd = { python3 tools/ux/ux-measure.py --check }
# HD2 — the society ratchet step: society-measure.py --check (the mirror of ux).
(Get-Result 'society').tools = @('python3')
(Get-Result 'society').cmd = { python3 tools/society/society-measure.py --check }

# --- run the selected steps in order -----------------------------------------------
Write-Host "check.ps1 — IMPROVE-DEVX one-command loop (D3)" -ForegroundColor Cyan
Write-Host "  repo : $repo"
Write-Host "  steps: $($selected -join ', ')"
Write-Host ""
foreach ($s in $selected) {
  $r = Get-Result $s
  if ($s -eq 'core' -and $Fast) {
    $r.status = 'SKIPPED'
    $r.why = '-Fast skips `core` (the slow step)'
    continue
  }
  Write-Host ">> $($r.name)" -NoNewline
  Invoke-Step $r
  Write-Host "  [$(if ($r.status -eq 'PASS') {'OK'} elseif ($r.status -eq 'FAIL') {'FAIL'} else {'skip'})] $($r.secs)s"
}

# --- summary table ------------------------------------------------------------------
Write-Host ""
$header = ("{0,-6}  {1,8}  {2,-9}  {3}" -f 'step', 'seconds', 'result', 'why')
Write-Host $header -ForegroundColor Cyan
Write-Host ('-' * $header.Length)
foreach ($r in $results) {
  $secs = if ($r.secs -gt 0) { "$($r.secs)" } else { '-' }
  Write-Host ("{0,-6}  {1,8}  {2,-9}  {3}" -f $r.name, $secs, $r.status, $r.why)
}

# --- show the full log for each failing step ----------------------------------------
$failed = @($results | Where-Object { $_.status -eq 'FAIL' })
if ($failed.Count -gt 0) { Show-KnownRedAnnotation }
foreach ($r in $failed) {
  Write-Host ""
  Write-Host "---- $($r.name) — full output ----" -ForegroundColor Red
  if ($r.log -and $r.log.Trim().Length -gt 0) { Write-Host $r.log.Trim() }
  Show-RedAnnotation $r
  Show-ShapeAnnotation $r
}

# --- exit -----------------------------------------------------------------------------
Write-Host ""
if ($failed.Count -eq 0) {
  $ran = @($results | Where-Object { $_.status -eq 'PASS' }).Count
  Write-Host "check.ps1: ALL $($ran) STEP(S) PASS" -ForegroundColor Green
  exit 0
} else {
  $names = @($failed | ForEach-Object { $_.name } | Where-Object { $_ })
  Write-Host "check.ps1: $($failed.Count) STEP(S) FAILED: $($names -join ', ')" -ForegroundColor Red
  exit 1
}
