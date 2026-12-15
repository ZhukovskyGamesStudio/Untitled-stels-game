@echo off
rem Every robot, device and trap as a table (Stealth > Robot Audit): name, what it does, how it sees and hears, a picture,
rem its steps, danger, faction, pipeline -> Logs\robots\index.html (+ audit.md, <Kind>.png), opened when done.
rem Double-click it, or run it from a console (set TILE=640 for bigger pictures; set NOOPEN=1 not to open the page).
rem Unity must not have the project open (then use the menu item); needs graphics, so no -nographics.
setlocal
for %%I in ("%~dp0..") do set "PROJECT=%%~fI"
if not defined UNITY (
  if exist "C:\Program Files\Unity\Hub\Editor\7000.0.0a22\Editor\Unity.exe" set "UNITY=C:\Program Files\Unity\Hub\Editor\7000.0.0a22\Editor\Unity.exe"
)
if not defined UNITY (
  if exist "D:\Apps\Unity\Hub\Editor\7000.0.0a22\Editor\Unity.exe" set "UNITY=D:\Apps\Unity\Hub\Editor\7000.0.0a22\Editor\Unity.exe"
)
if not defined UNITY (
  echo Unity 7000.0.0a22 not found. Set UNITY to the path of Unity.exe and run again.
  set CODE=2
  goto end
)
set "LOG=%PROJECT%\Logs\robot_audit.log"
if exist "%LOG%" del "%LOG%"
echo Robot audit: Unity is building the table, about two minutes...
"%UNITY%" -batchmode -projectPath "%PROJECT%" -executeMethod Stealth.EditorTools.RobotAudit.Batch -logFile "%LOG%"
set CODE=%ERRORLEVEL%
if exist "%LOG%" findstr /R /C:"error CS" /C:"Exception" /C:"\[RobotAudit\]" /C:"another Unity instance" "%LOG%"
if not "%CODE%"=="0" (
  echo Unity exited with %CODE% - full log: %LOG%
  goto end
)
if not defined NOOPEN start "" "%PROJECT%\Logs\robots\index.html"
:end
rem keep the window open when it was double-clicked
echo %CMDCMDLINE% | findstr /I /C:"/c" >nul && pause
exit /b %CODE%
