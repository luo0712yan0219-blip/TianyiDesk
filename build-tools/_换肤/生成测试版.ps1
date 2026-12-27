param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$app=if(Test-Path -LiteralPath 'Unity-大字版'){Resolve-Path 'Unity-大字版'}else{Resolve-Path '原版重力修复'}
$managed="$app/MateEngineX_Data/Managed"
$hostBase="$PSScriptRoot/构建基线"
$skin="Mate-Engine-Lite/Assets/StreamingAssets/TianyiSkin"
if(!(Test-Path -LiteralPath "$skin/icons/app.png")){throw 'Missing Tianyi tray PNG'}
$bin="$PSScriptRoot/build"
New-Item -ItemType Directory -Path $bin -Force|Out-Null
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
# StructLayout is compiler metadata omitted from the stripped Unity player.
# Validate all emitted member references against the actual player below.
$framework="$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs=foreach($name in 'System','System.Core','UnityEngine.CoreModule','UnityEngine.ImageConversionModule','Unity.TextMeshPro','UnityEngine.TextRenderingModule','UnityEngine.UIModule','UnityEngine.UI','UnityEngine.AnimationModule','UnityEngine.InputLegacyModule','UnityEngine.AudioModule','Kirurobo.UniWindowController','UnityEngine.TextCoreTextEngineModule','UnityEngine.TextCoreFontEngineModule','Newtonsoft.Json','UnityEngine.UnityWebRequestModule'){"/r:$managed/$name.dll"}
$refs+="/r:$hostBase/Assembly-CSharp.dll"
$refs+="/r:$framework/mscorlib.dll"
$refs+="/r:$managed/NAudio.Wasapi.dll"
$refs+="/r:$managed/NAudio.Core.dll"
$refs+='/deterministic+'
foreach($name in 'VRM10','UniGLTF','UniGLTF.Utils','UnityEngine.PhysicsModule','SpringBoneJobs','VrmLib'){$refs+="/r:$managed/$name.dll"}
$refs+='Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiSkirt.cs'
$refs+='Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiTypography.cs'
dotnet $csc /noconfig /nostdlib+ /target:library /langversion:9 /nologo /optimize+ /utf8output /define:UNITY_STANDALONE_WIN "/out:$bin/TianyiSkin.dll" @refs 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiSkin.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiWheelPixels.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiSizing.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiFrame.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiTrayLabels.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiChat.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/DeepSeekSession.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/DeepSeekKey.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/DanceSelection.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiDance.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiSinging.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/SingerRig.cs' 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/VocalMic.cs'
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}

Add-Type -Path "_核对记录/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll"
$reader=[Mono.Cecil.ReaderParameters]::new()
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($hostBase)
$resolver.AddSearchDirectory($bin)
$resolver.AddSearchDirectory($managed)
$reader.AssemblyResolver=$resolver
$reader.ReadSymbols=$true
$dst=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$hostBase/Assembly-CSharp.dll",$reader)
$reader.ReadSymbols=$false
$src=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bin/TianyiSkin.dll",$reader)
$module=$dst.MainModule
$op=[Mono.Cecil.Cil.OpCodes]
$link=$src.MainModule.GetType('TianyiSkin')

$target=$module.GetType('MenuActions').Methods | Where-Object Name -eq 'Start'
$method=$link.Methods | Where-Object Name -eq 'Attach'
$signature=[Mono.Cecil.MethodReference]::new('Attach',$module.TypeSystem.Void,$module.ImportReference($link))
$signature.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($module.GetType('MenuActions')))
if($signature.FullName -ne $method.FullName){throw "signature mismatch"}
$il=$target.Body.GetILProcessor()
$first=$target.Body.Instructions[0]
$il.InsertBefore($first,$il.Create($op::Ldarg_0))
$il.InsertBefore($first,$il.Create($op::Call,$signature))
# Mirror the source changes in AvatarAnimatorController for the prebuilt player.
$avatar=$module.GetType('AvatarAnimatorController')
$picker=$src.MainModule.GetType('TianyiDance')
function Get-DanceMethodReference([string]$name){
    $fn=$picker.Methods|Where-Object Name -eq $name
    $r=[Mono.Cecil.MethodReference]::new($fn.Name,$module.ImportReference($fn.ReturnType),$module.ImportReference($picker))
    foreach($param in $fn.Parameters){
        $pt=if($param.ParameterType.Name -eq 'AvatarAnimatorController'){$avatar}else{$module.ImportReference($param.ParameterType)}
        $r.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($pt))
    }
    if($r.FullName -ne $fn.FullName){throw "Dance signature: $name"}
    return $r
}
foreach($pair in @(@('CheckForSound','IsMovementBlocked','BlockMusic'),@('StartDancing','Range','PickStart'))){
    $fn=$avatar.Methods | Where-Object Name -eq $pair[0]
    $ed=$fn.Body.GetILProcessor()
    $calls=@($fn.Body.Instructions | Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.Name -eq $pair[1]})
    if($calls.Count -ne 1){throw "Dance call: $pair"}
    $ed.InsertBefore($calls[0],$ed.Create($op::Ldarg_0))
    $calls[0].Operand=Get-DanceMethodReference $pair[2]
}
$fn=$avatar.Methods|Where-Object Name -eq 'Update'
$ed=$fn.Body.GetILProcessor()
# Both reads already receive 'this'. Replace only these two blend weights in
# Update, preserving the saved flag, OnEnable and the other character systems.
$modes=@($fn.Body.Instructions | Where-Object {
    $_.OpCode -eq $op::Ldfld -and $_.Operand.FullName -eq 'System.Boolean AvatarAnimatorController::enableHusbandoMode'
})
if($modes.Count -ne 2){throw 'Unexpected avatar mode reads in Update'}
$modeHook=Get-DanceMethodReference 'UseHusbando'
if($modeHook.FullName -ne 'System.Boolean TianyiDance::UseHusbando(AvatarAnimatorController)'){throw 'Incorrect dance mode signature'}
for($i=0;$i -lt 2;$i++){
    $read=$modes[$i]
    if($read.Previous.OpCode -ne $op::Ldarg_0 -or $read.Previous.Previous.Operand.Name -ne @('isFemaleParam','isMaleParam')[$i]){
        throw 'Unexpected avatar blend weight layout'
    }
    $read.OpCode=$op::Call
    $read.Operand=$modeHook
}
$first=$fn.Body.Instructions[0]
$ed.InsertBefore($first,$ed.Create($op::Ldarg_0))
$ed.InsertBefore($first,$ed.Create($op::Call,(Get-DanceMethodReference 'Preview')))
$ed.InsertBefore($first,$ed.Create($op::Brfalse,$first))
$ed.InsertBefore($first,$ed.Create($op::Ret))
$rem=$fn.Body.Instructions|Where-Object {$_.OpCode -eq $op::Rem -and $_.Previous.Operand.Name -eq 'DANCE_CLIP_COUNT'}
$branch=$rem.Next.Next.Next
$zero=$branch.Next.Next.Next.Next
if($rem.Next.OpCode -ne $op::Stloc_1 -or $branch.OpCode -ne $op::Brtrue_S -or
   $zero.OpCode -ne $op::Ldc_R4 -or $zero.Next.Operand.Name -ne 'SetFloat'){throw 'Dance transition shape changed'}
$ed.InsertBefore($rem,$ed.Create($op::Ldarg_0))
$rem.OpCode=$op::Call
$rem.Operand=Get-DanceMethodReference 'Advance'
$ed.InsertBefore($branch,$ed.Create($op::Ldarg_0))
$ed.InsertBefore($branch,$ed.Create($op::Call,(Get-DanceMethodReference 'Blend')))
$ed.Replace($zero,$ed.Create($op::Ldloc_1))
$ed.InsertBefore($branch.Next.Next.Next.Next.Next,$ed.Create($op::Conv_R4))
# Add the singer to the native expression pass; leave all other expressions intact.
function Get-SongMethodReference([string]$name){
    $linkType=$src.MainModule.GetType('TianyiSinging')
    $fn=$linkType.Methods|Where-Object Name -eq $name
    $r=[Mono.Cecil.MethodReference]::new($fn.Name,$module.ImportReference($fn.ReturnType),$module.ImportReference($linkType))
    foreach($param in $fn.Parameters){
        $pt=if($param.ParameterType.Name -in 'AvatarAnimatorController','UniversalBlendshapes'){$module.GetType($param.ParameterType.Name)}else{$module.ImportReference($param.ParameterType)}
        $r.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($pt))
    }
    if($r.FullName -ne $fn.FullName){throw "Song signature: $name"}
    return $r
}
$face=$module.GetType('UniversalBlendshapes').Methods|Where-Object Name -eq LateUpdate
$ed=$face.Body.GetILProcessor()
$first=$face.Body.Instructions[0]
$ed.InsertBefore($first,$ed.Create($op::Ldarg_0))
$ed.InsertBefore($first,$ed.Create($op::Call,(Get-SongMethodReference 'Perform')))
$get=$face.Body.Instructions|Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.Name -eq 'GetInputValue'}
if($get.Previous.OpCode -ne $op::Ldloc_2 -or $get.Next.OpCode -ne $op::Dup){throw 'Unexpected viseme layout'}
$dup=$get.Next
$ed.InsertBefore($dup,$ed.Create($op::Ldloc_2))
$ed.InsertBefore($dup,$ed.Create($op::Ldarg_0))
$ed.InsertBefore($dup,$ed.Create($op::Call,(Get-SongMethodReference 'Vowel')))
$disable=$avatar.Methods|Where-Object Name -eq OnDisable
$ed=$disable.Body.GetILProcessor()
$first=$disable.Body.Instructions[0]
$ed.InsertBefore($first,$ed.Create($op::Ldarg_0))
$ed.InsertBefore($first,$ed.Create($op::Call,(Get-SongMethodReference 'Release')))
# Existing player only. Prevent the legacy local prompt binder from reading
# or creating a local model prompt file before MenuActions.Start.
$binder=$module.GetType('AISystemPromptBinder').Methods | Where-Object Name -eq 'Awake'
$binderIL=$binder.Body.GetILProcessor()
$binderIL.InsertBefore($binder.Body.Instructions[0],$binderIL.Create($op::Ret))
# Only localize the string argument to AppendMenuW. Do not change the separator,
# the command lookup keys, or the callbacks created by SystemTray.BuildMenu.
$tray=$module.GetType('Utils.TrayIcon').Methods | Where-Object Name -eq 'ShowContextMenu'
$append=@($tray.Body.Instructions | Where-Object {
    $_.OpCode -eq $op::Call -and $_.Operand.Name -eq 'AppendMenu' -and
    $_.Previous.OpCode -eq $op::Ldfld -and $_.Previous.Operand.Name -eq 'Item1'
})
if($append.Count -ne 1){throw 'Unexpected Windows tray menu implementation'}
$display=$src.MainModule.GetType('TianyiTrayLabels').Methods | Where-Object Name -eq 'Display'
$trayIL=$tray.Body.GetILProcessor()
$trayIL.InsertBefore($append[0],$trayIL.Create($op::Call,$module.ImportReference($display)))
# Keep the scene texture as a fallback for missing or unreadable artwork.
$awake=$module.GetType('SystemTray').Methods | Where-Object Name -eq 'Awake'
$icon=@($awake.Body.Instructions|Where-Object {$_.OpCode -eq $op::Ldfld -and $_.Operand.FullName -eq 'UnityEngine.Texture2D SystemTray::icon'})
if($icon.Count -ne 1){throw 'Unexpected tray texture field'}
$getIcon=$link.Methods|Where-Object Name -eq 'TrayIcon'
$ed=$awake.Body.GetILProcessor()
$ed.InsertAfter($icon[0],$ed.Create($op::Call,$module.ImportReference($getIcon)))
foreach($ref in $src.MainModule.GetMemberReferences()){
    if(!$ref.Resolve()){throw "Missing runtime API $ref"}
}
$writer=[Mono.Cecil.WriterParameters]::new()
$writer.WriteSymbols=$true
$writer.DeterministicMvid=$true
$writer.Timestamp=[uint32]0
$dst.Write("$bin/Assembly-CSharp.dll",$writer)
$dst.Dispose()
$src.Dispose()
$before=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$hostBase/Assembly-CSharp.dll")
$reader.ReadSymbols=$true
$after=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bin/Assembly-CSharp.dll",$reader)
$changed=0
$checked=0
foreach($t in $before.MainModule.GetTypes()){
    $newType=$after.MainModule.GetType($t.FullName)
    if(!$newType){throw "Missing type $($t.FullName)"}
    for($i=0;$i -lt $t.Methods.Count;$i++){
        $m=$t.Methods[$i]
        $nm=$newType.Methods[$i]
        if($m.FullName -ne $nm.FullName){throw 'Method mismatch'}
        if(!$m.HasBody){continue}
        if($nm.Body.Instructions.Count -ne $m.Body.Instructions.Count){
            if($m.FullName -in 'System.Void UniversalBlendshapes::LateUpdate()','System.Void AvatarAnimatorController::OnDisable()'){
                $expected=if($m.Name -eq 'LateUpdate'){'Perform,Vowel'}else{'Release'}
                $songCalls=@($nm.Body.Instructions|Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.DeclaringType.Name -eq 'TianyiSinging'})
                if(($songCalls.Operand.Name -join ',') -ne $expected){throw "Incorrect singer hook $m"}
                foreach($call in $songCalls){if(!$call.Operand.Resolve()){throw "Unresolved singer hook $call"}}
                $changed++
                continue
            }
            if($t.FullName -eq 'AvatarAnimatorController'){
                $expected=@{Update='Preview,UseHusbando,UseHusbando,Advance,Blend';CheckForSound='BlockMusic';StartDancing='PickStart'}[$m.Name]
                $danceCalls=@($nm.Body.Instructions|Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.DeclaringType.Name -eq 'TianyiDance'})
                if(!$expected -or ($danceCalls.Operand.Name -join ',') -ne $expected){throw "Incorrect dance hook $m"}
                foreach($call in $danceCalls){if(!$call.Operand.Resolve()){throw "Unresolved dance hook $call"}}
                $changed++
                continue
            }
            if($t.FullName -eq 'AISystemPromptBinder' -and $m.Name -eq 'Awake'){
                if($nm.Body.Instructions[0].OpCode -ne $op::Ret -or
                   $nm.Body.Instructions.Count -ne $m.Body.Instructions.Count+1){throw 'Legacy AI binder is still enabled'}
                $changed++
                continue
            }
            if($t.FullName -eq 'SystemTray' -and $m.Name -eq 'Awake'){
                $call=@($nm.Body.Instructions|Where-Object {$_.OpCode -eq $op::Call -and $_.Operand.FullName -eq 'UnityEngine.Texture2D TianyiSkin::TrayIcon(UnityEngine.Texture2D)'})
                if($call.Count -ne 1 -or $call[0].Previous.Operand.Name -ne 'icon' -or !$call[0].Operand.Resolve() -or
                   $nm.Body.Instructions.Count -ne $m.Body.Instructions.Count+1){throw 'Incorrect tray icon call'}
                $changed++
                continue
            }
            if($t.FullName -eq 'Utils.TrayIcon' -and $m.Name -eq 'ShowContextMenu'){
                $labelCall=@($nm.Body.Instructions | Where-Object {
                    $_.OpCode -eq $op::Call -and $_.Operand.DeclaringType.Name -eq 'TianyiTrayLabels'
                })
                if($labelCall.Count -ne 1 -or $labelCall[0].Next.Operand.Name -ne 'AppendMenu' -or
                   $labelCall[0].Previous.Operand.Name -ne 'Item1' -or !$labelCall[0].Operand.Resolve() -or
                   $nm.Body.Instructions.Count -ne $m.Body.Instructions.Count+1){throw 'Incorrect tray translation call'}
                $changed++
                continue
            }
            if($t.Name -ne 'MenuActions' -or $m.Name -ne 'Start'){throw $m.FullName}
            if($nm.Body.Instructions.Count -ne $m.Body.Instructions.Count+2){throw 'Unexpected hook length'}
            $entry=$nm.Body.Instructions|Select-Object -First 2|Where-Object OpCode -eq $op::Call
            if($entry.Operand.DeclaringType.Name -ne 'TianyiSkin' -or !$entry.Operand.Resolve()){throw "Cannot resolve hook $m"}
            $changed++
        }else{
            if([string]::Join("§",[string[]]$m.Body.Instructions) -cne [string]::Join("§",[string[]]$nm.Body.Instructions)){throw "Other method changed $m"}
            $checked++
        }
    }
}
if($changed -ne 9){throw "Expected four UI, three dance and two singer methods"}
Write-Output "PASS $changed UI hooks, $checked other method bodies identical"
$before.Dispose()
$after.Dispose()
$resolver.Dispose()
if($CheckOnly){exit 0}
$out="$PWD/Unity-大字版"
if(Test-Path -LiteralPath $out){
    # Existing installations keep all models, settings, artwork and player files.
    # Only upgrade from the verified current desktop player.
    $dest="$out/MateEngineX_Data/Managed"
    $legacy=[ordered]@{
        'TianyiSkin.dll'='566AD4AEC95269AFB24C6761D158E0E5B535919866A8748715157FEC7FD9DA0C'
        'Assembly-CSharp.pdb'='311ECD697DC76BE5233F4CE2044F7DE52DD3A16F6627DF98450C6B5202F5F4A3'
        'Assembly-CSharp.dll'='619B172EF400B452E3E477D397067BA3E3B94F607EE86E64EA2779E104E1F327'
    }
    $upgrade=(Get-FileHash -LiteralPath "$dest/Assembly-CSharp.dll").Hash -ne (Get-FileHash -LiteralPath "$bin/Assembly-CSharp.dll").Hash
    $names=if($upgrade){$legacy.Keys}else{'TianyiSkin.dll'}
    $plan=foreach($name in $names){
        $file="$dest/$name"
        $old=(Get-FileHash -LiteralPath $file).Hash
        $new=(Get-FileHash -LiteralPath "$bin/$name").Hash
        if($upgrade -and $old -ne $legacy[$name]){throw "Unrecognised $name. No changes made."}
        if($old -eq $new){continue}
        $base=if($name -eq 'TianyiSkin.dll'){'TianyiSkin'}else{$name}
        [pscustomobject]@{File=$file;Source="$bin/$name";Old=$old;New=$new;Backup="$bin/$base-$old.bak";Stage="$bin/$base-$new.stage"}
    }
    # Stage and verify the entire set before replacing anything. Install the
    # compatible UI library first so the new host always has its dependencies.
    foreach($item in $plan){
        if(!(Test-Path -LiteralPath $item.Backup)){[System.IO.File]::Copy($item.File,$item.Backup)}
        if((Get-FileHash -LiteralPath $item.Backup).Hash -ne $item.Old){throw "Backup mismatch: $($item.File)"}
        [System.IO.File]::Copy($item.Source,$item.Stage,$true)
        if((Get-FileHash -LiteralPath $item.Stage).Hash -ne $item.New){throw "Staging mismatch: $($item.File)"}
    }
    $installed=[System.Collections.Stack]::new()
    try{
        $png="$out/MateEngineX_Data/StreamingAssets/TianyiSkin/icons/app.png"
        if(!(Test-Path -LiteralPath $png) -or (Get-FileHash $png).Hash -ne (Get-FileHash "$skin/icons/app.png").Hash){
            Copy-Item -LiteralPath "$skin/icons/app.png" -Destination $png -Force
        }
        foreach($item in $plan){
            if((Get-FileHash -LiteralPath $item.File).Hash -ne $item.Old){throw "Changed during staging: $($item.File)"}
            [System.IO.File]::Move($item.Stage,$item.File,$true)
            $installed.Push($item)
            if((Get-FileHash -LiteralPath $item.File).Hash -ne $item.New){throw "Installed hash mismatch: $($item.File)"}
        }
    }catch{
        $cause=$_
        while($installed.Count){
            $item=$installed.Pop()
            try{
                [System.IO.File]::Copy($item.Backup,$item.Stage,$true)
                if((Get-FileHash -LiteralPath $item.Stage).Hash -ne $item.Old){throw 'Rollback staging mismatch'}
                [System.IO.File]::Move($item.Stage,$item.File,$true)
                if((Get-FileHash -LiteralPath $item.File).Hash -ne $item.Old){throw 'Rollback hash mismatch'}
            }catch{Write-Warning "Restore $($item.File) from $($item.Backup): $_"}
        }
        throw $cause
    }
    Write-Output "PASS verified existing installation ($($installed.Count) files updated in place)"
    exit 0
}
if(!(Test-Path "$skin/wheel/rim.png")){throw "Skin not found"}
Copy-Item -LiteralPath $app.Path -Destination $out -Recurse
Copy-Item -LiteralPath "$PSScriptRoot/DeepSeek使用说明.txt" -Destination $out
Copy-Item -LiteralPath "$PSScriptRoot/舞蹈筛选说明.txt" -Destination $out
Copy-Item -LiteralPath "$PSScriptRoot/持麦演唱说明.txt" -Destination $out
$dest="$out/MateEngineX_Data/Managed"
foreach($name in 'Assembly-CSharp.dll','Assembly-CSharp.pdb','TianyiSkin.dll'){Copy-Item -LiteralPath "$bin/$name" -Destination "$dest/$name" -Force}
$ui="$out/MateEngineX_Data/StreamingAssets/TianyiSkin"
New-Item -ItemType Directory -Path $ui|Out-Null
Copy-Item "$skin/*" -Destination $ui -Recurse -Exclude '*.meta'
if(Test-Path "$ui/art"){throw 'Art was not requested'}
foreach($id in 'icons/chat_white','controls/pill_aqua','controls/pill_milk','controls/input','background/chat'){
    if(!(Test-Path "$ui/$id.png")){throw "Missing chat UI asset $id"}
}
foreach($name in 'Assembly-CSharp.dll','Assembly-CSharp.pdb','TianyiSkin.dll'){
    if((Get-FileHash "$bin/$name").Hash -ne (Get-FileHash "$dest/$name").Hash){throw "Package mismatch $name"}
}
foreach($p in Get-ChildItem $app -File -Recurse){
    $rel=$p.FullName.Substring($app.Path.Length+1)
    if($rel -in 'MateEngineX_Data\Managed\Assembly-CSharp.dll','MateEngineX_Data\Managed\Assembly-CSharp.pdb'){continue}
    if((Get-FileHash -LiteralPath $p.FullName).Hash -ne (Get-FileHash -LiteralPath "$out/$rel").Hash){throw "Unexpected file change $rel"}
}
python -X utf8 "$PSScriptRoot/图标/写入图标.py"
if($LASTEXITCODE){throw 'Could not package Windows icon'}
[System.IO.File]::Move("$bin/MateEngineX.icon.stage","$out/MateEngineX.exe",$true)
Write-Output "PASS $out/MateEngineX.exe"
