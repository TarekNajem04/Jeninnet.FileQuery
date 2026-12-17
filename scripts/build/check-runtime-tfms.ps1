<#
.SYNOPSIS
    Verifies the shared RuntimeTargetFrameworks policy.

.DESCRIPTION
    Ensures Directory.Build.props defines the single RuntimeTargetFrameworks property and that
    no project hardcodes the current standard runtime set instead of using the property (or
    inheriting the global default sourced from it). Projects with fewer or extra frameworks
    (for example, netstandard2.0 for the Roslyn host) keep an explicit list and are allowed.

.EXAMPLE
    pwsh scripts/build/check-runtime-tfms.ps1
#>

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Find-RepositoryRoot {
    param(
        [Parameter(Mandatory)]
        [string]$StartPath
    )

    $current = (Get-Item -LiteralPath $StartPath).FullName

    while ($true) {
        $solutionFile = Get-ChildItem -Path $current -File -Filter "*.slnx" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($solutionFile) {
            return $current
        }

        $parent = [System.IO.Directory]::GetParent($current)
        if ($null -eq $parent) {
            throw "Unable to locate repository root. No solution file was found."
        }

        $current = $parent.FullName
    }
}

$root = Find-RepositoryRoot -StartPath $PSScriptRoot
$propsFile = Join-Path $root "Directory.Build.props"
$propsText = Get-Content -LiteralPath $propsFile -Raw

$match = [regex]::Match($propsText, '<RuntimeTargetFrameworks>([^<]+)</RuntimeTargetFrameworks>')
if (-not $match.Success) {
    throw "Directory.Build.props must define <RuntimeTargetFrameworks>."
}

$runtimeTfms = $match.Groups[1].Value.Trim()
if ([string]::IsNullOrWhiteSpace($runtimeTfms)) {
    throw "Directory.Build.props defines an empty <RuntimeTargetFrameworks>."
}

if ($propsText -notmatch [regex]::Escape('<TargetFrameworks>$(RuntimeTargetFrameworks)</TargetFrameworks>')) {
    throw "Directory.Build.props must source the global default from the property: <TargetFrameworks>`$(RuntimeTargetFrameworks)</TargetFrameworks>."
}

$literal = "<TargetFrameworks>$runtimeTfms</TargetFrameworks>"
$legacyLiteral = "<TargetFramework>$runtimeTfms</TargetFramework>"
$offenders = @()

foreach ($project in Get-ChildItem -Path $root -Recurse -Filter "*.csproj" -File) {
    if ($project.FullName -match '[\\/]obj[\\/]|[\\/]bin[\\/]') {
        continue
    }

    $text = Get-Content -LiteralPath $project.FullName -Raw
    if ($text.Contains($literal) -or $text.Contains($legacyLiteral)) {
        $offenders += $project.FullName.Replace($root + [System.IO.Path]::DirectorySeparatorChar, "")
    }
}

if ($offenders.Count -gt 0) {
    throw ("Projects hardcode the standard runtime set '$runtimeTfms'; use `$(RuntimeTargetFrameworks)` or inherit the global default:`n" + ($offenders -join "`n"))
}

Write-Host ("RuntimeTargetFrameworks OK: {0}" -f $runtimeTfms)
