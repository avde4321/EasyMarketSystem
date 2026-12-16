[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
# Run locally on the VPS as an IIS administrator. No password in command history.
$assembly = Join-Path $env:windir 'System32\inetsrv\Microsoft.Web.Administration.dll'
Add-Type -Path $assembly
$manager = [Microsoft.Web.Administration.ServerManager]::new()
try {
    $pool = $manager.ApplicationPools['EasyMarketApiPool']
    if (-not $pool) { throw 'No se encontró EasyMarketApiPool.' }
    $entry = $pool.GetCollection('environmentVariables') | Where-Object { $_.GetAttributeValue('name') -eq 'ConnectionStrings__DefaultConnection' } | Select-Object -First 1
    if (-not $entry) { throw 'No se encontró la conexión SQL del pool IIS.' }
    $connection = [string]$entry.GetAttributeValue('value')
} finally { $manager.Dispose() }

$password = Read-Host 'Nueva contraseña de AdminSaasSudo (16–128 caracteres)' -AsSecureString
$confirm = Read-Host 'Confirma la nueva contraseña' -AsSecureString
$p = [IntPtr]::Zero
$q = [IntPtr]::Zero
$oldConnection = $env:ConnectionStrings__DefaultConnection
$oldPassword = $env:EASYMARKET_NEW_SUDO_PASSWORD
try {
    $p = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($password)
    $q = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirm)
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($p)
    if ($plain -cne [Runtime.InteropServices.Marshal]::PtrToStringBSTR($q)) { throw 'Las contraseñas no coinciden.' }
    $env:ConnectionStrings__DefaultConnection = $connection
    $env:EASYMARKET_NEW_SUDO_PASSWORD = $plain
    $dll = Join-Path (Split-Path $PSScriptRoot -Parent) 'TestDeIa.Api.dll'
    & dotnet $dll --reset-saas-superadmin
    if ($LASTEXITCODE -ne 0) { throw 'No se restableció la contraseña. Verifique acceso SQL de la identidad Windows que ejecuta este script.' }
} finally {
    $env:ConnectionStrings__DefaultConnection = $oldConnection
    $env:EASYMARKET_NEW_SUDO_PASSWORD = $oldPassword
    if ($p -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($p) }
    if ($q -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($q) }
    $plain = $null; $connection = $null
    $password.Dispose(); $confirm.Dispose()
}
