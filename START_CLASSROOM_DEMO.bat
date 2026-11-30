@echo off
title College Management System - Classroom Demo Server
color 0B
cd /d "%~dp0"

echo ================================================================
echo       GOVERNMENT DEGREE COLLEGE MADYAN, SWAT
echo       COLLEGE MANAGEMENT SYSTEM - CLASSROOM DEMO LAUNCHER
echo ================================================================
echo.

:: 1. Check PostgreSQL service
echo [1/4] Checking PostgreSQL Database Service...
sc query postgresql-x64-18 | find "RUNNING" >nul 2>&1
if %errorLevel% neq 0 (
    echo [INFO] Starting PostgreSQL service...
    net start postgresql-x64-18 >nul 2>&1
)
echo [OK] Database service is ready.
echo.

:: Clear any stale process on port 5000
for /f "tokens=5" %%a in ('netstat -aon ^| findstr ":5000" ^| findstr "LISTENING"') do (
    taskkill /F /PID %%a >nul 2>&1
)

:: 2. Check Firewall Rule for Port 5000
echo [2/4] Checking Windows Firewall rule for Port 5000...
netsh advfirewall firewall show rule name="CollegeMS Demo Port 5000" >nul 2>&1
if %errorLevel% neq 0 (
    echo [WARNING] Firewall rule for Port 5000 not found!
    echo Mobile phones on Hotspot might be blocked by Windows Firewall.
    echo Running one-time firewall setup...
    call "1_ALLOW_FIREWALL_ONCE.bat"
) else (
    echo [OK] Firewall rule for Port 5000 is active.
)
echo.

:: 3. Detect IP, print ASCII QR code & generate demo.html
echo [3/4] Detecting Network / Hotspot IP and generating QR Code...
python get_ip_and_qr.py
echo.

:: 4. Start browser after server starts
start /b cmd /c "timeout /t 3 >nul && start http://localhost:5000/demo.html"

:: 5. Launch ASP.NET Core Kestrel Server
echo Building project to incorporate latest changes...
dotnet build
if %errorlevel% neq 0 (
    echo [ERROR] Build failed! Check compiler output.
    pause
    exit /b %errorlevel%
)

echo [4/4] Starting CollegeMS Web Server on 0.0.0.0:5000...
echo.
echo ================================================================
echo   SERVER RUNNING! KEEP THIS WINDOW OPEN DURING YOUR DEMO.
echo   Mobile phones can scan the QR code above or open the URL.
echo   Press Ctrl+C anytime to stop the server.
echo ================================================================
echo.

dotnet run --no-build --launch-profile http
pause
