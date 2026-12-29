@echo off
REM Registruje pomocni zadatak SOM-Stop (gasi SOM elevated). Pokreni kao administrator.
set DIR=%~dp0
echo Registrujem SOM-Stop...
schtasks /create /tn "SOM-Stop" /xml "%DIR%som-stop.xml" /f
echo.
echo Gotovo. Mozes zatvoriti ovaj prozor.
pause
