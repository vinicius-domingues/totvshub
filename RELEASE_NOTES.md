# TOTVSHub - Release Oficial v3.0.0

## 🛡️ Verificação de Integridade (SHA-256)
```text
Portátil:   TOTVSHub.exe
SHA-256:    496139B1BDFBF370A7ADADBE7E3A8E05640A79E1D81BAEE83681E241CFF40CE3

Corp (Sem UAC): TOTVSHub_Corp.exe
SHA-256:        C957368C4282CB7FC8B4416A9691A1DE9CF1D359A7906DE415A3C10175B20B9B
```

Para verificar no PowerShell:
```powershell
Get-FileHash .\TOTVSHub_Setup_v3.0.0.exe -Algorithm SHA256
```

---

## 🚀 Novidades desta Versão (v3.0.0)
1. **Fluxo unificado `Substituir D-1`**: opções de atualizar e baixar D-1 reunidas em uma única entrada com status visual mostrando se a base já possui D-1 ativo/salvo.
2. **Tela `Baixar` simplificada (4 cards)**: removidos botões extras (`Procurar .rpo`, `Abrir`, `Atualizar D-1 da base`), retornando automaticamente à tela anterior (`Atualizar/informar` / `Baixar`).
3. **Download real de D-1 com progresso**: streaming via `HttpWebRequest` direto para `Downloads` mantendo o nome `tttm120.rpo` (incrementando `tttm120_1.rpo`, etc. se já existir), com barra de progresso real (`%`, MB e MB/s) e aviso de conclusão.
4. **Link atualizado do D-1 12.1.2610**: apontando para o repositório oficial `next/repositorio/release26/`.
5. **Anexo manual de D-1 assíncrono (sem travamento)**: cópia com buffer de 4 MB em thread dedicada e barra de progresso por etapa, eliminando congelamento de UI com RPOs grandes (~810 MB).
6. **Troca de binário do AppServer aprimorada**: preservação automática também da pasta `webapp` completa e dos atalhos `.lnk` do `appserver.exe` da pasta `.old`.
7. **Troca de binário do DBAccess completa**: seleciona e salva pasta do novo binário, para o serviço, renomeia atual para `.old` (incrementando `.old1`, `.old2`...), aplica o novo, restaura `dbaccess.ini`, grava `binario_atualizado_por_totvshub.txt` e inicia automaticamente o novo DBAccess.
8. **Seletor moderno de pastas (`IFileOpenDialog`)**: troca de binário do AppServer e do DBAccess usando o diálogo moderno do Windows Explorer.
9. **Ordenação automática de ambientes rodando**: ambientes `Active` sobem automaticamente para o topo da lista e retornam à ordem original ao parar.
10. **Notificações do Windows configuráveis**: toggle nas Configurações (desativado por padrão) para avisar status de ações explícitas (iniciar/parar/reiniciar, trocas e atualizações de binário), sem ruído de bases paradas.
11. **Correção da abertura automática no navegador**: priorização de `explorer.exe` (compatível com execução elevada + Brave/Chrome/Edge), espera ativa até o AppServer ficar pronto e verificação de porta TCP.
12. **Suporte multiusuário em servidor (`Local\` Mutex)**: troca de `Global\` para `Local\` no `Program.cs` permitindo sessões RDP simultâneas independentes.
13. **Atualizar `dbapi` no AppServer e em lote no DBAccess**: cópia automática da pasta `client` do DBAccess (sem caminho chumbado), incluindo modal multi-seleção com CheckBox de todos os AppServers não ocultos no DBAccess.
14. **Eliminação do lag ao iniciar/parar pela bandeja**: remoção de sincronização WMI/`netstat` na thread de UI e despacho assíncrono dos cliques do menu de bandeja.
15. **Filtro `.old` por substring e ícones exclusivos por função**: qualquer pasta contendo `.old` (`.old`, `.old1`, etc.) é filtrada quando a opção está ativa, e cada ação nos cards de Ambientes, DBAccess e SmartView possui ícone vetorial dedicado com identidade visual consistente.

---

## 📦 Versões Disponíveis
- **`TOTVSHub.exe`**: Versão portátil padrão (requer administrador para controle total de serviços do Windows).
- **`TOTVSHub_Corp.exe`**: Versão corporativa sem UAC (`asInvoker`).
- **`TOTVSHub_Setup_v3.0.0.exe`**: Instalador oficial para Windows.
