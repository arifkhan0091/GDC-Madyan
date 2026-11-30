@echo off
setlocal
echo ========================================================
echo   CollegeMS Demo - Windows Firewall Configuration
echo ========================================================
echo.

:: Check for Administrator permissions
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [INFO] Administrator rights required to open Firewall port 5000.
    echo [INFO] Requesting elevation...
    powershell -Command "Start-Process '%~f0' -Verb RunAs"
    exit /b
)

echo [1/2] Adding inbound firewall rule for Port 5000 (HTTP)...
netsh advfirewall firewall delete rule name="CollegeMS Demo Port 5000" >nul 2>&1
netsh advfirewall firewall add rule name="CollegeMS Demo Port 5000" dir=in action=allow protocol=TCP localport=5000 profile=any >nul 2>&1

echo [2/2] Adding inbound firewall rule for Port 7292 (HTTPS)...
netsh advfirewall firewall delete rule name="CollegeMS Demo Port 7292" >nul 2>&1
netsh advfirewall firewall add rule name="CollegeMS Demo Port 7292" dir=in action=allow protocol=TCP localport=7292 profile=any >nul 2>&1

echo.
echo ========================================================
echo  [SUCCESS] Firewall rules successfully created!
echo  Mobile phones on your Hotspot can now access the project.
echo ========================================================
echo.
timeout /t 4
exit /b
