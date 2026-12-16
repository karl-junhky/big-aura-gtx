@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 1.0 -NoTimes -IniName settings-fps-8gb-1080p.ini -CardBudget 6800 -StreamBudget 1400 -CardOver 2 -KeepSmall 128 -KeptMips 64 -CardCopiesMb 256 -TexBlock 16 -CopySlabMb 4 -CardHeapMb 64 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -FrameRate 60 -PipelineWorkers 4
pause
