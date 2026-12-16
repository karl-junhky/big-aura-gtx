@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 0.667 -NoTimes -IniName settings-fps-4gb-turbo.ini -CardBudget 3450 -StreamBudget 850 -CardOver 3 -KeepSmall 48 -KeptMips 24 -CardCopiesMb 128 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -FrameRate 40 -PipelineWorkers 2
pause
