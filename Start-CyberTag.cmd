@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Get the published Windows build the first time this launcher is run.
set "CACHE=%LOCALAPPDATA%\CyberTag\Launcher"
set "RELEASE=%CACHE%\v1.0.0"
if exist "%RELEASE%\Start-CyberTag.cmd" goto launch

if not exist "%CACHE%\" mkdir "%CACHE%"
if not exist "%CACHE%\" goto failed
set "STAGE=%CACHE%\download-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" || goto failed

set "URL=https://github.com/dvvpp/CyberTag/releases/download/v1.0.0/CyberTag-win-x64.zip"
set "HASH=bd27468b22c86912b38559c51cfd390d24ae750bac9d132c9f2f7edbda772afb"
echo Downloading CyberTag for Windows x64 (125 MB)...
curl.exe --fail --location --retry 2 --connect-timeout 15 --proto "=https" --output "%STAGE%\CyberTag-win-x64.zip" "%URL%"
if errorlevel 1 goto failed

certutil.exe -hashfile "%STAGE%\CyberTag-win-x64.zip" SHA256 | findstr.exe /i /x /c:"%HASH%" >nul
if errorlevel 1 (
    echo The downloaded file did not pass the SHA-256 check.
    goto failed
)

echo Extracting CyberTag...
tar.exe -xf "%STAGE%\CyberTag-win-x64.zip" -C "%STAGE%"
if errorlevel 1 goto failed
if not exist "%STAGE%\Start-CyberTag.cmd" goto failed
if not exist "%STAGE%\Admin\CyberTag.Admin.exe" goto failed
if not exist "%STAGE%\Web\CyberTag.Web.exe" goto failed
del /q "%STAGE%\CyberTag-win-x64.zip"
ren "%STAGE%" "v1.0.0"
if not exist "%RELEASE%\Start-CyberTag.cmd" goto failed

:launch
call "%RELEASE%\Start-CyberTag.cmd"
exit /b %errorlevel%

:failed
if defined STAGE if exist "%STAGE%\CyberTag-win-x64.zip" del /q "%STAGE%\CyberTag-win-x64.zip"
echo.
echo Could not prepare CyberTag. Check your internet connection and try again.
echo You can also download and extract CyberTag-win-x64.zip from GitHub Releases.
pause
exit /b 1
