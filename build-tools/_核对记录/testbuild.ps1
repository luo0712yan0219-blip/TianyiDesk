try{.\build.ps1 | Out-Null}catch{}
(Get-Content build/compile.log | Where-Object {$_ -like '*error*'}).Count
Get-Content build/compile.log | Where-Object {$_ -like '*error*'} | Select-Object -First 12
