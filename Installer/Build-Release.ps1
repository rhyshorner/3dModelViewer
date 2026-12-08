[CmdletBinding()]
param(
    [string]$MSBuildPath,
    [string]$InnoSetupPath,
    [string[]]$Cabinet = @(),
    [switch]$StageOnly
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot
$projectFile = Join-Path $projectRoot '3dModelViewer.csproj'
$exeName = '3dModelViewer.exe'

function Find-Application([string]$Name) {
    $command = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($command) { $command.Source }
}

function Resolve-Tool([string]$Path, [string]$Description) {
    if (!$Path -or !(Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "$Description was not found. See Installer\README.md for build prerequisites."
    }
    (Resolve-Path -LiteralPath $Path).Path
}

if (![Environment]::Is64BitOperatingSystem) {
    throw 'The release build and CLR 2/CLR 4 regression matrix require an x64 Windows build host.'
}
$programFilesX86 = [Environment]::GetFolderPath('ProgramFilesX86')
if (!$MSBuildPath) {
    $vswhere = Join-Path $programFilesX86 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' |
            Select-Object -First 1
    }
    if (!$MSBuildPath) { $MSBuildPath = Find-Application 'MSBuild.exe' }
}
$msbuild = Resolve-Tool $MSBuildPath 'Visual Studio MSBuild'
$python = Resolve-Tool (Find-Application 'python.exe') 'Python 3'
& $python -c 'import sys; sys.exit(sys.version_info.major != 3)'
if ($LASTEXITCODE -ne 0) { throw 'Python 3 is required by the regression fixtures.' }

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework'
$framework64 = $framework + '64'
$references = Join-Path $programFilesX86 'Reference Assemblies\Microsoft\Framework\v3.0'
foreach ($file in @(
    "$framework\v3.5\csc.exe",
    "$framework64\v3.5\csc.exe",
    "$references\WindowsBase.dll",
    "$references\PresentationCore.dll",
    "$references\PresentationFramework.dll",
    "$env:WINDIR\assembly\GAC_64\PresentationCore\3.0.0.0__31bf3856ad364e35\PresentationCore.dll",
    "$framework64\v4.0.30319\clr.dll"
)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "The x64 release host is missing a .NET build or regression prerequisite: $file"
    }
}

if (!$StageOnly) {
    if (!$InnoSetupPath) {
        $InnoSetupPath = @(
            (Join-Path $programFilesX86 'Inno Setup 6\ISCC.exe')
            (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
            (Find-Application 'ISCC.exe')
        ) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } |
            Select-Object -First 1
    }
    $compiler = Resolve-Tool $InnoSetupPath 'Inno Setup 6 (ISCC.exe)'
    # ISCC treats its help invocation as a usage error and writes part of it to stderr.
    try {
        $ErrorActionPreference = 'Continue'
        $compilerHelp = & $compiler '/?' 2>$null
    } finally {
        $ErrorActionPreference = 'Stop'
    }
    if (!($compilerHelp -match '^Inno Setup 6 Command-Line Compiler$')) {
        throw "Expected Inno Setup 6 at $compiler."
    }
}

[xml]$versionFile = Get-Content -LiteralPath (Join-Path $projectRoot 'ReleaseVersion.props') -Raw
$version = [string]$versionFile.Project.PropertyGroup.ReleaseVersion
if ($version -notmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or
    ($version.Split('.') | Where-Object { [int]$_ -gt 65534 })) {
    throw 'ReleaseVersion must contain three numeric version components from 0 through 65534.'
}

$run = [Guid]::NewGuid().ToString('N')
$artifactRoot = Join-Path $projectRoot 'artifacts'
$work = Join-Path $artifactRoot "work\$run"
$build = Join-Path $work 'build'
$intermediate = Join-Path $work 'obj'
$stage = Join-Path $work 'stage'
$compiled = Join-Path $work 'compiled'
New-Item -ItemType Directory -Path $stage, $compiled | Out-Null

try {
    Write-Host "Building Release $version into $build"
    $buildArguments = @($projectFile, '/restore', '/t:Rebuild', '/p:Configuration=Release', '/p:Platform=AnyCPU',
        "/p:OutputPath=$build", "/p:BaseIntermediateOutputPath=$intermediate/", '/nologo', '/v:minimal')
    & $msbuild @buildArguments
    if ($LASTEXITCODE -ne 0) { throw "Release build failed ($LASTEXITCODE)." }

    $exe = Get-Item -LiteralPath (Join-Path $build $exeName)
    if ($exe.Length -eq 0 -or $exe.VersionInfo.ProductName -ne '3D Model Viewer' -or
        $exe.VersionInfo.FileDescription -ne '3D Model Viewer' -or
        $exe.VersionInfo.FileVersion -ne "$version.0" -or $exe.VersionInfo.ProductVersion -ne $version -or
        [Reflection.AssemblyName]::GetAssemblyName($exe.FullName).Version.ToString() -ne "$version.0") {
        throw "Release executable metadata does not match $version."
    }

    Write-Host 'Running the existing CLR 2 x86, CLR 2 x64 and CLR 4 x64 validation'
    $validation = @{
        Configuration = 'Release'
        BuildOutput = $build
        Cabinet = $Cabinet
        ScreenshotDirectory = Join-Path $work 'screenshots'
    }
    & (Join-Path $projectRoot 'Tests\Run-Validation.ps1') @validation

    $packageAssets = Get-Content -LiteralPath (Join-Path $intermediate 'project.assets.json') -Raw |
        ConvertFrom-Json
    $assimp = @($packageAssets.libraries.PSObject.Properties |
        Where-Object { $_.Name -like 'AssimpNet/*' })
    if ($assimp.Count -ne 1) { throw 'Expected exactly one restored AssimpNet package.' }
    $package = $packageAssets.packageFolders.PSObject.Properties.Name |
        ForEach-Object { Join-Path $_ $assimp[0].Value.path } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    if (!$package) { throw 'Could not locate the restored AssimpNet package.' }

    $assimpFiles = @{
        'AssimpNet.dll' = 'lib\net35\AssimpNet.dll'
        'runtimes\win-x86\native\assimp.dll' = 'runtimes\win-x86\native\assimp.dll'
        'runtimes\win-x64\native\assimp.dll' = 'runtimes\win-x64\native\assimp.dll'
    }
    foreach ($relativePath in $assimpFiles.Keys) {
        $source = Join-Path $build $relativePath
        $original = Join-Path $package $assimpFiles[$relativePath]
        if (!(Test-Path -LiteralPath $source -PathType Leaf) -or
            !(Test-Path -LiteralPath $original -PathType Leaf) -or
            (Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $original).Hash) {
            throw "Missing runtime dependency or mismatch with the restored package: $relativePath"
        }
        $destination = Join-Path $stage $relativePath
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $destination
    }
    Copy-Item -LiteralPath $exe.FullName -Destination $stage
    $config = $exe.FullName + '.config'
    if (Test-Path -LiteralPath $config -PathType Leaf) {
        Copy-Item -LiteralPath $config -Destination $stage
    }
    $license = Get-Item -LiteralPath (Join-Path $package 'License.txt')
    if ($license.Length -eq 0) { throw 'The AssimpNet package licence notice is empty.' }
    Copy-Item -LiteralPath $license.FullName -Destination (Join-Path $stage 'Third-Party-Notices.txt')

    if ($StageOnly) {
        $destination = Join-Path $artifactRoot "staging\$version"
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        $stagedPath = Join-Path $destination $run
        Move-Item -LiteralPath $stage -Destination $stagedPath
        Write-Host "Validated staging directory: $stagedPath"
        return
    }

    $installerScript = Join-Path $PSScriptRoot '3DModelViewer.iss'
    & $compiler "/DReleaseVersion=$version" "/DStageDirectory=$stage" "/O$compiled" $installerScript
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed ($LASTEXITCODE)." }

    $installerName = "3DModelViewer-Setup-$version.exe"
    $installer = Get-Item -LiteralPath (Join-Path $compiled $installerName)
    if ($installer.Length -eq 0) { throw 'Inno Setup produced an empty installer.' }
    $hash = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$($installer.FullName).sha256" -Encoding Ascii -Value "$hash  $installerName"

    $releaseParent = Join-Path $artifactRoot "release\$version"
    New-Item -ItemType Directory -Path $releaseParent -Force | Out-Null
    $release = Join-Path $releaseParent $run
    Move-Item -LiteralPath $compiled -Destination $release
    Write-Host "Installer: $(Join-Path $release $installerName)"
    Write-Host "Size: $($installer.Length) bytes"
    Write-Host "SHA-256: $hash"
} finally {
    $resolvedWork = (Resolve-Path -LiteralPath $work).Path
    $expectedWork = Join-Path (Resolve-Path -LiteralPath $artifactRoot).Path "work\$run"
    if ($resolvedWork -eq $expectedWork) {
        Remove-Item -LiteralPath $resolvedWork -Recurse -Force
    }
}
