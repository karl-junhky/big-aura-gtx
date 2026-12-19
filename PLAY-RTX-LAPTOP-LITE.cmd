@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch\play.ps1" -Scale 0.58 -NoTimes -IniName settings-rtx-laptop-lite.ini -CardBudget 4700 -StreamBudget 700 -CardOver 3 -KeepSmall 64 -KeptMips 32 -CardCopiesMb 192 -TexBlock 16 -CopySlabMb 2 -CardHeapMb 32 -NoPipelineEvict -NoPlaceMove -LazyPipelines -MeshOpt -StripPost -ReflexOff -PipelineWorkers 2 -FrameRate 40 -Tuned39 -Upscaler dlss -NoGrid
pause
