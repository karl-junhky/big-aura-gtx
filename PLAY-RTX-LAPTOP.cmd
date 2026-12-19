@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 0.667 -NoTimes -IniName settings-rtx-laptop.ini -CardBudget 4700 -StreamBudget 800 -CardOver 3 -KeepSmall 64 -KeptMips 32 -CardCopiesMb 192 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -PipelineWorkers 2 -FrameRate 40 -Tuned39 -Upscaler dlss
pause
