#Requires -RunAsAdministrator
[CmdletBinding()]
param()

# Use only before the first deployment. Rotating JWT invalidates existing tokens.
$ErrorActionPreference = 'Stop'
Add-Type -Path "$env:windir\System32\inetsrv\Microsoft.Web.Administration.dll"
$manager = [Microsoft.Web.Administration.ServerManager]::new()
$pointer = [IntPtr]::Zero
try {
    $section = $manager.GetApplicationHostConfiguration().GetSection('system.applicationHost/applicationPools')
    $pool = @($section.GetCollection() | Where-Object { $_.GetAttributeValue('name') -eq 'EasyMarketApiPool' })
    if ($pool.Count -ne 1) { throw 'No se encontró el pool API.' }
    $variables = $pool[0].GetCollection('environmentVariables')
    $jwt = @($variables | Where-Object { $_.GetAttributeValue('name') -eq 'Security__Jwt__SecretKey' })
    $admin = @($variables | Where-Object { $_.GetAttributeValue('name') -eq 'AdminSettings__InitialPassword' })
    if ($jwt.Count -ne 1 -or $admin.Count -ne 1) { throw 'La configuración inicial no está completa; no se modificó.' }
    $secure = Read-Host 'Nueva contraseña inicial (16-128 caracteres, mayúscula, minúscula, número y símbolo)' -AsSecureString
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ($password.Length -lt 16 -or $password.Length -gt 128 -or $password -match '\s' -or
        $password -cnotmatch '[A-Z]' -or $password -cnotmatch '[a-z]' -or
        $password -notmatch '[0-9]' -or $password -notmatch '[^a-zA-Z0-9]') { throw 'Contraseña inválida.' }
    $bytes = New-Object byte[] 48
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $jwt[0].SetAttributeValue('value', [Convert]::ToBase64String($bytes))
    $admin[0].SetAttributeValue('value', $password)
    $manager.CommitChanges()
    Write-Host 'Secretos de arranque renovados sin mostrarlos.'
} finally {
    if ($pointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
    $password = $null
    $manager.Dispose()
}
