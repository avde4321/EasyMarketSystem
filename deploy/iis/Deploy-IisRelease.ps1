[CmdletBinding()]
param([Parameter(Mandatory = $true)][string] $ReleaseRoot)

$ErrorActionPreference = 'Stop'
$root = 'C:\inetpub\EasyMarket'
$api = Join-Path $root 'api'
$client = Join-Path $root 'cliente'
$apiSource = Join-Path $ReleaseRoot 'api'
$clientSource = Join-Path $ReleaseRoot 'client'
$offline = Join-Path $api 'app_offline.htm'
$clientOffline = Join-Path $client 'app_offline.htm'

function Assert-Https([string] $Url) {
    $uri = $null
    if (-not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$uri) -or $uri.Scheme -ne 'https') {
        throw 'Configure las URLs HTTPS de comprobación en GitHub.'
    }
}

function Mirror([string] $Source, [string] $Destination) {
    & robocopy.exe $Source $Destination /MIR /COPY:DAT /DCOPY:DAT /R:5 /W:2 /XJ /XF app_offline.htm /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Robocopy falló: $LASTEXITCODE" }
}

function Test-Endpoint([string] $Url, [string] $Name) {
    for ($i = 1; $i -le 18; $i++) {
        try {
            $headers = @{}
            if ($Url -eq 'http://127.0.0.1:8080/health') { $headers['X-Forwarded-Proto'] = 'https' }
            $r = Invoke-WebRequest -Uri $Url -Headers $headers -UseBasicParsing -TimeoutSec 10
            if ($r.StatusCode -ge 200 -and $r.StatusCode -lt 300) {
                if ($Name -like '*API*' -and ([string]$r.Content).Trim() -ne 'Healthy') {
                    throw 'La respuesta no es el health check de la API.'
                }
                return
            }
        } catch {
            $status = 'error de red'
            if ($_.Exception.Response) { $status = "HTTP $([int]$_.Exception.Response.StatusCode)" }
            $detail = [regex]::Match([string]$_.ErrorDetails.Message, 'HTTP Error [0-9.]+').Value
            Write-Host "Esperando $Name ($i/18): $status $detail"
        }
        Start-Sleep -Seconds 5
    }
    throw "$Name no respondió correctamente."
}

function Test-PublishedVersion([string] $Url, [string] $Commit) {
    if ($Commit -notmatch '^[0-9a-fA-F]{40}$') { throw 'Falta el SHA completo de la publicación.' }
    $separator = if ($Url.Contains('?')) { '&' } else { '?' }
    for ($i = 1; $i -le 18; $i++) {
        try {
            $response = Invoke-WebRequest -Uri "$Url${separator}release=$Commit" -Headers @{ 'Cache-Control' = 'no-cache' } -UseBasicParsing -TimeoutSec 10
            if ($response.StatusCode -eq 200 -and ([string]$response.Content).Contains($Commit)) {
                Write-Host "Versión pública verificada: $Commit"
                return
            }
        } catch { Write-Host "Esperando versión pública ($i/18)." }
        Start-Sleep -Seconds 5
    }
    throw 'El dominio no está sirviendo la versión publicada esperada.'
}

Assert-Https $env:EASYMARKET_CLIENT_HEALTH_URL
$rewrite = Join-Path $env:windir 'System32\inetsrv\rewrite.dll'
if (-not (Test-Path -LiteralPath $rewrite -PathType Leaf)) {
    throw 'Falta IIS URL Rewrite 2.1 x64. Instale el modulo en el VPS antes de desplegar.'
}
foreach ($file in @((Join-Path $apiSource 'web.config'), (Join-Path $clientSource 'wwwroot\index.html'),
    (Join-Path $apiSource 'TestDeIa.Api.dll'), (Join-Path $clientSource 'web.config'), $api, $client)) {
    if (-not (Test-Path -LiteralPath $file)) { throw "Falta $file" }
}
if ((Test-Path -LiteralPath $offline) -or (Test-Path -LiteralPath $clientOffline)) { throw 'Un sitio ya está en mantenimiento; revise app_offline.htm.' }

$backup = Join-Path $root ('.deploy-backup-' + [Guid]::NewGuid().ToString('N'))
$apiBackup = Join-Path $backup 'api'
$clientBackup = Join-Path $backup 'cliente'
New-Item -ItemType Directory -Path $apiBackup, $clientBackup -Force | Out-Null
Mirror $api $apiBackup
Mirror $client $clientBackup
# La API aplica la migración aditiva al arrancar bajo su identidad IIS.
# El health check impide completar la publicación si el SP no está disponible.
$changed = $false
$removeOffline = $false
try {
    New-Item -ItemType File -Path $offline -ErrorAction Stop | Out-Null
    $removeOffline = $true
    New-Item -ItemType File -Path $clientOffline -ErrorAction Stop | Out-Null
    Start-Sleep -Seconds 5
    $changed = $true
    Mirror $apiSource $api
    Mirror $clientSource $client
    Remove-Item -LiteralPath $offline
    Remove-Item -LiteralPath $clientOffline
    $removeOffline = $false
    Test-Endpoint 'http://127.0.0.1:8080/health' 'API interna'
    Test-Endpoint 'http://127.0.0.1:8081/api/ready' 'Proxy API local'
    Test-Endpoint $env:EASYMARKET_CLIENT_HEALTH_URL 'Cliente'
    Test-PublishedVersion $env:EASYMARKET_CLIENT_HEALTH_URL $env:EASYMARKET_RELEASE_SHA
    Test-Endpoint ([Uri]::new([Uri]$env:EASYMARKET_CLIENT_HEALTH_URL, 'api/ready').AbsoluteUri) 'Proxy API'
    # Read-only connectivity check; never submit a fiscal document from a deployment.
    foreach ($environment in @('celcer', 'cel')) {
        foreach ($service in @('RecepcionComprobantesOffline', 'AutorizacionComprobantesOffline')) {
            try {
                $uri = "https://$environment.sri.gob.ec/comprobantes-electronicos-ws/$service`?wsdl"
                $response = Invoke-WebRequest -Uri $uri -UseBasicParsing -TimeoutSec 20
                if ($response.Content -notmatch 'definitions|description') { throw 'Respuesta WSDL no reconocida' }
                Write-Host "SRI $environment/$service : WSDL accesible"
            } catch {
                Write-Warning "SRI $environment/$service : no se pudo verificar conectividad WSDL."
            }
        }
    }
    Write-Host "Despliegue completado. Respaldo: $backup"
} catch {
    $failure = $_
    if ($changed) {
        try {
            if (-not (Test-Path -LiteralPath $offline)) {
                New-Item -ItemType File -Path $offline | Out-Null
                $removeOffline = $true
            }
            if (-not (Test-Path -LiteralPath $clientOffline)) { New-Item -ItemType File -Path $clientOffline | Out-Null }
            $removeOffline = $true
            Start-Sleep -Seconds 5
            Mirror $apiBackup $api
            Mirror $clientBackup $client
        } catch {
            $removeOffline = $false
            throw "Falló la restauración. Revise $backup y la API en mantenimiento. $($_.Exception.Message)"
        }
    }
    throw $failure
} finally {
    if ($removeOffline -and (Test-Path -LiteralPath $offline)) {
        Remove-Item -LiteralPath $offline
    }
    if ($removeOffline -and (Test-Path -LiteralPath $clientOffline)) { Remove-Item -LiteralPath $clientOffline }
}
$global:LASTEXITCODE = 0
