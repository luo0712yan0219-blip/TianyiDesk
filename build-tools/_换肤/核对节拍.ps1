param([switch]$Detail,[switch]$ReportOnly)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
# Exercise the actual meter processing code with deterministic, silent level traces.
$source=Get-Content -Raw -LiteralPath 'Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Settings/TianyiSinging.cs'
$start=$source.IndexOf('internal sealed class SongBeat')
$tests=Get-Content -Raw -LiteralPath '_换肤/BeatCheck.cs'
if($start -lt 0){throw 'Missing rhythm code'}
$end=$source.IndexOf('public static class TianyiSinging')
Add-Type -TypeDefinition ($tests+"`n"+$source.Substring($start,$end-$start)) -CompilerOptions '/optimize'
[BeatCheck]::Run($Detail.IsPresent,$ReportOnly.IsPresent)
