$managed="$e\MateEngineX_Data\Managed"
Add-Type -Path "$PSScriptRoot\tools\cecil\lib\netstandard2.0\Mono.Cecil.dll"
$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$managed\Assembly-CSharp.dll")
$types=$asm.MainModule.Types
function Show-Api([string]$t,[string]$filter='.*'){
foreach($type in ($types | Where-Object Name -Match "^($t)$")){
  $type.FullName
  ($type.Fields | ForEach-Object {if($_.IsPublic){"+"+$_.Name}else{$_.Name}}) -join " "
  ($type.Methods | Where-Object Name -Match $filter | ForEach-Object {if($_.IsPublic){"+"+$_.Name}else{$_.Name}}) -join " "
}}
function Show-Code([string]$t,[string]$method,[string]$filter='.*'){
foreach($type in ($types | Where-Object Name -Match "^($t)$")){
  foreach($fn in ($type.Methods | Where-Object Name -Match "^($method)$")){$fn.FullName; $fn.Body.Instructions | ForEach-Object ToString | Where-Object {$_ -match $filter}}}}
