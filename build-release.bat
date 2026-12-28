@echo off
REM ============================================================
REM  Zooyie - build (Release) + publish a single-file EXE
REM  Requires the .NET 8 SDK (x64):
REM  https://dotnet.microsoft.com/download/dotnet/8.0
REM  Run this file by double-clicking it.
REM ============================================================
dotnet build -c Release
if errorlevel 1 (
  echo.
  echo Build failed. Check the errors above.
  pause
  exit /b 1
)
dotnet publish src\Zooyie\Zooyie.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
if errorlevel 1 (
  echo.
  echo Publish failed. Check the errors above.
  pause
  exit /b 1
)
echo.
echo Done. Run publish\Zooyie.exe
pause
