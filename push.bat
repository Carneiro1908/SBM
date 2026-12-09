@echo off
setlocal

cd /d "%~dp0"

git rev-parse --show-toplevel >nul 2>&1
if errorlevel 1 (
    echo Error: This directory is not part of a Git repository.
    exit /b 1
)

git remote get-url origin >nul 2>&1
if errorlevel 1 (
    echo Error: No Git remote named origin is configured.
    exit /b 1
)

for /f "delims=" %%B in ('git branch --show-current') do set "BRANCH=%%B"
if not defined BRANCH (
    echo Error: The current branch could not be determined.
    exit /b 1
)

echo Pushing commits from branch "%BRANCH%" to origin...
git push --set-upstream origin "%BRANCH%"
if errorlevel 1 (
    echo Push failed. Check authentication and the remote repository state.
    exit /b 1
)

echo Push completed.
exit /b 0
