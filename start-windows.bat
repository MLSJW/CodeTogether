@echo off
cd /d "%~dp0"
echo Starting CodeTogether...
dotnet restore
if errorlevel 1 pause & exit /b 1
dotnet run --urls http://localhost:5080
pause
