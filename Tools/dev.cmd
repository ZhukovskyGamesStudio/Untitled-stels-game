@echo off
rem Tools/dev.sh from cmd.exe: runs Tools\dev.ps1 (which runs dev.sh under Git Bash). Settings go before the verb:
rem   Tools\dev ward          Tools\dev SEED=8 ward          Tools\dev NOASSETS=1 NOTESTS=1 cycle
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0dev.ps1" %*
exit /b %ERRORLEVEL%
