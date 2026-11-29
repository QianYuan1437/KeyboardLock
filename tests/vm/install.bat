@echo off
rem Guest-only installation. install.bat is copied into the disposable VM OEM image.
if /i not "%~dp0"=="C:\OEM\" exit /b 2
cd /d C:\OEM
echo INSTALL guest>COM2
install-interception.exe /install > install.log 2>&1
type install.log > COM2
reg add "HKLM\Software\Microsoft\Windows\CurrentVersion\RunOnce" /v KeyboardLockGuest /t REG_SZ /d C:\OEM\Guest.exe /f
rem Finish automatic setup before restarting the guest.
shutdown /r /t 75 /c "Activate the keyboard filter in the disposable test guest"
