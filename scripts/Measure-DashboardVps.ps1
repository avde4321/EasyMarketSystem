param(
    [ValidateRange(3, 300)][int]$Samples = 30,
    [ValidateRange(1, 10)][int]$IntervalSeconds = 1
)

# Read-only Windows VM diagnostics. Run while opening the dashboard in a browser.
$ErrorActionPreference = 'Stop'
for ($i = 0; $i -lt $Samples; $i++) {
    $cpu = Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'"
    $memory = Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory
    $disk = Get-CimInstance Win32_PerfFormattedData_PerfDisk_PhysicalDisk -Filter "Name='_Total'"
    $processes = @(Get-CimInstance Win32_PerfFormattedData_PerfProc_Process |
        Where-Object { $_.Name -match '^(sqlservr|w3wp|dotnet)(#\d+)?$' })
    [pscustomobject]@{
        Time = (Get-Date).ToString('HH:mm:ss')
        CpuPct = $cpu.PercentProcessorTime
        AvailableMB = $memory.AvailableMBytes
        DiskReadMBps = [math]::Round($disk.DiskReadBytesPersec / 1MB, 2)
        DiskWriteMBps = [math]::Round($disk.DiskWriteBytesPersec / 1MB, 2)
        SqlMB = [math]::Round((($processes | Where-Object Name -match '^sqlservr' | Measure-Object WorkingSet -Sum).Sum / 1MB), 0)
        WebMB = [math]::Round((($processes | Where-Object Name -match '^(w3wp|dotnet)' | Measure-Object WorkingSet -Sum).Sum / 1MB), 0)
    }
    if ($i -lt $Samples - 1) { Start-Sleep -Seconds $IntervalSeconds }
}
