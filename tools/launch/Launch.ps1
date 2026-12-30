param(
    [ValidateSet('game','terrain','objects')][string]$Mode = 'game',
    [string]$SettingsFile,
    [switch]$Install,
    [switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$launcher = Join-Path $env:LOCALAPPDATA 'StardewPBRLauncher'
if (!$SettingsFile) { $SettingsFile = Join-Path $launcher 'settings.json' }
# Old shortcuts still resolve, but no longer select a separate save or review build.
$Mode = 'game'
$names = [ordered]@{ game = 'Stardew PBR - Latest' }

try {
    $SettingsFile = (Resolve-Path -LiteralPath $SettingsFile).Path
    $settings = Get-Content -LiteralPath $SettingsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($Install) {
        $programs = [Environment]::GetFolderPath('Programs')
        $shell = New-Object -ComObject WScript.Shell
        foreach ($key in $names.Keys) {
            $shortcut = $shell.CreateShortcut((Join-Path $programs ($names[$key] + '.lnk')))
            $shortcut.TargetPath = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
            $shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode $key -SettingsFile `"$SettingsFile`""
            $shortcut.WorkingDirectory = $PSScriptRoot
            $shortcut.Save()
        }
        return
    }

    $repo = (Resolve-Path -LiteralPath $settings.Repo).Path
    $runtime = $settings.Runtime
    $startup = 'game'
    if ($settings.LatestRuntime.Save) {
        $runtime = $settings.LatestRuntime
        $startup = 'play'
    } elseif ($settings.TerrainRuntime.Save) {
        $runtime = $settings.TerrainRuntime
        $startup = 'play'
    }
    $game = (Resolve-Path -LiteralPath $runtime.Game).Path
    $exe = Join-Path $game 'StardewModdingAPI.exe'
    $profileDirectory = (Resolve-Path -LiteralPath $runtime.Profile).Path
    $saves = Join-Path $profileDirectory 'StardewValley\Saves'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'The offline SMAPI game is missing.' }
    if ($startup -eq 'play') {
        $slot = [string]$runtime.Save
        if (!$slot -or $slot -match '[\\/]' -or $slot -in '.', '..' -or
            !(Test-Path -LiteralPath (Join-Path $saves "$slot\$slot") -PathType Leaf)) {
            throw 'The configured offline review save is missing.'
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
    # Advance shared preferences and review records only when local drafts are safe.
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

    Write-Host "$($names[$Mode]) ready ($revision)."
    if (!$PrepareOnly) {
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
        [void][System.Windows.Forms.MessageBox]::Show($_.Exception.Message, $names[$Mode], 'OK', 'Information')
    }
    exit 1
} finally {
    if ($locked) { $mutex.ReleaseMutex() }
    if ($mutex) { $mutex.Dispose() }
}
