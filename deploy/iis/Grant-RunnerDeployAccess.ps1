[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $ServiceName = 'actions.runner.avde4321-EasyMarketSystem.EasyMarket-IIS'
)

$ErrorActionPreference = 'Stop'
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Ejecute PowerShell como administrador.'
}
$service = Get-Service -Name $ServiceName -ErrorAction Stop
if ($service.Name -ne $ServiceName -or -not $ServiceName.StartsWith('actions.runner.')) {
    throw 'Nombre de servicio no válido.'
}
$root = 'C:\inetpub\EasyMarket'
foreach ($path in @($root, "$root\api", "$root\cliente")) {
    if (-not (Test-Path -LiteralPath $path -PathType Container)) { throw "Falta $path" }
    if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "No se admiten enlaces en $path"
    }
}
if ($PSCmdlet.ShouldProcess($ServiceName, 'Habilitar SID de servicio, conceder acceso a EasyMarket y reiniciar runner')) {
    & sc.exe sidtype $ServiceName unrestricted | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo habilitar el SID del servicio.' }
    $sidOutput = & sc.exe showsid $ServiceName
    if ($LASTEXITCODE -ne 0 -or ($sidOutput -join ' ') -notmatch 'S-1-5-80-(?:\d+-){4}\d+') {
        throw 'No se pudo obtener el SID del servicio.'
    }
    $sid = $Matches[0]
    & icacls.exe $root /grant ("*{0}:(OI)(CI)M" -f $sid) | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'No se pudieron conceder permisos.' }
    Restart-Service -Name $ServiceName -ErrorAction Stop
    Write-Host 'Permisos concedidos al SID del runner únicamente sobre EasyMarket. Servicio reiniciado.'
}
