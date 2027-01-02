param (
    [string]$Directory = (Join-Path $PSScriptRoot '../engine'),
    [string]$Version,
    [string]$ApiKey,
    [switch]$ListOnly
)

$ProjectFilter = "*.csproj"

if ($Version -like "v*") {
    $Version = $Version.Substring(1)
} elseif ($Version -like "input*") {
    $Version = $Version.Substring(5)
    $ProjectFilter = "Orbit.Input.csproj"
} elseif ($Version -like "engine*") {
    $Version = $Version.Substring(6)
    $ProjectFilter = "Orbit.Engine*.csproj"
}

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$projects = @(Get-ChildItem -Path $Directory -Recurse -Filter $ProjectFilter -File |
    Where-Object { $_.Name -in 'Orbit.Engine.csproj', 'Orbit.Engine.Skia.csproj', 'Orbit.Input.csproj' })
if (!$projects.Count) { throw "No release projects found in $Directory" }
if ($ListOnly) { $projects.Name; return }

$output = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
$packages = foreach ($project in $projects) {
    dotnet pack $project.FullName -c Release -p:GeneratePackageOnBuild=false "-p:Version=$Version" -o $output.FullName | Out-Host
    foreach ($extension in 'nupkg', 'snupkg') {
        $file = Join-Path $output.FullName "Bijington.$($project.BaseName).$Version.$extension"
        $archive = [IO.Compression.ZipFile]::OpenRead($file)
        try {
            if (!$archive.Entries.Count) { throw "Empty package $file" }
        } finally { $archive.Dispose() }
        $file
    }
}

foreach ($package in $packages) {
    dotnet nuget push $package -s https://api.nuget.org/v3/index.json -k $ApiKey
}
