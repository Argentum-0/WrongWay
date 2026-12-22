param([int[]]$Stages = 0..5, [string[]]$Modes = @('guided','blind'), [string]$Label='Balance11')
$ErrorActionPreference = 'Stop'
foreach ($mode in $Modes) {
    foreach ($stage in $Stages) {
        $prefix = "Logs/$Label-$mode-$stage"
        $options = "-batchmode -force-d3d11 -screen-width 640 -screen-height 360 -stage$stage -radio"
        if ($mode -eq 'blind') { $options += ' -blind' }
        if ($mode -eq 'farm') { $options += ' -farm' }
        $driver = Start-Process -FilePath 'Builds/Balance11/WrongWay.exe' -WindowStyle Hidden -PassThru -ArgumentList "$options -driver -logFile $prefix-driver.log"
        Start-Sleep -Seconds 3
        $navigator = Start-Process -FilePath 'Builds/Balance11/WrongWay.exe' -WindowStyle Hidden -PassThru -ArgumentList "$options -navigator -logFile $prefix-navigator.log"
        if (!$driver.WaitForExit(260000) -or !$navigator.WaitForExit(240000)) { throw "Timeout $prefix" }
        foreach ($role in 'driver','navigator') {
            $log = "$prefix-$role.log"
            $result = Select-String -Path $log -Pattern '^RESULT '
            if (!$result) { Get-Content $log -Tail 16; throw "No result $log" }
            "$role $mode " + $result.Line
        }
    }
}
