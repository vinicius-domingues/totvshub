# TOTVSHub - Release Oficial v2.7.0

## 🛡️ Verificação de Integridade (SHA-256)
```text
Instalador: TOTVSHub_Setup_v2.7.0.exe
SHA-256:    B36E5BA4E9D42730B29A7B6E69E835092A319AA9240A60CA3D696EB588B72F98

Portátil:   TOTVSHub.exe
SHA-256:    FC9696A73597821D8BAE753FADAFCEEAC1CA4B26A631E477EB263B0C47D6050E

Corp (Sem UAC): TOTVSHub_Corp.exe
SHA-256:        7A07275EAA7AF34E2D070B9D96C188F196E14911A033583967E519E2DF735A7A
```

Para verificar no PowerShell:
```powershell
Get-FileHash .\TOTVSHub_Setup_v2.7.0.exe -Algorithm SHA256
```

---

## 🚀 Novidades desta Versão (v2.7.0)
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
- **`TOTVSHub_Setup_v2.7.0.exe`**: Instalador oficial para Windows (requer administrador, ideal para controle completo de serviços do Windows).
- **`TOTVSHub.exe`**: Executável portátil padrão (ofuscado e assinado digitalmente, com elevação administrativa).
- **`TOTVSHub_Corp.exe`**: Executável portátil corporativo (`asInvoker`, não solicita UAC — ideal para estações corporativas com restrição de administrador).
