param([string]$Base='upstream-player',[switch]$Package)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$managed=Join-Path $Base 'MateEngineX_Data\Managed'
if((Get-FileHash "$managed\Assembly-CSharp.dll").Hash -ne 'C29522F2F86ECCC709CE71C18D07CD40AD35BC3DD5501F11FA2D789A39B83148'){throw '此构建脚本只匹配开发时的 MateEngineX 版本。'}
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
New-Item -ItemType Directory -Force -Path build | Out-Null
$src=Get-Content tools/docs.txt | Where-Object {$_ -like 'Assets/*' -and $_ -notin 'Assets/Scripts/Rotate.cs','Assets/Scripts/Switch.cs'}
$src+=@('Assets/MATE ENGINE - Packages/StandaloneFileBrowser/IStandaloneFileBrowser.cs','Assets/MATE ENGINE - Shaders/kage-master/kage-master/kage-BRP/Assets/Scripts/Switch.cs','Assets/MATE ENGINE - Shaders/kage-master/kage-master/kage-BRP/Assets/Scripts/Rotate.cs')
$src+=Get-ChildItem 'Mate-Engine/Assets/MATE ENGINE - System Tray/SystemTray' -Filter '*.cs' | ForEach-Object {'Assets/MATE ENGINE - System Tray/SystemTray/'+$_.Name}
$src=$src | Sort-Object -Unique
$defs='UNITY_6000_2_OR_NEWER,UNITY_6000_0_OR_NEWER,UNITY_WIN,UNITY_STANDALONE,UNITY_STANDALONE_WIN,UNITY_64,ENABLE_MONO,ENABLE_LEGACY_INPUT_MANAGER,STEAMWORKS_NET,UNITY_POST_PROCESSING_STACK_V2,NET_4_6,NET_STANDARD_2_0,UNITY_5_3_OR_NEWER,UNITY_5_4_OR_NEWER,UNITY_5_5_OR_NEWER,UNITY_5_6_OR_NEWER,UNITY_2017_1_OR_NEWER,UNITY_2018_1_OR_NEWER,UNITY_2018_3_OR_NEWER,UNITY_2019_1_OR_NEWER,UNITY_2019_3_OR_NEWER,UNITY_2020_1_OR_NEWER,UNITY_2020_2_OR_NEWER,UNITY_2021_1_OR_NEWER,UNITY_2022_1_OR_NEWER,UNITY_2022_2_OR_NEWER,UNITY_2023_1_OR_NEWER'
@(
  '/target:library','/nostdlib+','/langversion:9','/optimize+','/unsafe+','/debug:portable','/utf8output','/nowarn:0618,0649,0414,0169','/out:build/Assembly-CSharp.dll',"/define:$defs"
  Get-ChildItem $managed -Filter '*.dll' | Where-Object Name -ne 'Assembly-CSharp.dll' | ForEach-Object {'/reference:"'+$_.FullName+'"'}
  'tools/Reference.cs'
  foreach($file in $src){'"Mate-Engine/'+$file+'"'}
  Get-ChildItem 'Mate-Engine/Assets/Tianyi' -Filter '*.cs' -ErrorAction SilentlyContinue | ForEach-Object {'"'+$_.FullName+'"'}
) | Set-Content build/compile.rsp -Encoding utf8BOM
dotnet $csc /noconfig /nologo '@build/compile.rsp' | Tee-Object -FilePath build/compile.log
if($LASTEXITCODE -ne 0){throw 'C# 编译失败'}
if($Package){ & "$PSScriptRoot\package.ps1" -Base $Base }

