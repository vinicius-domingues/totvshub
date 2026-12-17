using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        // =====================================================================
        // FEATURE 2: VERSAO REAL DO BINARIO (FileVersionInfo) + DATA/TAMANHO RPO
        // =====================================================================
        private static string LerVersaoBinarioArquivo(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                return null;

            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                string ver = !string.IsNullOrWhiteSpace(fvi.FileVersion)
                    ? fvi.FileVersion.Trim()
                    : (!string.IsNullOrWhiteSpace(fvi.ProductVersion) ? fvi.ProductVersion.Trim() : null);

                if (string.IsNullOrEmpty(ver))
                {
                    if (fvi.FileMajorPart > 0 || fvi.FileMinorPart > 0)
                        ver = string.Format("{0}.{1}.{2}.{3}", fvi.FileMajorPart, fvi.FileMinorPart, fvi.FileBuildPart, fvi.FilePrivatePart);
                }

                if (!string.IsNullOrEmpty(ver))
                {
                    ver = ver.Replace(", ", ".").Replace(",", ".").Trim();
                    int spaceIdx = ver.IndexOf(' ');
                    if (spaceIdx > 0) ver = ver.Substring(0, spaceIdx).Trim();
                }
                return ver;
            }
            catch
            {
                return null;
            }
        }

        private void PreencherMetadadosBinarioERpo(AmbienteInfo amb)
        {
            if (amb == null) return;
            try
            {
                amb.BinaryVersion = LerVersaoBinarioArquivo(amb.ExePath);
            }
            catch { amb.BinaryVersion = null; }

            try
            {
                string apoFolder = LocalizarPastaApo(amb);
                string rpoPath = null;
                if (!string.IsNullOrEmpty(apoFolder) && Directory.Exists(apoFolder))
                {
                    rpoPath = LocalizarRpoBaseAtual(apoFolder, "tttm120.rpo");
                    if (string.IsNullOrEmpty(rpoPath))
                        rpoPath = LocalizarRpoBaseAtual(apoFolder, "tttp120.rpo");
                }
                if (!string.IsNullOrEmpty(rpoPath) && File.Exists(rpoPath))
                {
                    FileInfo fi = new FileInfo(rpoPath);
                    amb.RpoSummary = string.Format("{0} • {1} • {2}",
                        fi.Name,
                        FormatarTamanhoRpo(fi.Length),
                        fi.LastWriteTime.ToString("dd/MM/yy"));
                }
                else
                {
                    amb.RpoSummary = null;
                }
            }
            catch { amb.RpoSummary = null; }
        }

        private void PreencherVersaoBinarioDbAccess()
        {
            if (_dbAccessConfig == null || string.IsNullOrEmpty(_dbAccessConfig.FolderPath)) return;
            try
            {
                string exe = Path.Combine(_dbAccessConfig.FolderPath, "dbaccess64.exe");
                if (!File.Exists(exe)) exe = Path.Combine(_dbAccessConfig.FolderPath, "dbaccess.exe");
                _dbAccessConfig.BinaryVersion = LerVersaoBinarioArquivo(exe);
            }
            catch { _dbAccessConfig.BinaryVersion = null; }
        }

        // =====================================================================
        // FEATURE 1: SINCRONIZAR COM TDS-VSCODE (%USERPROFILE%\.totvsls\servers.json)
        // =====================================================================
        private static string MapearBuildVersionTds(string binaryVersion)
        {
            if (string.IsNullOrWhiteSpace(binaryVersion))
                return "7.00.210324P";
            if (binaryVersion.StartsWith("24.") || binaryVersion.StartsWith("23.") || binaryVersion.StartsWith("20."))
                return "7.00.210324P";
            if (binaryVersion.StartsWith("19."))
                return "7.00.191205P";
            return "7.00.210324P";
        }

        private static string FormatarJsonIdentado(string json)
        {
            if (string.IsNullOrEmpty(json)) return "{}";
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inQuotes)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }
                if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else if (!char.IsWhiteSpace(ch))
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private void SincronizarTdsVsCode(AmbienteInfo amb)
        {
            if (amb == null) return;

            int tcpPort = 0;
            int.TryParse((amb.TcpPort ?? "").Trim(), out tcpPort);
            if (tcpPort <= 0)
            {
                StyledDialog.Info(this, "Porta TCP Ausente",
                    string.Format("O ambiente '{0}' não possui porta TCP válida configurada no appserver.ini para sincronizar com o TDS-VSCode.", amb.NomeIni));
                return;
            }

            string tdsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".totvsls");
            string serversJsonPath = Path.Combine(tdsDir, "servers.json");
            string buildVer = MapearBuildVersionTds(amb.BinaryVersion);
            string envName = string.IsNullOrWhiteSpace(amb.NomeIni) ? "ENVIRONMENT" : amb.NomeIni.Trim();

            bool confirm = StyledDialog.AskYesNo(
                this,
                "Sincronizar com TDS-VSCode",
                string.Format("Deseja adicionar/atualizar '{0}' no servers.json do VS Code (TOTVS Developer Studio)?", envName),
                string.Format("• Arquivo: {0}\n• Endereço: localhost:{1}\n• Ambiente: {2}\n• Build Version: {3}",
                    serversJsonPath, tcpPort, envName, buildVer),
                "Sincronizar",
                "Cancelar");
            if (!confirm) return;

            try
            {
                if (!Directory.Exists(tdsDir))
                    Directory.CreateDirectory(tdsDir);

                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 20 * 1024 * 1024;

                Dictionary<string, object> rootObj = null;
                if (File.Exists(serversJsonPath))
                {
                    try
                    {
                        string existingRaw = File.ReadAllText(serversJsonPath, Encoding.UTF8);
                        rootObj = js.DeserializeObject(existingRaw) as Dictionary<string, object>;
                    }
                    catch { rootObj = null; }
                }

                if (rootObj == null)
                {
                    rootObj = new Dictionary<string, object>();
                    rootObj["version"] = "0.2.0";
                    rootObj["includes"] = new object[0];
                    rootObj["configurations"] = new object[0];
                }

                List<object> configs = new List<object>();
                object rawCfgs;
                if (rootObj.TryGetValue("configurations", out rawCfgs) && rawCfgs is IEnumerable)
                {
                    foreach (object item in (IEnumerable)rawCfgs)
                        configs.Add(item);
                }

                Dictionary<string, object> existingEntry = null;
                foreach (object obj in configs)
                {
                    Dictionary<string, object> d = obj as Dictionary<string, object>;
                    if (d == null) continue;
                    object nObj;
                    if (d.TryGetValue("name", out nObj) && nObj != null &&
                        string.Equals(nObj.ToString().Trim(), envName, StringComparison.OrdinalIgnoreCase))
                    {
                        existingEntry = d;
                        break;
                    }
                }

                bool updated = (existingEntry != null);
                if (existingEntry == null)
                {
                    existingEntry = new Dictionary<string, object>();
                    existingEntry["id"] = Guid.NewGuid().ToString("N").Substring(0, 12);
                    existingEntry["type"] = "totvs_server_protheus";
                    existingEntry["includes"] = new object[0];
                    configs.Add(existingEntry);
                }

                existingEntry["name"] = envName;
                existingEntry["address"] = "localhost";
                existingEntry["port"] = tcpPort;
                existingEntry["buildVersion"] = buildVer;
                existingEntry["environment"] = envName;
                existingEntry["environments"] = new string[] { envName };
                existingEntry["secure"] = 0;

                rootObj["configurations"] = configs.ToArray();
                if (!rootObj.ContainsKey("version"))
                    rootObj["version"] = "0.2.0";

                string serialized = FormatarJsonIdentado(js.Serialize(rootObj));
                File.WriteAllText(serversJsonPath, serialized, Encoding.UTF8);

                NotificarWindows("TDS-VSCode Sincronizado", string.Format("Ambiente {0} (:{1}) {2} no servers.json.", envName, tcpPort, updated ? "atualizado" : "adicionado"));

                StyledDialog.Info(
                    this,
                    "TDS-VSCode Sincronizado",
                    string.Format("Ambiente '{0}' {1} com sucesso no servers.json!", envName, updated ? "atualizado" : "adicionado"),
                    string.Format("• Arquivo: {0}\n• Host/Porta: localhost:{1}\n• Build: {2}\n\nSe o VS Code já estiver aberto, recarregue a árvore do TOTVS Developer Studio.", serversJsonPath, tcpPort, buildVer));
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Sincronizar TDS-VSCode", "Não foi possível atualizar o arquivo servers.json.", ex.Message);
            }
        }

        // =====================================================================
        // FEATURE 7A: HISTORICO / SNAPSHOTS DE .INI (ULTIMOS 5) + ROLLBACK
        // =====================================================================
        private string ObterPastaSnapshotsIni(AmbienteInfo amb)
        {
            string key = Math.Abs((amb != null && amb.IniPath != null ? amb.IniPath : "").ToLowerInvariant().GetHashCode()).ToString("X8");
            string safeName = SanitizePathName(amb != null ? amb.NomeIni : "ini") + "_" + key;
            string dir = Path.Combine(_appDataDir, "ini_snapshots", safeName);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
        }

        private void SalvarSnapshotIni(AmbienteInfo amb)
        {
            if (amb == null || string.IsNullOrEmpty(amb.IniPath) || !File.Exists(amb.IniPath))
                return;

            try
            {
                string dir = ObterPastaSnapshotsIni(amb);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string dest = Path.Combine(dir, string.Format("appserver_{0}.ini", stamp));
                File.Copy(amb.IniPath, dest, true);

                // Mantem apenas os ultimos 5 snapshots
                FileInfo[] files = new DirectoryInfo(dir)
                    .GetFiles("*.ini")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToArray();
                for (int i = 5; i < files.Length; i++)
                {
                    try { files[i].Delete(); } catch { }
                }
            }
            catch { }
        }

        private void AbrirModalHistoricoIni(AmbienteInfo amb, Action onRestored)
        {
            if (amb == null || string.IsNullOrEmpty(amb.IniPath)) return;

            string dir = ObterPastaSnapshotsIni(amb);
            FileInfo[] snaps = Directory.Exists(dir)
                ? new DirectoryInfo(dir).GetFiles("*.ini").OrderByDescending(f => f.LastWriteTimeUtc).ToArray()
                : new FileInfo[0];

            if (snaps.Length == 0)
            {
                StyledDialog.Info(this, "Histórico de .ini",
                    string.Format("Ainda não existem backups automáticos de appserver.ini para '{0}'.", amb.NomeIni),
                    "Os últimos 5 snapshots são salvos automaticamente sempre que você edita o .ini pelo TOTVSHub.");
                return;
            }

            Window dlg = new Window();
            dlg.Title = "Histórico de appserver.ini - " + amb.NomeIni;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 560;
            dlg.Height = 440;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.WindowStyle = WindowStyle.ToolWindow;
            dlg.Background = UiTheme.BgWindow;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            head.Children.Add(new TextBlock { Text = "Histórico / Rollback — " + amb.NomeIni, Foreground = UiTheme.TextPrimary, FontSize = 15, FontWeight = FontWeights.Bold });
            head.Children.Add(new TextBlock { Text = "Selecione uma versão anterior salva automaticamente antes de edições no appserver.ini:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetRow(head, 0);
            g.Children.Add(head);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel list = new StackPanel();
            foreach (FileInfo fi in snaps)
            {
                FileInfo captured = fi;
                Border row = new Border();
                row.Background = UiTheme.BgCard;
                row.BorderBrush = UiTheme.BorderSubtle;
                row.BorderThickness = new Thickness(1);
                row.CornerRadius = new CornerRadius(8);
                row.Padding = new Thickness(12, 10, 12, 10);
                row.Margin = new Thickness(0, 0, 0, 8);

                DockPanel dp = new DockPanel();
                Button btnRestore = UiTheme.CreateActionButton("Restaurar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnRestore.Padding = new Thickness(12, 6, 12, 6);
                DockPanel.SetDock(btnRestore, Dock.Right);
                btnRestore.Click += delegate
                {
                    bool ok = StyledDialog.AskYesNo(dlg, "Restaurar Snapshot",
                        string.Format("Deseja restaurar o appserver.ini de {0}?", captured.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss")),
                        "A versão atual também será salva como snapshot antes de restaurar.",
                        "Restaurar", "Cancelar");
                    if (!ok) return;

                    try
                    {
                        SalvarSnapshotIni(amb);
                        File.Copy(captured.FullName, amb.IniPath, true);
                        AtualizarDadosIniAmbiente(amb);
                        RecalcularAlertas();
                        NotificarWindows("INI Restaurado", string.Format("appserver.ini de {0} restaurado.", amb.NomeIni));
                        dlg.Close();
                        if (onRestored != null) onRestored();
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(dlg, "Erro", "Não foi possível restaurar o snapshot: " + ex.Message);
                    }
                };
                dp.Children.Add(btnRestore);

                StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = captured.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss"),
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold
                });
                info.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}  •  {1}", captured.Name, FormatarTamanhoRpo(captured.Length)),
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11
                });
                dp.Children.Add(info);

                row.Child = dp;
                list.Children.Add(row);
            }
            sv.Content = list;
            Grid.SetRow(sv, 1);
            g.Children.Add(sv);

            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.HorizontalAlignment = HorizontalAlignment.Right;
            btnClose.Padding = new Thickness(16, 7, 16, 7);
            btnClose.Margin = new Thickness(0, 10, 0, 0);
            btnClose.Click += delegate { dlg.Close(); };
            Grid.SetRow(btnClose, 2);
            g.Children.Add(btnClose);

            dlg.Content = g;
            dlg.ShowDialog();
        }

        // =====================================================================
        // FEATURE 5: RESOLUCAO AUTOMATICA DE CONFLITO DE PORTAS (1 CLIQUE)
        // =====================================================================
        private HashSet<int> ColetarTodasPortasUsadasNosAmbientes()
        {
            HashSet<int> used = new HashSet<int>();
            if (_ambientes != null)
            {
                foreach (AmbienteInfo a in _ambientes)
                {
                    if (a == null) continue;
                    string[] vals = new string[] { a.TcpPort, a.WebAppPort, a.RestPort, a.WebServicesPort };
                    foreach (string s in vals)
                    {
                        int p;
                        if (int.TryParse((s ?? "").Trim(), out p) && p > 0) used.Add(p);
                    }
                }
            }
            if (_dbAccessConfig != null && _dbAccessConfig.MonitorPort > 0)
                used.Add(_dbAccessConfig.MonitorPort);
            return used;
        }

        private int EncontrarProximaPortaLivre(int portaBase, HashSet<int> usadasNoHub)
        {
            int candidate = portaBase > 1024 ? portaBase + 1 : 1235;
            Dictionary<int, int> listening = NativeWin32.GetListeningTcpPortsMap();
            for (int tries = 0; tries < 5000; tries++)
            {
                if (candidate >= 65000) candidate = 10000;
                if (!usadasNoHub.Contains(candidate) && !listening.ContainsKey(candidate))
                    return candidate;
                candidate++;
            }
            return candidate;
        }

        private bool RealocarPortaLivreParaAmbiente(AmbienteInfo amb, AlertaConflito alerta)
        {
            if (amb == null || alerta == null || string.IsNullOrEmpty(amb.IniPath) || !File.Exists(amb.IniPath))
                return false;

            string targetSection = alerta.PortSection;
            string targetKey = string.IsNullOrWhiteSpace(alerta.PortKey) ? "Port" : alerta.PortKey;
            if (string.IsNullOrWhiteSpace(targetSection))
                return false;

            int currentPort = 0;
            int.TryParse((alerta.ConflictingPortValue ?? "").Trim(), out currentPort);
            if (currentPort <= 0)
            {
                if (string.Equals(targetSection, "TCP", StringComparison.OrdinalIgnoreCase)) int.TryParse(amb.TcpPort, out currentPort);
                else if (string.Equals(targetSection, "WEBAPP", StringComparison.OrdinalIgnoreCase)) int.TryParse(amb.WebAppPort, out currentPort);
                else if (string.Equals(targetSection, "HTTPREST", StringComparison.OrdinalIgnoreCase)) int.TryParse(amb.RestPort, out currentPort);
                else if (string.Equals(targetSection, "WEBSERVICES", StringComparison.OrdinalIgnoreCase)) int.TryParse(amb.WebServicesPort, out currentPort);
            }
            if (currentPort <= 0) currentPort = 1234;

            HashSet<int> used = ColetarTodasPortasUsadasNosAmbientes();
            int newPort = EncontrarProximaPortaLivre(currentPort, used);

            bool confirm = StyledDialog.AskYesNo(
                this,
                "Realocar Porta Livre",
                string.Format("Alterar [{0}] > {1} em '{2}' de {3} para {4}?", targetSection, targetKey, amb.NomeIni, currentPort, newPort),
                "Um snapshot automático do appserver.ini será salvo antes da alteração.",
                "Realocar agora",
                "Cancelar");
            if (!confirm) return false;

            try
            {
                SalvarSnapshotIni(amb);
                List<IniSection> sections = ParseIniFile(amb.IniPath);
                IniSection sec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, targetSection, StringComparison.OrdinalIgnoreCase));
                if (sec == null)
                {
                    sec = new IniSection { Name = targetSection, IsCommented = false };
                    sections.Add(sec);
                }
                AtualizarOuAdicionarChave(sec, targetKey, newPort.ToString());
                SalvarArquivoIni(amb.IniPath, sections);

                AtualizarDadosIniAmbiente(amb);
                if (amb.State == EnvRunState.Active)
                    MarcarNecessitaReinicio(amb);
                RecalcularAlertas();
                RenderizarCards();

                NotificarWindows("Porta Realocada", string.Format("{0}: [{1}] {2} -> {3}.", amb.NomeIni, targetSection, currentPort, newPort));
                StyledDialog.Info(this, "Porta Realocada",
                    string.Format("Porta [{0}] > {1} de '{2}' alterada de {3} para {4} com sucesso!", targetSection, targetKey, amb.NomeIni, currentPort, newPort));
                return true;
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Realocar Porta", "Não foi possível gravar o appserver.ini: " + ex.Message);
                return false;
            }
        }

        // =====================================================================
        // FEATURE 6: DIFF VISUAL DE APPSERVER.INI ENTRE 2 AMBIENTES
        // =====================================================================
        private void AbrirModalDiffIni(AmbienteInfo initialAmb = null)
        {
            List<AmbienteInfo> validos = _ambientes
                .Where(a => a != null && !string.IsNullOrEmpty(a.IniPath) && File.Exists(a.IniPath) && !_hiddenDirs.Contains(a.AppDir))
                .OrderBy(a => a.NomeIni)
                .ToList();

            if (validos.Count < 2)
            {
                StyledDialog.Info(this, "Diff de appserver.ini", "São necessários pelo menos 2 ambientes visíveis para comparar appserver.ini.");
                return;
            }

            Window dlg = new Window();
            dlg.Title = "Diff Visual de appserver.ini";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 920;
            dlg.Height = 620;
            dlg.MinWidth = 720;
            dlg.MinHeight = 460;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.WindowStyle = WindowStyle.ToolWindow;
            dlg.Background = UiTheme.BgWindow;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Selectors
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header row
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Diff list
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            Grid selGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ComboBox cmbA = new ComboBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
            ComboBox cmbB = new ComboBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
            foreach (AmbienteInfo a in validos)
            {
                cmbA.Items.Add(new ComboBoxItem { Content = a.NomeIni + "  (" + a.PastaBase + ")", Tag = a });
                cmbB.Items.Add(new ComboBoxItem { Content = a.NomeIni + "  (" + a.PastaBase + ")", Tag = a });
            }

            int idxA = initialAmb != null ? validos.FindIndex(x => string.Equals(x.AppDir, initialAmb.AppDir, StringComparison.OrdinalIgnoreCase)) : 0;
            if (idxA < 0) idxA = 0;
            int idxB = (idxA == 0) ? 1 : 0;
            cmbA.SelectedIndex = idxA;
            cmbB.SelectedIndex = idxB;

            Grid.SetColumn(cmbA, 0);
            selGrid.Children.Add(cmbA);

            TextBlock vsLbl = new TextBlock { Text = "  vs  ", Foreground = UiTheme.AccentLightBlue, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            Grid.SetColumn(vsLbl, 1);
            selGrid.Children.Add(vsLbl);

            Grid.SetColumn(cmbB, 2);
            selGrid.Children.Add(cmbB);

            CheckBox chkOnlyDiff = new CheckBox
            {
                Content = "Somente diferenças",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(chkOnlyDiff, 3);
            selGrid.Children.Add(chkOnlyDiff);

            Grid.SetRow(selGrid, 0);
            g.Children.Add(selGrid);

            TextBlock lblCount = new TextBlock { Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(lblCount, 1);
            g.Children.Add(lblCount);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel rowsPanel = new StackPanel();
            sv.Content = rowsPanel;
            Grid.SetRow(sv, 2);
            g.Children.Add(sv);

            Action renderDiff = delegate
            {
                rowsPanel.Children.Clear();
                ComboBoxItem ia = cmbA.SelectedItem as ComboBoxItem;
                ComboBoxItem ib = cmbB.SelectedItem as ComboBoxItem;
                AmbienteInfo a = ia != null ? ia.Tag as AmbienteInfo : null;
                AmbienteInfo b = ib != null ? ib.Tag as AmbienteInfo : null;
                if (a == null || b == null) return;

                Dictionary<string, string> mapA = ExtrairMapaFlatIni(a.IniPath);
                Dictionary<string, string> mapB = ExtrairMapaFlatIni(b.IniPath);
                List<string> allKeys = mapA.Keys.Union(mapB.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k).ToList();

                bool onlyDiff = chkOnlyDiff.IsChecked == true;
                int diffCount = 0;

                foreach (string k in allKeys)
                {
                    string va, vb;
                    bool hasA = mapA.TryGetValue(k, out va);
                    bool hasB = mapB.TryGetValue(k, out vb);
                    bool equal = hasA && hasB && string.Equals(va ?? "", vb ?? "", StringComparison.OrdinalIgnoreCase);
                    if (!equal) diffCount++;
                    if (onlyDiff && equal) continue;

                    Border row = new Border();
                    row.Background = !equal
                        ? (!hasB ? UiTheme.BrushFromHex("#052E16") : (!hasA ? UiTheme.BrushFromHex("#0C2D48") : UiTheme.BrushFromHex("#451A03")))
                        : UiTheme.BgCard;
                    row.BorderBrush = UiTheme.BorderSubtle;
                    row.BorderThickness = new Thickness(1);
                    row.CornerRadius = new CornerRadius(5);
                    row.Padding = new Thickness(10, 6, 10, 6);
                    row.Margin = new Thickness(0, 0, 0, 4);

                    Grid rg = new Grid();
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    TextBlock tKey = new TextBlock { Text = k, Foreground = UiTheme.AccentLightBlue, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
                    TextBlock tA = new TextBlock { Text = hasA ? va : "(ausente)", Foreground = hasA ? UiTheme.TextPrimary : UiTheme.TextMuted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
                    TextBlock tB = new TextBlock { Text = hasB ? vb : "(ausente)", Foreground = hasB ? UiTheme.TextPrimary : UiTheme.TextMuted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

                    Grid.SetColumn(tKey, 0);
                    Grid.SetColumn(tA, 1);
                    Grid.SetColumn(tB, 2);
                    rg.Children.Add(tKey);
                    rg.Children.Add(tA);
                    rg.Children.Add(tB);

                    row.Child = rg;
                    rowsPanel.Children.Add(row);
                }

                lblCount.Text = string.Format("Total de chaves analisadas: {0}  •  Diferenças encontradas: {1}  (Verde = só em {2} | Azul = só em {3} | Âmbar = valores diferentes)",
                    allKeys.Count, diffCount, a.NomeIni, b.NomeIni);
            };

            cmbA.SelectionChanged += delegate { renderDiff(); };
            cmbB.SelectionChanged += delegate { renderDiff(); };
            chkOnlyDiff.Checked += delegate { renderDiff(); };
            chkOnlyDiff.Unchecked += delegate { renderDiff(); };

            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.HorizontalAlignment = HorizontalAlignment.Right;
            btnClose.Padding = new Thickness(16, 7, 16, 7);
            btnClose.Margin = new Thickness(0, 10, 0, 0);
            btnClose.Click += delegate { dlg.Close(); };
            Grid.SetRow(btnClose, 3);
            g.Children.Add(btnClose);

            dlg.Content = g;
            renderDiff();
            dlg.ShowDialog();
        }

        private Dictionary<string, string> ExtrairMapaFlatIni(string iniPath)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (IniSection sec in ParseIniFile(iniPath))
            {
                if (sec.IsCommented) continue;
                foreach (IniEntry e in sec.Entries)
                {
                    if (e.IsPureComment || e.IsCommented || string.IsNullOrWhiteSpace(e.Key)) continue;
                    string fullKey = string.Format("[{0}] {1}", sec.Name, e.Key);
                    map[fullKey] = e.Value ?? "";
                }
            }
            return map;
        }

        // =====================================================================
        // FEATURE 7B: WIZARD PARA CLONAR AMBIENTE (PORTAS LIVRES + SPECIALKEY)
        // =====================================================================
        private void AbrirWizardClonarAmbiente(AmbienteInfo origem)
        {
            if (origem == null || string.IsNullOrEmpty(origem.AppDir) || !Directory.Exists(origem.AppDir))
                return;

            string baseRoot = Path.GetDirectoryName(NormalizePath(origem.AppDir));
            string defaultFolderName = Path.GetFileName(NormalizePath(origem.AppDir)) + "_clone";
            string defaultEnvName = (origem.NomeIni ?? "ENV") + "_CLONE";

            HashSet<int> usedPorts = ColetarTodasPortasUsadasNosAmbientes();
            int baseTcp = 1234; int.TryParse(origem.TcpPort, out baseTcp);
            int baseWeb = 8080; int.TryParse(origem.WebAppPort, out baseWeb);
            int baseRest = 8090; int.TryParse(origem.RestPort, out baseRest);

            int freeTcp = EncontrarProximaPortaLivre(baseTcp > 0 ? baseTcp : 1234, usedPorts); usedPorts.Add(freeTcp);
            int freeWeb = !string.IsNullOrEmpty(origem.WebAppPort) ? EncontrarProximaPortaLivre(baseWeb > 0 ? baseWeb : 8080, usedPorts) : 0; if (freeWeb > 0) usedPorts.Add(freeWeb);
            int freeRest = !string.IsNullOrEmpty(origem.RestPort) ? EncontrarProximaPortaLivre(baseRest > 0 ? baseRest : 8090, usedPorts) : 0; if (freeRest > 0) usedPorts.Add(freeRest);
            string newSpecialKey = defaultEnvName.ToUpperInvariant() + "_" + DateTime.Now.ToString("HHmm");

            Window dlg = new Window();
            dlg.Title = "Clonar Ambiente - " + origem.NomeIni;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 520;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.WindowStyle = WindowStyle.ToolWindow;
            dlg.ResizeMode = ResizeMode.NoResize;
            dlg.Background = UiTheme.BgWindow;
            dlg.FontFamily = new FontFamily("Segoe UI");

            StackPanel st = new StackPanel { Margin = new Thickness(20) };
            st.Children.Add(new TextBlock { Text = "Clonar Ambiente: " + origem.NomeIni, Foreground = UiTheme.TextPrimary, FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            st.Children.Add(new TextBlock { Text = "Copia a pasta do AppServer e já configura portas livres + nova SpecialKey no appserver.ini.", Foreground = UiTheme.TextSecondary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });

            st.Children.Add(new TextBlock { Text = "Nome da nova pasta (em " + baseRoot + "):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtFolder = new TextBox { Text = defaultFolderName, Background = UiTheme.BgInput, Foreground = UiTheme.TextPrimary, BorderBrush = UiTheme.BorderSubtle, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 10) };
            st.Children.Add(txtFolder);

            st.Children.Add(new TextBlock { Text = "Nome do novo ambiente (seção [ENV]):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtEnv = new TextBox { Text = defaultEnvName, Background = UiTheme.BgInput, Foreground = UiTheme.TextPrimary, BorderBrush = UiTheme.BorderSubtle, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 10) };
            st.Children.Add(txtEnv);

            st.Children.Add(new TextBlock
            {
                Text = string.Format("Portas livres sorteadas:  TCP={0}{1}{2}\nSpecialKey:  {3}",
                    freeTcp,
                    freeWeb > 0 ? "  •  WebApp=" + freeWeb : "",
                    freeRest > 0 ? "  •  REST=" + freeRest : "",
                    newSpecialKey),
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 12)
            });

            CheckBox chkSkipLogs = new CheckBox { Content = "Ignorar arquivos .log existentes na cópia (mais rápido)", IsChecked = true, Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 14) };
            st.Children.Add(chkSkipLogs);

            StackPanel btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Padding = new Thickness(14, 8, 14, 8);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };
            btnRow.Children.Add(btnCancel);

            Button btnClone = UiTheme.CreateActionButton("Clonar agora", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnClone.Padding = new Thickness(16, 8, 16, 8);
            btnClone.Click += delegate
            {
                string newFolderName = (txtFolder.Text ?? "").Trim();
                string newEnvName = (txtEnv.Text ?? "").Trim();
                if (string.IsNullOrEmpty(newFolderName) || string.IsNullOrEmpty(newEnvName))
                {
                    StyledDialog.Info(dlg, "Campos Obrigatórios", "Informe o nome da nova pasta e do novo ambiente.");
                    return;
                }

                string destDir = Path.Combine(baseRoot, newFolderName);
                if (Directory.Exists(destDir))
                {
                    StyledDialog.Info(dlg, "Pasta Já Existe", "Já existe uma pasta com esse nome:\n" + destDir);
                    return;
                }

                bool skipLogs = chkSkipLogs.IsChecked == true;
                btnClone.IsEnabled = false;
                btnClone.Content = "Clonando...";

                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        CopiarPastaClone(origem.AppDir, destDir, skipLogs);

                        string newIniPath = Path.Combine(destDir, "appserver.ini");
                        if (File.Exists(newIniPath))
                        {
                            List<IniSection> sections = ParseIniFile(newIniPath);
                            IniSection envSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, origem.NomeIni, StringComparison.OrdinalIgnoreCase));
                            if (envSec != null)
                            {
                                envSec.Name = newEnvName;
                                AtualizarOuAdicionarChave(envSec, "SpecialKey", newSpecialKey);
                            }

                            IniSection tcpSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, "TCP", StringComparison.OrdinalIgnoreCase));
                            if (tcpSec != null) AtualizarOuAdicionarChave(tcpSec, "Port", freeTcp.ToString());

                            if (freeWeb > 0)
                            {
                                IniSection webSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, "WEBAPP", StringComparison.OrdinalIgnoreCase));
                                if (webSec != null) AtualizarOuAdicionarChave(webSec, "Port", freeWeb.ToString());
                            }
                            if (freeRest > 0)
                            {
                                IniSection restSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, "HTTPREST", StringComparison.OrdinalIgnoreCase));
                                if (restSec != null) AtualizarOuAdicionarChave(restSec, "Port", freeRest.ToString());
                            }
                            SalvarArquivoIni(newIniPath, sections);
                        }

                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            dlg.Close();
                            NotificarWindows("Ambiente Clonado", string.Format("{0} criado com porta TCP {1}.", newEnvName, freeTcp));
                            CarregarAmbientesAsync(true);
                            StyledDialog.Info(this, "Ambiente Clonado com Sucesso",
                                string.Format("Ambiente '{0}' clonado em:\n{1}", newEnvName, destDir),
                                string.Format("• Porta TCP: {0}{1}{2}\n• SpecialKey: {3}",
                                    freeTcp,
                                    freeWeb > 0 ? "\n• Porta WebApp: " + freeWeb : "",
                                    freeRest > 0 ? "\n• Porta REST: " + freeRest : "",
                                    newSpecialKey));
                        }));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            btnClone.IsEnabled = true;
                            btnClone.Content = "Clonar agora";
                            StyledDialog.Info(dlg, "Erro ao Clonar", "Falha ao clonar o ambiente: " + ex.Message);
                        }));
                    }
                });
            };
            btnRow.Children.Add(btnClone);
            st.Children.Add(btnRow);

            dlg.Content = st;
            dlg.ShowDialog();
        }

        private static void CopiarPastaClone(string srcDir, string dstDir, bool skipLogs)
        {
            if (!Directory.Exists(dstDir)) Directory.CreateDirectory(dstDir);
            foreach (string file in Directory.GetFiles(srcDir))
            {
                if (skipLogs && file.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                    continue;
                File.Copy(file, Path.Combine(dstDir, Path.GetFileName(file)), true);
            }
            foreach (string sub in Directory.GetDirectories(srcDir))
            {
                string subName = Path.GetFileName(sub);
                if (subName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                CopiarPastaClone(sub, Path.Combine(dstDir, subName), skipLogs);
            }
        }
    }
}
