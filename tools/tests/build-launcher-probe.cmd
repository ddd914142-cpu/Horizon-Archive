@echo off
call "%~1" >nul
if errorlevel 1 exit /b 1
cl.exe /nologo /W4 /WX /GS- /Zl /utf-8 /c "tools\tests\launcher-probe.c" /Fo"%~2\probe.obj"
if errorlevel 1 exit /b 1
link.exe /nologo /NODEFAULTLIB /SUBSYSTEM:WINDOWS /ENTRY:LauncherEntry /OUT:"%~2\probe.exe" "%~2\probe.obj" kernel32.lib
exit /b %errorlevel%
