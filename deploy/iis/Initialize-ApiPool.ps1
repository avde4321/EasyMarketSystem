#Requires -RunAsAdministrator
[CmdletBinding()]
param()

# Run once on the VPS in 64-bit Windows PowerShell as administrator.
# Stores settings in the IIS app pool configuration, not in the repository.
$ErrorActionPreference = 'Stop'
$poolName = 'EasyMarketApiPool'
$tailscale = 'C:\Program Files\Tailscale\tailscale.exe'
if (-not (Test-Path -LiteralPath $tailscale)) { throw 'No se encontró Tailscale.' }
$status = & $tailscale status --json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or -not $status.Self.DNSName) { throw 'Tailscale no tiene un nombre DNS disponible.' }
$dns = $status.Self.DNSName.TrimEnd('.')

Add-Type -Path "$env:windir\System32\inetsrv\Microsoft.Web.Administration.dll"
$manager = [Microsoft.Web.Administration.ServerManager]::new()
$secretPointer = [IntPtr]::Zero
try {
    $pool = $manager.ApplicationPools[$poolName]
    if (-not $pool -or $pool.ProcessModel.IdentityType.ToString() -ne 'ApplicationPoolIdentity') {
        throw 'El pool API debe existir y usar ApplicationPoolIdentity.'
    }
    $section = $manager.GetApplicationHostConfiguration().GetSection('system.applicationHost/applicationPools')
    $element = @($section.GetCollection() | Where-Object { $_.GetAttributeValue('name') -eq $poolName })
    if ($element.Count -ne 1) { throw 'No se pudo identificar el pool API.' }
    $variables = $element[0].GetCollection('environmentVariables')
    if ($variables.Count -gt 0) { throw 'El pool ya tiene variables. Revísalas antes de cambiar o rotar secretos.' }

    $email = (Read-Host 'Correo del administrador inicial').Trim()
    if ($email -notmatch '^[^\s@]+@[^\s@]+\.[^\s@]+$') { throw 'Correo inválido.' }
    $securePassword = Read-Host 'Contraseña inicial (16-128 caracteres, mayúscula, minúscula, número y símbolo)' -AsSecureString
    $secretPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPointer)
    if ($password.Length -lt 16 -or $password.Length -gt 128 -or $password -match '\s' -or
        $password -cnotmatch '[A-Z]' -or $password -cnotmatch '[a-z]' -or
        $password -notmatch '[0-9]' -or $password -notmatch '[^a-zA-Z0-9]') {
        throw 'La contraseña no cumple los requisitos.'
    }
    $bytes = New-Object byte[] 48
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $dataRoot = 'C:\ProgramData\EasyMarketData'
    $keys = Join-Path $dataRoot 'keys'
    $storage = Join-Path $dataRoot 'storage'
    if (Test-Path -LiteralPath $dataRoot) { throw 'La carpeta de datos ya existe. Revise su contenido y permisos antes de continuar.' }
    foreach ($path in @($keys, $storage)) {
        New-Item -ItemType Directory -Path $path -Force | Out-Null
        & icacls.exe $path '/inheritance:r' '/grant:r' '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' 'IIS APPPOOL\EasyMarketApiPool:(OI)(CI)M' | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "No se pudieron conceder permisos en $path" }
    }
    $settings = @{
        'ASPNETCORE_ENVIRONMENT' = 'Production'
        'ConnectionStrings__DefaultConnection' = 'Server=localhost\SQLEXPRESS01;Database=TestDeIaCrm;Integrated Security=True;TrustServerCertificate=True;'
        'Security__Jwt__SecretKey' = [Convert]::ToBase64String($bytes)
        'DataProtection__KeysPath' = $keys
        'DocumentoStorage__RootPath' = $storage
        'Cors__AllowedOrigins__0' = "https://$dns"
        'AdminSettings__Email' = $email
        'AdminSettings__InitialPassword' = $password
        'SriOutbox__Enabled' = 'false'
    }
    foreach ($key in $settings.Keys) {
        $item = $variables.CreateElement('add')
        $item.SetAttributeValue('name', $key)
        $item.SetAttributeValue('value', [string]$settings[$key])
        $null = $variables.Add($item)
    }
    $manager.CommitChanges()
    Write-Host 'Configuración del pool guardada. No se inició ni publicó la aplicación.'
} finally {
    if ($secretPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPointer) }
    $password = $null
    $settings = $null
    $manager.Dispose()
}
