@echo off
setlocal
set "SVC_NAME=TOTVSHub-Portal"
set "NSSM=C:\Windows\System32\nssm.exe"
set "NODE_EXE=E:\Node\node-v24.16.0-win-x64\node.exe"
set "SVC_DIR=E:\Projects\totvshub2\landing-page"
set "SCRIPT=%SVC_DIR%\server.js"
set "LOG_DIR=%SVC_DIR%\logs"

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [AVISO] Este script precisa ser executado como Administrador.
    echo Clique com o botao direito em instalar_servico_landing.bat e escolha "Executar como administrador".
    pause
    exit /b 1
)

if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"

echo [1/5] Removendo servicos anteriores e liberando porta 7777 (se houver processo avulso)...
"%NSSM%" stop "TOTVSHub-Landing" >nul 2>&1
"%NSSM%" remove "TOTVSHub-Landing" confirm >nul 2>&1
"%NSSM%" stop "%SVC_NAME%" >nul 2>&1
"%NSSM%" remove "%SVC_NAME%" confirm >nul 2>&1
powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-CimInstance Win32_Process -Filter \"Name='node.exe'\" | Where-Object { $_.CommandLine -match 'landing-page' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }" >nul 2>&1

echo [2/5] Instalando servico Windows '%SVC_NAME%' via NSSM...
"%NSSM%" install "%SVC_NAME%" "%NODE_EXE%" "\"%SCRIPT%\""
if %errorlevel% neq 0 (
    echo [ERRO] Falha ao instalar servico via NSSM.
    pause
    exit /b 1
)

echo [3/5] Configurando inicializacao automatica, porta 7777, diretorio e logs...
"%NSSM%" set "%SVC_NAME%" DisplayName "TOTVSHub Portal (Vinicius Domingues)"
"%NSSM%" set "%SVC_NAME%" Description "Portal web de ferramentas e downloads do TOTVSHub (SQLite, porta 7777)"
"%NSSM%" set "%SVC_NAME%" AppDirectory "%SVC_DIR%"
"%NSSM%" set "%SVC_NAME%" AppEnvironmentExtra PORT=7777
"%NSSM%" set "%SVC_NAME%" Start SERVICE_AUTO_START
"%NSSM%" set "%SVC_NAME%" AppRestartDelay 3000
"%NSSM%" set "%SVC_NAME%" AppStdout "%LOG_DIR%\stdout.log"
"%NSSM%" set "%SVC_NAME%" AppStderr "%LOG_DIR%\stderr.log"
"%NSSM%" set "%SVC_NAME%" AppRotateFiles 1
"%NSSM%" set "%SVC_NAME%" AppRotateBytes 5242880

echo [4/5] Liberando porta TCP 7777 no Firewall do Windows (VPN/Rede)...
netsh advfirewall firewall delete rule name="TOTVSHub Landing Page 6000" >nul 2>&1
netsh advfirewall firewall delete rule name="TOTVSHub Portal 7777" >nul 2>&1
netsh advfirewall firewall add rule name="TOTVSHub Portal 7777" dir=in action=allow protocol=TCP localport=7777 >nul

echo [5/5] Iniciando servico '%SVC_NAME%'...
"%NSSM%" start "%SVC_NAME%"
timeout /t 2 /nobreak >nul
sc query "%SVC_NAME%"

echo.
echo [OK] Servico NSSM '%SVC_NAME%' instalado e ativo!
echo   Portal:   http://10.171.83.139:7777/vinicius.domingues
echo   TOTVSHub: http://10.171.83.139:7777/vinicius.domingues/totvshub
pause
