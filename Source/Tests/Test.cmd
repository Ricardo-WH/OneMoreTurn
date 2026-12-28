@echo off
setlocal
pushd "%~dp0"
where csc.exe >nul 2>nul
if errorlevel 1 (
 echo Use a Visual Studio Developer Command Prompt with .NET Framework 4.8.
 popd
 exit /b 2
)
csc.exe /nologo /codepage:65001 /define:TEST /target:exe /r:System.Xml.dll /out:"RulesTests.exe" "..\Rules.cs" "..\Schedule.cs" "RulesTests.cs"
if errorlevel 1 (
 popd
 exit /b 1
)
"RulesTests.exe"
set "result=%errorlevel%"
popd
exit /b %result%
