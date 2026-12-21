#requires -Version 7.0
[CmdletBinding()]
param([switch]$Install)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
# Inno Setup's RedirectionGuard rejects user-owned junctions. Resolve a workspace
# alias to its physical location instead of disabling the installer's protection.
$ancestor = [IO.DirectoryInfo]$repository
$relativeTail = ''
while ($null -ne $ancestor) {
    if ($ancestor.LinkTarget) {
        $repository = Join-Path $ancestor.ResolveLinkTarget($true).FullName $relativeTail
        break
    }
    $relativeTail = Join-Path $ancestor.Name $relativeTail
    $ancestor = $ancestor.Parent
}
$artifacts = Join-Path $repository 'artifacts'
$outputDirectory = Join-Path $artifacts 'installer'
$project = Join-Path $repository 'src\WinLaunch\WinLaunch.csproj'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

# Use a pinned, verified portable compiler, without installing development tools
# into Windows or changing file associations.
$compilerVersion = '7.1.1'
$compilerHash = '8A5A6711C3766A6E5FB74F280BA0E3551E719CE94538D901FDBD1F8F9920B3F0'
$compilerDirectory = Join-Path $artifacts "tools\innosetup-$compilerVersion"
$compiler = Join-Path $compilerDirectory 'ISCC.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $downloadDirectory = Join-Path $artifacts 'tools'
    New-Item -ItemType Directory -Path $downloadDirectory -Force | Out-Null
    $download = Join-Path $downloadDirectory "innosetup-$compilerVersion-x64.exe"
    $uri = "https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-$compilerVersion-x64.exe"
    if (-not (Test-Path -LiteralPath $download)) {
        Write-Host "Downloading Inno Setup $compilerVersion..."
        Invoke-WebRequest -Uri $uri -OutFile $download
    }
    if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $compilerHash) {
        throw "Compiler download checksum mismatch: $download"
    }
    $bootstrap = Start-Process -FilePath $download -ArgumentList @(
        '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/PORTABLE=1',
        ('/DIR="' + $compilerDirectory + '"'), ('/LOG="' + (Join-Path $downloadDirectory 'bootstrap.log') + '"')
    ) -WindowStyle Hidden -Wait -PassThru
    if ($bootstrap.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $compiler)) {
        throw "Inno Setup bootstrap failed (exit code $($bootstrap.ExitCode))."
    }
}

$version = (& dotnet msbuild $project -nologo -getProperty:Version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
    throw "Cannot determine a numeric installer version from the project: $version"
}

# A new staging directory prevents old assemblies or preview data being bundled.
$stagingRoot = Join-Path $artifacts 'installer-staging'
$publishDirectory = Join-Path $stagingRoot ([Guid]::NewGuid().ToString('N'))
try {
    & dotnet publish $project -c Release -r win-x64 --self-contained true -o $publishDirectory --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'WinLaunch publish failed.' }
    foreach ($requiredFile in @('WinLaunch.exe', 'WinLaunch.dll', 'WinLaunch.pri', 'App.xbf', 'Views\MainWindow.xbf', 'coreclr.dll', 'Microsoft.ui.xaml.dll', 'Assets\WinLaunch.ico')) {
        if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory $requiredFile))) {
            throw "Publish output is missing $requiredFile."
        }
    }
    & $compiler '/Qp' "/DAppVersion=$version" "/DPublishDir=$publishDirectory" "/DOutputDir=$outputDirectory" (Join-Path $repository 'packaging\WinLaunch.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
} finally {
    # Never recursively remove a path outside our generated staging directory.
    $resolvedStaging = [IO.Path]::GetFullPath($publishDirectory)
    $stagingPrefix = [IO.Path]::GetFullPath($stagingRoot) + [IO.Path]::DirectorySeparatorChar
    if (-not $resolvedStaging.StartsWith($stagingPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean unexpected staging path: $resolvedStaging"
    }
    if (Test-Path -LiteralPath $resolvedStaging) { Remove-Item -LiteralPath $resolvedStaging -Recurse -Force }
}

$installer = Join-Path $outputDirectory "WinLaunch-$version-win-x64-Setup.exe"
if (-not (Test-Path -LiteralPath $installer)) { throw 'Installer output was not created.' }
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($installer))" | Set-Content -LiteralPath "$installer.sha256" -Encoding ascii
Write-Host "Installer: $installer"

if ($Install) {
    # Back up before updating an existing installation. Require a closed app to
    # avoid creating an inconsistent archive while settings are being saved.
    if (Get-Process -Name WinLaunch -ErrorAction SilentlyContinue) {
        throw 'Exit WinLaunch from its tray menu before running with -Install. The installer has already been built.'
    }
    $backupDirectory = Join-Path $artifacts ('backups\before-install-' + [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ'))
    New-Item -ItemType Directory -Path $backupDirectory | Out-Null
    $installation = Join-Path $env:LOCALAPPDATA 'Programs\WinLaunch'
    $registered = Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B63F13E2-D431-4A15-8D54-9674CBCA1A6C}_is1' -ErrorAction SilentlyContinue
    if ($registered -and $registered.InstallLocation) { $installation = $registered.InstallLocation }
    $sources = @{
        'UserData.zip' = Join-Path $env:APPDATA 'WinLaunch'
        'PreviousInstallation.zip' = $installation
    }
    foreach ($name in $sources.Keys) {
        if (Test-Path -LiteralPath $sources[$name]) {
            [IO.Compression.ZipFile]::CreateFromDirectory($sources[$name], (Join-Path $backupDirectory $name))
        }
    }
    $startupShortcut = Join-Path ([Environment]::GetFolderPath('Startup')) 'WinLaunch.lnk'
    if (Test-Path -LiteralPath $startupShortcut) {
        Copy-Item -LiteralPath $startupShortcut -Destination (Join-Path $backupDirectory 'StartupShortcut.lnk')
    }
    Write-Host "Backup: $backupDirectory"
    $log = Join-Path $outputDirectory 'install.log'
    $setup = Start-Process -FilePath $installer -ArgumentList @(
        '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', ('/LOG="' + $log + '"')
    ) -WindowStyle Hidden -Wait -PassThru
    if ($setup.ExitCode -ne 0) { throw "Installation failed (exit code $($setup.ExitCode)). See $log" }
    Write-Host "Installed WinLaunch $version. Open WinLaunch from the Start menu."
}
