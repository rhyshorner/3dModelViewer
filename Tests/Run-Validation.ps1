[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string[]]$Cabinet = @(),
    [string]$ScreenshotDirectory,
    [string]$BuildOutput
)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$output = if ($BuildOutput) { (Resolve-Path -LiteralPath $BuildOutput).Path } else {
    Join-Path $project "bin\$Configuration"
}
$work = Join-Path ([IO.Path]::GetTempPath()) ('ViewerTests-' + [Guid]::NewGuid())
$references = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.0'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework'
$native = Join-Path $work 'MissingNative'
New-Item -ItemType Directory -Path $work, $native | Out-Null
foreach ($file in @('3dModelViewer.exe', 'AssimpNet.dll')) {
    Copy-Item (Join-Path $output $file) -Destination $work
    Copy-Item (Join-Path $output $file) -Destination $native
}
Copy-Item (Join-Path $output 'runtimes') -Destination $work -Recurse
$cabinetPaths = @($Cabinet | ForEach-Object { (Resolve-Path -LiteralPath $_).Path })
if ($cabinetPaths.Count -gt 0) {
    if (!$ScreenshotDirectory) { $ScreenshotDirectory = Join-Path $project 'Screenshots' }
    $ScreenshotDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ScreenshotDirectory)
    New-Item -ItemType Directory -Path $ScreenshotDirectory -Force | Out-Null
}

function Assert-Success {
    if ($LASTEXITCODE -ne 0) { throw "Viewer validation failed ($LASTEXITCODE) in $work." }
}

Push-Location $work
try {
    & python (Join-Path $PSScriptRoot 'fixtures.py')
    Assert-Success
    foreach ($target in @('Clr2-x86', 'Clr2-x64', 'Clr4-x64')) {
        $architecture = $target.Split('-')[1]
        $compilerRoot = if ($architecture -eq 'x64') { $framework + '64' } else { $framework }
        $compiler = Join-Path $compilerRoot 'v3.5\csc.exe'
        $presentationCore = if ($architecture -eq 'x64') {
            Join-Path $env:WINDIR 'assembly\GAC_64\PresentationCore\3.0.0.0__31bf3856ad364e35\PresentationCore.dll'
        } else {
            Join-Path $references 'PresentationCore.dll'
        }
        $test = Join-Path $work "ViewerValidation-$target.exe"
        $options = @('/nologo', '/target:exe', "/platform:$architecture", "/out:$test",
            "/r:$(Join-Path $references 'WindowsBase.dll')",
            "/r:$presentationCore",
            "/r:$(Join-Path $references 'PresentationFramework.dll')",
            '/r:3dModelViewer.exe', '/r:AssimpNet.dll', (Join-Path $PSScriptRoot 'ViewerValidation.cs'),
            (Join-Path $PSScriptRoot 'MeasurementValidation.cs'))
        & $compiler @options
        Assert-Success
        if ($target -eq 'Clr4-x64') {
            Set-Content -Path "$test.config" -Value '<configuration><startup><supportedRuntime version="v4.0" /></startup></configuration>'
        }
        if ($target -eq 'Clr4-x64' -and $cabinetPaths.Count -gt 0) {
            & $test $ScreenshotDirectory @cabinetPaths
        } else {
            & $test
        }
        Assert-Success
    }

    Copy-Item 'mixed.glb', 'ViewerValidation-Clr2-x86.exe' -Destination $native
    Push-Location $native
    try {
        & '.\ViewerValidation-Clr2-x86.exe' --missing-native
        Assert-Success
    } finally {
        Pop-Location
    }
} finally {
    Pop-Location
}
