<#
.SYNOPSIS
Builds AutoMapper v16.3.0 from source with patches/bisect-toggles.patch applied.

.DESCRIPTION
The patch adds three environment switches: AM_NOFILTER=1 (emit the 16.2.0-style catch without the filter),
AM_DEFERRED=1 (use AutoMapper's own no-filter path for runtimes without exception filters, which keeps the
stack-overflow protection) and AM_NOSTACK=1 (skip EnsureSufficientExecutionStack). The patched AutoMapper.dll is
copied over a copy of the 16.3.0 repro build into out/src. Then compare with:

  .\run.ps1 -SkipBuild -Variants "16.2.0:16.2.0:","16.3.0:16.3.0:","16.3.0-src:src:","16.3.0-nofilter:src:AM_NOFILTER=1","16.3.0-deferred:src:AM_DEFERRED=1"

.PARAMETER Checkout
Where to clone AutoMapper. Defaults to src-checkout/ in the repository root (git-ignored).
#>
[CmdletBinding()]
param(
    [string]$Checkout = (Join-Path $PSScriptRoot '../src-checkout')
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$reproBuild = Join-Path $root 'out/16.3.0'
$patchedBuild = Join-Path $root 'out/src'

Write-Host 'Building the repro against AutoMapper 16.3.0...'
$log = dotnet build (Join-Path $root 'src/AmRepro/AmRepro.csproj') -c Release -p:AmVersion=16.3.0 -o $reproBuild --nologo -v q 2>&1
if ($LASTEXITCODE) {
    $log
    throw 'Repro build failed.'
}

if (-not (Test-Path $Checkout)) {
    Write-Host 'Cloning AutoMapper v16.3.0...'
    git -c advice.detachedHead=false clone -q --depth 1 --branch v16.3.0 https://github.com/LuckyPennySoftware/AutoMapper.git $Checkout
    if ($LASTEXITCODE) {
        throw 'Clone failed.'
    }
}

Push-Location $Checkout
try {
    git checkout -q -- .
    git apply --ignore-whitespace (Join-Path $root 'patches/bisect-toggles.patch')
    if ($LASTEXITCODE) {
        throw 'Patch did not apply.'
    }

    Write-Host 'Building patched AutoMapper...'
    $log = dotnet build src/AutoMapper/AutoMapper.csproj -c Release -f net10.0 --nologo -v q 2>&1
    if ($LASTEXITCODE) {
        $log
        throw 'AutoMapper build failed.'
    }
    $dll = Resolve-Path 'src/AutoMapper/bin/Release/net10.0/AutoMapper.dll'
} finally {
    Pop-Location
}

Remove-Item $patchedBuild -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item $reproBuild $patchedBuild -Recurse
Copy-Item $dll (Join-Path $patchedBuild 'AutoMapper.dll') -Force
Write-Host "Patched build ready: $patchedBuild (set AM_NOFILTER=1 to remove the filter)"
