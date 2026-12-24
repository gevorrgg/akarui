@echo off
rem Builds Akarui and starts it: run windows, run web, run android or run linux.
rem Without a name: the Windows app.
setlocal
cd /d "%~dp0.."
where node >nul 2>nul || set "PATH=%PATH%;%ProgramFiles%\nodejs"
where node >nul 2>nul || goto nodeMissing
node scripts/run.ts %* || goto failed
exit /b 0

:nodeMissing
echo Node.js is missing: install it from https://nodejs.org/

:failed
rem Started by double click: keep the window open, so that the message can be read.
if "%~1"=="" pause
exit /b 1
