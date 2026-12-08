<#
.SYNOPSIS
Shows that the only difference between the 16.2.0 and 16.3.0 execution plans is the catch filter.

.PARAMETER Regenerate
Dump fresh plans from the out/<version> builds (made by run.ps1) instead of using the committed plans/.
#>
[CmdletBinding()]
param(
    [switch]$Regenerate
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$plans = Join-Path $root 'plans'

if ($Regenerate) {
    foreach ($version in '16.2.0', '16.3.0') {
        dotnet (Join-Path $root "out/$version/AmRepro.dll") plan (Join-Path $plans "plan-$version.txt") | Out-Null
        if ($LASTEXITCODE) {
            throw "Dumping the $version plan failed. Run run.ps1 first to build out/$version."
        }
    }
}

$old = Get-Content (Join-Path $plans 'plan-16.2.0.txt')
$new = Get-Content (Join-Path $plans 'plan-16.3.0.txt')
$groups = Compare-Object $old $new | Group-Object SideIndicator
foreach ($group in $groups) {
    $side = if ($group.Name -eq '<=') { '16.2.0 only' } else { '16.3.0 only' }
    '{0}: {1} differing lines' -f $side, $group.Count
}

'Distinct line shapes only in 16.2.0:'
($groups | Where-Object Name -EQ '<=').Group.InputObject | ForEach-Object { $_.Trim() } | Sort-Object -Unique
'Distinct line shapes only in 16.3.0:'
($groups | Where-Object Name -EQ '=>').Group.InputObject | ForEach-Object { $_.Trim() } | Sort-Object -Unique

# Remove the filter from the 16.3.0 text; the plans must then be identical.
$filtered = '.Catch (System.Exception $ex) .If (!($ex .Is System.InsufficientExecutionStackException)) {'
$unfiltered = '.Catch (System.Exception $ex) {'
$oldBody = $old | Where-Object { $_ -notmatch '^#####' }
$newBody = $new | Where-Object { $_ -notmatch '^#####' } | ForEach-Object { $_.Replace($filtered, $unfiltered) }
"After removing the filter from the 16.3.0 text (ignoring '#####' header lines), plans identical: " + (-not (Compare-Object $oldBody $newBody))
