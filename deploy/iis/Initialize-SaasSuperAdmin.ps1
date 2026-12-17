[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $env:windir 'System32\inetsrv\Microsoft.Web.Administration.dll')
$manager = [Microsoft.Web.Administration.ServerManager]::new()
try {
    $pool = $manager.ApplicationPools['EasyMarketApiPool']
    if (-not $pool) { throw 'No se encontró EasyMarketApiPool.' }
    $poolVars = @{}
    foreach ($entry in $pool.GetCollection('environmentVariables')) {
        $poolVars[[string]$entry.GetAttributeValue('name')] = [string]$entry.GetAttributeValue('value')
    }
    foreach ($key in @('ConnectionStrings__DefaultConnection', 'DataProtection__KeysPath')) {
        if (-not $poolVars[$key]) { throw "Falta $key en el pool IIS." }
    }
} finally { $manager.Dispose() }

$email = Read-Host 'Correo privado del propietario de la plataforma'
$password = Read-Host 'Nueva contraseña de AdminSaasSudo (16–128 caracteres)' -AsSecureString
$confirm = Read-Host 'Confirma la contraseña' -AsSecureString
$names = @('ConnectionStrings__DefaultConnection','DataProtection__KeysPath','ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT',
    'Saas__SuperAdminBootstrap__UserName','Saas__SuperAdminBootstrap__Email','Saas__SuperAdminBootstrap__NombreCompleto','Saas__SuperAdminBootstrap__Password')
$previous = @{}
foreach ($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
$p = [IntPtr]::Zero
$q = [IntPtr]::Zero
$pushed = $false
try {
    $p = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($password)
    $q = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($confirm)
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($p)
    if ($plain -cne [Runtime.InteropServices.Marshal]::PtrToStringBSTR($q)) { throw 'Las contraseñas no coinciden.' }
    $env:ConnectionStrings__DefaultConnection = $poolVars['ConnectionStrings__DefaultConnection']
    $env:DataProtection__KeysPath = $poolVars['DataProtection__KeysPath']
    $env:ASPNETCORE_ENVIRONMENT = 'Production'; $env:DOTNET_ENVIRONMENT = 'Production'
    $env:Saas__SuperAdminBootstrap__UserName = 'AdminSaasSudo'
    $env:Saas__SuperAdminBootstrap__Email = $email
    $env:Saas__SuperAdminBootstrap__NombreCompleto = 'Administrador de la plataforma'
    $env:Saas__SuperAdminBootstrap__Password = $plain
    $api = Split-Path $PSScriptRoot -Parent
    Push-Location $api; $pushed = $true
    & dotnet (Join-Path $api 'TestDeIa.Api.dll') --bootstrap-superadmin
    if ($LASTEXITCODE -ne 0) { throw 'La inicialización falló. Revisa el error sin compartir secretos.' }
    Write-Host 'Proceso terminado. Verifica en SaasInicializaciones si se creó la cuenta o ya existía.'
} finally {
    if ($pushed) { Pop-Location }
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    if ($p -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($p) }
    if ($q -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($q) }
    $plain = $null; $poolVars = $null; $password.Dispose(); $confirm.Dispose()
}
