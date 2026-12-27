param([string]$Base='upstream-player')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$managed=Join-Path $Base 'MateEngineX_Data\Managed'
$pr=[System.Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream([IO.File]::OpenRead("$managed\Assembly-CSharp.pdb"))
$rd=$pr.GetMetadataReader([System.Reflection.Metadata.MetadataReaderOptions]::Default)
$all=foreach($h in $rd.Documents){
  $d=$rd.GetDocument($h)
  $f=$rd.GetString($d.Name) -replace '^.*[\\/]Assets[\\/]','Assets/' -replace '\\','/'
  if(!$f.StartsWith('Assets/')){continue}
  $hash=[Convert]::ToHexString($rd.GetBlobBytes($d.Hash))
  $path=Join-Path $PWD "Mate-Engine/$f"
  $state='missing'
  if(Test-Path -LiteralPath $path){
    $sha=if($hash.Length -eq 64){'SHA256'}else{'SHA1'}
    $state=if((Get-FileHash -LiteralPath $path -Algorithm $sha).Hash -eq $hash){'match'}else{'diff'}
  }
  [pscustomobject]@{Path=$f; Status=$state; Expected=$hash}
}
$pr.Dispose()
$all | Export-Csv tools/comparison.csv -NoTypeInformation
$all | Group-Object Status | Format-Table Count,Name
$all | Where-Object Status -NE match | Select-Object -First 18 -ExpandProperty Path
