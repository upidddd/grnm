@echo off
rem build.cmd          the loader, into Mods\
rem build.cmd MyMod    the loader and Mods\MyMod, into GrannyMods\MyMod.grnm
if "%~1"=="" (
  dotnet build -c Release "%~dp0Loader\GrannyModLoader.csproj"
  if errorlevel 1 exit /b 1
  echo Done: Mods\GrannyModLoader.dll
  exit /b 0
)
if not exist "%~dp0Mods\%~1\Mod.csproj" ( echo No mod called %~1 in Mods\ & exit /b 1 )
dotnet build -c Release "%~dp0Mods\%~1\Mod.csproj"
if errorlevel 1 exit /b 1
echo Done: GrannyMods\%~1.grnm
