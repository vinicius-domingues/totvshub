$ErrorActionPreference = 'Stop'

Write-Host '========================================================' -ForegroundColor Cyan
Write-Host '   TOTVSHub - Gerador de Release e Checksum SHA-256    ' -ForegroundColor Cyan
Write-Host '========================================================' -ForegroundColor Cyan

$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

$issPath = Join-Path $rootDir 'scripts\installer.iss'
$version = '3.20.0'
if (Test-Path $issPath) {
    $match = Select-String -Path $issPath -Pattern '#define MyAppVersion "([^"]+)"'
    if ($match -and $match.Matches.Groups.Count -gt 1) {
        $version = $match.Matches.Groups[1].Value
    }
}

$portableExe = Join-Path $rootDir 'Dist_Protected\TOTVSHub.exe'
if (-not (Test-Path $portableExe)) {
    $portableExe = Join-Path $rootDir 'TOTVSHub.exe'
}

$corpExe = Join-Path $rootDir 'TOTVSHub_Corp.exe'

$setupName = "TOTVSHub_Setup_v$version.exe"
$setupExe = Join-Path $rootDir "Output\$setupName"

$lines = @(
"# TOTVSHub - Release Oficial v$version",
'',
'## 🛡️ Verificação de Integridade (SHA-256)',
'```text'
)

if (Test-Path $setupExe) {
    $setupHash = (Get-FileHash -Path $setupExe -Algorithm SHA256).Hash
    Write-Host "[INFO] Instalador: $setupName" -ForegroundColor Gray
    Write-Host "  Hash: $setupHash" -ForegroundColor Green
    $lines += "Instalador: $setupName"
    $lines += "SHA-256:    $setupHash"
    $lines += ""
}

if (Test-Path $portableExe) {
    $portHash = (Get-FileHash -Path $portableExe -Algorithm SHA256).Hash
    Write-Host "[INFO] Portatil:   TOTVSHub.exe (Protegido)" -ForegroundColor Gray
    Write-Host "  Hash: $portHash" -ForegroundColor Green
    $lines += "Portátil:   TOTVSHub.exe"
    $lines += "SHA-256:    $portHash"
    $lines += ""
}

if (Test-Path $corpExe) {
    $corpHash = (Get-FileHash -Path $corpExe -Algorithm SHA256).Hash
    Write-Host "[INFO] Corporativo: TOTVSHub_Corp.exe (asInvoker / sem UAC)" -ForegroundColor Gray
    Write-Host "  Hash: $corpHash" -ForegroundColor Green
    $lines += "Corp (Sem UAC): TOTVSHub_Corp.exe"
    $lines += "SHA-256:        $corpHash"
}

$lines += @(
'```',
'',
'Para verificar no PowerShell:',
'```powershell',
"Get-FileHash .\$setupName -Algorithm SHA256",
'```',
'',
'---',
'',
"## 🚀 Novidades desta Versão (v$version)",
'- **Criador Completo de Ambientes Protheus (Assistente 6 Etapas)**:',
'  - **Download de Bundles Oficiais (Arte TOTVS)**: catálogo de versões/SO (`12.1.2210` a `12.1.2610`, Windows/Linux) com consulta ao vivo em `arte.engpro.totvs.com.br/engenharia/bundles/protheus/`, cache local reaproveitável e seleção de arquivo `.zip` local.',
'  - **Organização Automática**: extração de `protheus` e `tec`, remoção de `init.bat`/`contents.txt`, limpeza de `.pfs`/`.pss` e arquivos não-`.xnu` de menus, e criação de atalhos `appserver.exe -console` (pasta do AppServer e Área de Trabalho).',
'  - **Preview Interativo do `appserver.ini`**: geração a partir de base modelo existente ou template limpo com substituição automática de seção, caminhos, `DBAlias`, `SpecialKey` e sugestão automática de portas livres (TCP, WebApp e REST) editável em tela.',
'  - **Banco SQL Server, ODBC 64-bit e DBAccess**: criação automatizada do banco com `COLLATE Latin1_General_BIN`, registro de DSN ODBC 64-bit (Sistema ou Usuário) e configuração do alias no `dbaccess.ini` com atalhos para `odbcad32.exe` e `dbmonitor.exe`.',
'  - **Primeiro Acesso Guiado**: ações diretas para subir o AppServer, abrir WebApp em `SIGACFG` / `SIGAMDI` e checklist interativo da rotina `CFGA040` (Inscr. Event Viewer).',
'- **Inicialização de AppServer sem solicitação de usuário e senha (UAC)**:',
'  - Removido o disparo forçado de elevação (`runas`) ao iniciar o `appserver.exe -console`, eliminando a exigência de credenciais de administrador especialmente na edição corporativa (`TOTVSHub_Corp.exe`).',
'  - Verificação de atalhos `.lnk` com flag de elevação (`RunAsUser`) para evitar prompts inesperados de UAC.',
'- **Dois botões de acesso rápido ao Protheus nos cards**:',
'  - **`Protheus (webapp)`**: abre `http://localhost:<WEBAPP:PORT>`.',
'  - **`Protheus (tcp)`**: abre `http://localhost:<TCP:PORT>` (também disponível no menu da bandeja do sistema).',
'  - Largura dos botões de link ajustada para exibir ambos os rótulos por completo sem truncamento e alinhados ao topo do botão de opções (três pontos).',
'  - Menu da bandeja (System Tray) com dois iniciadores (`Iniciar Protheus (webapp)` e `Iniciar Protheus (tcp)`), abrindo automaticamente no navegador padrão do sistema e lembrando a última escolha do usuário (padrão `tcp` se nunca clicado).',
'- **Encerramento robusto de serviços e processos (AppServer e DBAccess)**:',
'  - Restaurada e reforçada a estratégia de encerramento em camadas: `ServiceController.Stop`, fallback silencioso via `net stop` / `sc stop`, coleta completa de PIDs (por serviço, executável e portas TCP/WebApp/REST com suporte a `LISTENING`/`ESCUTANDO`), `Process.Kill()` e fallback `taskkill /F /T /PID`.',
'  - Adicionada detecção automática do serviço Windows do DBAccess via WMI para parada e reinício confiáveis.',
'- **Central de Monitoramento (Home) como Tela Inicial Padrão**:',
'  - Novo layout 25-25-50: serviços ativos à esquerda, **Consumo Total consolidado** no centro (com gráficos donut/pizza de CPU e RAM, barras consolidadas e resumo de serviços) e **Visualizador de Logs em tempo real** à direita.',
'  - Campo de busca nos logs com ícone de lupa e placeholder informativo (`Digite aqui o trecho do log para procurar...`).',
'  - Novo ícone de auto-scroll (chevrons duplos para baixo) e correção do scrollbar horizontal proporcional no terminal de logs.',
'- **Módulos Dedicados para DBAccess e SmartView**:',
'  - **DBAccess**: leitura de `dbaccess.ini`, controle do serviço/console, detecção real do usuário do processo (com fallback padronizado para `system`), verificação já no escaneamento inicial e medição nativa precisa de CPU/RAM mesmo em serviços `AUTORIDADE NT\SISTEMA` rodando sem elevação.',
'  - **SmartView**: monitoramento dedicado das portas `7017` (Home) e `7019` (Diagnostic) com latência TCP, notas e acesso rápido.',
'- **Skeleton Loading com Animação Shimmer em Todas as Abas**:',
'  - Tela de carregamento skeleton ao iniciar o aplicativo até a conclusão do escaneamento completo dos serviços.',
'  - Skeleton animado na transição entre todas as abas (`Monitoramento`, `Ambientes`, `DBAccess` e `SmartView`), eliminando piscadas e telas vazias.',
'- **Edição Corporativa sem UAC (`TOTVSHub_Corp.exe`)**:',
'  - Disponibilizada versão `TOTVSHub_Corp.exe` compilada com `asInvoker` para execução em ambientes corporativos sem exigência de privilégios de administrador (UAC).',
'- **Refinamentos de UI/UX, Bandeja e Arquitetura**:',
'  - Gestão de D-1 / RPOCustom nos cards de AppServer com ícone de calendário diário.',
'  - Harmonização de barra de informações, diretório, status e altura de cards entre AppServer, DBAccess e SmartView.',
'  - Menu da bandeja (System Tray) listando todos os ambientes com status coloridos e ações diretas de iniciar/parar.',
'  - Substituição de popups nativos (`MessageBox`) pelo `StyledDialog` em Dark Theme.',
'  - Refatoração arquitetural separando Design e Lógica em todas as telas da aplicação.',
'',
'---',
'',
'## 📦 Qual arquivo baixar?',
"- **``$setupName``**: Instalador oficial para Windows (requer administrador, ideal para controle completo de serviços do Windows).",
'- **`TOTVSHub.exe`**: Executável portátil padrão (ofuscado e assinado digitalmente, com elevação administrativa).',
'- **`TOTVSHub_Corp.exe`**: Executável portátil corporativo (`asInvoker`, não solicita UAC — ideal para estações corporativas com restrição de administrador).'
)

$releasePath = Join-Path $rootDir 'RELEASE_NOTES.md'
[System.IO.File]::WriteAllLines($releasePath, $lines, [System.Text.Encoding]::UTF8)

Write-Host ''
Write-Host '[SUCESSO] RELEASE_NOTES.md atualizado com todos os binarios!' -ForegroundColor Green
