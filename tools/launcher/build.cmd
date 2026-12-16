@echo off
call "%~1" >nul
if errorlevel 1 exit /b 1
rc.exe /nologo /fo "%~2\launcher.res" "tools\launcher\launcher.rc"
if errorlevel 1 exit /b 1
cl.exe /nologo /W4 /WX /GS- /Zl /utf-8 /c "tools\launcher\launcher.c" /Fo"%~2\launcher.obj"
if errorlevel 1 exit /b 1
link.exe /nologo /NODEFAULTLIB /SUBSYSTEM:WINDOWS /ENTRY:LauncherEntry /OUT:"%~3" "%~2\launcher.obj" "%~2\launcher.res" kernel32.lib user32.lib
exit /b %errorlevel%
