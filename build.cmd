@echo off
setlocal
cd /d "%~dp0"
set "OUT=%~1"
if "%OUT%"=="" set "OUT=Shy Boost.exe"
set "RES="
if exist presentmon.exe set "RES=/resource:presentmon.exe,PresentMon.exe"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" (
  echo Nao achei o compilador do Windows em %FW%.
  echo Ative o .NET Framework 4.8 em "Ativar ou desativar recursos do Windows".
  exit /b 1
)
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:"%OUT%" /win32manifest:app.manifest /win32icon:icone.ico %RES% /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:System.Management.dll /r:System.ServiceProcess.dll src\*.cs
exit /b %errorlevel%
