@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 0.667 -NoTimes -IniName settings-fps-30-cleanfast.ini -CardBudget 4850 -StreamBudget 1050 -CardOver 3 -KeepSmall 64 -KeptMips 32 -CardCopiesMb 192 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -FrameRate 40 -PipelineWorkers 2
pause
