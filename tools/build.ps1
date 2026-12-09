<#
.SYNOPSIS
  Headless build of the HexFall Unity project for one target.

.DESCRIPTION
  Runs the matching HexFall.Editor.Build entry point in Unity batch mode:

    WebGL          WebGLBuilder.BuildFromCommandLine                    (-buildTarget WebGL)
    LinuxServer    StandaloneBuilder.BuildLinuxServerFromCommandLine    (-buildTarget Linux64, subtarget Server)
    WindowsServer  StandaloneBuilder.BuildServerFromCommandLine         (-buildTarget Win64, subtarget Server)
    WindowsClient  StandaloneBuilder.BuildClientFromCommandLine         (-buildTarget Win64, subtarget Player)

  The Unity editor must be closed for this project. Set UNITY_EDITOR to override
  the editor path (default: Unity Hub install matching ProjectVersion.txt).

  LinuxServer also writes build-commit.txt next to the binary after a successful build (the
  full HEAD commit, plus a second line "dirty" when git status listed changes before the build
  started), and removes an old one before building. tools/publish_server_image.py refuses a
  build without it, made from another commit, or made from a dirty tree (unless --allow-dirty).

  NOTE: a batch build dirties some tracked settings files (URP assets,
  ProjectSettings.asset) and creates game/Data. The script does not restore them;
  see docs/BUILD.md for the restore command.

.PARAMETER Target
  WebGL, LinuxServer, WindowsServer or WindowsClient.

.PARAMETER OutputPath
  Build output (directory for WebGL, file for the others), relative to the Unity
  project. Default: the default of each builder (see docs/BUILD.md).

.PARAMETER DryRun
  Print the Unity command line (arguments containing spaces are double-quoted) and exit 0 without launching Unity.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('WebGL', 'LinuxServer', 'WindowsServer', 'WindowsClient')]
    [string]$Target,
    [string]$OutputPath,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$targets = @{
    WebGL         = @{ Method = 'HexFall.Editor.Build.WebGLBuilder.BuildFromCommandLine'; BuildTarget = 'WebGL'; Subtarget = $null; Log = 'webgl_build.log' }
    LinuxServer   = @{ Method = 'HexFall.Editor.Build.StandaloneBuilder.BuildLinuxServerFromCommandLine'; BuildTarget = 'Linux64'; Subtarget = 'Server'; Log = 'linux_server_build.log' }
    WindowsServer = @{ Method = 'HexFall.Editor.Build.StandaloneBuilder.BuildServerFromCommandLine'; BuildTarget = 'Win64'; Subtarget = 'Server'; Log = 'windows_server_build.log' }
    WindowsClient = @{ Method = 'HexFall.Editor.Build.StandaloneBuilder.BuildClientFromCommandLine'; BuildTarget = 'Win64'; Subtarget = 'Player'; Log = 'windows_client_build.log' }
}
$plan = $targets[$Target]

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'game'

$versionLine = Select-String -Path (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)'
if (-not $versionLine) { throw 'Could not read m_EditorVersion from ProjectVersion.txt.' }
$version = $versionLine.Matches[0].Groups[1].Value

if ($env:UNITY_EDITOR) {
    $unity = $env:UNITY_EDITOR
} else {
    $unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
}

$buildsDir = Join-Path $project 'Builds'
$log = Join-Path $buildsDir $plan.Log

$unityArgs = @(
    '-batchmode', '-nographics', '-quit',
    '-projectPath', $project,
    '-buildTarget', $plan.BuildTarget
)
if ($plan.Subtarget) { $unityArgs += @('-standaloneBuildSubtarget', $plan.Subtarget) }
$unityArgs += @('-executeMethod', $plan.Method, '-logFile', $log)
if ($OutputPath) { $unityArgs += @('-buildOutput', $OutputPath) }

if ($DryRun) {
    # Quote what contains whitespace so the printed line can be pasted into a shell.
    $printed = @($unity) + $unityArgs | ForEach-Object { if ($_ -match '\s') { '"{0}"' -f $_ } else { $_ } }
    Write-Host ($printed -join ' ')
    exit 0
}

if (-not (Test-Path $unity)) {
    throw "Unity $version not found at '$unity'. Install it (with the module for $Target) or set UNITY_EDITOR."
}

$lockfile = Join-Path $project 'Temp/UnityLockfile'
if ((Test-Path $lockfile) -and (Get-Process -Name 'Unity' -ErrorAction SilentlyContinue)) {
    throw 'The project appears to be open in the Unity editor. Close it and retry.'
}

New-Item -ItemType Directory -Force -Path $buildsDir | Out-Null

# The commit stamp (LinuxServer only) lets the image publish prove the build comes from HEAD and
# from a clean tree. Dirty state is read now: the build itself dirties tracked settings files.
$stampPath = $null
$stampDirty = $false
if ($Target -eq 'LinuxServer') {
    $relative = $OutputPath
    if (-not $relative) {
        # One source of truth for the default output: the constant the Unity builder uses.
        $configPath = Join-Path $project 'Assets/_Project/Editor/Build/StandaloneBuildConfig.cs'
        $declared = Select-String -Path $configPath -Pattern 'DefaultLinuxServerOutputPath\s*=\s*"([^"]+)"'
        if (-not $declared) { throw "Could not read DefaultLinuxServerOutputPath from $configPath." }
        $relative = $declared.Matches[0].Groups[1].Value
    }
    $binaryPath = if ([System.IO.Path]::IsPathRooted($relative)) { $relative } else { Join-Path $project $relative }
    $stampPath = Join-Path (Split-Path -Parent $binaryPath) 'build-commit.txt'
    Remove-Item -LiteralPath $stampPath -Force -ErrorAction SilentlyContinue
    $status = & git -C $repoRoot status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the git status to stamp the build.' }
    $stampDirty = [bool]$status
}

Write-Host "Building $Target with Unity $version (log: $log) ..."
$process = Start-Process -FilePath $unity -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
$exitCode = $process.ExitCode

if (Test-Path $log) {
    Select-String -Path $log -Pattern 'HEXFALL_BUILD_RESULT' | Select-Object -Last 1 | ForEach-Object { Write-Host $_.Line }
}

if ($stampPath -and $exitCode -eq 0) {
    $commit = (& git -C $repoRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $commit) { throw 'Could not read HEAD to stamp the build (git rev-parse failed).' }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $stampPath) | Out-Null
    $content = "$commit`n"
    if ($stampDirty) { $content += "dirty`n" }
    [System.IO.File]::WriteAllText($stampPath, $content)
    Write-Host "Stamped $stampPath with $commit$(if ($stampDirty) { ' (dirty tree)' })"
}
exit $exitCode
