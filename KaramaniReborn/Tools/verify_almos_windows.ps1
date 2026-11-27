$ErrorActionPreference='Stop'
$almosProject=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$almosExe=Join-Path $almosProject 'Build\KaramaniReborn.exe'
$almosOutput=Join-Path $almosProject 'Review\characters\almos-hd\native'
New-Item -ItemType Directory -Path $almosOutput -Force | Out-Null
$almosLog=Join-Path $almosOutput 'player.log'
$almosArgs=@('-batchmode','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','--karamani-almos-verify','--karamani-output',('"{0}"' -f $almosOutput),'-logFile',('"{0}"' -f $almosLog))
$almosProcess=Start-Process -FilePath $almosExe -ArgumentList $almosArgs -WindowStyle Hidden -PassThru
if(-not $almosProcess.WaitForExit(120000)){Stop-Process -Id $almosProcess.Id;throw 'Bu denetimin başlattığı Álmos oyuncusu zaman aşımında kapatıldı.'}
if($almosProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $almosLog -SimpleMatch 'KARAMANI_ALMOS_PLAYER_SUCCESS' -Quiet)){throw "Álmos Windows kontrolü başarısız: $almosLog"}
Get-Content -LiteralPath (Join-Path $almosOutput 'verification.txt')
Write-Output 'ALMOS_WINDOWS_SUCCESS'
