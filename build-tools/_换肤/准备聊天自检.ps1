param([switch]$Dance,[switch]$Singer,[switch]$Readability,[switch]$TypeScale,[switch]$Skirt)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$bin="$PSScriptRoot/build"
$test="$bin/ChatSmoke"
if(!(Test-Path $test)){
    Copy-Item -LiteralPath 'Unity-大字版' -Destination $test -Recurse
}
$data="$test/MateEngineX_Data"
Copy-Item -LiteralPath 'Mate-Engine-Lite/Assets/StreamingAssets/TianyiSkin/icons/app.png' -Destination "$data/StreamingAssets/TianyiSkin/icons/app.png" -Force
$m="$data/Managed"
foreach($name in 'Assembly-CSharp.dll','Assembly-CSharp.pdb'){Copy-Item -LiteralPath "$bin/$name" -Destination "$m/$name" -Force}
Add-Type -Path "_核对记录/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll"
$reader=[Mono.Cecil.ReaderParameters]::new()
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($m)
$reader.AssemblyResolver=$resolver
$skin=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bin/TianyiSkin.dll",$reader)
# All credential calls in this test use a fresh nonexistent test identifier.
$testTarget='TianyiSmoke/'+[guid]::NewGuid().ToString()
$changes=0
foreach($method in $skin.MainModule.GetType('DeepSeekKey').Methods){
    foreach($i in $method.Body.Instructions){
        if($i.OpCode.Name -eq 'ldstr' -and $i.Operand -like 'TianyiDesk/*'){$i.Operand=$testTarget;$changes++}
    }
}
if($changes -ne 3){throw "Credential isolation failed"}
if($TypeScale){
    $n=0
    foreach($fn in $skin.MainModule.GetType('TianyiTypography').Methods){
        if(!$fn.HasBody){continue}
        foreach($i in $fn.Body.Instructions){
            if($i.OpCode.Name -eq 'ldstr' -and $i.Operand -eq 'Tianyi.UnityUI.FontPercent'){
                $i.Operand='Tianyi.Test.FontPercent'
                $n++
            }
        }
    }
    if($n -ne 2){throw 'Font prefs not isolated'}
}
if($Dance -or $TypeScale){
    $replaced=0
    $modes=0
    $ranges=0
    foreach($type in $skin.MainModule.GetTypes()){
        foreach($method in $type.Methods){
            if(!$method.HasBody){continue}
            foreach($i in $method.Body.Instructions){
                if($i.OpCode.Name -eq 'ldstr' -and $i.Operand -eq 'Tianyi.Dance.Selection.v1'){
                    $i.Operand='Tianyi.Test.Dance.Selection'
                    $replaced++
                }
                if($i.OpCode.Name -eq 'ldstr' -and $i.Operand -eq 'Tianyi.Performance.Sing.v1'){
                    $i.Operand='Tianyi.Test.Sing.Mode'
                    $modes++
                }
                if($i.OpCode.Name -eq 'ldstr' -and $i.Operand -eq 'Tianyi.Performance.Range.v1'){
                    $i.Operand='Tianyi.Test.Sing.Range'
                    $ranges++
                }
            }
        }
    }
    if($replaced -ne 2 -or $modes -ne 2 -or $ranges -ne 2){throw 'Performance preferences not isolated'}
}
$skin.Write("$m/TianyiSkin.dll")
$skin.Dispose()
$resolver.Dispose()
$csc=Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$refs=foreach($name in 'mscorlib','System','System.Core','UnityEngine.CoreModule','UnityEngine.TextRenderingModule','UnityEngine.UIModule','UnityEngine.UI','Assembly-CSharp','TianyiSkin'){"/r:$m/$name.dll"}
$refs+="/r:$m/UnityEngine.AnimationModule.dll"
$source=if($Dance){'_换肤/DanceSmoke.cs'}else{'_换肤/ChatSmoke.cs'}
if($Readability){
    $refs+='/define:CHECK_TEXT'
    $refs+="/r:$m/UnityEngine.ImageConversionModule.dll"
}
if($TypeScale){
    $source='_换肤/FontSmoke.cs'
    $refs+="/r:$m/UnityEngine.PhysicsModule.dll"
    foreach($dll in 'UnityEngine.ImageConversionModule','Unity.TextMeshPro','UnityEngine.TextCoreTextEngineModule','UnityEngine.TextCoreFontEngineModule'){
        $refs+="/r:$m/$dll.dll"
    }
}
if($Singer){
    if(!$Dance){throw 'Use -Dance with -Singer'}
    $source=@($source,'_换肤/SingSmoke.cs')
    $refs+='/define:CHECK_SING'
    $refs+="/r:$m/FastSpringBone10.dll"
    foreach($dll in 'UnityEngine.ImageConversionModule','VRM10','UniGLTF','VrmLib','VRM','UnityEngine.PhysicsModule','UnityEngine.AssetBundleModule'){
        $refs+="/r:$m/$dll.dll"
    }
}
if($Skirt){
    $source='_换肤/SkirtSmoke.cs'
    foreach($dll in 'FastSpringBone10','SpringBoneJobs','UnityEngine.ImageConversionModule','VRM10','UniGLTF','VrmLib','VRM','UnityEngine.PhysicsModule','UnityEngine.AssetBundleModule'){
        $refs+="/r:$m/$dll.dll"
    }
}
$inputs=@($source)
dotnet $csc /noconfig /nostdlib+ /target:library /langversion:9 /nologo /optimize+ /utf8output "/out:$m/ChatSmoke.dll" @refs @inputs
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
$manifest=Get-Content -Raw 'Unity-大字版/MateEngineX_Data/ScriptingAssemblies.json' |ConvertFrom-Json
$manifest.names+=@('TianyiSkin.dll','ChatSmoke.dll')
$manifest.types+=@(16,16)
$manifest|ConvertTo-Json -Compress|Set-Content "$data/ScriptingAssemblies.json" -Encoding utf8NoBOM
$init=Get-Content -Raw 'Unity-大字版/MateEngineX_Data/RuntimeInitializeOnLoads.json' |ConvertFrom-Json
$init.root+=@([pscustomobject]@{assemblyName='ChatSmoke';nameSpace='';className='ChatSmoke';methodName='Run';loadTypes=1;isUnityClass=$false})
$init|ConvertTo-Json -Depth 5 -Compress|Set-Content "$data/RuntimeInitializeOnLoads.json" -Encoding utf8NoBOM
Write-Output "Prepared isolated player test"
