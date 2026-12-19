@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Prefer the local preview when installed.
if exist "%~dp0.local\Start-CyberTag.cmd" (
    call "%~dp0.local\Start-CyberTag.cmd"
    exit /b
)

rem Get the published Windows build the first time this launcher is run.
set "CACHE=%LOCALAPPDATA%\CyberTag\Launcher"
set "RELEASE=%CACHE%\v1.1.0"
if exist "%RELEASE%\Start-CyberTag.cmd" goto launch

if not exist "%CACHE%\" mkdir "%CACHE%"
if not exist "%CACHE%\" goto failed
set "STAGE=%CACHE%\download-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" || goto failed

set "URL=https://github.com/dvvpp/CyberTag/releases/download/v1.1.0/CyberTag-win-x64.zip"
set "HASH=f6e9e2b9c22dc536e7e8d3d8092c42e43dcbf002ff6d3ba4e4013b2a3a3abda7"
echo Downloading CyberTag for Windows x64 (133 MB)...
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
ren "%STAGE%" "v1.1.0"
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
