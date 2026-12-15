[CmdletBinding()]
param (
    [Parameter(Mandatory)]
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $repo 'spikes/S1.BuildDll/S1.BuildDll.csproj'
$template = [IO.File]::ReadAllText((Join-Path $repo 'tests/KeyAssign.Core.Tests/Samples/us.kal'))
$qRow = '(?m)^key 10[ \t]+q[ \t]+Q[ \t]+none[ \t]+none(?=\r?$)'
if ([regex]::Matches($template, $qRow).Count -ne 1) {
    throw 'Expected one unmodified Q row in the US sample.'
}

$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$dllNames = @('kbdkas31.dll', 'kbdkas32.dll')
foreach ($name in $dllNames) {
    if (Test-Path -LiteralPath (Join-Path $output $name)) {
        throw "Output file already exists: $name"
    }
}

$runId = [guid]::NewGuid().ToString('N')
$scratch = Join-Path ([IO.Path]::GetTempPath()) "keyassign-s3-$runId"
$s1Output = Join-Path ([IO.Path]::GetTempPath()) 'keyassign-s1'
$versions = @(
    @{ Marker = 'U+00A7'; Name = $dllNames[0] }
    @{ Marker = 'U+00B6'; Name = $dllNames[1] }
)
[IO.Directory]::CreateDirectory($scratch) | Out-Null
try {
    $fixtures = foreach ($version in $versions) {
        $stem = [IO.Path]::GetFileNameWithoutExtension($version.Name)
        $inputFile = Join-Path $scratch "$stem-$runId.kal"
        $version.InputFile = $inputFile
        $version.GeneratedDll = Join-Path $s1Output "$stem-$runId.dll"
        $layout = [regex]::Replace($template, $qRow, "key 10 q Q $($version.Marker) none")
        [IO.File]::WriteAllText($inputFile, $layout)
        $inputFile
    }

    $report = & dotnet run --project $project -- roundtrip @fixtures
    $exitCode = $LASTEXITCODE
    $report | Write-Host
    if ($exitCode -ne 0 -or $report -notcontains '2 layouts: 2 round-trip exactly, 0 differ, 0 with warnings') {
        throw 'The S1 generator did not verify both S3 layouts.'
    }

    [IO.Directory]::CreateDirectory($output) | Out-Null
    foreach ($version in $versions) {
        $destination = Join-Path $output $version.Name
        [IO.File]::Copy($version.GeneratedDll, $destination)
        Get-FileHash -LiteralPath $destination
    }
}
finally {
    foreach ($version in $versions) {
        foreach ($path in @($version.InputFile, $version.GeneratedDll)) {
            if ($path) { [IO.File]::Delete($path) }
        }
    }

    [IO.Directory]::Delete($scratch)
}
