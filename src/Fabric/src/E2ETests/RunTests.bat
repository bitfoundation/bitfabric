@echo off
rem The stages against bit Fabric's Test environment (appsettings.json). Each account signs in once first, and nothing
rem else runs when one can't: every test signing in again with a wrong password would lock the live account out. A
rem refused one isn't tried again by a later run either, until the user secrets hold another (RefusedSignIns).
rem "RunTests.bat Production" runs the same stages against Production (appsettings.Production.json), each with only its
rem ReadOnly tests, which neither sign in nor change data.
setlocal
cd /d "%~dp0"

set EXIT_CODE=0
set ONLY=

echo ================================ The suite's own unit tests ===============================
dotnet test --filter "TestCategory=Unit"
if errorlevel 1 exit /b 1

if /i "%~1"=="Production" goto production

echo ============================ The Test site's accounts sign in ============================
dotnet test --filter "FullyQualifiedName~TestSiteAccountsTests" --no-build
if errorlevel 1 exit /b 1

goto stages

:production
set TestSite__Environment=Production
set "ONLY=&TestCategory=ReadOnly"

:stages
set PLAYWRIGHT_SERVER_ENDPOINT=ws://192.168.178.24:4444/

echo ======================= Web tests on chromium on the remote mac =======================
dotnet test --filter "TestCategory=Web%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ==================== Web tests on webkit (Safari) on the remote mac ===================
set BROWSER=webkit
dotnet test --filter "TestCategory=Web%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1
set PLAYWRIGHT_SERVER_ENDPOINT=

echo ================================ Web tests on firefox =================================
set BROWSER=firefox
dotnet test --filter "TestCategory=Web%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1
set BROWSER=

echo ================================== Android app tests ==================================
dotnet test --filter "TestCategory=Android%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ================================== Windows app tests ==================================
dotnet test --filter "TestCategory=Windows%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1

echo ====================================== API tests ======================================
dotnet test --filter "TestCategory=Api%ONLY%" --no-build
if errorlevel 1 set EXIT_CODE=1

exit /b %EXIT_CODE%
