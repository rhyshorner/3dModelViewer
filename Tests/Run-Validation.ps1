[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string[]]$Cabinet = @(),
    [string]$ScreenshotDirectory,
    [string]$BuildOutput,
    [switch]$Smoke,
    [string]$PythonPath = 'python'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ('ViewerTests-' + [Guid]::NewGuid())
New-Item -ItemType Directory -Path $work | Out-Null
$buildArguments = @('build', (Join-Path $PSScriptRoot 'ViewerValidation.csproj'), '-c', $Configuration, '-o', (Join-Path $work 'runner'))
if ($BuildOutput) { $buildArguments += "-p:ViewerOutput=$((Resolve-Path -LiteralPath $BuildOutput).Path)" }
& dotnet @buildArguments
if ($LASTEXITCODE -ne 0) { throw 'Validation harness build failed.' }
$cabinetPaths = @($Cabinet | ForEach-Object { (Resolve-Path -LiteralPath $_).Path })
Push-Location $work
try {
    & $PythonPath (Join-Path $PSScriptRoot 'fixtures.py')
    if ($LASTEXITCODE -ne 0) { throw 'Python fixture generation failed.' }
    $arguments = @()
    if ($Smoke) { $arguments = @('--smoke') }
    elseif ($cabinetPaths.Count -gt 0) {
        if (!$ScreenshotDirectory) { $ScreenshotDirectory = Join-Path $project 'Screenshots' }
        New-Item -ItemType Directory -Path $ScreenshotDirectory -Force | Out-Null
        $arguments = @($ScreenshotDirectory) + $cabinetPaths
    }
    & (Join-Path $work 'runner\ViewerValidation.exe') @arguments
    if ($LASTEXITCODE -ne 0) { throw "Viewer validation failed ($LASTEXITCODE) in $work." }
} finally {
    Pop-Location
}
