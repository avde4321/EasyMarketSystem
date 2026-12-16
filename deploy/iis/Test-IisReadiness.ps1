[CmdletBinding()]
param()

# Read-only: does not change IIS, Windows services or credentials.
$ErrorActionPreference = 'Stop'
$checks = [System.Collections.Generic.List[object]]::new()
function Add-Check([string] $Name, [bool] $Passed, [string] $Detail) {
    $checks.Add([pscustomobject]@{ Check = $Name; Status = $(if ($Passed) { 'OK' } else { 'REVISAR' }); Detail = $Detail })
}

$appCmd = Join-Path $env:windir 'System32\inetsrv\appcmd.exe'
Add-Check 'IIS' (Test-Path -LiteralPath $appCmd) 'appcmd.exe'
if (Test-Path -LiteralPath $appCmd) {
    foreach ($pool in @('EasyMarketApiPool', 'EasyMarketCleinte')) {
        $state = & $appCmd list apppool "/name:$pool" '/text:state' 2>$null
        Add-Check "Pool $pool" ($LASTEXITCODE -eq 0 -and [bool]$state) 'Existencia del pool'
    }
    foreach ($site in @('EasyMarketApi', 'EasyMarketCleinte')) {
        $state = & $appCmd list site "/name:$site" '/text:state' 2>$null
        Add-Check "Sitio $site" ($LASTEXITCODE -eq 0 -and $state -eq 'Started') "Estado: $state"
    }
}
foreach ($path in @('C:\inetpub\EasyMarket\api', 'C:\inetpub\EasyMarket\cliente')) {
    Add-Check $path (Test-Path -LiteralPath $path -PathType Container) 'Directorio de publicación'
}
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$runtimes = if ($dotnet) { & $dotnet.Source --list-runtimes } else { @() }
Add-Check 'ASP.NET Core 10' ([bool]($runtimes -match '^Microsoft\.AspNetCore\.App 10\.')) 'Runtime requerido por el proyecto actual'
$services = @(Get-Service -Name 'actions.runner*' -ErrorAction SilentlyContinue)
Add-Check 'Runner EasyMarket-IIS' ([bool]($services | Where-Object { $_.Name -like '*EasyMarket-IIS' -and $_.Status -eq 'Running' })) 'Servicio Windows en ejecución'
$checks | Format-Table -AutoSize
if ($checks.Status -contains 'REVISAR') { exit 1 }
