@echo off
rem The stages against bit Fabric's Test environment (appsettings.json). Each account signs in once first, and nothing
rem else runs when one can't: every test signing in again with a wrong password would lock the live account out. A
rem refused one isn't tried again by a later run either, until the user secrets hold another (RefusedSignIns).
setlocal
cd /d "%~dp0"

set EXIT_CODE=0

echo ================================ The suite's own unit tests ===============================
dotnet test --filter "TestCategory=Unit"
if errorlevel 1 exit /b 1

echo ============================ The Test site's accounts sign in ============================
dotnet test --filter "FullyQualifiedName~TestSiteAccountsTests" --no-build
if errorlevel 1 exit /b 1

set PLAYWRIGHT_SERVER_ENDPOINT=ws://192.168.178.24:4444/

echo ======================= Web tests on chromium on the remote mac =======================
dotnet test --filter "TestCategory=Web" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ==================== Web tests on webkit (Safari) on the remote mac ===================
set BROWSER=webkit
dotnet test --filter "TestCategory=Web" --no-build
if errorlevel 1 set EXIT_CODE=1
set PLAYWRIGHT_SERVER_ENDPOINT=

echo ================================ Web tests on firefox =================================
set BROWSER=firefox
dotnet test --filter "TestCategory=Web" --no-build
if errorlevel 1 set EXIT_CODE=1
set BROWSER=

echo ================================== Android app tests ==================================
dotnet test --filter "TestCategory=Android" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ================================== Windows app tests ==================================
dotnet test --filter "TestCategory=Windows" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ====================================== API tests ======================================
dotnet test --filter "TestCategory=Api" --no-build
if errorlevel 1 set EXIT_CODE=1

exit /b %EXIT_CODE%
