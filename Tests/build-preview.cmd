@echo off
rem Build the preview variant (adds /preview <png>) used for UI screenshots.
setlocal
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo csc.exe not found
    exit /b 1
)

set ROOT=%~dp0..
set SOURCES=
set SOURCES=%SOURCES% "%ROOT%\PowerHUB.cs"
set SOURCES=%SOURCES% "%ROOT%\Core\AppModels.cs"
set SOURCES=%SOURCES% "%ROOT%\Core\AppConfig.cs"
set SOURCES=%SOURCES% "%ROOT%\Core\DeviceManager.cs"
set SOURCES=%SOURCES% "%ROOT%\Core\Migration.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\NativeHid.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\HidDevice.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\HidEnumerator.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\BatteryProvider.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\MchoseBatteryProvider.cs"
set SOURCES=%SOURCES% "%ROOT%\Devices\AtkBatteryProvider.cs"
set SOURCES=%SOURCES% "%ROOT%\Utils\Logger.cs"
set SOURCES=%SOURCES% "%ROOT%\Utils\IniHelper.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\ThemeManager.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\UiText.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\UiKit.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\IconPainter.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\AppIcons.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\TrayPopupForm.cs"
set SOURCES=%SOURCES% "%ROOT%\UI\PopupControls.cs"

"%CSC%" /nologo /optimize+ /target:winexe /define:POWERHUB_PREVIEW /out:"%ROOT%\Tests\PowerHUBPreview.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:"%ROOT%\assets\Icons\powerhub.ico" /win32manifest:"%ROOT%\app.manifest" %SOURCES%
if errorlevel 1 (
    echo Preview build FAILED
    exit /b 1
)
echo Preview build OK
endlocal
