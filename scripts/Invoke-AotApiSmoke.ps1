#Requires -Version 7.0
<#
.SYNOPSIS
Smoke test for a published Sample.Api.Aot executable.

.DESCRIPTION
Starts the executable with Start-Process and keeps its process handle. Waits until /health answers, then calls every
endpoint of the sample and checks the status codes, the Location header of the created item, the JSON body shape,
a 404 case and a validation failure case. The process is stopped only through that handle, in a finally block.
Prints a PASS/FAIL line per check and a summary. Exit code 0 when every check passes, 1 otherwise.

.PARAMETER ExePath
Path to the published Sample.Api.Aot.exe.

.PARAMETER Port
Local TCP port on 127.0.0.1 that the app listens on. The app is started with --urls for this port.

.PARAMETER TimeoutSeconds
Seconds to wait for /health to answer before the run fails.

.EXAMPLE
pwsh -File scripts/Invoke-AotApiSmoke.ps1 -ExePath 'D:\Projects\I-Synergy\I-Synergy.Framework\.ai\tmp\aot-sample-api\run2-publish\Sample.Api.Aot.exe' -Port 5088
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ExePath,

    [ValidateRange(1, 65535)]
    [int] $Port = 5088,

    [ValidateRange(1, 300)]
    [int] $TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'

$results = [System.Collections.Generic.List[pscustomobject]]::new()
$process = $null
$healthy = $false
$baseUri = "http://127.0.0.1:$Port"

function Add-Check {
    param(
        [string] $Name,
        [bool] $Passed,
        [string] $Detail = ''
    )

    $results.Add([pscustomobject]@{ Name = $Name; Passed = $Passed; Detail = $Detail })
}

function Invoke-Api {
    param(
        [string] $Method,
        [string] $Uri,
        [string] $Body = $null
    )

    $parameters = @{
        Uri                = $Uri
        Method             = $Method
        SkipHttpErrorCheck = $true
        TimeoutSec         = 10
    }

    if ($null -ne $Body) {
        $parameters['Body'] = $Body
        $parameters['ContentType'] = 'application/json'
    }

    return Invoke-WebRequest @parameters
}

function Test-Integer {
    param($Value)

    return ($Value -is [int]) -or ($Value -is [long])
}

try {
    $exe = (Resolve-Path -LiteralPath $ExePath).Path
    $exeDirectory = Split-Path -Parent $exe

    $process = Start-Process -FilePath $exe `
        -ArgumentList @('--urls', $baseUri) `
        -WorkingDirectory $exeDirectory `
        -WindowStyle Hidden `
        -PassThru

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while (-not $healthy -and -not $process.HasExited -and (Get-Date) -lt $deadline) {
        try {
            $probe = Invoke-Api -Method 'GET' -Uri "$baseUri/health"
            $healthy = ($probe.StatusCode -eq 200)
        }
        catch {
            $healthy = $false
        }

        if (-not $healthy) {
            Start-Sleep -Milliseconds 250
        }
    }

    Add-Check -Name "GET /health answers 200 within $TimeoutSeconds s" -Passed $healthy `
        -Detail "process exited: $($process.HasExited)"

    if ($healthy) {
        # Liveness route.
        $alive = Invoke-Api -Method 'GET' -Uri "$baseUri/alive"
        Add-Check -Name 'GET /alive returns 200' -Passed ($alive.StatusCode -eq 200) `
            -Detail "status $($alive.StatusCode)"

        # Weather forecast: five items with date, temperatureC, temperatureF and summary.
        $forecastResponse = Invoke-Api -Method 'GET' -Uri "$baseUri/WeatherForecast"
        $forecast = @()
        if ($forecastResponse.StatusCode -eq 200) {
            $forecast = @($forecastResponse.Content | ConvertFrom-Json)
        }

        $validForecastItems = @($forecast | Where-Object {
                ($_.date -is [string]) -and ($_.date -match '^\d{4}-\d{2}-\d{2}$') -and
                (Test-Integer $_.temperatureC) -and (Test-Integer $_.temperatureF) -and
                ($_.summary -is [string])
            }).Count

        Add-Check -Name 'GET /WeatherForecast returns 200 with five items of the expected shape' `
            -Passed (($forecastResponse.StatusCode -eq 200) -and ($forecast.Count -eq 5) -and ($validForecastItems -eq 5)) `
            -Detail "status $($forecastResponse.StatusCode), items $($forecast.Count), valid $validForecastItems"

        # Create an item: 201, absolute Location that ends with the id of the body.
        $createResponse = Invoke-Api -Method 'POST' -Uri "$baseUri/items" `
            -Body '{"name":"Smoke item","quantity":3}'
        $location = @($createResponse.Headers['Location'])[0]
        $created = $null
        if ($createResponse.StatusCode -eq 201) {
            $created = $createResponse.Content | ConvertFrom-Json
        }

        Add-Check -Name 'POST /items returns 201' -Passed ($createResponse.StatusCode -eq 201) `
            -Detail "status $($createResponse.StatusCode)"

        $createdIdValid = $false
        if ($null -ne $created) {
            $parsedId = [guid]::Empty
            $createdIdValid = [guid]::TryParse([string] $created.id, [ref] $parsedId)
        }

        Add-Check -Name 'POST /items body has a GUID id, the name and the quantity' `
            -Passed ($createdIdValid -and ($created.name -eq 'Smoke item') -and ($created.quantity -eq 3)) `
            -Detail "id valid: $createdIdValid"

        $locationIsAbsolute = ($location -match '^https?://')
        $locationMatchesId = $false
        if ($locationIsAbsolute -and $createdIdValid) {
            $locationMatchesId = $location.EndsWith("/items/$($created.id)", [System.StringComparison]::OrdinalIgnoreCase)
        }

        Add-Check -Name 'POST /items Location is absolute and ends with the created id' `
            -Passed ($locationIsAbsolute -and $locationMatchesId) -Detail "Location: $location"

        # Read the created item back through the Location header.
        if ($locationIsAbsolute -and $createdIdValid) {
            $fetched = Invoke-Api -Method 'GET' -Uri $location
            $fetchedBody = $null
            if ($fetched.StatusCode -eq 200) {
                $fetchedBody = $fetched.Content | ConvertFrom-Json
            }

            Add-Check -Name 'GET the Location URI returns 200 with the same item' `
                -Passed (($fetched.StatusCode -eq 200) -and ($fetchedBody.id -eq $created.id) -and ($fetchedBody.name -eq 'Smoke item')) `
                -Detail "status $($fetched.StatusCode)"
        }
        else {
            Add-Check -Name 'GET the Location URI returns 200 with the same item' -Passed $false `
                -Detail 'skipped: the Location header was not absolute or the id was not valid'
        }

        # Unknown id: 404.
        $missingId = [guid]::NewGuid()
        $notFound = Invoke-Api -Method 'GET' -Uri "$baseUri/items/$missingId"
        Add-Check -Name 'GET /items/{unknown id} returns 404' -Passed ($notFound.StatusCode -eq 404) `
            -Detail "status $($notFound.StatusCode)"

        # Validation: empty name and quantity 0 fail Data Annotations; the response is a validation problem.
        $invalid = Invoke-Api -Method 'POST' -Uri "$baseUri/items" -Body '{"name":"","quantity":0}'
        $invalidKeys = @()
        if ($invalid.StatusCode -eq 400) {
            $problem = $invalid.Content | ConvertFrom-Json
            if ($null -ne $problem.errors) {
                $invalidKeys = @($problem.errors.PSObject.Properties.Name)
            }
        }

        $hasNameError = @($invalidKeys -match '^name$').Count -gt 0
        $hasQuantityError = @($invalidKeys -match '^quantity$').Count -gt 0
        Add-Check -Name 'POST /items with invalid values returns 400 with errors for name and quantity' `
            -Passed (($invalid.StatusCode -eq 400) -and $hasNameError -and $hasQuantityError) `
            -Detail "status $($invalid.StatusCode), error keys: $($invalidKeys -join ', ')"

        # Validation: a name longer than 100 characters fails the StringLength attribute.
        $tooLong = Invoke-Api -Method 'POST' -Uri "$baseUri/items" -Body ('{"name":"' + ('a' * 101) + '","quantity":1}')
        Add-Check -Name 'POST /items with a 101-character name returns 400' -Passed ($tooLong.StatusCode -eq 400) `
            -Detail "status $($tooLong.StatusCode)"
    }
}
catch {
    Add-Check -Name 'Script ran without an unexpected exception' -Passed $false -Detail $_.Exception.Message
}
finally {
    # Stop only the process started above, through its own handle.
    if ($null -ne $process) {
        try {
            if (-not $process.HasExited) {
                $process.Kill()
                [void] $process.WaitForExit(10000)
            }

            Add-Check -Name 'Started process stopped' -Passed $process.HasExited -Detail "process id $($process.Id)"
        }
        catch {
            Add-Check -Name 'Started process stopped' -Passed $false -Detail $_.Exception.Message
        }
    }
}

Write-Host ''
foreach ($result in $results) {
    $status = if ($result.Passed) { 'PASS' } else { 'FAIL' }
    $detail = if ($result.Detail) { " ($($result.Detail))" } else { '' }
    Write-Host ("{0}  {1}{2}" -f $status, $result.Name, $detail)
}

$passedCount = @($results | Where-Object { $_.Passed }).Count
$failedCount = $results.Count - $passedCount
$overall = if (($failedCount -eq 0) -and ($results.Count -gt 0)) { 'PASS' } else { 'FAIL' }

Write-Host ''
Write-Host "Summary: $overall - $passedCount passed, $failedCount failed"

if ($overall -eq 'PASS') {
    exit 0
}

exit 1
