@echo off
rem Example ORRH dedicated server launcher. Copy next to OnlyRetroRobloxHere.exe and edit.
cd /d "%~dp0"

set CLIENT=2010M
set MAP=Crossroads.rbxl
set PORT=53640
set NAME=My 24/7 ORRH Server
set MASTER=203.0.113.5:5000
set MASTER_PASSWORD=

start "" /wait OnlyRetroRobloxHere.exe --dedicated --client %CLIENT% --map "%MAP%" --port %PORT% --name "%NAME%" --master %MASTER% --master-password "%MASTER_PASSWORD%"
