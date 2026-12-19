@echo off
echo TEST A: threads are not pinned to cores (LARP_CORES=free). Play 3 minutes in the same place, close the game, run SUMMARY-LAST-LOG.cmd.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\launch\play.ps1" -Scale 0.667 -NoTimes -IniName settings-rtx-laptop.ini -CardBudget 4700 -StreamBudget 800 -CardOver 3 -KeepSmall 64 -KeptMips 32 -CardCopiesMb 192 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -PipelineWorkers 2 -FrameRate 40 -Tuned39 -Upscaler dlss -Cores free
pause
