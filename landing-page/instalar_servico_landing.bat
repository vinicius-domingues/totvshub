@echo off
setlocal
set "SVC_NAME=TOTVSHub-Landing"
set "NSSM=C:\Windows\System32\nssm.exe"
set "NODE_EXE=E:\Node\node-v24.16.0-win-x64\node.exe"
set "SVC_DIR=E:\Projects\totvshub2\landing-page"
set "SCRIPT=%SVC_DIR%\server.js"
set "LOG_DIR=%SVC_DIR%\logs"

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [AVISO] Este script precisa ser executado como Administrador.
    pause
    exit /b 1
)

if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"

echo [1/5] Removendo servico anterior (se existir)...
"%NSSM%" stop "%SVC_NAME%" >nul 2>&1
"%NSSM%" remove "%SVC_NAME%" confirm >nul 2>&1

echo [2/5] Instalando servico Windows '%SVC_NAME%' via NSSM...
"%NSSM%" install "%SVC_NAME%" "%NODE_EXE%" "\"%SCRIPT%\""
if %errorlevel% neq 0 (
    echo [ERRO] Falha ao instalar servico via NSSM.
    pause
    exit /b 1
)

echo [3/5] Configurando inicializacao automatica, diretorio e logs...
"%NSSM%" set "%SVC_NAME%" DisplayName "TOTVSHub Landing Page"
"%NSSM%" set "%SVC_NAME%" Description "Landing page de instalacao e download do TOTVSHub (porta 6000)"
"%NSSM%" set "%SVC_NAME%" AppDirectory "%SVC_DIR%"
"%NSSM%" set "%SVC_NAME%" AppEnvironmentExtra PORT=6000
"%NSSM%" set "%SVC_NAME%" Start SERVICE_AUTO_START
"%NSSM%" set "%SVC_NAME%" AppRestartDelay 3000
"%NSSM%" set "%SVC_NAME%" AppStdout "%LOG_DIR%\stdout.log"
"%NSSM%" set "%SVC_NAME%" AppStderr "%LOG_DIR%\stderr.log"
"%NSSM%" set "%SVC_NAME%" AppRotateFiles 1
"%NSSM%" set "%SVC_NAME%" AppRotateBytes 5242880

echo [4/5] Liberando portas TCP 6000 e 6060 no Firewall do Windows...
netsh advfirewall firewall delete rule name="TOTVSHub Landing Page 6000" >nul 2>&1
netsh advfirewall firewall add rule name="TOTVSHub Landing Page 6000" dir=in action=allow protocol=TCP localport=6000,6060 >nul

echo [5/5] Iniciando servico '%SVC_NAME%'...
"%NSSM%" start "%SVC_NAME%"
timeout /t 2 /nobreak >nul
sc query "%SVC_NAME%"

echo.
echo [OK] Landing page ativa em: http://10.171.83.139:6060/totvshub-vinicius-domingues (e porta 6000)
pause
