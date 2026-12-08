# Contributing

C# follows the dotnet/runtime conventions in [`.editorconfig`](.editorconfig). [`Directory.Build.props`](Directory.Build.props)
makes style violations fail the build. Fix them with:

```powershell
dotnet format src/AmRepro/AmRepro.csproj
```

PowerShell scripts follow [`PSScriptAnalyzerSettings.psd1`](PSScriptAnalyzerSettings.psd1):

```powershell
Invoke-ScriptAnalyzer -Path . -Recurse -Settings .\PSScriptAnalyzerSettings.psd1
Invoke-Formatter -ScriptDefinition (Get-Content .\run.ps1 -Raw) -Settings .\PSScriptAnalyzerSettings.psd1
```

All text files use LF line endings ([`.gitattributes`](.gitattributes)).

Changes must not alter the measured counts (IL bytes, plan nodes, filters). Check with `.\run.ps1 -Runs 1` and
`.\scripts\diff-plans.ps1 -Regenerate`; the regenerated `plans/` must not change.
