# TOTVSHub - Release Oficial v2.7.1

## 🛡️ Verificação de Integridade (SHA-256)
```text
Portátil:   TOTVSHub.exe
SHA-256:    0A3166C80C618806460118EF7226525109860CF745D2936E908F0E1164544534

Corp (Sem UAC): TOTVSHub_Corp.exe
SHA-256:        796F2252C75ED6C617ADC8B5B09021DF01A5D4FD4577D68AE37EAA46BCF2B1D5
```

Para verificar no PowerShell:
```powershell
Get-FileHash .\TOTVSHub_Setup_v2.7.1.exe -Algorithm SHA256
```

---

## 🚀 Novidades desta Versão (v2.7.1)
- **Inicialização de AppServer sem solicitação de usuário e senha (UAC)**:
  - Removido o disparo forçado de elevação (`runas`) ao iniciar o `appserver.exe -console`, eliminando a exigência de credenciais de administrador especialmente na edição corporativa (`TOTVSHub_Corp.exe`).
  - Verificação de atalhos `.lnk` com flag de elevação (`RunAsUser`) para evitar prompts inesperados de UAC.
- **Dois botões de acesso rápido ao Protheus nos cards**:
  - **`Protheus (webapp)`**: abre `http://localhost:<WEBAPP:PORT>`.
  - **`Protheus (tcp)`**: abre `http://localhost:<TCP:PORT>` (também disponível no menu da bandeja do sistema).
  - Largura dos botões de link ajustada para exibir ambos os rótulos por completo sem truncamento e alinhados ao topo do botão de opções (três pontos).
  - Menu da bandeja (System Tray) com dois iniciadores (`Iniciar Protheus (webapp)` e `Iniciar Protheus (tcp)`), abrindo automaticamente no navegador padrão do sistema e lembrando a última escolha do usuário (padrão `tcp` se nunca clicado).
- **Encerramento robusto de serviços e processos (AppServer e DBAccess)**:
  - Restaurada e reforçada a estratégia de encerramento em camadas: `ServiceController.Stop`, fallback silencioso via `net stop` / `sc stop`, coleta completa de PIDs (por serviço, executável e portas TCP/WebApp/REST com suporte a `LISTENING`/`ESCUTANDO`), `Process.Kill()` e fallback `taskkill /F /T /PID`.
  - Adicionada detecção automática do serviço Windows do DBAccess via WMI para parada e reinício confiáveis.
- **Central de Monitoramento (Home) como Tela Inicial Padrão**:
  - Novo layout 25-25-50: serviços ativos à esquerda, **Consumo Total consolidado** no centro (com gráficos donut/pizza de CPU e RAM, barras consolidadas e resumo de serviços) e **Visualizador de Logs em tempo real** à direita.
  - Campo de busca nos logs com ícone de lupa e placeholder informativo (`Digite aqui o trecho do log para procurar...`).
  - Novo ícone de auto-scroll (chevrons duplos para baixo) e correção do scrollbar horizontal proporcional no terminal de logs.
- **Módulos Dedicados para DBAccess e SmartView**:
  - **DBAccess**: leitura de `dbaccess.ini`, controle do serviço/console, detecção real do usuário do processo (com fallback padronizado para `system`), verificação já no escaneamento inicial e medição nativa precisa de CPU/RAM mesmo em serviços `AUTORIDADE NT\SISTEMA` rodando sem elevação.
  - **SmartView**: monitoramento dedicado das portas `7017` (Home) e `7019` (Diagnostic) com latência TCP, notas e acesso rápido.
- **Skeleton Loading com Animação Shimmer em Todas as Abas**:
  - Tela de carregamento skeleton ao iniciar o aplicativo até a conclusão do escaneamento completo dos serviços.
  - Skeleton animado na transição entre todas as abas (`Monitoramento`, `Ambientes`, `DBAccess` e `SmartView`), eliminando piscadas e telas vazias.
- **Edição Corporativa sem UAC (`TOTVSHub_Corp.exe`)**:
  - Disponibilizada versão `TOTVSHub_Corp.exe` compilada com `asInvoker` para execução em ambientes corporativos sem exigência de privilégios de administrador (UAC).
- **Refinamentos de UI/UX, Bandeja e Arquitetura**:
  - Gestão de D-1 / RPOCustom nos cards de AppServer com ícone de calendário diário.
  - Harmonização de barra de informações, diretório, status e altura de cards entre AppServer, DBAccess e SmartView.
  - Menu da bandeja (System Tray) listando todos os ambientes com status coloridos e ações diretas de iniciar/parar.
  - Substituição de popups nativos (`MessageBox`) pelo `StyledDialog` em Dark Theme.
  - Refatoração arquitetural separando Design e Lógica em todas as telas da aplicação.

---

## 📦 Qual arquivo baixar?
- **`TOTVSHub_Setup_v2.7.1.exe`**: Instalador oficial para Windows (requer administrador, ideal para controle completo de serviços do Windows).
- **`TOTVSHub.exe`**: Executável portátil padrão (ofuscado e assinado digitalmente, com elevação administrativa).
- **`TOTVSHub_Corp.exe`**: Executável portátil corporativo (`asInvoker`, não solicita UAC — ideal para estações corporativas com restrição de administrador).
