@echo off
rem build.cmd          the loader, into Mods\
rem build.cmd MyMod    the loader and Mods\MyMod, into GrannyMods\MyMod.grnm
where dotnet >nul 2>nul
if errorlevel 1 (
  echo dotnet not found. Install the .NET 8 SDK from https://dotnet.microsoft.com/download
  exit /b 1
)
if not exist "%~dp0..\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll" (
  echo MelonLoader not found in %~dp0..\MelonLoader, or the game was not started once with it.
  echo Put this folder inside the Granny folder, install MelonLoader and start the game once.
  exit /b 1
)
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
