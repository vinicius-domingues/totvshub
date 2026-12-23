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

:: Detecta versao atual (telemetry-service\versao.txt ou installer.iss)
set "APP_VER=3.19.2"
if exist "telemetry-service\versao.txt" (
    set /p APP_VER=<"telemetry-service\versao.txt"
)
set "APP_VER=!APP_VER: =!"
set "EXE_VERSIONED=TOTVSHub_v!APP_VER!.exe"

taskkill /F /IM TOTVSHub.exe >nul 2>&1
taskkill /F /IM TOTVSHub_Corp.exe >nul 2>&1
taskkill /F /IM "!EXE_VERSIONED!" >nul 2>&1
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

set "SOURCES=Properties\AssemblyInfo.cs Program.cs Models\Models.cs Models\DbAccessModels.cs Native\NativeWin32.cs Theme\UiTheme.cs Theme\TotvsLogo.cs Dialogs\Dialogs.cs Views\AlertCenterWindow.cs Views\MainWindow.Core.cs Views\MainWindow.Onboarding.Design.cs Views\MainWindow.Onboarding.Logic.cs Views\MainWindow.Tray.cs Views\MainWindow.Home.Design.cs Views\MainWindow.Home.Logic.cs Views\MainWindow.Scanner.cs Views\MainWindow.Settings.Design.cs Views\MainWindow.Settings.Logic.cs Views\MainWindow.IniEditor.Design.cs Views\MainWindow.IniEditor.Logic.cs Views\MainWindow.DbAccess.Design.cs Views\MainWindow.DbAccess.Logic.cs Views\MainWindow.SmartView.Design.cs Views\MainWindow.SmartView.Logic.cs Views\MainWindow.Tabs.cs Views\MainWindow.Logs.Design.cs Views\MainWindow.Logs.Logic.cs Views\MainWindow.Overview.Design.cs Views\MainWindow.Overview.Logic.cs Views\MainWindow.MonitorHistory.cs Views\MainWindow.License.cs Views\MainWindow.Advanced.Tools.cs Views\MainWindow.Advanced.Productivity.cs Views\MainWindow.TdsVsCode.cs Views\MainWindow.Telemetry.cs Views\MainWindow.Ambientes.cs Views\MainWindow.Central.cs Views\MainWindow.Ferramentas.cs Views\MainWindow.SsmsExtras.cs Views\MainWindow.ApiTester.cs"

set "REFS=/reference:System.dll /reference:System.Core.dll /reference:System.Data.dll /reference:System.Xml.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Management.dll /reference:System.Security.dll /reference:System.ServiceProcess.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Xaml.dll /reference:"%WPF%\PresentationCore.dll" /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\WindowsBase.dll""

set "RES_ARGS="
if exist "assets\postman_logo.png" set "RES_ARGS=!RES_ARGS! /resource:assets\postman_logo.png,postman_logo.png"
if exist "assets\supportens_logo.png" set "RES_ARGS=!RES_ARGS! /resource:assets\supportens_logo.png,supportens_logo.png"

echo [1/3] Compilando !EXE_VERSIONED! (Padrao, otimizado sem debug)...
"%FW%\csc.exe" /nologo /optimize+ /debug- /target:winexe /out:TOTVSHub.exe %ICO_ARG% %MANIFEST_ARG% !RES_ARGS! %REFS% %SOURCES%
set "CSC_ERR=!errorlevel!"

if !CSC_ERR!==0 (
    echo [SUCESSO] Padrao compilado com sucesso!
) else (
    echo [ERRO] Falha na compilacao de TOTVSHub.exe.
    popd
    if "%NOPAUSE%"=="" pause
    exit /b !CSC_ERR!
)

set "MANIFEST_CORP_ARG="
if exist "assets\app_corp.manifest" set "MANIFEST_CORP_ARG=/win32manifest:assets\app_corp.manifest"
if not exist "Corp" mkdir "Corp"

echo.
echo [2/3] Compilando Corp\!EXE_VERSIONED! (sem UAC, otimizado sem debug)...
"%FW%\csc.exe" /nologo /optimize+ /debug- /target:winexe /define:CORP /out:Corp\TOTVSHub.exe %ICO_ARG% %MANIFEST_CORP_ARG% !RES_ARGS! %REFS% %SOURCES%
set "CSC_CORP_ERR=!errorlevel!"

if !CSC_CORP_ERR! neq 0 (
    echo [ERRO] Falha na compilacao da versao Corp.
    popd
    if "%NOPAUSE%"=="" pause
    exit /b !CSC_CORP_ERR!
)
echo [SUCESSO] Corp\!EXE_VERSIONED! compilado com sucesso!

echo.
echo [3/3] Aplicando protecao e ofuscacao anti-engenharia reversa (Obfuscar)...
set "OBFUSCAR_EXE=%ROOT%\tools\obfuscar\Obfuscar.Console.exe"
if not exist "%OBFUSCAR_EXE%" (
    if exist "%ROOT%\tools\obfuscar\tools\Obfuscar.Console.exe" (
        copy /Y "%ROOT%\tools\obfuscar\tools\Obfuscar.Console.exe" "%OBFUSCAR_EXE%" >nul
    )
)

if not exist "Dist_Protected" mkdir "Dist_Protected"
if not exist "Dist_Protected\Corp" mkdir "Dist_Protected\Corp"

if exist "%OBFUSCAR_EXE%" (
    del /F /Q "Dist_Protected\TOTVSHub*.exe" >nul 2>&1
    del /F /Q "Dist_Protected\Corp\TOTVSHub*.exe" >nul 2>&1

    "%OBFUSCAR_EXE%" "%SCRIPT_DIR%obfuscar.xml"
    if !errorlevel! neq 0 (
        echo [ERRO] Falha ao proteger TOTVSHub.exe com Obfuscar.
        popd
        if "%NOPAUSE%"=="" pause
        exit /b 1
    )

    "%OBFUSCAR_EXE%" "%SCRIPT_DIR%obfuscar_corp.xml"
    if !errorlevel! neq 0 (
        echo [ERRO] Falha ao proteger Corp\TOTVSHub.exe com Obfuscar.
        popd
        if "%NOPAUSE%"=="" pause
        exit /b 1
    )

    if exist "Dist_Protected\TOTVSHub.exe" (
        copy /y "Dist_Protected\TOTVSHub.exe" "TOTVSHub.exe" >nul 2>&1
        copy /y "Dist_Protected\TOTVSHub.exe" "Dist_Protected\!EXE_VERSIONED!" >nul 2>&1
    )
    if exist "Dist_Protected\Corp\TOTVSHub.exe" (
        copy /y "Dist_Protected\Corp\TOTVSHub.exe" "Dist_Protected\Corp\!EXE_VERSIONED!" >nul 2>&1
    )
    echo [PROTEGIDO] Binarios criptografados/ofuscados com HideStrings + SuppressIldasm + UnicodeNames!
) else (
    echo [AVISO] Obfuscar nao encontrado em tools\obfuscar; executando sem ofuscacao.
    copy /y "TOTVSHub.exe" "Dist_Protected\!EXE_VERSIONED!" >nul 2>&1
    copy /y "Corp\TOTVSHub.exe" "Dist_Protected\Corp\!EXE_VERSIONED!" >nul 2>&1
)

:: Publica nas pastas finais (sem 'Corp' no nome do .exe; 'Corp' apenas na pasta)
if not exist "Release_All" mkdir "Release_All"
if not exist "Release_Corp" mkdir "Release_Corp"
if not exist "advanced" mkdir "advanced"
if not exist "advanced\corp" mkdir "advanced\corp"

del /F /Q "Release_All\TOTVSHub*.exe" >nul 2>&1
del /F /Q "Release_Corp\TOTVSHub*.exe" >nul 2>&1
del /F /Q "advanced\TOTVSHub*.exe" >nul 2>&1
del /F /Q "advanced\corp\TOTVSHub*.exe" >nul 2>&1
del /F /Q "TOTVSHub_Corp.exe" >nul 2>&1
del /F /Q "TOTVSHub_v*.exe" >nul 2>&1

copy /y "Dist_Protected\!EXE_VERSIONED!" "Release_All\!EXE_VERSIONED!" >nul 2>&1
copy /y "Dist_Protected\Corp\!EXE_VERSIONED!" "Release_Corp\!EXE_VERSIONED!" >nul 2>&1
copy /y "Dist_Protected\!EXE_VERSIONED!" "advanced\!EXE_VERSIONED!" >nul 2>&1
copy /y "Dist_Protected\Corp\!EXE_VERSIONED!" "advanced\corp\!EXE_VERSIONED!" >nul 2>&1
copy /y "Dist_Protected\!EXE_VERSIONED!" "!EXE_VERSIONED!" >nul 2>&1

:: Limpeza de arquivos temporarios e obsoletos
rmdir /S /Q "Corp" >nul 2>&1
if exist "TOTVSHub.exe.old" del /F /Q "TOTVSHub.exe.old" >nul 2>&1
if exist "Dist_Protected\TOTVSHub.exe.old" del /F /Q "Dist_Protected\TOTVSHub.exe.old" >nul 2>&1
if exist "Dist_Protected\Mapping.txt" del /F /Q "Dist_Protected\Mapping.txt" >nul 2>&1
if exist "Dist_Protected\Corp\Mapping.txt" del /F /Q "Dist_Protected\Corp\Mapping.txt" >nul 2>&1

:: [4/4] Atualiza automaticamente o Historico de Versoes no portal (/vinicius.domingues/totvshub)
echo.
echo [4/4] Atualizando Historico de Versoes no portal...
set "NODE_BIN=E:\Node\node-v24.16.0-win-x64\node.exe"
if not exist "%NODE_BIN%" set "NODE_BIN=node"
if exist "scripts\sync_changelog.js" (
    "%NODE_BIN%" "scripts\sync_changelog.js"
)

popd
echo.
echo ========================================
echo  AMBAS AS VERSOES COMPILADAS E PROTEGIDAS!
echo   - Release_All\!EXE_VERSIONED!
echo   - Release_Corp\!EXE_VERSIONED!
echo ========================================
if "%NOPAUSE%"=="" pause
exit /b 0
