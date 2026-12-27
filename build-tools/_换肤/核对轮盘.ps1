$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
dotnet $csc /noconfig /nostdlib+ /langversion:9 /optimize+ /nologo "/r:$fx/mscorlib.dll" "/r:$fx/System.dll" "/r:$fx/System.Core.dll" "/r:$fx/System.Drawing.dll" /out:_换肤/build/WheelCheck.exe _换肤/WheelCheck.cs 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiWheelPixels.cs'
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
& '_换肤/build/WheelCheck.exe'
exit $LASTEXITCODE
