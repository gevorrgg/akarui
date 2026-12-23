@echo off
rem Builds Akarui and opens it at http://localhost:8321/
cd /d "%~dp0"
where node >nul 2>nul || set "PATH=%PATH%;%ProgramFiles%\nodejs"
if not exist node_modules call npm ci || goto failed
call npm run build || goto failed
call npm run preview -- --open || goto failed
exit /b 0

:failed
pause
exit /b 1
