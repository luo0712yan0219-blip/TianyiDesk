param([switch]$Installed)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$data=(Resolve-Path 'Unity-大字版/MateEngineX_Data').Path
$managed="$data/Managed"
$bin=if($Installed){$managed}else{"$PSScriptRoot/build"}
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class TrayMenuCheck {
    [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern bool AppendMenuW(IntPtr h, uint flags,uint id,string text);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetMenuStringW(IntPtr h, uint id, StringBuilder text,int length,uint flags);
    [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr menu);
}
'@
Add-Type -Path "_核对记录/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll"
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($bin)
$resolver.AddSearchDirectory($managed)
$reader=[Mono.Cecil.ReaderParameters]::new()
$reader.AssemblyResolver=$resolver
$d=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bin/Assembly-CSharp.dll",$reader)
$method=$d.MainModule.GetType('Utils.TrayIcon').Methods|Where-Object Name -eq ShowContextMenu
$call=$method.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.DeclaringType.Name -eq 'TianyiTrayLabels'}
if($call.Next.Operand.Name -ne 'AppendMenu' -or !$call.Operand.Resolve() -or !$call.Next.Operand.Resolve().PInvokeInfo.IsCharSetUnicode){throw 'Missing Unicode tray hook'}
$build=$d.MainModule.GetType('SystemTray').Methods|Where-Object Name -eq BuildMenu
$dynamic=@($build.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'ldstr' -and $_.Operand.Length -gt 2}|ForEach-Object Operand)
if($dynamic.Count -ne 3){throw 'Unexpected dynamic labels'}
$d.Dispose();$resolver.Dispose()
$helper=[Reflection.Assembly]::LoadFrom("$bin/TianyiSkin.dll").GetType("TianyiTrayLabels")
$level=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$data/level0"))
$all=@{}
foreach($scene in @('Mate-Engine-Lite/Assets/MATE ENGINE - Scenes/Mate Engine Main.unity','Mate-Engine-Lite/Assets/MATE ENGINE - Scenes/Mate Engine Update.unity','Mate-Engine/Assets/MATE ENGINE - Scenes/Mate Engine Main.unity')){
    $block=(Get-Content -Raw -LiteralPath $scene).Split('b4d6393985df1b144a6bafbc4dab8d1d')[1].Split('--- !u!')[0]
    $entries=[regex]::Matches($block,'(?m)^  - label: (.+)\r?\n    type: (\d+)')
    if($entries.Count -ne 14){throw 'Unexpected tray item count'}
    foreach($entry in $entries){
        $key=$entry.Groups[1].Value.Trim()
        if($scene.StartsWith('Mate-Engine/') -and !$level.Contains($key)){throw "Missing player label $key"}
        if($entry.Groups[2].Value -eq '0'){$all["✔ $key"]=1;$all["✖ $key"]=1}else{$all[$key]=1}
    }
}
foreach($key in $dynamic){$all[$key]=1}
$menu=[TrayMenuCheck]::CreatePopupMenu()
if($menu -eq [IntPtr]::Zero){throw 'CreatePopupMenu failed'}
$id=1000
$unique=@{}
try{
    foreach($key in ($all.Keys|Sort-Object)){
        $zh=$helper::Display($key)
        if($zh -notmatch '[一-龥]' -or $unique.ContainsKey($zh)){throw "Untranslated or duplicate $zh"}
        if($key -match '^[✔✖] ' -and $key.Substring(0,2) -cne $zh.Substring(0,2)){throw 'Changed toggle marker'}
        $unique[$zh]=1
        if(![TrayMenuCheck]::AppendMenuW($menu,0,$id,$zh)){throw 'AppendMenuW failed'}
        $out=[Text.StringBuilder]::new(128)
        if([TrayMenuCheck]::GetMenuStringW($menu,$id,$out,128,0) -eq 0 -or $out.ToString() -cne $zh){throw "Caption mismatch $key"}
        $id++
    }
    if($helper::Display('New option') -cne 'New option'){throw 'Unknown label changed'}
    "PASS $($unique.Count) unique captions, Unicode Windows menu readback and both toggle states"
    ($unique.Keys|Where-Object {$_ -notlike '✖*'}|Sort-Object) -join ' / '
}finally{[void][TrayMenuCheck]::DestroyMenu($menu)}
