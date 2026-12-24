@echo off
rem Build PowerHUB.exe with the csc.exe that ships with Windows (.NET Framework 4)
setlocal
cd /d "%~dp0"
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo csc.exe not found
    exit /b 1
)

set SOURCES=
set SOURCES=%SOURCES% PowerHUB.cs
set SOURCES=%SOURCES% Core\AppModels.cs
set SOURCES=%SOURCES% Core\AppConfig.cs
set SOURCES=%SOURCES% Core\DeviceManager.cs
set SOURCES=%SOURCES% Core\Migration.cs
set SOURCES=%SOURCES% Devices\NativeHid.cs
set SOURCES=%SOURCES% Devices\HidDevice.cs
set SOURCES=%SOURCES% Devices\HidEnumerator.cs
set SOURCES=%SOURCES% Devices\BatteryProvider.cs
set SOURCES=%SOURCES% Devices\MchoseBatteryProvider.cs
set SOURCES=%SOURCES% Devices\AtkBatteryProvider.cs
set SOURCES=%SOURCES% Utils\Logger.cs
set SOURCES=%SOURCES% Utils\IniHelper.cs
set SOURCES=%SOURCES% UI\ThemeManager.cs
set SOURCES=%SOURCES% UI\UiText.cs
set SOURCES=%SOURCES% UI\UiKit.cs
set SOURCES=%SOURCES% UI\IconPainter.cs
set SOURCES=%SOURCES% UI\AppIcons.cs
set SOURCES=%SOURCES% UI\TrayPopupForm.cs
set SOURCES=%SOURCES% UI\PopupControls.cs

"%CSC%" /nologo /optimize+ /target:winexe /out:PowerHUB.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:assets\Icons\powerhub.ico /win32manifest:app.manifest %SOURCES%
if errorlevel 1 (
    echo Build FAILED
    exit /b 1
)
echo Build OK: PowerHUB.exe
endlocal
