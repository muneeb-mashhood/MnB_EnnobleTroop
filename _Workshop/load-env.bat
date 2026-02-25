@echo off
setlocal

REM Load .env from this repository root (one level above _Workshop)
set "ENV_FILE=%~dp0..\.env"
if exist "%ENV_FILE%" (
  for /f "usebackq eol=# delims=" %%A in ("%ENV_FILE%") do (
    if not "%%A"=="" set "%%A"
  )
)

if not defined GAME_DIR set "GAME_DIR=D:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord"
if not defined GAME_MODULE_DIR set "GAME_MODULE_DIR=%GAME_DIR%\Modules\MnB_EnnobleTroop"

endlocal & set "GAME_DIR=%GAME_DIR%" & set "GAME_MODULE_DIR=%GAME_MODULE_DIR%"
