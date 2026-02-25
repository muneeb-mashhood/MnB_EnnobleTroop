@echo off
setlocal

call "%~dp0load-env.bat"

set "TOOL=%GAME_DIR%\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.SteamWorkshop.exe"
set "TEMPLATE=%~dp0WorkshopUpdate.xml.template"
set "OUTXML=%~dp0WorkshopUpdate.xml"

if not exist "%TOOL%" (
    echo Steam Workshop tool not found:
    echo %TOOL%
    pause
    exit /b 1
)

if not exist "%TEMPLATE%" (
    echo Workshop XML template not found:
    echo %TEMPLATE%
    pause
    exit /b 1
)

REM Determine module folder: prefer GAME_MODULE_DIR (may be set by .env), else default
if defined GAME_MODULE_DIR (
    set "MODULE_FOLDER=%GAME_MODULE_DIR%"
) else (
    set "MODULE_FOLDER=%GAME_DIR%\Modules\MnB_EnnobleTroop"
)

REM Escape ampersands for XML: replace & with &amp; using PowerShell
set "MODULE_FOLDER_ESC=%MODULE_FOLDER%"
for /f "usebackq delims=" %%A in (`powershell -NoProfile -Command "'%MODULE_FOLDER_ESC%'.Replace('&','&amp;')"`) do set "MODULE_FOLDER_ESC=%%A"

REM Generate final XML by replacing placeholders
powershell -NoProfile -ExecutionPolicy Bypass -Command "(Get-Content -Raw -Path '%TEMPLATE%') -replace '__MODULE_FOLDER__',[System.Text.RegularExpressions.Regex]::Escape('%MODULE_FOLDER_ESC%') -replace '__ITEM_ID__','0' -replace '__CHANGE_NOTES__','Automated update' | Set-Content -Path '%OUTXML%' -Encoding UTF8"

if not exist "%OUTXML%" (
    echo Failed to generate %OUTXML%
    pause
    exit /b 1
)

"%TOOL%" "%OUTXML%"
pause
