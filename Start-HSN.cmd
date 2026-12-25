@echo off
setlocal EnableExtensions
pushd "%~dp0" || exit /b 1
if not exist "%~dp0start\local.ps1" (
  echo Extract the whole GitHub ZIP before starting.
  pause
  exit /b 1
)
set "PATH=%ProgramFiles%\PowerShell\7;%ProgramFiles%\dotnet;%ProgramFiles%\nodejs;%LOCALAPPDATA%\Programs\Ollama;%PATH%"
set "NEEDED="
where pwsh.exe >nul 2>&1 || set "NEEDED=1"
where dotnet.exe >nul 2>&1 || set "NEEDED=1"
where node.exe >nul 2>&1 || set "NEEDED=1"
where npm.cmd >nul 2>&1 || set "NEEDED=1"
where ollama.exe >nul 2>&1 || set "NEEDED=1"
if defined NEEDED (
  echo This project needs PowerShell 7, .NET 10 SDK, Node.js LTS and Ollama.
  echo You also need SQL Server Express or LocalDB with Windows authentication.
  echo See docs\setup.md for the software list, sizes and offline instructions.
  where winget.exe >nul 2>&1 || goto prerequisites
  choice /c YN /n /m "Install missing developer tools using WinGet? [Y/N] "
  if errorlevel 2 goto prerequisites
  where pwsh.exe >nul 2>&1 || call :install Microsoft.PowerShell
  where dotnet.exe >nul 2>&1 || call :install Microsoft.DotNet.SDK.10
  where node.exe >nul 2>&1 || call :install OpenJS.NodeJS.LTS
  where ollama.exe >nul 2>&1 || call :install Ollama.Ollama
)
where pwsh.exe >nul 2>&1 || goto prerequisites
pwsh.exe -NoLogo -NoProfile -File "%~dp0start\local.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo See docs\setup.md and the .local logs for troubleshooting.
  pause
)
popd
exit /b %RC%

:install
winget install --exact --id %1 --source winget
if errorlevel 1 echo Check the installer message above for %1.
exit /b

:prerequisites
echo After setup, open Start-HSN.cmd again. See docs\setup.md for details.
popd
pause
exit /b 1
