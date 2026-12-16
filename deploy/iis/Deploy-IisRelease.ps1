[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ReleaseRoot
)

$ErrorActionPreference = 'Stop'

$deploymentRoot = 'C:\inetpub\EasyMarket'
$apiPath = Join-Path $deploymentRoot 'api'
$clientPath = Join-Path $deploymentRoot 'client'
$apiPool = 'EasyMarketApiPool'
$clientPool = 'EasyMarketClientPool'
$apiHealthUrl = $env:EASYMARKET_API_HEALTH_URL
$clientHealthUrl = $env:EASYMARKET_CLIENT_HEALTH_URL
$appCmd = Join-Path $env:windir 'System32\inetsrv\appcmd.exe'

function Assert-RequiredHttpsUrl([string] $Url, [string] $Name) {
    $parsed = $null
    if ([string]::IsNullOrWhiteSpace($Url) -or
        -not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$parsed) -or
        $parsed.Scheme -ne 'https') {
        throw "Configure la variable de repositorio $Name con una URL HTTPS pública."
    }
}

function Invoke-AppPool([string] $Action, [string] $PoolName) {
    $state = & $appCmd list apppool "/name:$PoolName" '/text:state' 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "No existe el App Pool '$PoolName'. Créelo antes del primer despliegue."
    }
    if (($Action -eq 'stop' -and $state -match 'Stopped') -or
        ($Action -eq 'start' -and $state -match 'Started')) {
        return
    }

    & $appCmd $Action 'apppool' "/apppool.name:$PoolName" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo $Action el App Pool '$PoolName'. Verifique IIS y los permisos del runner."
    }
}

function Test-Endpoint([string] $Url, [string] $Name) {
    for ($attempt = 1; $attempt -le 18; $attempt++) {
        try {
            $response = Invoke-WebRequest -Uri $Url -Method Get -TimeoutSec 10 -UseBasicParsing
            if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300) {
                Write-Host "$Name responde HTTP $($response.StatusCode)."
                return
            }
        }
        catch {
            Write-Host "Esperando respuesta de $Name (intento $attempt de 18)."
        }
        Start-Sleep -Seconds 5
    }

    throw "$Name no respondió correctamente tras 90 segundos: $Url"
}

Assert-RequiredHttpsUrl $apiHealthUrl 'EASYMARKET_API_HEALTH_URL'
Assert-RequiredHttpsUrl $clientHealthUrl 'EASYMARKET_CLIENT_HEALTH_URL'

$releaseRoot = [System.IO.Path]::GetFullPath($ReleaseRoot)
$apiSource = Join-Path $releaseRoot 'api'
$clientSource = Join-Path $releaseRoot 'client'
if (-not (Test-Path -LiteralPath (Join-Path $apiSource 'web.config'))) {
    throw 'El artefacto API no contiene web.config. Revise que el proyecto API se haya publicado para IIS.'
}
if (-not (Test-Path -LiteralPath (Join-Path $clientSource 'index.html'))) {
    throw 'El artefacto cliente no contiene index.html.'
}
if (-not (Test-Path -LiteralPath (Join-Path $clientSource 'web.config'))) {
    throw 'El artefacto cliente no contiene web.config para las rutas SPA y el tipo MIME WebAssembly.'
}
if (-not (Test-Path -LiteralPath $appCmd)) {
    throw 'IIS no está instalado o no se encontró appcmd.exe.'
}
if (-not (Test-Path -LiteralPath $apiPath) -or -not (Test-Path -LiteralPath $clientPath)) {
    throw "Cree primero los directorios de publicación '$apiPath' y '$clientPath' y configure los sitios IIS para usarlos."
}

$stamp = '{0}-{1}' -f (Get-Date -Format 'yyyyMMdd-HHmmss'), ([Guid]::NewGuid().ToString('N').Substring(0, 6))
$apiStage = Join-Path $deploymentRoot ".api-stage-$stamp"
$clientStage = Join-Path $deploymentRoot ".client-stage-$stamp"
$apiBackup = Join-Path $deploymentRoot "api-backup-$stamp"
$clientBackup = Join-Path $deploymentRoot "client-backup-$stamp"
$apiMoved = $false
$clientMoved = $false
$apiInstalled = $false
$clientInstalled = $false

try {
    New-Item -ItemType Directory -Path $apiStage, $clientStage -Force | Out-Null
    Copy-Item -Path (Join-Path $apiSource '*') -Destination $apiStage -Recurse -Force
    Copy-Item -Path (Join-Path $clientSource '*') -Destination $clientStage -Recurse -Force

    Invoke-AppPool 'stop' $apiPool
    Invoke-AppPool 'stop' $clientPool

    Move-Item -LiteralPath $apiPath -Destination $apiBackup
    $apiMoved = $true
    Move-Item -LiteralPath $clientPath -Destination $clientBackup
    $clientMoved = $true

    Move-Item -LiteralPath $apiStage -Destination $apiPath
    $apiInstalled = $true
    Move-Item -LiteralPath $clientStage -Destination $clientPath
    $clientInstalled = $true

    Invoke-AppPool 'start' $apiPool
    Invoke-AppPool 'start' $clientPool

    Test-Endpoint $apiHealthUrl 'API'
    Test-Endpoint $clientHealthUrl 'Cliente Blazor'

    Write-Host "Despliegue completado. Version anterior conservada en '$apiBackup' y '$clientBackup'."
}
catch {
    Write-Error "Falló el despliegue o su comprobación: $($_.Exception.Message)"

    try { Invoke-AppPool 'stop' $apiPool } catch { Write-Warning $_ }
    try { Invoke-AppPool 'stop' $clientPool } catch { Write-Warning $_ }

    if ($apiInstalled -and (Test-Path -LiteralPath $apiPath)) {
        Remove-Item -LiteralPath $apiPath -Recurse -Force
    }
    if ($clientInstalled -and (Test-Path -LiteralPath $clientPath)) {
        Remove-Item -LiteralPath $clientPath -Recurse -Force
    }
    if ($apiMoved -and (Test-Path -LiteralPath $apiBackup)) {
        Move-Item -LiteralPath $apiBackup -Destination $apiPath
    }
    if ($clientMoved -and (Test-Path -LiteralPath $clientBackup)) {
        Move-Item -LiteralPath $clientBackup -Destination $clientPath
    }

    try { Invoke-AppPool 'start' $apiPool } catch { Write-Warning $_ }
    try { Invoke-AppPool 'start' $clientPool } catch { Write-Warning $_ }
    throw
}
finally {
    foreach ($stagingPath in @($apiStage, $clientStage)) {
        if (Test-Path -LiteralPath $stagingPath) {
            Remove-Item -LiteralPath $stagingPath -Recurse -Force
        }
    }
}
