@echo off
setlocal
call "%~1\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
cl /nologo /O2 /MT /LD /DINTERCEPTION_EXPORT /D_CRT_SECURE_NO_WARNINGS /Fo"build\interception.obj" vendor\interception\interception.c /link /OUT:build\KeyboardLock\KeyboardLock.Filter.dll /IMPLIB:build\interception.lib
exit /b %ERRORLEVEL%
