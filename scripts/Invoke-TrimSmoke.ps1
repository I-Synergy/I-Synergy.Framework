#Requires -Version 7.0
<#
.SYNOPSIS
    Publishes the trim smoke apps of UI.WinUI and UI.Maui fully trimmed, proves the output is trimmed, fails on
    ILLink warnings from our own code, runs the apps and checks their results. Windows only.

.DESCRIPTION
    For each head the script runs these steps and records every result in .ai/tmp/trim-smoke/<head>/<stamp>/:

      1. Trimmed publish: Release, the app project sets TrimMode=full and PublishTrimmed=true. The publish gets a
         fresh IntermediateLinkDir, so the linker always runs and its output stays available for step 3.
      2. Warnings: every "warning ILxxxx" line of the publish log is attributed. A warning is OURS when its origin
         (the member it is reported against) starts with "ISynergy.", or its source file lies under this repository,
         or it cannot be attributed at all. Other warnings (third-party, BCL, WinUI / Windows App SDK, MAUI) are
         counted and listed but do not fail. The MSBuild "[project.csproj::TargetFramework=...]" suffix names the
         project that ran the trimmer, not the origin of the warning, so it is ignored.
      3. Trimmed proof: the linker output must exist, and the published System.Private.CoreLib.dll must be the same
         size as the linker's copy. A publish that copied untrimmed assemblies (a mixed or stale build) fails here.
      4. Run: the app is started -Launches times, one after another, each with --timeout-seconds and its own --result
         file (result-<run>-<nnn>.txt). Every launch must pass: exit code 0 (1 = a scenario failed or the run ended
         early, 2 = no result before the app timeout), a result file that says "Run: trimmed", contains
         "Summary: n/n passed" with n > 0, and "RESULT: PASS". A missing result file fails. A launch that has to be
         killed ends the series, which then fails.
      5. Control (unless -SkipControl): the same app published with PublishTrimmed=false into its own folder and run
         the same number of times. It must say "Run: untrimmed" and its System.Private.CoreLib.dll must be larger than
         the trimmed one.

    Files this script deletes: only the two build caches of the smoke app that a publish with a different trim
    setting would otherwise reuse (*.deps.json and *.genpublishdeps.cache under obj/<Configuration>/<TFM>). That is
    the workaround the smoke app readme documents. Everything else the script writes goes under the output root
    (default .ai/tmp/trim-smoke).

    Not covered: Android, iOS and Mac Catalyst (run by the user on a Mac; see the smoke app readme).

.PARAMETER Head
    WinUI, Maui, or both (default).

.PARAMETER SkipControl
    Do not publish and run the untrimmed control.

.PARAMETER TimeoutSeconds
    Passed to the app as --timeout-seconds. The script waits TimeoutSeconds + 60 seconds for the process and kills it
    (only the process it started) when that is exceeded.

.PARAMETER Launches
    How many times each published app is started (trimmed, control and AOT runs). Default 10: a start-up race that
    fails one launch in three would pass all ten less than 2% of the time. Any launch without a passing result fails
    the head.

.PARAMETER OutputRoot
    Output folder. Default: <repository>/.ai/tmp/trim-smoke.

.PARAMETER Aot
    Native AOT mode instead of the trimmed mode. Copies the working tree (tracked and untracked files, not ignored ones)
    into a NEW folder under <output root>\aot\<Head>\<stamp>\tree, publishes the smoke app there with PublishAot (scratch
    props file, smoke app only), attributes its ILC warnings with the same rules as the trimmed mode, proves the output
    is a Native AOT output (executable present, no managed CoreLib or app DLL), and runs it -Launches times (every result
    must say "Run: aot" and pass).
    It deletes nothing and refuses to reuse an existing folder. -SkipControl does not apply: there is no AOT control.

.PARAMETER AssessLog
    Only attributes the ILLink warnings of an existing publish log and exits with the warning gate result.

.PARAMETER SelfTest
    Only checks the warning attribution, the run verdict and the trimmed-output proof against sample input. Exits 1
    if an expectation fails. No publish, no process is started.

.EXAMPLE
    pwsh -NoProfile -File scripts/Invoke-TrimSmoke.ps1

.EXAMPLE
    pwsh -NoProfile -File scripts/Invoke-TrimSmoke.ps1 -SelfTest

.EXAMPLE
    pwsh -NoProfile -File scripts/Invoke-TrimSmoke.ps1 -AssessLog .ai/tmp/trim-smoke/sample.log

.OUTPUTS
    Exit code 0 when every selected head passes, 1 otherwise.
#>
[CmdletBinding()]
param(
    [ValidateSet('WinUI', 'Maui')]
    [string[]] $Head = @('WinUI', 'Maui'),

    [switch] $SkipControl,

    [ValidateRange(5, 3600)]
    [int] $TimeoutSeconds = 120,

    [ValidateRange(1, 100)]
    [int] $Launches = 10,

    [string] $OutputRoot,

    [string] $AssessLog,

    [switch] $SelfTest,

    # Native AOT mode: copies the working tree into a new folder, publishes the smoke app with PublishAot there,
    # attributes its ILC warnings, proves the output is a Native AOT output, and runs it. Deletes nothing.
    [switch] $Aot
)

$ErrorActionPreference = 'Stop'

# Builds: never node reuse on this machine (see AGENTS.md, Environment).
$env:MSBUILDDISABLENODEREUSE = '1'

$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $OutputRoot) { $OutputRoot = Join-Path $repoRoot '.ai/tmp/trim-smoke' }
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)

$configuration = 'Release'
$tfm = 'net11.0-windows10.0.26100.0'

# Smoke app project per head. Both are Windows-only here; the Apple and Android heads are not built by this script.
$projects = @{
    WinUI = 'tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests/ISynergy.Framework.UI.WinUI.TrimSmokeTests.csproj'
    Maui  = 'tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj'
}

# Console output. Every Write-Host of this script is in one of these Show- helpers, so the functions that return data
# never print into their own pipeline output.

function Show-Line {
    param([string] $Text)
    Write-Host $Text
}

function Show-Step {
    param([string] $Text)
    Write-Host "  $Text"
}

function Show-Expectation {
    param([bool] $Condition, [string] $Label)
    Write-Host ("  {0} {1}" -f $(if ($Condition) { 'ok  ' } else { 'FAIL' }), $Label)
}

function Show-PublishCommand {
    param([string[]] $Arguments)
    Write-Host "    dotnet $($Arguments -join ' ')"
}

function Show-LaunchLine {
    param([string] $Label, [int] $Launch, [int] $Launches, [object] $Run, [object] $Verdict)
    Write-Host "    $Label launch $Launch of ${Launches}: exit $(if ($Run.TimedOut) { 'killed' } else { $Run.ExitCode }); $($Verdict.Passed)/$($Verdict.Total) passed; $(if ($Verdict.Pass) { 'PASS' } else { 'FAIL' })"
}

function Get-IlLinkFindings {
    <#
    Attributes every "warning ILxxxx" line. Duplicates (the same text) are counted once.
    #>
    param([string[]] $Lines, [string] $RepositoryRoot)

    $seen = @{}
    $findings = [System.Collections.Generic.List[object]]::new()
    foreach ($raw in $Lines) {
        $warningMatch = [regex]::Match($raw, 'warning (IL\d{4}): ')
        if (-not $warningMatch.Success) { continue }

        # Strip the MSBuild project suffix, e.g. " [d:\...\X.csproj::TargetFramework=net11.0-...]".
        $text = $raw.Trim() -replace '\s\[[^\[\]]*\.(?:csproj|fsproj|vbproj|props|targets)(?:::[^\]]*)?\]$', ''
        if ($seen.ContainsKey($text)) { continue }
        $seen[$text] = $true

        $code = $warningMatch.Groups[1].Value
        $prefix = $text.Substring(0, $warningMatch.Index)
        $message = $text.Substring($warningMatch.Index + $warningMatch.Length)

        $file = ''
        $fileMatch = [regex]::Match($prefix, '^(.+?)\(\d+,\d+\): ')
        if ($fileMatch.Success) { $file = $fileMatch.Groups[1].Value }

        $origin = ''
        $colon = $message.IndexOf(': ')
        if ($colon -gt 0) { $origin = $message.Substring(0, $colon) }

        $reason = 'other'
        if ($origin -like 'ISynergy.*') { $reason = 'origin' }
        elseif ($file -and $file.StartsWith($RepositoryRoot, [StringComparison]::OrdinalIgnoreCase)) { $reason = 'file' }
        elseif (-not $origin -and -not $file) { $reason = 'unattributed' }

        $findings.Add([pscustomobject]@{
            Code   = $code
            Ours   = $reason -ne 'other'
            Reason = $reason
            Origin = $origin
            File   = $file
            Text   = $text
        })
    }

    return , $findings.ToArray()
}

function Get-IlLinkGate {
    param([object[]] $Findings)

    $own = @($Findings | Where-Object { $_.Ours })
    [pscustomobject]@{
        Total  = $Findings.Count
        Own    = $own.Count
        Other  = $Findings.Count - $own.Count
        Pass   = ($own.Count -eq 0)
        Owned  = $own
    }
}

function Get-ExitCodeReasons {
    <#
    The reasons a process exit fails a run. Empty for exit code 0 of a process that was not killed.
    #>
    param([AllowNull()][Nullable[int]] $ExitCode, [bool] $TimedOut)

    if ($TimedOut) { return , @('process did not exit within the wait limit (killed by the script)') }
    if ($ExitCode -eq 2) { return , @('exit code 2: no result before the app timeout') }
    if ($ExitCode -eq 1) { return , @('exit code 1: a scenario failed or the run ended early') }
    if ($ExitCode -ne 0) { return , @("unexpected exit code $ExitCode") }
    return , @()
}

function Get-ScenarioSummaryVerdict {
    <#
    Reads the "Summary: n/n passed" line of a result file text. Passed and Total are 0 when there is no such line.
    #>
    param([string] $ResultText)

    $summaryMatch = [regex]::Match($ResultText, '(?m)^Summary: (\d+)/(\d+) passed')
    if (-not $summaryMatch.Success) {
        return [pscustomobject]@{ Passed = 0; Total = 0; Reasons = @('result has no Summary line') }
    }

    $passed = [int] $summaryMatch.Groups[1].Value
    $total = [int] $summaryMatch.Groups[2].Value
    $reasons = [System.Collections.Generic.List[string]]::new()
    if ($total -eq 0) { $reasons.Add('no scenario ran (Summary 0/0)') }
    elseif ($passed -ne $total) { $reasons.Add("$passed of $total scenarios passed") }

    [pscustomobject]@{ Passed = $passed; Total = $total; Reasons = $reasons.ToArray() }
}

function Get-ResultFileVerdict {
    <#
    Checks the text of one result file: the run kind, the scenario summary and the RESULT line. A missing or empty
    text is one reason, with no kind and no counts.
    #>
    param([AllowNull()][string] $ResultText, [string] $ExpectedKind)

    if ([string]::IsNullOrWhiteSpace($ResultText)) {
        return [pscustomobject]@{ Kind = $null; Passed = 0; Total = 0; Reasons = @('result file missing or empty') }
    }

    $reasons = [System.Collections.Generic.List[string]]::new()
    $kind = $null
    $kindMatch = [regex]::Match($ResultText, '(?m)^Run: (\S+)')
    if ($kindMatch.Success) { $kind = $kindMatch.Groups[1].Value }
    if ($kind -ne $ExpectedKind) { $reasons.Add("result says 'Run: $kind', expected '$ExpectedKind' (stale or mixed build)") }

    $summary = Get-ScenarioSummaryVerdict -ResultText $ResultText
    foreach ($reason in $summary.Reasons) { $reasons.Add($reason) }

    if ($ResultText -notmatch '(?m)^RESULT: PASS\s*$') { $reasons.Add('result line is not RESULT: PASS') }

    [pscustomobject]@{ Kind = $kind; Passed = $summary.Passed; Total = $summary.Total; Reasons = $reasons.ToArray() }
}

function Get-SmokeVerdict {
    <#
    Decides pass or fail of one app run from its exit code, the timeout flag and the result file text.
    #>
    param([AllowNull()][Nullable[int]] $ExitCode, [bool] $TimedOut, [AllowNull()][string] $ResultText, [string] $ExpectedKind)

    $reasons = [System.Collections.Generic.List[string]]::new()
    foreach ($reason in (Get-ExitCodeReasons -ExitCode $ExitCode -TimedOut $TimedOut)) { $reasons.Add($reason) }
    $file = Get-ResultFileVerdict -ResultText $ResultText -ExpectedKind $ExpectedKind
    foreach ($reason in $file.Reasons) { $reasons.Add($reason) }

    [pscustomobject]@{
        Pass     = ($reasons.Count -eq 0)
        Kind     = $file.Kind
        Passed   = $file.Passed
        Total    = $file.Total
        Reasons  = $reasons.ToArray()
    }
}

function Get-SeriesVerdict {
    <#
    Decides pass or fail of a series of launches: every requested launch must have run and passed. Passed and Total
    are the scenario counts of the first failing launch, or of the last launch when none failed.
    #>
    param([AllowEmptyCollection()][object[]] $Verdicts, [int] $Requested)

    $reasons = [System.Collections.Generic.List[string]]::new()
    $good = 0
    $shown = $null
    $firstFailure = $null
    $number = 0
    foreach ($verdict in $Verdicts) {
        $number++
        $shown = $verdict
        if ($verdict.Pass) { $good++; continue }
        if (-not $firstFailure) { $firstFailure = $verdict }
        foreach ($reason in $verdict.Reasons) { $reasons.Add("launch $number of ${Requested}: $reason") }
    }
    if ($Requested -lt 1) { $reasons.Add('no launch was requested') }
    if ($Verdicts.Count -lt $Requested) { $reasons.Add("only $($Verdicts.Count) of $Requested launches ran") }
    if ($firstFailure) { $shown = $firstFailure }

    [pscustomobject]@{
        Pass     = ($reasons.Count -eq 0 -and $good -eq $Requested)
        Launches = $Requested
        Good     = $good
        Passed   = if ($shown) { $shown.Passed } else { 0 }
        Total    = if ($shown) { $shown.Total } else { 0 }
        Reasons  = $reasons.ToArray()
    }
}

function Test-LinkedOutput {
    <#
    Proves that the publish copied the linker's output, not untrimmed assemblies: the published CoreLib must be
    the same size as the linked CoreLib.
    #>
    param([string] $LinkDirectory, [string] $PublishDirectory)

    $reasons = [System.Collections.Generic.List[string]]::new()
    $linked = Join-Path $LinkDirectory 'System.Private.CoreLib.dll'
    $published = Join-Path $PublishDirectory 'System.Private.CoreLib.dll'
    $publishedBytes = 0L
    if (-not (Test-Path -LiteralPath $linked)) {
        $reasons.Add("linker output missing ($linked): the linker did not run")
    }
    elseif (-not (Test-Path -LiteralPath $published)) {
        $reasons.Add('published System.Private.CoreLib.dll is missing')
    }
    else {
        $linkedBytes = (Get-Item -LiteralPath $linked).Length
        $publishedBytes = (Get-Item -LiteralPath $published).Length
        if ($linkedBytes -ne $publishedBytes) {
            $reasons.Add("published CoreLib ($publishedBytes bytes) is not the linker output ($linkedBytes bytes): mixed or stale build")
        }
    }

    [pscustomobject]@{ Reasons = $reasons.ToArray(); CoreLibBytes = $publishedBytes }
}

function Remove-StaleSmokeBuildCaches {
    <#
    Deletes only the smoke app's *.deps.json and *.genpublishdeps.cache under obj/<Configuration>/<TFM>. A publish
    with the other trim setting reuses them and fails on System.Runtime (smoke app readme).
    #>
    param([string] $ProjectDirectory)

    $obj = Join-Path $ProjectDirectory "obj/$configuration/$tfm"
    if (-not (Test-Path -LiteralPath $obj)) { return , @() }

    $stale = @(Get-ChildItem -LiteralPath $obj -Recurse -File |
        Where-Object { $_.Name -like '*.deps.json' -or $_.Name -like '*.genpublishdeps.cache' })
    foreach ($file in $stale) { Remove-Item -LiteralPath $file.FullName }
    return , @($stale | ForEach-Object { $_.FullName })
}

function Invoke-Publish {
    param([string] $ProjectPath, [string] $OutputDirectory, [string] $LogPath, [string[]] $ExtraArguments = @())

    # Plain `dotnet publish` prefix on purpose: the permission rule matches it. Everything else is switches.
    $arguments = @('publish', $ProjectPath, '-c', $configuration, '-f', $tfm, '-o', $OutputDirectory,
        '-nodeReuse:false', '-maxcpucount:1') + $ExtraArguments
    Show-PublishCommand -Arguments $arguments
    & dotnet @arguments *>&1 | ForEach-Object { "$_" } | Set-Content -LiteralPath $LogPath -Encoding utf8
    return $LASTEXITCODE
}

function Invoke-SmokeApp {
    param([string] $Directory, [string] $AssemblyName, [string] $ResultPath, [string] $RunLogPath)

    $exe = Join-Path $Directory "$AssemblyName.exe"
    if (-not (Test-Path -LiteralPath $exe)) {
        return [pscustomobject]@{ Found = $false; ExitCode = $null; TimedOut = $false; Exe = $exe }
    }

    $process = Start-Process -FilePath $exe -WorkingDirectory $Directory -PassThru `
        -ArgumentList @('--result', $ResultPath, '--timeout-seconds', "$TimeoutSeconds") `
        -RedirectStandardOutput $RunLogPath -RedirectStandardError "$RunLogPath.err"

    if (-not $process.WaitForExit(($TimeoutSeconds + 60) * 1000)) {
        # Only the process started above is stopped.
        $process.Kill($true)
        $null = $process.WaitForExit(10000)
        return [pscustomobject]@{ Found = $true; ExitCode = $null; TimedOut = $true; Exe = $exe }
    }

    [pscustomobject]@{ Found = $true; ExitCode = [int] $process.ExitCode; TimedOut = $false; Exe = $exe }
}

function Invoke-SmokeSeries {
    <#
    Starts the app -Launches times, one after another, each with its own result file and run log in $Folder. Returns
    the series verdict, and the exit code, timeout flag and result file of the first failing launch (or of the last
    launch). A killed launch ends the series.
    #>
    param([string] $Directory, [string] $AssemblyName, [string] $Folder, [string] $Label, [string] $ExpectedKind)

    $verdicts = [System.Collections.Generic.List[object]]::new()
    $shown = $null
    $failureShown = $false
    for ($launch = 1; $launch -le $Launches; $launch++) {
        $suffix = '{0}-{1:d3}' -f $Label, $launch
        $resultPath = Join-Path $Folder "result-$suffix.txt"
        # An earlier result must never count for this launch.
        if (Test-Path -LiteralPath $resultPath) { throw "Result file already exists; refusing to reuse it: $resultPath" }

        $run = Invoke-SmokeApp -Directory $Directory -AssemblyName $AssemblyName -ResultPath $resultPath `
            -RunLogPath (Join-Path $Folder "run-$suffix.log")
        if (-not $run.Found) {
            $shown = [pscustomobject]@{ Found = $false; Exe = $run.Exe; ExitCode = $null; TimedOut = $false; Result = $resultPath }
            break
        }

        $resultText = if (Test-Path -LiteralPath $resultPath) { Get-Content -LiteralPath $resultPath -Raw } else { $null }
        $verdict = Get-SmokeVerdict -ExitCode $run.ExitCode -TimedOut $run.TimedOut -ResultText $resultText -ExpectedKind $ExpectedKind
        $verdicts.Add($verdict)
        if (-not $failureShown) {
            $shown = [pscustomobject]@{ Found = $true; Exe = $run.Exe; ExitCode = $run.ExitCode; TimedOut = $run.TimedOut; Result = $resultPath }
            $failureShown = -not $verdict.Pass
        }
        Show-LaunchLine -Label $Label -Launch $launch -Launches $Launches -Run $run -Verdict $verdict
        if ($run.TimedOut) { break }
    }

    [pscustomobject]@{
        Found    = $shown.Found
        Exe      = $shown.Exe
        ExitCode = $shown.ExitCode
        TimedOut = $shown.TimedOut
        Result   = $shown.Result
        Verdict  = (Get-SeriesVerdict -Verdicts $verdicts.ToArray() -Requested $Launches)
    }
}

function Invoke-SeriesStep {
    <#
    Runs the launch series of one published output and records the result in $Section (the summary section of the
    output): exit code, timeout flag, verdict and result file. Each verdict reason becomes a failure named after
    $Prefix. Returns the series result; the caller prints the line of its own output.
    #>
    param([string] $Directory, [string] $AssemblyName, [string] $Folder, [string] $Label, [string] $ExpectedKind,
        [string] $Prefix, [System.Collections.IDictionary] $Section, [System.Collections.Generic.List[string]] $Failures)

    $run = Invoke-SmokeSeries -Directory $Directory -AssemblyName $AssemblyName -Folder $Folder -Label $Label -ExpectedKind $ExpectedKind
    if (-not $run.Found) { $Failures.Add("$Prefix app not found: $($run.Exe)") }
    foreach ($reason in $run.Verdict.Reasons) { $Failures.Add("$Prefix run: $reason") }
    $Section['ExitCode'] = $run.ExitCode
    $Section['TimedOut'] = $run.TimedOut
    $Section['Verdict'] = $run.Verdict
    $Section['Result'] = $run.Result
    return $run
}

function Invoke-WarningStep {
    <#
    Attributes the warnings of one publish log, writes the report file, shows the count and records every own warning
    as a failure. $Tool names the warning family in the output: ILLink (trimmed publish) or ILC (Native AOT publish).
    Returns the Warnings section of the summary.
    #>
    param([string] $Tool, [string] $LogPath, [string] $ReportPath, [System.Collections.Generic.List[string]] $Failures)

    $findings = Get-IlLinkFindings -Lines (Get-Content -LiteralPath $LogPath) -RepositoryRoot $repoRoot
    $gate = Get-IlLinkGate -Findings $findings
    $findings | ForEach-Object { "[{0}] {1}" -f $(if ($_.Ours) { "OURS ($($_.Reason))" } else { 'other' }), $_.Text } |
        Set-Content -LiteralPath $ReportPath -Encoding utf8
    Show-Step "$Tool warnings: $($gate.Total) unique; ours $($gate.Own); other $($gate.Other) (listed in $ReportPath)"
    foreach ($own in $gate.Owned) { $Failures.Add("own $Tool warning ($($own.Reason)): $($own.Text)") }
    return [ordered]@{ Total = $gate.Total; Own = $gate.Own; Other = $gate.Other; File = $ReportPath }
}

function New-HeadContext {
    <#
    Names and paths of one trimmed head: its smoke project, the assembly name and the run folder under the output root.
    #>
    param([string] $Name, [string] $RunStamp)

    $projectPath = Join-Path $repoRoot $projects[$Name]
    [pscustomobject]@{
        Name             = $Name
        ProjectPath      = $projectPath
        ProjectDirectory = Split-Path -Parent $projectPath
        AssemblyName     = [IO.Path]::GetFileNameWithoutExtension($projectPath)
        Folder           = Join-Path $OutputRoot "$Name\$RunStamp"
    }
}

function Invoke-ControlStep {
    <#
    Step 5 of a trimmed head: the untrimmed control, published with PublishTrimmed=false into its own folder and run the
    same number of times. Returns the Control section of the summary.
    #>
    param([pscustomobject] $Head, [long] $TrimmedCoreLibBytes, [System.Collections.Generic.List[string]] $Failures)

    $controlPublish = Join-Path $Head.Folder 'control'
    $controlLog = Join-Path $Head.Folder 'publish-control.log'
    $stale = Remove-StaleSmokeBuildCaches -ProjectDirectory $Head.ProjectDirectory
    Show-Step "control publish, PublishTrimmed=false (removed $($stale.Count) stale build cache file(s))"
    $controlExit = Invoke-Publish -ProjectPath $Head.ProjectPath -OutputDirectory $controlPublish -LogPath $controlLog `
        -ExtraArguments @('-p:PublishTrimmed=false')
    $control = [ordered]@{ PublishExit = $controlExit; PublishLog = $controlLog }
    if ($controlExit -ne 0) {
        $Failures.Add("control publish failed with exit code $controlExit (see $controlLog)")
        return $control
    }

    $controlCoreLib = Join-Path $controlPublish 'System.Private.CoreLib.dll'
    $controlBytes = if (Test-Path -LiteralPath $controlCoreLib) { (Get-Item -LiteralPath $controlCoreLib).Length } else { 0 }
    if ($controlBytes -le $TrimmedCoreLibBytes) {
        $Failures.Add("control CoreLib ($controlBytes bytes) is not larger than the trimmed one ($TrimmedCoreLibBytes bytes): the trimmed publish was not trimmed")
    }
    $control['CoreLibBytes'] = $controlBytes

    $controlRun = Invoke-SeriesStep -Directory $controlPublish -AssemblyName $Head.AssemblyName -Folder $Head.Folder `
        -Label 'control' -ExpectedKind 'untrimmed' -Prefix 'control' -Section $control -Failures $Failures
    Show-Step "control run: $($controlRun.Verdict.Good)/$($controlRun.Verdict.Launches) launches passed; CoreLib $controlBytes bytes; $(if ($controlRun.Verdict.Pass) { 'PASS' } else { 'FAIL' })"
    return $control
}

function Invoke-Head {
    param([string] $Name, [string] $RunStamp)

    $head = New-HeadContext -Name $Name -RunStamp $RunStamp
    New-Item -ItemType Directory -Force -Path $head.Folder | Out-Null

    $failures = [System.Collections.Generic.List[string]]::new()
    $summary = [ordered]@{
        Head = $Name; Folder = $head.Folder; Warnings = $null; Trimmed = $null; Control = $null; Failures = $failures
    }

    Show-Line "== $Name ($tfm, win-x64, $configuration)"

    # 1. Trimmed publish. The fresh IntermediateLinkDir forces the linker to run and keeps its output for step 3.
    $trimmedPublish = Join-Path $head.Folder 'trimmed'
    $linkDirectory = Join-Path $head.Folder 'linked'
    $trimmedLog = Join-Path $head.Folder 'publish-trimmed.log'
    $stale = Remove-StaleSmokeBuildCaches -ProjectDirectory $head.ProjectDirectory
    Show-Step "trimmed publish (removed $($stale.Count) stale build cache file(s))"
    $exit = Invoke-Publish -ProjectPath $head.ProjectPath -OutputDirectory $trimmedPublish -LogPath $trimmedLog `
        -ExtraArguments @("-p:IntermediateLinkDir=$linkDirectory\")
    $summary.Trimmed = [ordered]@{ PublishExit = $exit; PublishLog = $trimmedLog }
    if ($exit -ne 0) {
        $failures.Add("trimmed publish failed with exit code $exit (see $trimmedLog)")
        return [pscustomobject]$summary
    }

    # 2. Warnings from the trimmed publish.
    $summary.Warnings = Invoke-WarningStep -Tool 'ILLink' -LogPath $trimmedLog `
        -ReportPath (Join-Path $head.Folder 'ilink-warnings.txt') -Failures $failures

    # 3. The output is the linker's output.
    $proof = Test-LinkedOutput -LinkDirectory $linkDirectory -PublishDirectory $trimmedPublish
    foreach ($reason in $proof.Reasons) { $failures.Add("trimmed proof: $reason") }
    $trimmedCoreLibBytes = $proof.CoreLibBytes
    Show-Step "trimmed CoreLib: $trimmedCoreLibBytes bytes"

    # 4. Run the trimmed app, repeatedly: a single passing launch does not show that it starts reliably.
    $run = Invoke-SeriesStep -Directory $trimmedPublish -AssemblyName $head.AssemblyName -Folder $head.Folder `
        -Label 'trimmed' -ExpectedKind 'trimmed' -Prefix 'trimmed' -Section $summary.Trimmed -Failures $failures
    Show-Step "trimmed run: $($run.Verdict.Good)/$($run.Verdict.Launches) launches passed; $(if ($run.Verdict.Pass) { 'PASS' } else { 'FAIL' })"

    # 5. Untrimmed control, its own output folder.
    if (-not $SkipControl -and $run.Found) {
        $summary.Control = Invoke-ControlStep -Head $head -TrimmedCoreLibBytes $trimmedCoreLibBytes -Failures $failures
    }

    return [pscustomobject]$summary
}

function Copy-WorkingTreeForAot {
    <#
    Copies the tracked and untracked (not ignored) files of the working tree into a NEW folder. The folder must not
    exist yet, and nothing is deleted. .ai/tmp and .git are skipped. Files staged for deletion are not in the working tree
    and are skipped.
    #>
    param([string] $Destination)

    if (Test-Path -LiteralPath $Destination) { throw "Destination already exists; refusing to reuse it: $Destination" }
    New-Item -ItemType Directory -Path $Destination | Out-Null

    $listing = @(& git -C $repoRoot ls-files -co --exclude-standard)
    if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed; cannot list the working tree' }

    $copied = 0
    foreach ($relative in $listing) {
        if ($relative -match '^\.ai/tmp/' -or $relative -match '^\.git/') { continue }
        $source = Join-Path $repoRoot $relative
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { continue }
        $target = Join-Path $Destination $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $source -Destination $target
        $copied++
    }
    return $copied
}

function Test-AotOutput {
    <#
    Proves a publish is a Native AOT output: the app executable is present, and neither the managed CoreLib nor the
    app assembly is in the folder (NativeAOT links them into the executable).
    #>
    param([string] $PublishDirectory, [string] $AssemblyName)

    $reasons = [System.Collections.Generic.List[string]]::new()
    if (-not (Test-Path -LiteralPath (Join-Path $PublishDirectory "$AssemblyName.exe"))) {
        $reasons.Add("$AssemblyName.exe is missing")
    }
    foreach ($managed in @('System.Private.CoreLib.dll', "$AssemblyName.dll")) {
        if (Test-Path -LiteralPath (Join-Path $PublishDirectory $managed)) {
            $reasons.Add("managed $managed is in the output: not a Native AOT publish")
        }
    }
    return , $reasons.ToArray()
}

function Invoke-AotHead {
    <#
    The AOT path of one head: copy, publish, attribute, prove, run. Every file goes into a new folder under
    <OutputRoot>\aot\<Head>\<stamp>. The copy is made by Copy-WorkingTreeForAot, so the repository is never touched.
    #>
    param([string] $Name, [string] $RunStamp)

    $projectPath = Join-Path $repoRoot $projects[$Name]
    $projectName = [IO.Path]::GetFileNameWithoutExtension($projectPath)
    $folder = Join-Path $OutputRoot "aot\$Name\$RunStamp"
    if (Test-Path -LiteralPath $folder) { throw "Output folder already exists; refusing to reuse it: $folder" }
    New-Item -ItemType Directory -Path $folder | Out-Null

    $failures = [System.Collections.Generic.List[string]]::new()
    $summary = [ordered]@{
        Head = $Name; Mode = 'Aot'; Folder = $folder; Warnings = $null; Aot = $null; Failures = $failures
    }

    Show-Line "== $Name AOT ($tfm, $configuration)"
    $tree = Join-Path $folder 'tree'
    $copied = Copy-WorkingTreeForAot -Destination $tree
    Show-Step "copied $copied file(s) to $tree"

    $treeProject = Join-Path $tree $projects[$Name]
    $propsPath = Join-Path $folder 'aot.props'
    @"
<Project>
  <!-- Scratch only, written by Invoke-TrimSmoke.ps1 -Aot. Native AOT for the smoke app only. -->
  <PropertyGroup Condition="'`$(MSBuildProjectName)' == '$projectName'">
    <PublishAot>true</PublishAot>
  </PropertyGroup>
</Project>
"@ | Set-Content -LiteralPath $propsPath -Encoding utf8

    # 1. Native AOT publish of the copy. WinUI needs its runtime identifier on the command line (its project sets none).
    $publishDirectory = Join-Path $folder 'publish'
    $publishLog = Join-Path $folder 'publish-aot.log'
    $extra = @("-p:CustomBeforeMicrosoftCommonProps=$propsPath")
    if ($Name -eq 'WinUI') { $extra = @('-r', 'win-x64') + $extra }
    $exit = Invoke-Publish -ProjectPath $treeProject -OutputDirectory $publishDirectory -LogPath $publishLog -ExtraArguments $extra
    $summary.Aot = [ordered]@{ PublishExit = $exit; PublishLog = $publishLog }
    if ($exit -ne 0) {
        $failures.Add("AOT publish failed with exit code $exit (see $publishLog)")
        return [pscustomobject]$summary
    }

    # 2. Warnings. Our own warnings fail the gate; the copy lies under the repository, so its file paths count as ours.
    $summary.Warnings = Invoke-WarningStep -Tool 'ILC' -LogPath $publishLog `
        -ReportPath (Join-Path $folder 'ilc-warnings.txt') -Failures $failures

    # 3. The output is a Native AOT output.
    foreach ($reason in (Test-AotOutput -PublishDirectory $publishDirectory -AssemblyName $projectName)) {
        $failures.Add("AOT proof: $reason")
    }

    # 4. Run, repeatedly. Every result must say "Run: aot" and pass.
    $run = Invoke-SeriesStep -Directory $publishDirectory -AssemblyName $projectName -Folder $folder `
        -Label 'aot' -ExpectedKind 'aot' -Prefix 'AOT' -Section $summary.Aot -Failures $failures
    Show-Step "AOT run: $($run.Verdict.Good)/$($run.Verdict.Launches) launches passed; $(if ($run.Verdict.Pass) { 'PASS' } else { 'FAIL' })"

    return [pscustomobject]$summary
}

function Invoke-SelfTest {
    <#
    Feeds the attribution, the verdict and the trimmed-output proof with known inputs. Returns the number of failed
    expectations; prints one line per expectation.
    #>
    $failed = [System.Collections.Generic.List[string]]::new()
    function Expect([bool] $Condition, [string] $Label) {
        Show-Expectation -Condition $Condition -Label $Label
        if (-not $Condition) { $failed.Add($Label) }
    }

    $csproj = "[$repoRoot\tests\ISynergy.Framework.UI.Maui.TrimSmokeTests\ISynergy.Framework.UI.Maui.TrimSmokeTests.csproj::TargetFramework=$tfm]"
    $sample = @(
        # Our own code, reported by the linker against an ISynergy member: must fail.
        "ILLink : Trim analysis warning IL2026: ISynergy.Framework.UI.Maui.Views.SampleView.Build(): Using member 'System.Reflection.Assembly.GetTypes()' which has 'RequiresUnreferencedCodeAttribute' can break functionality when trimming application code. $csproj",
        # Our own source file (analyzer), origin is not ours: attributed by the file, must fail.
        "$repoRoot\src\ISynergy.Framework.UI.Maui\Views\Foo.cs(12,5): warning IL2026: Microsoft.Maui.Foo.Bar(): Using member 'X' which has 'RequiresUnreferencedCodeAttribute'. $csproj",
        # MAUI's own warning (the known IL2070 in MauiItemsView.DragDrop): reported, not ours.
        "/_/src/Controls/src/Core/Handlers/Items2/Windows/MauiItemsView.DragDrop.cs(589,68): Trim analysis warning IL2070: Microsoft.Maui.Controls.Handlers.Items2.MauiItemsView.<>c.<TryMoveObservableCollection>b__113_0(Type): 'this' argument does not satisfy 'DynamicallyAccessedMemberTypes.PublicMethods'. $csproj",
        # Third-party warning: reported, not ours.
        "ILLink : Trim analysis warning IL2046: Syncfusion.UI.Xaml.Charts.LogarithmicAxis.GenerateVisibleLabels(): Base member 'Syncfusion.UI.Xaml.Charts.ChartAxis.GenerateVisibleLabels()' with 'RequiresUnreferencedCodeAttribute'. $csproj",
        # Same text twice: counted once.
        "ILLink : Trim analysis warning IL2046: Syncfusion.UI.Xaml.Charts.LogarithmicAxis.GenerateVisibleLabels(): Base member 'Syncfusion.UI.Xaml.Charts.ChartAxis.GenerateVisibleLabels()' with 'RequiresUnreferencedCodeAttribute'. $csproj",
        # Not a warning line at all.
        'Build succeeded.'
    )

    Show-Line 'Warning attribution:'
    $findings = Get-IlLinkFindings -Lines $sample -RepositoryRoot $repoRoot
    Expect ($findings.Count -eq 4) "4 unique warnings from 5 warning lines (got $($findings.Count))"
    Expect ($findings[0].Ours -and $findings[0].Reason -eq 'origin') 'own ILLink warning by origin is OURS'
    Expect ($findings[1].Ours -and $findings[1].Reason -eq 'file') 'own source-file warning is OURS'
    Expect (-not $findings[2].Ours) 'MAUI IL2070 (MauiItemsView.DragDrop) is reported, not OURS, despite the project suffix'
    Expect (-not $findings[3].Ours) 'third-party Syncfusion warning is reported, not OURS'
    $gate = Get-IlLinkGate -Findings $findings
    Expect ($gate.Pass -eq $false -and $gate.Own -eq 2) 'gate FAILS with two own warnings in the sample'

    $nonOwn = Get-IlLinkFindings -Lines @($sample[2], $sample[3]) -RepositoryRoot $repoRoot
    Expect ((Get-IlLinkGate -Findings $nonOwn).Pass) 'gate PASSES with only MAUI and third-party warnings'

    $unattributed = Get-IlLinkFindings -Lines @('ILLink : warning IL9999: something without an origin') -RepositoryRoot $repoRoot
    Expect ((Get-IlLinkGate -Findings $unattributed).Pass -eq $false) 'an unattributed warning counts as OURS (gate fails)'

    Show-Line 'Run verdict:'
    $pass = "Run: trimmed win`nPASS  a :: b`nSummary: 2/2 passed`nRESULT: PASS`n"
    Expect (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText $pass -ExpectedKind 'trimmed').Pass 'exit 0 + trimmed + all passed = PASS'
    Expect (-not (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText $pass.Replace('Run: trimmed', 'Run: untrimmed') -ExpectedKind 'trimmed').Pass) 'a run that says untrimmed when trimmed is expected FAILS (mixed build)'
    Expect (-not (Get-SmokeVerdict -ExitCode 2 -TimedOut $false -ResultText $pass -ExpectedKind 'trimmed').Pass) 'exit 2 (timeout) FAILS'
    Expect (-not (Get-SmokeVerdict -ExitCode 1 -TimedOut $false -ResultText $pass.Replace('Summary: 2/2', 'Summary: 1/2').Replace('PASS', 'FAIL') -ExpectedKind 'trimmed').Pass) 'exit 1 with a failed scenario FAILS'
    Expect (-not (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText $null -ExpectedKind 'trimmed').Pass) 'missing result file FAILS even with exit 0'
    Expect (-not (Get-SmokeVerdict -ExitCode $null -TimedOut $true -ResultText $pass -ExpectedKind 'trimmed').Pass) 'a killed (timed out) process FAILS'
    Expect (-not (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText "Run: trimmed`nSummary: 0/0 passed`nRESULT: PASS`n" -ExpectedKind 'trimmed').Pass) 'Summary 0/0 FAILS'
    Expect (-not (Get-SmokeVerdict -ExitCode 3 -TimedOut $false -ResultText $pass -ExpectedKind 'trimmed').Pass) 'an unexpected exit code FAILS'

    Show-Line 'Launch series verdict:'
    $good = Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText $pass -ExpectedKind 'trimmed'
    $early = Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText $null -ExpectedKind 'trimmed'
    $unfinished = Get-SmokeVerdict -ExitCode 1 -TimedOut $false -ResultText "Run: trimmed`nERROR: the run did not finish`nRESULT: FAIL`n" -ExpectedKind 'trimmed'
    $allGood = Get-SeriesVerdict -Verdicts @($good, $good, $good) -Requested 3
    Expect ($allGood.Pass -and $allGood.Good -eq 3) 'three passing launches of three PASS'
    $oneBad = Get-SeriesVerdict -Verdicts @($good, $early, $good) -Requested 3
    Expect (-not $oneBad.Pass -and $oneBad.Good -eq 2 -and $oneBad.Total -eq 0) 'one launch without a result among passing ones FAILS and is the one shown'
    Expect ($oneBad.Reasons[0] -like 'launch 2 of 3: *') 'the failing launch is named in the reasons'
    Expect (-not (Get-SeriesVerdict -Verdicts @($good, $good, $unfinished) -Requested 3).Pass) 'a last launch that ended early FAILS'
    Expect (-not (Get-SeriesVerdict -Verdicts @($good, $good) -Requested 3).Pass) 'fewer launches than requested FAILS'
    Expect (-not (Get-SeriesVerdict -Verdicts @() -Requested 3).Pass) 'no launch at all FAILS'

    # Every case writes into a new stamped folder. Nothing is deleted, so a self-test never touches earlier output.
    $root = Join-Path $OutputRoot "selftest\$(Get-Date -Format 'yyyyMMdd-HHmmss-fff')"
    New-Item -ItemType Directory -Path $root | Out-Null

    Show-Line 'Trimmed-output proof:'
    $link = Join-Path $root 'linked'
    $publish = Join-Path $root 'publish'
    $linkEmpty = Join-Path $root 'linked-empty'
    New-Item -ItemType Directory -Path $link, $publish, $linkEmpty | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $link 'System.Private.CoreLib.dll'), [byte[]] (1..10))
    [IO.File]::WriteAllBytes((Join-Path $publish 'System.Private.CoreLib.dll'), [byte[]] (1..10))
    Expect (-not (Test-LinkedOutput -LinkDirectory $link -PublishDirectory $publish).Reasons.Count) 'published copy equal to the linker output PASSES'
    $publishBig = Join-Path $root 'publish-big'
    New-Item -ItemType Directory -Path $publishBig | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $publishBig 'System.Private.CoreLib.dll'), [byte[]] (1..18))
    Expect ((Test-LinkedOutput -LinkDirectory $link -PublishDirectory $publishBig).Reasons.Count -eq 1) 'published copy different from the linker output (untrimmed copy) FAILS'
    Expect ((Test-LinkedOutput -LinkDirectory $linkEmpty -PublishDirectory $publish).Reasons.Count -eq 1) 'no linker output (linker did not run) FAILS'

    Show-Line 'Native AOT proof:'
    $aotGood = Join-Path $root 'aot-good'
    $aotManaged = Join-Path $root 'aot-managed'
    $aotNoExe = Join-Path $root 'aot-no-exe'
    New-Item -ItemType Directory -Path $aotGood, $aotManaged, $aotNoExe | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $aotGood 'Smoke.exe'), [byte[]] (1..10))
    [IO.File]::WriteAllBytes((Join-Path $aotManaged 'Smoke.exe'), [byte[]] (1..10))
    [IO.File]::WriteAllBytes((Join-Path $aotManaged 'System.Private.CoreLib.dll'), [byte[]] (1..10))
    [IO.File]::WriteAllBytes((Join-Path $aotNoExe 'Smoke.dll'), [byte[]] (1..10))
    Expect ((Test-AotOutput -PublishDirectory $aotGood -AssemblyName 'Smoke').Count -eq 0) 'an executable without managed CoreLib PASSES the AOT proof'
    Expect ((Test-AotOutput -PublishDirectory $aotManaged -AssemblyName 'Smoke').Count -eq 1) 'a managed CoreLib next to the executable FAILS the AOT proof'
    Expect ((Test-AotOutput -PublishDirectory $aotNoExe -AssemblyName 'Smoke').Count -eq 2) 'no executable and a managed app DLL FAIL the AOT proof'

    Show-Line 'AOT run verdict:'
    Expect (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText "Run: aot`nSummary: 2/2 passed`nRESULT: PASS`n" -ExpectedKind 'aot').Pass 'an aot run passes when aot is expected'
    Expect (-not (Get-SmokeVerdict -ExitCode 0 -TimedOut $false -ResultText "Run: trimmed`nSummary: 2/2 passed`nRESULT: PASS`n" -ExpectedKind 'aot').Pass) 'a trimmed run FAILS when aot is expected (mixed build)'

    Show-Line 'AOT warning attribution:'
    $aotSample = @(
        "ILC : warning IL3050: ISynergy.Framework.Core.Utilities.Foo.Bar(): Using method 'System.Enum.GetValues' which requires dynamic code",
        "ILC : warning IL2026: ISynergy.Framework.UI.WinUI.Views.Baz.<>c.<Run>b__1(): Using member 'X' which has RequiresUnreferencedCode",
        "$repoRoot\.ai\tmp\aot-x\tree\src\ISynergy.Framework.UI.Maui\Converters\Qux.cs(7,3): warning IL3050: Microsoft.Maui.Foo(): dynamic code",
        "/_/src/Controls/src/Core/Handlers/Items2/Windows/MauiItemsView.DragDrop.cs(589,68): warning IL2070: Microsoft.Maui.Controls.Handlers.Items2.MauiItemsView.<>c.<TryMove>b__113_0(Type): 'this' argument does not satisfy",
        "ILC : warning IL3050: Syncfusion.Foo.Bar(): dynamic code"
    )
    $aotFindings = Get-IlLinkFindings -Lines $aotSample -RepositoryRoot $repoRoot
    Expect ($aotFindings.Count -eq 5) 'five distinct ILC warnings are all counted (ILC prefix and file form)'
    Expect ($aotFindings[0].Ours -and $aotFindings[1].Ours) 'IL3050 and IL2026 from an ISynergy origin (also a lambda) are OURS'
    Expect ($aotFindings[2].Ours) 'a warning in a copy folder under the repository, with a foreign origin, is OURS by file'
    Expect (-not $aotFindings[3].Ours -and -not $aotFindings[4].Ours) 'MAUI and third-party ILC warnings are reported, not OURS'
    Expect ((Get-IlLinkGate -Findings $aotFindings).Own -eq 3) 'the gate counts exactly the three own warnings'

    Show-Line ''
    if ($failed.Count -eq 0) { Show-Line 'SELF-TEST PASSED' } else { Show-Line "SELF-TEST FAILED: $($failed.Count) expectation(s)" }
    return $failed.Count
}

# ---- entry point ------------------------------------------------------------------------------------------------------

if ($SelfTest) {
    $selfTestFailures = Invoke-SelfTest
    exit ([int] ($selfTestFailures -gt 0))
}

if ($AssessLog) {
    $logPath = [IO.Path]::GetFullPath($AssessLog)
    $findings = Get-IlLinkFindings -Lines (Get-Content -LiteralPath $logPath) -RepositoryRoot $repoRoot
    $gate = Get-IlLinkGate -Findings $findings
    Write-Host "ILLink warnings in ${logPath}: $($gate.Total) unique; ours $($gate.Own); other $($gate.Other)"
    foreach ($own in $gate.Owned) { Write-Host "  OWN [$($own.Reason)] $($own.Text)" }
    if ($gate.Pass) { Write-Host 'WARNING GATE: PASS'; exit 0 }
    Write-Host 'WARNING GATE: FAIL'
    exit 1
}

$runStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$results = foreach ($name in $Head) {
    if ($Aot) { Invoke-AotHead -Name $name -RunStamp $runStamp }
    else { Invoke-Head -Name $name -RunStamp $runStamp }
}

Write-Host ''
Write-Host '== Summary'
$overall = $true
foreach ($result in $results) {
    $headPass = $result.Failures.Count -eq 0
    if (-not $headPass) { $overall = $false }
    if ($result.Mode -eq 'Aot') {
        $aotRun = $result.Aot
        $aotLine = "{0,-7} AOT: publish {1}, ILC {2} unique (ours {3}, other {4}), launches {5}/{6} passed, run exit {7}, {8}/{9} scenarios; " -f `
            $result.Head, $aotRun.PublishExit, $result.Warnings.Total, $result.Warnings.Own, $result.Warnings.Other, `
            $aotRun.Verdict.Good, $aotRun.Verdict.Launches, `
            $(if ($aotRun.TimedOut) { 'killed' } else { $aotRun.ExitCode }), $aotRun.Verdict.Passed, $aotRun.Verdict.Total
        Write-Host ($aotLine + $(if ($headPass) { 'PASS' } else { 'FAIL' }))
        Write-Host "         folder: $($result.Folder)"
        foreach ($failure in $result.Failures) { Write-Host "         FAILURE: $failure" }
        continue
    }
    $trimmedRun = $result.Trimmed
    $line = "{0,-7} trimmed: publish {1}, ILLink {2} unique (ours {3}, other {4}), launches {5}/{6} passed, run exit {7}, {8}/{9} scenarios; " -f `
        $result.Head, $trimmedRun.PublishExit, $result.Warnings.Total, $result.Warnings.Own, $result.Warnings.Other, `
        $trimmedRun.Verdict.Good, $trimmedRun.Verdict.Launches, `
        $(if ($trimmedRun.TimedOut) { 'killed' } else { $trimmedRun.ExitCode }), $trimmedRun.Verdict.Passed, $trimmedRun.Verdict.Total
    if ($result.Control) {
        $line += "control: publish {0}, launches {1}/{2} passed, run exit {3}, {4}/{5} scenarios; " -f $result.Control.PublishExit, `
            $result.Control.Verdict.Good, $result.Control.Verdict.Launches, `
            $(if ($result.Control.TimedOut) { 'killed' } else { $result.Control.ExitCode }), $result.Control.Verdict.Passed, $result.Control.Verdict.Total
    }
    Write-Host ($line + $(if ($headPass) { 'PASS' } else { 'FAIL' }))
    Write-Host "         folder: $($result.Folder)"
    foreach ($failure in $result.Failures) { Write-Host "         FAILURE: $failure" }
}

if ($overall) { Write-Host 'TRIM SMOKE: PASS'; exit 0 }
Write-Host 'TRIM SMOKE: FAIL'
exit 1
