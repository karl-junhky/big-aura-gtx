@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 0.34 -NoTimes -IniName settings-ghetto-60.ini -CardBudget 4850 -StreamBudget 600 -CardOver 4 -KeepSmall 64 -KeptMips 32 -CardCopiesMb 192 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -PipelineWorkers 2 -FrameRate 60 -NoDynLod -Ghetto
pause
