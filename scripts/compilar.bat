@echo off
setlocal EnableDelayedExpansion
set "SCRIPT_DIR=%~dp0"
set "ROOT=%SCRIPT_DIR%.."
pushd "%ROOT%"

set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "WPF=%FW%\WPF"

set "NOPAUSE="
for %%a in (%*) do (
    if /i "%%~a"=="/nopause" set "NOPAUSE=1"
)

taskkill /F /IM TOTVSHub.exe >nul 2>&1
taskkill /F /IM TOTVSHub_Corp.exe >nul 2>&1
timeout /t 1 /nobreak >nul 2>&1
if exist "TOTVSHub.exe.old" del /F /Q "TOTVSHub.exe.old" >nul 2>&1
if exist "TOTVSHub.exe" (
    ren "TOTVSHub.exe" "TOTVSHub.exe.old" >nul 2>&1
)

set "ICO_ARG="
if exist "assets\totvs_white.ico" set "ICO_ARG=/win32icon:assets\totvs_white.ico"
if not defined ICO_ARG if exist "totvs_white.ico" set "ICO_ARG=/win32icon:totvs_white.ico"

set "MANIFEST_ARG="
if exist "assets\app.manifest" set "MANIFEST_ARG=/win32manifest:assets\app.manifest"

set "SOURCES=Program.cs Models\Models.cs Models\DbAccessModels.cs Native\NativeWin32.cs Theme\UiTheme.cs Theme\TotvsLogo.cs Dialogs\Dialogs.cs Views\AlertCenterWindow.cs Views\MainWindow.Core.cs Views\MainWindow.Onboarding.Design.cs Views\MainWindow.Onboarding.Logic.cs Views\MainWindow.Tray.cs Views\MainWindow.Home.Design.cs Views\MainWindow.Home.Logic.cs Views\MainWindow.Scanner.cs Views\MainWindow.Settings.Design.cs Views\MainWindow.Settings.Logic.cs Views\MainWindow.IniEditor.Design.cs Views\MainWindow.IniEditor.Logic.cs Views\MainWindow.DbAccess.Design.cs Views\MainWindow.DbAccess.Logic.cs Views\MainWindow.SmartView.Design.cs Views\MainWindow.SmartView.Logic.cs Views\MainWindow.Tabs.cs Views\MainWindow.Logs.Design.cs Views\MainWindow.Logs.Logic.cs Views\MainWindow.Overview.Design.cs Views\MainWindow.Overview.Logic.cs Views\MainWindow.License.cs Views\MainWindow.Advanced.Tools.cs Views\MainWindow.Advanced.Productivity.cs Views\MainWindow.TdsVsCode.cs Views\MainWindow.Telemetry.cs Views\MainWindow.Ambientes.cs Views\MainWindow.Central.cs Views\MainWindow.Ferramentas.cs"

set "REFS=/reference:System.dll /reference:System.Core.dll /reference:System.Data.dll /reference:System.Xml.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:System.Security.dll /reference:System.ServiceProcess.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Xaml.dll /reference:"%WPF%\PresentationCore.dll" /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\WindowsBase.dll""

echo [1/2] Compilando TOTVSHub.exe (Padrao)...
"%FW%\csc.exe" /nologo /target:winexe /out:TOTVSHub.exe %ICO_ARG% %MANIFEST_ARG% %REFS% %SOURCES%
set "CSC_ERR=!errorlevel!"

if !CSC_ERR!==0 (
    echo [SUCESSO] TOTVSHub.exe gerado com sucesso!
) else (
    echo [ERRO] Falha na compilacao de TOTVSHub.exe.
    popd
    if "%NOPAUSE%"=="" pause
    exit /b !CSC_ERR!
)

set "MANIFEST_CORP_ARG="
if exist "assets\app_corp.manifest" set "MANIFEST_CORP_ARG=/win32manifest:assets\app_corp.manifest"

echo.
echo [2/2] Compilando TOTVSHub_Corp.exe (Corp)...
"%FW%\csc.exe" /nologo /target:winexe /define:CORP /out:TOTVSHub_Corp.exe %ICO_ARG% %MANIFEST_CORP_ARG% %REFS% %SOURCES%
set "CSC_CORP_ERR=!errorlevel!"


if !CSC_CORP_ERR!==0 (
    echo [SUCESSO] TOTVSHub_Corp.exe gerado com sucesso!
    if not exist "Release_All" mkdir "Release_All"
    if not exist "Release_Corp" mkdir "Release_Corp"
    copy /y "TOTVSHub.exe" "Release_All\TOTVSHub.exe" >nul 2>&1
    copy /y "TOTVSHub_Corp.exe" "Release_Corp\TOTVSHub.exe" >nul 2>&1
    copy /y "TOTVSHub_Corp.exe" "Release_Corp\TOTVSHub_Corp.exe" >nul 2>&1
    if not exist "advanced" mkdir "advanced"
    copy /y "TOTVSHub.exe" "advanced\TOTVSHub.exe" >nul 2>&1
    copy /y "TOTVSHub_Corp.exe" "advanced\TOTVSHub_Corp.exe" >nul 2>&1
    popd
) else (
    echo [ERRO] Falha na compilacao de TOTVSHub_Corp.exe.
    popd
    if "%NOPAUSE%"=="" pause
    exit /b !CSC_CORP_ERR!
)

echo.
echo ========================================
echo  AMBAS AS VERSOES COMPILADAS COM SUCESSO!
echo ========================================
if "%NOPAUSE%"=="" pause
exit /b 0
