$ErrorActionPreference='Stop'
$chapterProject=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$chapterExe=Join-Path $chapterProject 'Build\KaramaniReborn.exe'
$chapterOutput=Join-Path $chapterProject ('Review\almos-chapter\native-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $chapterOutput -Force | Out-Null
foreach($chapterPhase in @('write','read')) {
    $chapterLog=Join-Path $chapterOutput ('player-'+$chapterPhase+'.log')
    $chapterArgs=@('-batchmode','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','--karamani-almos-chapter-verify','--karamani-output',('"{0}"' -f $chapterOutput),'--karamani-phase',$chapterPhase,'-logFile',('"{0}"' -f $chapterLog))
    $chapterProcess=Start-Process -FilePath $chapterExe -ArgumentList $chapterArgs -WindowStyle Hidden -PassThru
    if(-not $chapterProcess.WaitForExit(120000)){Stop-Process -Id $chapterProcess.Id;throw 'Chapter audit timed out.'}
    if($chapterProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $chapterLog -SimpleMatch 'KARAMANI_ALMOS_CHAPTER_PLAYER_SUCCESS' -Quiet)){throw "Chapter Windows audit failed: $chapterLog"}
    Get-Content -LiteralPath (Join-Path $chapterOutput ('verification-'+$chapterPhase+'.txt'))
}
Write-Output "ALMOS_CHAPTER_WINDOWS_SUCCESS output=$chapterOutput"
