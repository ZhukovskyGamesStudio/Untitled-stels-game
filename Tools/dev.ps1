<#
.SYNOPSIS
  Tools/dev.sh from a Windows terminal (PowerShell or, through dev.cmd, cmd.exe).

.DESCRIPTION
  The dev loop itself stays in Tools/dev.sh: this runs it under Git Bash, the same way it runs from the Claude session,
  so there is one copy of the logic. In Windows Terminal a plain `bash` is usually WSL's (WindowsApps\bash.exe), which
  sees another file system and has no Unity, python or tasklist of this machine: that is why dev.sh would not run there.

  The settings dev.sh reads from the environment go before the verb as NAME=value, as in bash; they hold for this one
  run only (the shell's own variables are put back afterwards):

    Tools\dev.ps1 ward
    Tools\dev.ps1 SEED=8 ward
    Tools\dev.ps1 NOASSETS=1 NOTESTS=1 cycle
    Tools\dev.ps1 FILTER=HousePlanTests tests
    Tools\dev.ps1 SEED=8 LEVEL=5 run gallery
    Tools\dev.cmd ward                      (from cmd.exe)

  Variables already set in the shell ($env:SEED = 8) are seen too. Git Bash is found from git on PATH, or set
  $env:GIT_BASH to its bash.exe. The exit code is dev.sh's.
#>
$ErrorActionPreference = 'Stop'

# Git for Windows' bash.exe (not WSL's): $env:GIT_BASH, else beside git.exe on PATH (<Git>\cmd or <Git>\mingw64\bin), else the usual folders.
function Find-GitBash {
    if ($env:GIT_BASH -and (Test-Path $env:GIT_BASH)) { return $env:GIT_BASH }
    $roots = @()
    foreach ($git in @(Get-Command git.exe -All -ErrorAction SilentlyContinue)) {
        $dir = Split-Path $git.Source
        $roots += (Split-Path $dir)                  # <Git>\cmd\git.exe, <Git>\bin\git.exe
        $roots += (Split-Path (Split-Path $dir))     # <Git>\mingw64\bin\git.exe
    }
    $roots += "$env:ProgramFiles\Git", "${env:ProgramFiles(x86)}\Git", "$env:LOCALAPPDATA\Programs\Git"
    foreach ($root in $roots) {
        if (-not $root) { continue }
        $bash = Join-Path $root 'bin\bash.exe'
        if (Test-Path $bash) { return $bash }
    }
    return $null
}

$bash = Find-GitBash
if (-not $bash) {
    Write-Host 'dev: Git Bash not found - install Git for Windows, or set $env:GIT_BASH to its bin\bash.exe'
    exit 1
}

# NAME=value before the verb: this run's environment.
$vars = [ordered]@{}
$rest = @()
foreach ($arg in $args) {
    # (PowerShell hands an unquoted REBUILD=RobotGuard,Safe over as an array: its commas are the value's)
    $text = if ($arg -is [array]) { $arg -join ',' } else { "$arg" }
    if ($rest.Count -eq 0 -and $text -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') { $vars[$Matches[1]] = $Matches[2] }
    else { $rest += $text }
}
if ($rest.Count -eq 0) {
    # the usage: dev.sh's opening comment
    foreach ($line in (Get-Content (Join-Path $PSScriptRoot 'dev.sh') -Encoding UTF8 | Select-Object -Skip 1)) {
        if ($line -notmatch '^#') { break }
        $line -replace '^# ?', '' -replace 'Tools/dev\.sh', 'Tools\dev.ps1'
    }
    exit 0
}

$saved = @{}
foreach ($name in $vars.Keys) {
    $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    [Environment]::SetEnvironmentVariable($name, $vars[$name], 'Process')
}
# dev.sh prints UTF-8 (dashes, Unity's log lines): the console shows it as such for this run.
$encoding = [Console]::OutputEncoding
try {
    [Console]::OutputEncoding = [Text.Encoding]::UTF8
    $script = (Join-Path $PSScriptRoot 'dev.sh') -replace '\\', '/'
    # (with 'Stop', PowerShell 5.1 ends the run at bash's first stderr line once the caller redirects 2>&1)
    $ErrorActionPreference = 'Continue'
    & $bash $script @rest
    $code = $LASTEXITCODE
} finally {
    [Console]::OutputEncoding = $encoding
    foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process') }
}
exit $code
