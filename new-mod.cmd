@echo off
if "%~1"=="" ( echo Usage: new-mod.cmd MyModName & exit /b 1 )
if exist "%~dp0Mods\%~1" ( echo Mods\%~1 already exists & exit /b 1 )
xcopy /E /I /Q "%~dp0Template" "%~dp0Mods\%~1" >nul
if errorlevel 1 ( echo Could not copy Template to Mods\%~1 & exit /b 1 )
echo Created Mods\%~1
echo Edit Mod.cs and mod.json, then run:  build.cmd %~1
