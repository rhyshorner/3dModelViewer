[CmdletBinding()]
param(
    [string]$DotNetPath = 'dotnet',
    [string]$InnoSetupPath,
    [string]$PythonPath = 'python',
    [switch]$StageOnly,
    [switch]$ReplaceDownload
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot
$projectFile = Join-Path $projectRoot '3dModelViewer.csproj'
if ($StageOnly -and $ReplaceDownload) { throw '-ReplaceDownload requires installer compilation.' }
if (![Environment]::Is64BitOperatingSystem) { throw 'A Windows x64 build host is required.' }

[xml]$versionFile = Get-Content -LiteralPath (Join-Path $projectRoot 'ReleaseVersion.props') -Raw
$version = [string]$versionFile.Project.PropertyGroup.ReleaseVersion
if ($version -notmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or
    ($version.Split('.') | Where-Object { [int]$_ -gt 65534 })) {
    throw 'ReleaseVersion must contain three numeric version components from 0 through 65534.'
}
if (!$StageOnly) {
    if (!$InnoSetupPath) {
        $InnoSetupPath = @(
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
            (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
            (Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1)
        ) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
        if (!$InnoSetupPath) {
            & $DotNetPath restore (Join-Path $PSScriptRoot 'InstallerTools.csproj')
            if ($LASTEXITCODE -ne 0) { throw 'Inno Setup tools restore failed.' }
            $toolAssets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'obj\project.assets.json') -Raw | ConvertFrom-Json
            $tool = @($toolAssets.libraries.PSObject.Properties | Where-Object { $_.Name -like 'Tools.InnoSetup/*' })
            $InnoSetupPath = $toolAssets.packageFolders.PSObject.Properties.Name |
                ForEach-Object { Join-Path $_ "$($tool[0].Value.path)\tools\ISCC.exe" } |
                Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
        }
    }
    if (!$InnoSetupPath -or !(Test-Path -LiteralPath $InnoSetupPath -PathType Leaf)) {
        throw 'Inno Setup 6 was not found. Supply -InnoSetupPath or use -StageOnly.'
    }
}
$run = [Guid]::NewGuid().ToString('N')
$artifactRoot = Join-Path $projectRoot 'artifacts'
$work = Join-Path $artifactRoot "work\$run"
$stage = Join-Path $work 'publish'
$compiled = Join-Path $work 'compiled'
New-Item -ItemType Directory -Path $stage, $compiled -Force | Out-Null
try {
    & $DotNetPath publish $projectFile -c Release -f net10.0-windows -r win-x64 --self-contained true -o $stage `
        -p:PublishSingleFile=false -p:PublishTrimmed=false -p:PublishAot=false
    if ($LASTEXITCODE -ne 0) { throw "Release publish failed ($LASTEXITCODE)." }
    foreach ($file in @('3dModelViewer.exe', '3dModelViewer.dll', '3dModelViewer.deps.json',
        '3dModelViewer.runtimeconfig.json', 'AssimpNet.dll', 'assimp.dll', 'coreclr.dll',
        'hostfxr.dll', 'hostpolicy.dll', 'PresentationFramework.dll', 'PresentationCore.dll',
        'WindowsBase.dll', 'wpfgfx_cor3.dll', 'System.Private.CoreLib.dll', 'LICENSE', 'THIRD-PARTY-NOTICES.md')) {
        if (!(Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) { throw "Missing published dependency: $file" }
    }
    $assembly = Get-Item -LiteralPath (Join-Path $stage '3dModelViewer.dll')
    if ($assembly.VersionInfo.ProductName -ne '3D Model Viewer' -or
        $assembly.VersionInfo.FileDescription -ne '3D Model Viewer' -or
        $assembly.VersionInfo.FileVersion -ne "$version.0" -or $assembly.VersionInfo.ProductVersion -ne $version -or
        [Reflection.AssemblyName]::GetAssemblyName($assembly.FullName).Version.ToString() -ne "$version.0") {
        throw "Release assembly metadata does not match $version."
    }
    $runtime = Get-Content -LiteralPath (Join-Path $stage '3dModelViewer.runtimeconfig.json') -Raw | ConvertFrom-Json
    if ($runtime.runtimeOptions.tfm -ne 'net10.0' -or !$runtime.runtimeOptions.includedFrameworks) {
        throw 'Expected a self-contained .NET 10 runtime configuration.'
    }
    foreach ($name in @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App')) {
        $framework = @($runtime.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq $name -and $_.version -like '10.*' })
        if ($framework.Count -ne 1) { throw "Missing bundled .NET 10 framework: $name" }
    }
    $deps = Get-Content -LiteralPath (Join-Path $stage '3dModelViewer.deps.json') -Raw | ConvertFrom-Json
    if ($deps.runtimeTarget.name -notmatch '/win-x64$') { throw 'Expected a Windows x64 payload.' }
    if (Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object { $_.Name -in @('3dViewer_3-5.exe', '3dModelViewer.exe.config') -or $_.FullName -match '[\\/]win-x86[\\/]' }) {
        throw 'Legacy or x86 files found in the publish directory.'
    }
    foreach ($file in @('3dModelViewer.exe', 'assimp.dll', 'coreclr.dll', 'wpfgfx_cor3.dll')) {
        $bytes = [IO.File]::ReadAllBytes((Join-Path $stage $file))
        $pe = [BitConverter]::ToInt32($bytes, 0x3c)
        if ([BitConverter]::ToUInt16($bytes, $pe + 4) -ne 0x8664) { throw "Expected x64 PE: $file" }
    }
    # Launch the actual self-contained apphost, independently of the validation harness runtime.
    $app = Start-Process -FilePath (Join-Path $stage '3dModelViewer.exe') -WorkingDirectory $stage -PassThru
    try {
        if ($app.WaitForExit(5000)) { throw "Published application exited during startup ($($app.ExitCode))." }
        $app.Refresh()
        if (!$app.MainWindowHandle) { throw 'Published application did not create a window.' }
    } finally {
        if (!$app.HasExited) { Stop-Process -Id $app.Id }
    }
    $assets = Get-Content -LiteralPath (Join-Path $projectRoot 'obj\project.assets.json') -Raw | ConvertFrom-Json
    $assimp = @($assets.libraries.PSObject.Properties | Where-Object { $_.Name -like 'AssimpNet/*' })
    if ($assimp.Count -ne 1) { throw 'Expected exactly one restored AssimpNet package.' }
    $package = $assets.packageFolders.PSObject.Properties.Name |
        ForEach-Object { Join-Path $_ $assimp[0].Value.path } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    $dependencies = @{
        'AssimpNet.dll' = 'lib\netstandard1.3\AssimpNet.dll'
        'assimp.dll' = 'runtimes\win-x64\native\assimp.dll'
    }
    foreach ($file in $dependencies.Keys) {
        if ((Get-FileHash -LiteralPath (Join-Path $stage $file)).Hash -ne
            (Get-FileHash -LiteralPath (Join-Path $package $dependencies[$file])).Hash) {
            throw "Published Assimp dependency differs from the restored package: $file"
        }
    }
    Copy-Item -LiteralPath (Join-Path $package 'License.txt') -Destination (Join-Path $stage 'Third-Party-Notices.txt')
    foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
        $runtimePackageName = ($framework.name + '.Runtime.win-x64').ToLowerInvariant()
        $runtimePackage = $assets.packageFolders.PSObject.Properties.Name |
            ForEach-Object { Join-Path $_ "$runtimePackageName\$($framework.version)" } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (!$runtimePackage) { throw "Runtime package not found for notices: $runtimePackageName" }
        $runtimeNotices = @(Get-ChildItem -LiteralPath $runtimePackage -File |
            Where-Object { $_.Name -match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$' })
        if (!$runtimeNotices.Count) { throw "Runtime licence files not found: $runtimePackageName" }
        foreach ($notice in $runtimeNotices) {
            Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $stage "$($framework.name)-$($notice.Name)")
        }
    }
    & (Join-Path $projectRoot 'Tests\Run-Validation.ps1') -Configuration Release -BuildOutput $stage -Smoke -PythonPath $PythonPath
    $portableName = "3DModelViewer-Portable-$version-win-x64.zip"
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath (Join-Path $compiled $portableName) -CompressionLevel Optimal
    $portableHash = (Get-FileHash -LiteralPath (Join-Path $compiled $portableName) -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath (Join-Path $compiled "$portableName.sha256") -Encoding Ascii -Value "$portableHash  $portableName"
    if ($StageOnly) {
        $destination = Join-Path $artifactRoot "staging\$version\$run"
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        Copy-Item -Path (Join-Path $stage '*') -Destination $destination -Recurse
        $portableDestination = "$destination-distribution"
        New-Item -ItemType Directory -Path $portableDestination -Force | Out-Null
        Copy-Item -Path (Join-Path $compiled '*') -Destination $portableDestination
        Write-Host "Smoke-validated self-contained payload: $destination"
        Write-Host "Portable archive and SHA-256: $portableDestination"
        return
    }
    & $InnoSetupPath "/DReleaseVersion=$version" "/DStageDirectory=$stage" "/O$compiled" (Join-Path $PSScriptRoot '3DModelViewer.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed ($LASTEXITCODE)." }
    $installerName = "3DModelViewer-Setup-$version.exe"
    $installer = Get-Item -LiteralPath (Join-Path $compiled $installerName)
    $hash = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$($installer.FullName).sha256" -Encoding Ascii -Value "$hash  $installerName"
    $release = Join-Path $artifactRoot "release\$version\$run"
    New-Item -ItemType Directory -Path $release -Force | Out-Null
    Copy-Item -Path (Join-Path $compiled '*') -Destination $release
    if ($ReplaceDownload) {
        Copy-Item -LiteralPath $installer.FullName -Destination (Join-Path $PSScriptRoot $installerName) -Force
        Copy-Item -LiteralPath "$($installer.FullName).sha256" -Destination (Join-Path $PSScriptRoot "$installerName.sha256") -Force
        if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $installerName) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) {
            throw 'Maintained installer copy failed SHA-256 verification.'
        }
        Write-Host "Replaced maintained download: $(Join-Path $PSScriptRoot $installerName)"
    }
    Write-Host "Local unsigned installer: $(Join-Path $release $installerName)"
    Write-Host "SHA-256: $hash"
} finally {
    $resolvedWork = (Resolve-Path -LiteralPath $work).Path
    $expectedWork = Join-Path (Resolve-Path -LiteralPath $artifactRoot).Path "work\$run"
    if ($resolvedWork -eq $expectedWork) { Remove-Item -LiteralPath $resolvedWork -Recurse -Force }
}
