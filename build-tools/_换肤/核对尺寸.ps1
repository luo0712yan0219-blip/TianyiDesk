$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
New-Item -ItemType Directory -Force '_换肤/build'|Out-Null
dotnet $csc /noconfig /nostdlib+ /langversion:9 /optimize+ /nologo "/r:$fx/mscorlib.dll" "/r:$fx/System.dll" "/r:$fx/System.Core.dll" /out:_换肤/build/SizeCheck.exe _换肤/SizeCheck.cs 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiFrame.cs'
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
& '_换肤/build/SizeCheck.exe'
exit $LASTEXITCODE
