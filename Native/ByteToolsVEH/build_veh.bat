@echo off
cd /d "%~dp0"

set "VSINST=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer"
if not exist "%VSINST%\vswhere.exe" goto :novs

pushd "%VSINST%"
set "VSDIR="
for /f "usebackq delims=" %%i in (`vswhere.exe -latest -prerelease -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSDIR=%%i"
popd

if not defined VSDIR goto :notools
echo Found Visual Studio: %VSDIR%
echo.

echo === Building ByteToolsVeh64.dll (x64) ===
setlocal
set "PATH=%SystemRoot%\System32;%SystemRoot%\System32\Wbem;%SystemRoot%\System32\WindowsPowerShell\v1.0"
set "INCLUDE="
set "LIB="
call "%VSDIR%\VC\Auxiliary\Build\vcvarsall.bat" x64
if errorlevel 1 goto :fail
cl /nologo /LD /O2 /MT /EHsc veh_agent.cpp /Fe:ByteToolsVeh64.dll
if errorlevel 1 goto :fail
endlocal

echo.
echo === Building ByteToolsVeh32.dll (x86) ===
setlocal
set "PATH=%SystemRoot%\System32;%SystemRoot%\System32\Wbem;%SystemRoot%\System32\WindowsPowerShell\v1.0"
set "INCLUDE="
set "LIB="
call "%VSDIR%\VC\Auxiliary\Build\vcvarsall.bat" x86
if errorlevel 1 goto :fail
cl /nologo /LD /O2 /MT /EHsc veh_agent.cpp /Fe:ByteToolsVeh32.dll
if errorlevel 1 goto :fail
endlocal

del /q veh_agent.obj ByteToolsVeh64.lib ByteToolsVeh64.exp ByteToolsVeh32.lib ByteToolsVeh32.exp 2>nul
echo.
echo [SUCCESS] Built ByteToolsVeh64.dll and ByteToolsVeh32.dll
echo Copy ByteToolsVeh64.dll (and ByteToolsVeh32.dll for 32-bit games) next to ByteTools.exe.
pause
exit /b 0

:novs
echo [ERROR] vswhere.exe not found at "%VSINST%".
pause
exit /b 1

:notools
echo [ERROR] MSVC C++ build tools not found.
echo Open Visual Studio Installer and install the "Desktop development with C++" workload.
pause
exit /b 1

:fail
echo.
echo [FAILED] Build error above.
pause
exit /b 1