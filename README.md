# TOTVSHub

Central unificada desktop (Windows / WPF / .NET Framework 4.0) para gerenciamento, monitoramento e produtividade diária de ambientes **TOTVS Protheus (AppServer)**, **DBAccess**, **SmartView**, **TOTVS License Server** e **TDS-VSCode**.

> **Branches do repositório:**
> - `main`: release estável **`v3.0.0`** (fluxo D-1 unificado, troca de binário AppServer/DBAccess, Atualizar DBApi, multiusuário `Local\`, notificações opt-in, ícones exclusivos).
> - `advanced`: evolução completa com recursos avançados de produtividade, **License Server**, **TDS VSCode (`servers.json` + `launch.json`)**, validação cruzada, **Command Palette (`Ctrl+K`)**, **Telemetria de Uso** (Serviço Windows via NSSM + opção Docker/PostgreSQL) e binários pré-compilados em `advanced/`.

---

## Objetivo do Projeto

Centralizar em um único executável leve (sem instalador obrigatório e sem dependências externas) toda a rotina técnica de equipes que operam múltiplas bases Protheus em máquina local ou servidor compartilhado com vários usuários simultâneos:

- Subir, parar, reiniciar e monitorar serviços/processos (inclusive iniciados por outros usuários no mesmo servidor);
- Detectar conflitos de portas, problemas de DBAccess, caminhos inválidos e crashes (`THREAD ERROR`) antes que derrubem o trabalho;
- Acelerar manutenção de binários, RPO/D-1, WebApp, DBApi, clonagem/comparação de `appserver.ini` e integração direta com o **VS Code (TOTVS Developer Studio)**;
- Mensurar adoção real das funcionalidades pela equipe via telemetria silenciosa (sem login, registrando apenas execuções concluídas).

---

## Funcionalidades Principais

### 1. Monitoramento (Home Overview)
- Visão consolidada de CPU e RAM de todos os serviços ativos (AppServers, DBAccess e SmartView) com gráficos ao vivo e visualizador de log em tempo real.
- Destaque automático em **vermelho** no card da Home quando um AppServer em execução registra um novo `THREAD ERROR`.

### 2. Ambientes (AppServer)
- **Ordenação inteligente:** ambientes **Fixados (Pin)** no topo → **Rodando (ACTIVE)** → **Parados (STOPPED)** em ordem alfabética.
- **Metadados reais nos cards:** versão real do binário (`FileVersionInfo` de `appserver.exe`), data e tamanho do RPO padrão (`tttm120.rpo` / `tttp120.rpo`), portas `WebApp`, `TCP`, `REST`, `WebServices`, `SpecialKey`, `DBAlias`, `DBPort`, PID e usuário dono do processo.
- **Ícone de cópia colado ao fim do caminho**, filtro por texto/tag, modo Lista/Cards responsivo multi-monitor, ocultar/desocultar ambientes e filtro automático de pastas contendo `.old` (ex.: `.old`, `.old1`).
- **Badge `NEW` progressivo:** cada opção do menu `⋮` do card exibe `NEW` à direita até ser usada pela primeira vez (persistido em `%AppData%\TOTVSHub\used_card_options.txt`).
- **Manutenção de Base e Binários:**
  - **Substituir D-1** (fluxo unificado: *Baixar* mantendo nome original `tttm120.rpo` ou *Atualizar/Informar* exibindo status do D-1 atual na base);
  - **Substituir RPO** e **Ver Fontes do D-1 (CSV)**;
  - **Atualizar WebApp** (`webapp.dll`);
  - **Atualizar DBApi** (copia dinamicamente da pasta `client` do DBAccess configurado para o AppServer);
  - **Trocar / Atualizar Binário** (renomeia pasta antiga com `.old` incremental e preserva `appserver.ini`, atalho do `appserver.exe` e pasta `webapp`).
- **Ferramentas Avançadas de INI e Clonagem:**
  - **Comparar ambiente:** diff visual lado a lado entre dois `appserver.ini`, com legenda vertical por bolinhas coloridas (**Vermelho** = diferente, **Amarelo** = ausente no 1º ambiente, **Azul** = ausente no 2º ambiente, **Cinza** = igual) e diferenças (vermelhos) sempre alinhadas no topo;
  - **Clonar appserver:** copia a estrutura sorteando portas livres (`TCP`, `WebApp`, `REST`) + nova `SpecialKey`, com **campo de busca real** varrendo todas as seções e tags do `appserver.ini` de origem (sem escrita livre) e presets prontos **`Retirar REST`** e **`Retirar WebServices`**;
  - **Histórico / Rollback de `.ini`:** salva automaticamente os últimos **5 snapshots** antes de cada gravação no Editor Visual, com botão **`Restaurar versão anterior`**.
- **Integração Direta com VS Code:**
  - **`Adicionar servidor ao VSCode`** (`servers.json`) e **`Configurar debug VSCode`** (`launch.json`).

### 3. DBAccess
- Monitoramento de status, latência, serviço/PID, CPU, RAM e versão real do binário (`dbaccess64.exe` / `dbaccess.exe`).
- **Trocar / Atualizar Binário do DBAccess** (para o serviço, move pasta atual para `.old` incremental, copia novo binário, preserva `dbaccess.ini`, cria `binario_atualizado_por_totvshub.txt` e sobe o serviço automaticamente).
- **Atualizar DBApi em lote:** ComboBox com checkboxes de todos os AppServers não ocultos para atualizar múltiplos ambientes de uma vez.
- Editor visual de `dbaccess.ini`, comentários e ocultação de ambientes do DBAccess.

### 4. SmartView
- Monitoramento das portas **`7017`** (Home) e **`7019`** (Diagnostic), teste de latência/HTTP, diagnóstico completo, logs e anotações.

### 5. License Server (Aba `License`)
- Detecta automaticamente `LicenseServer` e `LicensePort` nos `.ini` (`dbaccess.ini` / `appserver.ini`).
- Exibe estado **`AVALIANDO...`** na inicialização enquanto verifica os `.ini` e testa conectividade, mudando automaticamente para **`License Server Remoto`** ou **`License Server Local`** com badge **`ONLINE`** / **`OFFLINE`** no canto superior direito.
- Quando local, permite selecionar a pasta para monitorar versão do binário, serviço/PID/CPU/RAM, iniciar/parar, abrir logs e Explorer.
- Lista ambientes/serviços consumidores e traz a seção **`SpecialKey das Bases Não Ocultas`**, destacando duplicadas no topo com botão **`Alterar prefixo`** (sugestão automática de algumas letras na frente com validação de unicidade ao vivo + backup automático do `.ini`).

### 6. TDS VSCode (Aba `TDS VSCode`)
- Tela dividida **50% / 50%** com rolagem independente: **`servers.json`** à esquerda e **`launch.json`** à direita.
- Detecção automática dos caminhos + modal com **ComboBox e Procurar** para configurar manualmente ambos os arquivos sempre que não localizados.
- **`+ Novo` servidor** com modal de **2 cards**:
  - **Incluir por ambiente cadastrado** (preenche nome, `localhost`, porta TCP, `environment` e pasta `include` automaticamente, com ícone de pasta para selecionar `includes`);
  - **Incluir manualmente** (formulário limpo com apenas `localhost` e `include` se encontrado).
- **Desfazer / Histórico:** salva automaticamente os últimos **15 snapshots** de `servers.json` e `launch.json` antes de qualquer gravação, permitindo restaurar com 1 clique.
- **Ocultar / Desocultar independente:** permite ocultar servidores ou debugs na aba `TDS VSCode` separadamente dos ambientes (persistido em `%AppData%\TOTVSHub\tds_vscode_hidden.txt`).

### 7. Central de Alertas & Resolução Automática
- Detecta duplicidade de regras configuradas (`TCP`, `WebApp`, `HTTPREST`, `SpecialKey`, `DBAlias`, seção `[ambiente]`).
- **Validação cruzada AppServer ↔ DBAccess:** alerta se `DBAlias` não existe ou está comentado no `dbaccess.ini`, ou se `DBPort` diverge da porta do DBAccess local.
- **Validação de caminhos:** alerta se `RootPath`, `StartPath`, `SourcePath` ou `RPOCustom` apontam para pasta/arquivo inexistente.
- **Portas externas:** detecta via `netstat` se alguma porta configurada de ambiente parado está ocupada por outro processo do Windows.
- **Resolução em 1 clique:** botão **`Realocar porta livre`** ao lado de **`Configurar`** calcula a próxima porta disponível, salva snapshot do `.ini` e aplica automaticamente.

### 8. Monitoramento de Logs
- Chips rápidos de filtro (`Todos`, `THREAD ERROR`, `ERROR`, `WARN`, `DBError`, `REST`) + contador de erros.
- Alerta em tempo real de `THREAD ERROR` em ambientes rodando (badge clicável no card + destaque na Home + notificação do Windows se habilitada).
- **Rotação / Limpeza em 1 clique (`Truncar / Arquivar`):** permite arquivar cópia `.old` com data/hora antes de zerar o log, com alerta visual clicável quando o arquivo ultrapassar **100 MB**.

### 9. Produtividade, Equipe & UX
- **Command Palette (`Ctrl+K`):** busca instantânea por teclado para qualquer ambiente ou ação.
- **Favoritos (Pin)** e **Tags coloridas** com barra de filtro rápido.
- **Exportar / Importar Perfil (`.json`):** compartilha regras, links customizados, notas, favoritos, tags, caminhos e preferências entre a equipe.
- **Verificador de Atualizações com SHA-256:** suporta manifesto JSON customizado ou fallback automático para GitHub Releases + validador de integridade SHA-256.
- **Notificações do Windows:** desativadas por padrão (opt-in nas Configurações).
- **Janelas padronizadas e responsivas:** controles `—`, `□`/`❐`, `✕` em todas as janelas, `UseLayoutRounding`, `SnapsToDevicePixels` e recálculo automático ao mover entre monitores/DPIs.
- **Branding interno unificado:** tanto `TOTVSHub.exe` quanto `TOTVSHub_Corp.exe` exibem exclusivamente **`TOTVSHub`** na interface (o sufixo `Corp` fica apenas no nome do arquivo executável, compilado com manifesto `asInvoker`).

---

## Compilação e Execução do TOTVSHub

### Requisitos
- Windows com **.NET Framework 4.0+** (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).
- **Atenção para manutenção do código:** o projeto compila diretamente com `csc.exe` do .NET 4.0 (**C# 5**). Não utilizar sintaxe C# 6+ (`$"..."`, `?.`, `out var`, `=>` em métodos/propriedades, `nameof(...)`).

### Como compilar
Na raiz do repositório (`E:\Projects\totvshub2`):

```bat
compilar.bat
```
Ou sem pausa (ideal para scripts/automação):
```bat
compilar.bat /nopause
```

O script [scripts/compilar.bat](scripts/compilar.bat) gera automaticamente ambas as versões e sincroniza as pastas de distribuição:
- `TOTVSHub.exe` (manifesto padrão) → copiado para `Release_All\TOTVSHub.exe` e **`advanced\TOTVSHub.exe`**
- `TOTVSHub_Corp.exe` (manifesto corporativo `asInvoker`, sem exigir UAC) → copiado para `Release_Corp\TOTVSHub_Corp.exe`, `Release_Corp\TOTVSHub.exe` e **`advanced\TOTVSHub_Corp.exe`**

---

## Telemetria de Uso (Monitoramento da Equipe)

Como o TOTVSHub não exige login, o módulo [Views/MainWindow.Telemetry.cs](Views/MainWindow.Telemetry.cs) envia um `POST` silencioso em background (timeout `2500ms`, nunca trava nem exibe erro se fora da VPN) contendo:

```json
{
  "usuario": "nome.sobrenome",
  "versao": "3.0.0",
  "acao": "comparou ambiente"
}
```

- O usuário é obtido automaticamente via `Environment.UserName`.
- **Regra de disparo:** somente registra quando a funcionalidade **realmente conclui** (ex.: salvou `.ini`, clonou appserver, realocou porta, trocou binário, atualizou DBApi/WebApp, salvou servidor/debug no VSCode, alterou `SpecialKey`, truncou log, iniciou/parou/reiniciou serviço). Abrir um modal e cancelar **não gera registro**. Em ações de consulta (ex.: abrir logs, comparar ambiente, abrir TOTVSHub), registra quando o conteúdo é carregado.
- **URL padrão configurada:** `http://10.171.83.139:5050/api/ping` *(porta `5050` escolhida para não conflitar com o NeoWatcher rodando na porta `5000` do mesmo servidor)*.
- **Override local para testes:** se existir o arquivo `%AppData%\TOTVSHub\telemetry_url.txt`, o TOTVSHub usa a URL informada nele.

### Tabela enxuta do banco (`uso_funcionalidades`)

| Coluna | Tipo | Descrição |
| :--- | :--- | :--- |
| `id` | `INTEGER` (PK) | Identificador sequencial |
| `usuario` | `TEXT` / `VARCHAR(120)` | Login Windows (`Environment.UserName`) |
| `data_hora` | `TEXT` / `TIMESTAMP` | Data e hora no fuso de São Paulo (`dd/MM/yyyy - HH:mm`) |
| `versao` | `TEXT` / `VARCHAR(30)` | Versão do TOTVSHub executada pelo usuário (ex.: `3.0.0`) |
| `acao` | `TEXT` / `VARCHAR(255)` | Funcionalidade concluída |

---

### Opção 1 (Em Produção no Servidor) — Serviço Windows `TOTVSHub` via NSSM + SQLite Nativo

> **Recomendada para servidor Windows:** sobe automaticamente no boot, reinicia sozinha em caso de falha, não depende de Docker Desktop nem de VS Code/sessão aberta e grava tudo em 1 único banco SQLite em modo `WAL` (sem gerar `.txt` em disco).

- **Pasta:** `telemetry-service/`
- **Runtime:** `E:\Node\node-v24.16.0-win-x64\node.exe` (usa `node:sqlite` nativo, **zero `npm install`**)
- **Banco:** `telemetry-service\totvshub_telemetry.db`
- **NSSM:** `C:\Windows\System32\nssm.exe`

#### Instalação / Reinstalação (1 clique)
1. Clique com o botão direito em `telemetry-service\instalar_servico_totvshub.bat` → **Executar como administrador**.
2. O script registra o serviço **`TOTVSHub`** com `SERVICE_AUTO_START`, configura logs rotacionados em `telemetry-service\logs\`, abre a porta **TCP `5050`** no Firewall do Windows para acesso via VPN e inicia o serviço.

#### Comandos úteis de operação (NSSM)
```bat
sc query TOTVSHub
nssm status TOTVSHub
nssm restart TOTVSHub
nssm stop TOTVSHub
nssm start TOTVSHub
```

---

### Opção 2 (Alternativa em Container) — Docker Compose + PostgreSQL 16

Caso queira rodar a mesma API em um servidor Linux/Docker dedicado com PostgreSQL:

- **Pasta:** `telemetry-docker/` (`docker-compose.yml`, `Dockerfile`, `init.sql`, `server.js`, `package.json`)
- **Subir containers:**
  ```bash
  cd telemetry-docker
  docker compose up -d --build
  ```
- **Verificar status e tabela no PostgreSQL:**
  ```bash
  docker compose ps
  docker exec totvshub_telemetry_db psql -U totvshub -d totvshub_telemetry -c "\d uso_funcionalidades"
  docker exec totvshub_telemetry_db psql -U totvshub -d totvshub_telemetry -c "SELECT * FROM uso_funcionalidades ORDER BY id DESC LIMIT 20;"
  ```
- **Parar containers:**
  ```bash
  docker compose down
  ```

---

### Endpoints HTTP da Telemetria (Porta `5050`)

Funcionam de forma idêntica tanto no serviço NSSM (SQLite) quanto no Docker (PostgreSQL):

| Método | URL | Função |
| :--- | :--- | :--- |
| `GET` | `http://10.171.83.139:5050/health` | Status do serviço, tipo de storage e total de registros |
| `POST` | `http://10.171.83.139:5050/api/ping` | Registra um evento (`{ "usuario", "versao", "acao" }`) |
| `GET` | `http://10.171.83.139:5050/api/uso` | Lista últimos registros em JSON (suporta `?usuario=...&limit=200`) |
| `GET` | `http://10.171.83.139:5050/api/resumo` | Ranking por usuário (com `ultima_versao` e `ultimo_uso`) e por funcionalidade |
| `GET` | `http://10.171.83.139:5050/api/log.txt` | Visualização em texto plano gerada dinamicamente direto do banco (sem `.txt` em disco) |

#### Teste rápido via PowerShell
```powershell
Invoke-RestMethod "http://10.171.83.139:5050/health"
Invoke-RestMethod "http://10.171.83.139:5050/api/resumo" | ConvertTo-Json -Depth 4
```

---

## Estrutura de Pastas do Repositório

```text
totvshub2/
├── Program.cs                        # Ponto de entrada, single-instance (Local\) e tratamento global
├── Models/                           # Modelos de Ambiente, Alertas, DBAccess, SmartView e Abas
├── Native/                           # P/Invoke Win32, processos, portas TCP (netstat) e seletor moderno de pastas
├── Theme/                            # Tema Dark/Light, ícones vetoriais exclusivos e chrome padronizado de janelas
├── Dialogs/                          # Modais padronizados (StyledDialog)
├── Views/
│   ├── MainWindow.Core.cs            # Núcleo, persistência %AppData%, Ctrl+K, responsividade multi-monitor e badge NEW
│   ├── MainWindow.Tabs.cs            # Navegação e cache de abas (Home, Ambientes, DBAccess, SmartView, License, TDS VSCode)
│   ├── MainWindow.Home.*.cs          # Cards AppServer, ações (Play/Stop/Restart, D-1, RPO, WebApp, DBApi, Binário)
│   ├── MainWindow.Scanner.cs         # Scanner de ambientes, validação cruzada, caminhos, portas externas e watch THREAD ERROR
│   ├── MainWindow.IniEditor.*.cs     # Editor visual de appserver.ini + rollback de snapshots
│   ├── MainWindow.DbAccess.*.cs      # Aba DBAccess, troca de binário e DBApi em lote
│   ├── MainWindow.SmartView.*.cs     # Aba SmartView (7017 / 7019)
│   ├── MainWindow.License.cs         # Aba License (Local/Remoto + gerenciador de SpecialKey duplicadas)
│   ├── MainWindow.TdsVsCode.cs       # Aba TDS VSCode 50/50 (servers.json + launch.json + histórico + ocultos)
│   ├── MainWindow.Logs.*.cs          # Monitoramento de logs, chips de filtro, erro counter e truncar/arquivar
│   ├── MainWindow.Overview.*.cs      # Home Overview (gráficos CPU/RAM e logs ao vivo)
│   ├── MainWindow.Settings.*.cs      # Configurações, Perfil JSON, Notificações e Atualizações SHA-256
│   ├── MainWindow.Advanced.*.cs      # Diff Visual, Clonar AppServer, Realocar Portas, Pin/Tags, Ctrl+K, Perfil JSON, Updater
│   ├── MainWindow.Telemetry.cs       # Ping silencioso de telemetria ao concluir funcionalidades
│   └── AlertCenterWindow.cs          # Central de Alertas com categorias e resolução em 1 clique
├── scripts/                          # compilar.bat, instalador Inno Setup e geração de release
├── assets/                           # Ícone e manifestos (app.manifest, app_corp.manifest)
├── advanced/                         # Executáveis compilados da branch advanced (TOTVSHub.exe e TOTVSHub_Corp.exe)
├── telemetry-service/                # Backend de telemetria em produção (Node 24 + SQLite + instalador NSSM)
├── telemetry-docker/                 # Alternativa containerizada (Docker Compose + PostgreSQL 16)
└── docs/vault/                       # Documentação arquitetural detalhada
```

---

## Dados Locais do Usuário (`%AppData%\TOTVSHub`)

Todas as preferências locais ficam salvas por usuário em `%AppData%\TOTVSHub`:
- `config.txt`, `theme.txt`, `timers.txt`, `startup.txt`
- `ocultos.txt`, `notas.txt`, `favorites.txt`, `env_tags.txt`, `used_card_options.txt`
- `alert_rules.txt`, `custom_links.txt`, `windows_notifications.txt`, `ignore_old.txt`
- `license_path.txt`, `tds_vscode_paths.txt`, `tds_vscode_hidden.txt`, `update_manifest_url.txt`
- `ini_snapshots\` (últimos 5 backups por ambiente) e `tds_snapshots\` (últimos 15 backups de `servers.json` e `launch.json`)

---

## Contato
Dúvidas ou sugestões: `vinicius.domingues@totvs.com.br`
