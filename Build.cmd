@echo off
setlocal
pushd "%~dp0" || exit /b 1
where msbuild.exe >nul 2>nul
if errorlevel 1 (
    echo Run Build.cmd from a Visual Studio Developer Command Prompt with the .NET Framework 4.8 targeting pack.
    goto :failed
)
msbuild.exe "Source\OneMoreTurn.csproj" /nologo /t:Build /p:Configuration=Release /p:Platform=x64
if errorlevel 1 goto :failed
call "Source\Tests\Test.cmd"
if errorlevel 1 goto :failed
copy /Y "Source\bin\Release\OneMoreTurn.exe" "OneMoreTurn.exe" >nul
if errorlevel 1 goto :failed
echo Built and tested OneMoreTurn.exe
popd
exit /b 0

:failed
echo Build, test or copy failed. Check the output above.
popd
exit /b 1
