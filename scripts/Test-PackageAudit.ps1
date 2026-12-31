#Requires -Version 7.0
<#
.SYNOPSIS
    Fails when a package in the solution, direct or transitive, has a published vulnerability.

.DESCRIPTION
    `dotnet list package --vulnerable` exits 0 even when it reports packages, so the JSON report is inspected and any
    finding or reported error fails the script.

    The solution must be restored first. The script never restores by itself (`--no-restore`): it reports the packages the
    build really uses, and ci.yml can run it next to the build without changing the files the build reads.

.EXAMPLE
    pwsh -NoProfile -File scripts/Test-PackageAudit.ps1
#>
[CmdletBinding()]
param(
    [string]$Solution = 'I-Synergy.Framework.slnx'
)

$ErrorActionPreference = 'Stop'

$json = dotnet list $Solution package --vulnerable --include-transitive --no-restore --format json | Out-String
if ($LASTEXITCODE -ne 0) { Write-Host $json; throw "Package audit failed with exit code $LASTEXITCODE" }
$report = $json | ConvertFrom-Json
if (@($report.projects).Count -eq 0) { throw 'Package audit returned no projects.' }

$errors = @($report.problems | Where-Object { $_.level -eq 'error' })
$findings = @(foreach ($project in $report.projects) {
    foreach ($framework in $project.frameworks) {
        foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
            foreach ($vulnerability in $package.vulnerabilities) {
                "$($package.id) $($package.resolvedVersion) ($($vulnerability.severity)) in $(Split-Path $project.path -Leaf) [$($framework.framework)]: $($vulnerability.advisoryurl)"
            }
        }
    }
})

$errors | ForEach-Object { Write-Host "::error::$($_.text)" }
$findings | Sort-Object -Unique | ForEach-Object { Write-Host "::error::$_" }
if ($errors.Count -gt 0 -or $findings.Count -gt 0) {
    throw "Package audit found $($findings.Count) vulnerable reference(s) and $($errors.Count) error(s)."
}
Write-Host "No vulnerable packages in $(@($report.projects).Count) project(s)."
