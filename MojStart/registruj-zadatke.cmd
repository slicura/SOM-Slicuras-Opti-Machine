@echo off
REM Registruje elevated zadatke za MojStart. Pokreni kao administrator.
setlocal
set DIR=%~dp0

echo Registrujem MojStart-Pokretac...
schtasks /create /tn "MojStart-Pokretac" /xml "%DIR%ms-run.xml" /f
echo.
echo Registrujem MojStart-Stop...
schtasks /create /tn "MojStart-Stop" /xml "%DIR%ms-stop.xml" /f
echo.

echo Gasim trenutni (neelevated) MojStart...
taskkill /f /im MojStart.exe >nul 2>&1

echo Pokrecem MojStart s punim pravima...
schtasks /run /tn "MojStart-Pokretac"
echo.

echo Gotovo. Mozes zatvoriti ovaj prozor.
pause
