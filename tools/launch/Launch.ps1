[CmdletBinding(DefaultParameterSetName='Launch', PositionalBinding=$false)]
param(
    # Older Latest shortcuts pass -Mode game. Reject extra or retired modes before any side effects.
    [Parameter(Position=0)][ValidateSet('game')][string]$Mode = 'game',
    [string]$SettingsFile,
    [Parameter(ParameterSetName='Install')][switch]$Install,
    [Parameter(ParameterSetName='Launch')][switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$launcher = Join-Path $env:LOCALAPPDATA 'StardewPBRLauncher'
if (!$SettingsFile) { $SettingsFile = Join-Path $launcher 'settings.json' }
$name = 'Stardew PBR - Latest'
$powerShellExe = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$programs = [Environment]::GetFolderPath('Programs')

function Get-StardewShortcutArguments([string]$Entry) {
    "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode $Entry -SettingsFile `"$SettingsFile`""
}

function Move-RetiredStardewShortcuts {
    # Inspect only links from the old installer, in this user's menu and desktop.
    $old = @{ terrain = 'Stardew PBR - Terrain Review.lnk'; objects = 'Stardew PBR - Object Review.lnk' }
    foreach ($folder in @($programs, [Environment]::GetFolderPath('DesktopDirectory'))) {
        if (!$folder) { continue }
        foreach ($entry in $old.Keys) {
            $file = Join-Path $folder $old[$entry]
            try {
                if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
                $item = Get-Item -LiteralPath $file
                if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                    Write-Warning "Check this custom link manually: $file"
                    continue
                }
                $shell = New-Object -ComObject WScript.Shell
                $link = $shell.CreateShortcut($file)
                if ($link.TargetPath -ne $powerShellExe -or $link.WorkingDirectory -ne $PSScriptRoot -or
                    $link.Arguments -ne (Get-StardewShortcutArguments $entry)) {
                    Write-Warning "Check this custom shortcut manually: $file"
                    continue
                }
                $archive = Join-Path $launcher 'RetiredShortcuts'
                New-Item -ItemType Directory -Path $archive -Force | Out-Null
                $copy = Join-Path $archive ($item.Name + '.' + [Guid]::NewGuid().ToString('N') + '.disabled')
                Move-Item -LiteralPath $file -Destination $copy
                Write-Host "Archived $file in $archive"
            } catch {
                Write-Warning "Could not archive $file. Check it manually. $($_.Exception.Message)"
            }
        }
    }
}

try {
    $SettingsFile = (Resolve-Path -LiteralPath $SettingsFile).Path
    $settings = Get-Content -LiteralPath $SettingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($Install) {
        $shell = New-Object -ComObject WScript.Shell
        $shortcut = $shell.CreateShortcut((Join-Path $programs ($name + '.lnk')))
        $shortcut.TargetPath = $powerShellExe
        $shortcut.Arguments = Get-StardewShortcutArguments 'game'
        $shortcut.WorkingDirectory = $PSScriptRoot
        $shortcut.Save()
        Move-RetiredStardewShortcuts
        return
    }

    $repo = (Resolve-Path -LiteralPath $settings.Repo).Path
    # Only fall back to a legacy profile when the user has no Latest profile.
    $runtime = $settings.LatestRuntime
    if (!$runtime -and $settings.TerrainRuntime.Save) { $runtime = $settings.TerrainRuntime }
    $startup = if ($runtime.Save) { 'play' } else { 'game' }
    if (!$runtime) { $runtime = $settings.Runtime }
    $game = (Resolve-Path -LiteralPath $runtime.Game).Path
    $exe = Join-Path $game 'StardewModdingAPI.exe'
    $profileDirectory = (Resolve-Path -LiteralPath $runtime.Profile).Path
    $saves = Join-Path $profileDirectory 'StardewValley\Saves'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'The offline SMAPI game is missing.' }
    if ($startup -eq 'play') {
        $slot = [string]$runtime.Save
        if (!$slot -or $slot -match '[\\/]' -or $slot -in '.', '..' -or
            !(Test-Path -LiteralPath (Join-Path $saves "$slot\$slot") -PathType Leaf)) {
            throw 'The configured Standard Farm save is missing.'
        }
    }

    $mutex = [System.Threading.Mutex]::new($false, 'Local\StardewPBRLaunch')
    try { $locked = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw 'Another Stardew PBR shortcut is already starting.' }
    if (!$PrepareOnly) {
        if (Get-Process -Name 'StardewModdingAPI','Stardew Valley' -ErrorAction SilentlyContinue) {
            throw 'Close the running Stardew session before starting another.'
        }
    }

    Write-Host 'Checking the latest shared version...'
    $priorToken = $env:GH_TOKEN
    try {
        if (Get-Command gh -ErrorAction SilentlyContinue) {
            $account = if ($settings.GitHubAccount) { @('--user', $settings.GitHubAccount) } else { @() }
            $token = & gh auth token --hostname github.com @account 2>$null
        }
        if ($token) {
            $env:GH_TOKEN = $token
            & git -C $repo -c 'credential.helper=' -c 'credential.helper=!gh auth git-credential' fetch --no-tags origin main
        } else {
            & git -C $repo fetch --no-tags origin main
        }
        if ($LASTEXITCODE) { throw 'Could not fetch shared main. Check your connection and GitHub sign-in.' }
    } finally {
        $env:GH_TOKEN = $priorToken
        $token = $null
    }
    $revision = & git -C $repo rev-parse origin/main
    if ($LASTEXITCODE -or $revision -notmatch '^[0-9a-f]{40}$') { throw 'Could not identify shared main.' }
    # Only advance main when the local notes, approvals and drafts are safe.
    $branch = & git -C $repo branch --show-current
    if ($branch -eq 'main') {
        & git -C $repo merge-base --is-ancestor $revision HEAD
        if (!$LASTEXITCODE) {
            $revision = & git -C $repo rev-parse HEAD
        } else {
            & git -C $repo merge-base --is-ancestor HEAD $revision
            if (!$LASTEXITCODE) {
                & git -C $repo read-tree --dry-run -m -u HEAD $revision
                if (!$LASTEXITCODE) {
                    & git -C $repo merge --ff-only --no-autostash $revision
                    if ($LASTEXITCODE) { throw 'Could not fast-forward safely. Check local drafts.' }
                } else {
                    Write-Host 'Keeping the checkout and drafts unchanged. Building from shared main.'
                }
            }
        }
    }
    $build = Join-Path $launcher "launch-builds\$revision"
    $mods = Join-Path $build 'Mods'
    $mod = Join-Path $mods 'StardewPBR'
    $ready = Join-Path $build 'ready.txt'
    if (!(Test-Path -LiteralPath $ready -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $mod 'StardewPBR.dll') -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $mod 'manifest.json') -PathType Leaf)) {
        Write-Host "Building $revision..."
        New-Item -ItemType Directory -Path $mod -Force | Out-Null
        $archive = Join-Path $build 'source.zip'
        & git -C $repo archive --format=zip "--output=$archive" $revision
        if ($LASTEXITCODE) { throw 'Could not prepare the source files.' }
        Expand-Archive -LiteralPath $archive -DestinationPath $build -Force
        & dotnet build (Join-Path $build 'src\StardewPBR.csproj') -c Release "-p:GamePath=$game" `
            -p:DebugType=none -p:IncludeSourceRevisionInInformationalVersion=false -p:NuGetAudit=false -o $mod
        if ($LASTEXITCODE) { throw 'The mod build failed. See the output above.' }
        Set-Content -LiteralPath $ready -Value $revision
    }

    Write-Host "$name ready ($revision)."
    if (!$PrepareOnly) {
        Move-RetiredStardewShortcuts
        $edits = if ($settings.TerrainEdits) { $settings.TerrainEdits } else { Join-Path $repo 'terrain-edits' }
        $variables = @{
            APPDATA = $profileDirectory
            SMAPI_MODS_PATH = $mods
            PBR_LAUNCH_MODE = $startup
            PBR_LAUNCH_SAVE = $runtime.Save
            PBR_LAUNCH_SAVES = $saves
            PBR_LAUNCH_NOTES = (Join-Path $repo 'world-notes.json')
            PBR_LAUNCH_TERRAIN_EDITS = $edits
        }
        $prior = @{}
        try {
            foreach ($key in $variables.Keys) {
                $prior[$key] = [Environment]::GetEnvironmentVariable($key)
                [Environment]::SetEnvironmentVariable($key, $variables[$key])
            }
            Start-Process -FilePath $exe -WorkingDirectory $game -WindowStyle Normal `
                -ArgumentList @('--no-terminal', '--mods-path', ('"' + $mods + '"'))
        } finally {
            foreach ($key in $prior.Keys) { [Environment]::SetEnvironmentVariable($key, $prior[$key]) }
        }
    }
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    if (!$PrepareOnly) {
        Add-Type -AssemblyName System.Windows.Forms
        [void][System.Windows.Forms.MessageBox]::Show($_.Exception.Message, $name, 'OK', 'Information')
    }
    exit 1
} finally {
    if ($locked) { $mutex.ReleaseMutex() }
    if ($mutex) { $mutex.Dispose() }
}
