param(
    [Parameter(Mandatory = $true)][string]$AssemblyPath,
    [Parameter(Mandatory = $true)][string]$AssetsPath,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [string]$PackageVersion,
    [string]$WaveVersion
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $AssemblyPath -PathType Leaf)) {
    throw "Extension assembly not found: $AssemblyPath"
}
$assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
function Get-ResolvedVersion([string]$id) {
    $matches = @($assets.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$id/*" })
    if ($matches.Count -ne 1) { throw "Expected one resolved $id package in $AssetsPath; found $($matches.Count). Restore the extension project first." }
    return $matches[0].Substring($id.Length + 1)
}
if (!$WaveVersion) { $WaveVersion = Get-ResolvedVersion 'Wave' }
$counterStream = $null
try {
    if (!$PackageVersion) {
        $baseVersion = (Get-ResolvedVersion 'JetBrains.ReSharper.SDK') -replace '-.*$', ''
        # Share one counter across Debug/Release and keep it outside cleanable output folders.
        # An exclusive handle prevents simultaneous builds from using the same number.
        $counterPath = Join-Path $PSScriptRoot '.package-counter'
        $counterStream = [System.IO.File]::Open($counterPath, [System.IO.FileMode]::OpenOrCreate,
            [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        $reader = [System.IO.StreamReader]::new($counterStream, [System.Text.Encoding]::UTF8, $true, 1024, $true)
        try { $storedCounter = $reader.ReadToEnd().Trim() } finally { $reader.Dispose() }
        [int]$counter = 0
        if ($storedCounter -and (![int]::TryParse($storedCounter, [ref]$counter) -or $counter -lt 0)) {
            throw "Invalid package counter in $counterPath. Expected a non-negative integer."
        }
        if ($counter -eq [int]::MaxValue) { throw "Package counter exhausted: $counterPath" }
        $counter++
        $PackageVersion = "$baseVersion.$counter"
    }

    Write-Host "Packaging JetBrains.RsDocGenerator $PackageVersion (Wave $WaveVersion)"
    & dotnet pack "$PSScriptRoot/ExtensionPackage.csproj" --configuration Release --output $OutputDirectory `
        "-p:ExtensionAssemblyPath=$AssemblyPath" "-p:ExtensionPackageVersion=$PackageVersion" "-p:WaveVersion=$WaveVersion" `
        '-p:NuGetAudit=false'
    if ($LASTEXITCODE -ne 0) { throw "Extension packaging failed with exit code $LASTEXITCODE." }

    if ($counterStream) {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes([string]$counter)
        $counterStream.Position = 0
        $counterStream.Write($bytes, 0, $bytes.Length)
        $counterStream.SetLength($bytes.Length)
        $counterStream.Flush($true)
    }
}
finally {
    if ($counterStream) { $counterStream.Dispose() }
}
