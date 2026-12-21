param([string]$DataDirectory, [switch]$Publish)
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not $DataDirectory) { $DataDirectory = Join-Path ([IO.Path]::GetTempPath()) ('WinLaunch-ui-smoke-' + [Guid]::NewGuid().ToString('N')) }
$DataDirectory = [IO.Path]::GetFullPath($DataDirectory)
if (Test-Path -LiteralPath $DataDirectory) { throw 'Choose a new directory; smoke fixtures never overwrite existing data.' }
New-Item -ItemType Directory -Path $DataDirectory | Out-Null
@'
<Settings><Columns>4</Columns><Rows>3</Rows><SelectedLanguage>en-US</SelectedLanguage></Settings>
'@ | Set-Content -LiteralPath (Join-Path $DataDirectory 'Settings.xml') -Encoding utf8
@'
<ArrayOfICItem>
  <ICItem><Items/><IsFolder>false</IsFolder><GridIndex>0</GridIndex><Page>0</Page><Name>Notepad</Name><Keywords>text editor</Keywords><Application>notepad.exe</Application></ICItem>
  <ICItem><Items><ICItem><Items/><IsFolder>false</IsFolder><GridIndex>0</GridIndex><Page>0</Page><Name>Calculator</Name><Application>calculator:</Application></ICItem></Items><IsFolder>true</IsFolder><GridIndex>1</GridIndex><Page>0</Page><Name>Utilities</Name><Application>Folder</Application><ShowMiniatures>true</ShowMiniatures></ICItem>
</ArrayOfICItem>
'@ | Set-Content -LiteralPath (Join-Path $DataDirectory 'Items.xml') -Encoding utf8
if ($Publish) {
    # Publish into a new directory so stale XBF files cannot mask deployment errors.
    $publishedDirectory = Join-Path $DataDirectory 'published'
    dotnet publish (Join-Path $repository 'src\WinLaunch\WinLaunch.csproj') -c Debug -r win-x64 --self-contained true -o $publishedDirectory --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed.' }
    $executable = Join-Path $publishedDirectory 'WinLaunch.exe'
} else {
    dotnet build (Join-Path $repository 'src\WinLaunch\WinLaunch.csproj') -c Debug --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'WinUI build failed.' }
    $executable = Join-Path $repository 'src\WinLaunch\bin\Debug\net10.0-windows10.0.26100.0\win-x64\WinLaunch.exe'
}
$process = Start-Process -FilePath $executable -ArgumentList @('--preview', '--smoke-test', '--data-dir', ('"' + $DataDirectory + '"')) -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(45000)) { $process.Kill(); throw "UI check timed out. Inspect $DataDirectory" }
$reportPath = Join-Path $DataDirectory 'smoke-result.json'
if (-not (Test-Path -LiteralPath $reportPath)) { throw "UI process exited without a report. Inspect $DataDirectory" }
$report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
$report.passed | ForEach-Object { Write-Output "PASS: $_" }
Write-Output "Report: $reportPath"
if ($process.ExitCode -ne 0 -or $report.error) { throw "UI process exit code: $($process.ExitCode). Error: $($report.error). Report: $reportPath" }
