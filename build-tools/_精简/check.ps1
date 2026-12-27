param([string]$Base='upstream-player')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$managed=Join-Path $Base 'MateEngineX_Data\Managed'
$project=Resolve-Path '../Mate-Engine-Lite'
$old=Resolve-Path '../_核对记录'
$sys='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
New-Item -Path 'check' -Force -ItemType Directory | Out-Null
# Unity's stripped player omits constants. Restore those ONLY in a temporary compilation reference.
Add-Type -Path "$old/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll"
$ref=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$managed/UnityEngine.CoreModule.dll")
$math=$ref.MainModule.GetType('UnityEngine.Mathf')
foreach($entry in @{PI=[Math]::PI;Deg2Rad=[Math]::PI/180;Rad2Deg=180/[Math]::PI}.GetEnumerator()){
 if ($entry.Key -notin $math.Fields.Name){
  $field=[Mono.Cecil.FieldDefinition]::new($entry.Key,[Mono.Cecil.FieldAttributes]'Public,Static,Literal,HasDefault',$ref.MainModule.TypeSystem.Single)
  $field.Constant=[single]$entry.Value
  $math.Fields.Add($field)
 }
}
$ref.Write("$PWD/check/UnityEngine.CoreModule.dll")
$ref.Dispose()
$rsp=Get-Content "$old/build/compile.rsp"
$src=@($rsp | Where-Object {$_ -like '"Mate-Engine/*'} | ForEach-Object {$_.Trim('"').Substring(12)} | Where-Object {Test-Path -LiteralPath "$project/$_"})
$src+=Get-ChildItem "$project/Assets/MATE ENGINE - Scripts" -Filter '*.cs' -File -Recurse | Where-Object {$_.FullName -notmatch '[/\\]Editor[/\\]'} | ForEach-Object {$_.FullName.Substring($project.Path.Length+1).Replace('\','/')}
$src=$src | Sort-Object -Unique | Where-Object {$_ -notlike '*/SettingsCategoryPager.cs'}
@(
 '/target:library','/nostdlib+','/langversion:9','/optimize+','/unsafe+','/utf8output','/nowarn:0618,0649,0414,0169','/out:check/SourceCheck.dll'
 $rsp | Where-Object {$_ -like '/define:*'}
 foreach($file in Get-ChildItem $managed -Filter '*.dll'){
   if($file.Name -match '^(Assembly-CSharp|DiscordRPC|com\.lachee|undream\.|Cloud\.Unum|UnityEngine\.CoreModule)'){continue}
   $path=if((Test-Path "$sys/$($file.Name)") -and $file.Name -match '^(mscorlib|System\.)'){"$sys/$($file.Name)"}else{$file.FullName}
   '/reference:"'+$path+'"'
 }
 '/reference:check/UnityEngine.CoreModule.dll'
 ('/reference:"' + (Join-Path (Split-Path $csc) '../binfx/System.Memory.dll') + '"')
 foreach($file in $src){'"'+$project.Path+'/'+$file+'"'}
) | Set-Content 'check/check.rsp' -Encoding utf8BOM
Write-Output "Scripts: $($src.Count)"
dotnet $csc /noconfig /nologo '@check/check.rsp' | Tee-Object -FilePath 'check/compile.log'
exit $LASTEXITCODE


