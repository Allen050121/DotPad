param([ValidatePattern('^event[0-9]+$')][string]$Event)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$adb=(Get-Command adb.exe -ErrorAction Stop).Source
$env:DOTPAD_ADB=$adb
if((& $adb get-state) -ne 'device'){throw 'Connect one authorized tablet.'}
$listing=(& $adb shell getevent -pl) -join "`n"
$devices=@($listing -split '(?m)(?=^add device )' | Where-Object {
 $_ -match 'ABS_PRESSURE\s+:' -and $_ -match 'ABS_X\s+:' -and $_ -match 'ABS_Y\s+:' -and $_ -match 'BTN_TOUCH' -and $_ -match 'ABS_DISTANCE' -and (!$Event -or $_ -match "/$Event\s")
})
if($devices.Count -ne 1){throw 'Expected one compatible stylus. Check adb shell getevent -pl and specify -Event eventN.'}
if($devices[0] -notmatch '/dev/input/(event\d+)'){throw 'Missing event node'}
$env:DOTPAD_EVENT=$Matches[1]
foreach($axis in 'X','Y','PRESSURE'){
 if($devices[0] -notmatch "ABS_$axis\s+:.*min 0, max (\d+)" -or [int]$Matches[1] -lt 1){throw "Unsupported $axis range"}
 Set-Item "env:DOTPAD_$axis" $Matches[1]
}
dotnet build windows\Pen.csproj -c Release --nologo
if($LASTEXITCODE){throw 'Host build failed'}
$pkg='io.github.allen050121.dotpad'
if(!(& $adb shell pm path $pkg)){throw 'Install android/DotPad.apk first.'}
& $adb shell am start -W -n "$pkg/.Pad"
$env:DOTPAD_PORT=(& $adb forward tcp:0 "localabstract:$pkg.state").Trim()
if($env:DOTPAD_PORT -notmatch '^\d+$'){throw 'USB forwarding failed'}
try { & .\windows\bin\Release\net8.0-windows\Pen.exe }
finally { & $adb forward --remove "tcp:$env:DOTPAD_PORT" }
