$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$fx='C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
$bin="$PSScriptRoot/build"
New-Item -ItemType Directory -Force $bin|Out-Null
Copy-Item -LiteralPath 'Unity-大字版/MateEngineX_Data/Managed/Newtonsoft.Json.dll' -Destination $bin -Force
dotnet $csc /noconfig /nostdlib+ /langversion:9 /optimize+ /nologo "/r:$fx/mscorlib.dll" "/r:$fx/System.dll" "/r:$fx/System.Core.dll" "/r:$bin/Newtonsoft.Json.dll" "/out:$bin/ChatCheck.exe" _换肤/ChatCheck.cs 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/DeepSeekSession.cs'
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
& "$bin/ChatCheck.exe"
exit $LASTEXITCODE
