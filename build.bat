@echo off
setlocal
cd /d "%~dp0"

rem ---- C# compiler bundled with Windows (.NET Framework 4.x) ----
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto nocsc

if not exist dist mkdir dist

echo [1/2] Building RightClickChanger.exe ...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:src\icon.ico /win32manifest:src\app.manifest /out:dist\RightClickChanger.exe /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll src\Program.cs
if errorlevel 1 goto buildfail
echo       OK: dist\RightClickChanger.exe

rem ---- Inno Setup (optional) ----
set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC goto noiscc

echo [2/2] Building installer ...
"%ISCC%" /Q installer\installer.iss
if errorlevel 1 goto buildfail
echo       OK: output\RightClickChanger_Setup.exe
goto end

:nocsc
echo ERROR: csc.exe (.NET Framework 4.x) was not found.
goto end

:noiscc
echo [2/2] Inno Setup 6 was not found. Skipped installer creation.
echo       Install it from https://jrsoftware.org/isdl.php and run build.bat again,
echo       or open installer\installer.iss in Inno Setup and press Compile.
goto end

:buildfail
echo Build failed.

:end
echo.
pause
