<#
.SYNOPSIS
Builds the repro against each AutoMapper version and compares them.

.DESCRIPTION
Runs every variant in a fresh process, alternating variant by variant, one process at a time,
and prints median [min-max] per metric.

.PARAMETER Mode
cold | compile | multi | scale | plan (see src/AmRepro/Program.cs).

.PARAMETER Runs
Fresh processes per variant.

.PARAMETER Extra
Mode arguments, space separated, for example "128 16" for multi.

.PARAMETER Variants
label:outDirName:ENV=1;ENV=1. After scripts/build-patched.ps1, add for example "16.3.0-nofilter:src:AM_NOFILTER=1".

.PARAMETER SkipBuild
Reuse the existing out/ builds.
#>
[CmdletBinding()]
param(
    [string]$Mode = 'cold',
    [int]$Runs = 7,
    [string]$Extra = '',
    [string[]]$Variants = @('16.2.0:16.2.0:', '16.3.0:16.3.0:'),
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$culture = [Globalization.CultureInfo]::InvariantCulture
$project = Join-Path $PSScriptRoot 'src/AmRepro/AmRepro.csproj'

if (-not $SkipBuild) {
    foreach ($version in '16.2.0', '16.3.0') {
        Write-Host "Building against AutoMapper $version..."
        $log = dotnet build $project -c Release -p:AmVersion=$version -o (Join-Path $PSScriptRoot "out/$version") --nologo -v q 2>&1
        if ($LASTEXITCODE) {
            $log
            throw "Build against AutoMapper $version failed."
        }
    }
}

$parsed = foreach ($variant in $Variants) {
    $label, $outDir, $envText = $variant -split ':', 3
    $envVars = @{}
    if ($envText) {
        foreach ($pair in $envText -split ';') {
            $name, $value = $pair -split '=', 2
            $envVars[$name] = $value
        }
    }
    [pscustomobject]@{ Label = $label; Dll = Join-Path $PSScriptRoot "out/$outDir/AmRepro.dll"; Env = $envVars }
}

$results = @{}
foreach ($variant in $parsed) {
    $results[$variant.Label] = @()
}

$modeArgs = @($Mode) + @($Extra -split ' ' | Where-Object { $_ })
$total = $Runs * $parsed.Count
$done = 0
for ($run = 0; $run -lt $Runs; $run++) {
    foreach ($variant in $parsed) {
        Write-Progress -Activity "AmRepro $Mode" -Status "Run $($run + 1)/$Runs, $($variant.Label)" -PercentComplete (100 * $done / $total)
        foreach ($name in $variant.Env.Keys) {
            Set-Item "env:$name" $variant.Env[$name]
        }
        $json = & dotnet $variant.Dll @modeArgs | Select-Object -Last 1
        if ($LASTEXITCODE) {
            throw "$($variant.Label) exited with $LASTEXITCODE."
        }
        foreach ($name in $variant.Env.Keys) {
            Remove-Item "env:$name"
        }
        $results[$variant.Label] += , ($json | ConvertFrom-Json)
        $done++
    }
}
Write-Progress -Activity "AmRepro $Mode" -Completed

function Format-Summary([double[]]$values) {
    $sorted = @($values | Sort-Object)
    $median = $sorted[[int][math]::Floor(($sorted.Count - 1) / 2)]
    [string]::Format($culture, '{0} [{1}-{2}]', $median, $sorted[0], $sorted[-1])
}

$labels = $parsed.Label
$metrics = $results[$labels[0]][0].PSObject.Properties.Name | Where-Object { $_ -notmatch 'amVersion|amInformational' }
$rows = foreach ($metric in $metrics) {
    $row = [ordered]@{ metric = $metric }
    foreach ($label in $labels) {
        $row[$label] = Format-Summary ($results[$label] | ForEach-Object { [double]$_.$metric })
    }
    [pscustomobject]$row
}

# Provenance line, so saved output records how it was produced
$command = "run.ps1 -Mode $Mode -Runs $Runs"
if ($Extra) {
    $command += " -Extra `"$Extra`""
}
$command += ' -Variants ' + (($Variants | ForEach-Object { "`"$_`"" }) -join ',')
$os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
"# $command | .NET SDK $(dotnet --version) | $os | $([Environment]::ProcessorCount) logical CPUs | $(Get-Date -Format 'yyyy-MM-dd')"
"# Each cell: median [min-max] over $Runs fresh processes (for an even count, the lower of the two middle values)"
$rows | Format-Table -AutoSize | Out-String -Width 300
