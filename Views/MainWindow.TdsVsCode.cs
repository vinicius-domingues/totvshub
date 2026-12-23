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
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private string _tdsServersJsonPath = "";
        private string _tdsLaunchJsonPath = "";
        private string _tdsVsCodePathsPrefPath;
        private string _tdsFilterText = "";
        private DateTime _tdsLastUpdatedTime = DateTime.Now;
        private StackPanel _tdsServersListPanel;
        private StackPanel _tdsLaunchListPanel;
        private TextBlock _tdsFolderLabel;
        private TextBlock _tdsLastUpdateLabel;
        private TextBlock _tdsStatsLabel;
        private string _tdsHiddenPrefPath;
        private HashSet<string> _hiddenTdsServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _hiddenTdsLaunches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _tdsShowingHidden = false;
        private Button _btnTdsToggleHidden;

        private void InicializarTdsVsCodeConfig()
        {
            if (string.IsNullOrEmpty(_tdsVsCodePathsPrefPath))
                _tdsVsCodePathsPrefPath = Path.Combine(_appDataDir, "tds_vscode_paths.txt");

            try
            {
                if (File.Exists(_tdsVsCodePathsPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_tdsVsCodePathsPrefPath, Encoding.UTF8))
                    {
                        int sep = line.IndexOf('=');
                        if (sep > 0)
                        {
                            string k = line.Substring(0, sep).Trim();
                            string v = line.Substring(sep + 1).Trim();
                            if (string.Equals(k, "servers", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                                _tdsServersJsonPath = v;
                            else if (string.Equals(k, "launch", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                                _tdsLaunchJsonPath = v;
                        }
                    }
                }
            }
            catch { }

            CarregarOcultosTdsVsCodeAppData();
            ThreadPool.QueueUserWorkItem(delegate { DetectarCaminhosTdsVsCodeAuto(); });
        }

        private void CarregarOcultosTdsVsCodeAppData()
        {
            if (string.IsNullOrEmpty(_tdsHiddenPrefPath))
                _tdsHiddenPrefPath = Path.Combine(_appDataDir, "tds_vscode_hidden.txt");
            _hiddenTdsServers.Clear();
            _hiddenTdsLaunches.Clear();
            try
            {
                if (File.Exists(_tdsHiddenPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_tdsHiddenPrefPath, Encoding.UTF8))
                    {
                        int sep = line.IndexOf('|');
                        if (sep > 0)
                        {
                            string kind = line.Substring(0, sep).Trim();
                            string key = line.Substring(sep + 1).Trim();
                            if (string.IsNullOrEmpty(key)) continue;
                            if (string.Equals(kind, "server", StringComparison.OrdinalIgnoreCase))
                                _hiddenTdsServers.Add(key);
                            else if (string.Equals(kind, "launch", StringComparison.OrdinalIgnoreCase))
                                _hiddenTdsLaunches.Add(key);
                        }
                    }
                }
            }
            catch { }
        }

        private void SalvarOcultosTdsVsCodeAppData()
        {
            try
            {
                if (string.IsNullOrEmpty(_tdsHiddenPrefPath))
                    _tdsHiddenPrefPath = Path.Combine(_appDataDir, "tds_vscode_hidden.txt");
                List<string> lines = new List<string>();
                foreach (string k in _hiddenTdsServers) lines.Add("server|" + k);
                foreach (string k in _hiddenTdsLaunches) lines.Add("launch|" + k);
                File.WriteAllLines(_tdsHiddenPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private string DetectarPastaIncludeExistenteTds()
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_tdsServersJsonPath) && File.Exists(_tdsServersJsonPath))
                {
                    Dictionary<string, object> r = LerJsonDicionario(_tdsServersJsonPath);
                    foreach (Dictionary<string, object> cfg in ObterListaConfiguracoes(r))
                    {
                        if (cfg.ContainsKey("includes") && cfg["includes"] is ArrayList)
                        {
                            foreach (object o in (ArrayList)cfg["includes"])
                            {
                                string cand = o != null ? o.ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(cand) && Directory.Exists(cand))
                                    return cand;
                            }
                        }
                    }
                }
            }
            catch { }

            string[] commonDirs = new string[] { @"C:TOTVSinclude", @"C:TOTVSFontesinclude", @"C:	otvsinclude" };
            foreach (string d in commonDirs)
            {
                if (Directory.Exists(d)) return d;
            }
            return "";
        }

        private void SalvarTdsVsCodePathsAppData()
        {
            try
            {
                if (string.IsNullOrEmpty(_tdsVsCodePathsPrefPath))
                    _tdsVsCodePathsPrefPath = Path.Combine(_appDataDir, "tds_vscode_paths.txt");

                List<string> lines = new List<string>();
                lines.Add("servers=" + (_tdsServersJsonPath ?? "").Trim());
                lines.Add("launch=" + (_tdsLaunchJsonPath ?? "").Trim());
                File.WriteAllLines(_tdsVsCodePathsPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private List<string> DescobrirCandidatosArquivoTds(string fileName)
        {
            List<string> found = new List<string>();
            Action<string> tryAdd = delegate(string candidate)
            {
                if (string.IsNullOrWhiteSpace(candidate)) return;
                string norm = NormalizePath(candidate);
                if (File.Exists(norm) && !found.Any(x => string.Equals(x, norm, StringComparison.OrdinalIgnoreCase)))
                    found.Add(norm);
            };

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.Equals(fileName, "servers.json", StringComparison.OrdinalIgnoreCase))
            {
                tryAdd(_tdsServersJsonPath);
                tryAdd(Path.Combine(userProfile, ".totvsls", "servers.json"));
                tryAdd(Path.Combine(userProfile, ".vscode", "servers.json"));
            }
            else
            {
                tryAdd(_tdsLaunchJsonPath);
                tryAdd(Path.Combine(userProfile, ".vscode", "launch.json"));
            }

            // Busca rasa em pastas comuns de fontes/projetos (max 2 niveis)
            List<string> roots = new List<string>();
            roots.Add(@"C:\TOTVS");
            roots.Add(@"C:\totvs");
            roots.Add(@"C:\Fontes");
            roots.Add(@"E:\Projects");
            roots.Add(Path.Combine(userProfile, "Documents"));
            roots.Add(Path.Combine(userProfile, "Desktop"));
            if (!string.IsNullOrEmpty(_rootPath))
            {
                roots.Add(_rootPath);
                try
                {
                    string parent = Path.GetDirectoryName(_rootPath);
                    if (!string.IsNullOrEmpty(parent)) roots.Add(parent);
                }
                catch { }
            }

            foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    tryAdd(Path.Combine(root, ".vscode", fileName));
                    tryAdd(Path.Combine(root, ".totvsls", fileName));
                    foreach (string sub in Directory.GetDirectories(root))
                    {
                        tryAdd(Path.Combine(sub, ".vscode", fileName));
                        tryAdd(Path.Combine(sub, ".totvsls", fileName));
                    }
                }
                catch { }
            }

            return found;
        }

        private void DetectarCaminhosTdsVsCodeAuto(bool checkServers = true, bool checkLaunch = true)
        {
            if (checkServers && (string.IsNullOrWhiteSpace(_tdsServersJsonPath) || !File.Exists(_tdsServersJsonPath)))
            {
                List<string> srvCandidates = DescobrirCandidatosArquivoTds("servers.json");
                if (srvCandidates.Count > 0)
                    _tdsServersJsonPath = srvCandidates[0];
            }

            if (checkLaunch && (string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) || !File.Exists(_tdsLaunchJsonPath)))
            {
                List<string> launchCandidates = DescobrirCandidatosArquivoTds("launch.json");
                if (launchCandidates.Count > 0)
                    _tdsLaunchJsonPath = launchCandidates[0];
            }
        }

        private static string NormalizarCaminhoArquivoTds(string rawPath, string defaultFileName)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return "";
            string clean = rawPath.Trim().Trim('"');
            if (Directory.Exists(clean))
                return Path.Combine(clean, defaultFileName);
            if (!clean.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(clean, defaultFileName);
            return clean;
        }

        private bool GarantirCaminhosTdsVsCode(bool exigirServers, bool exigirLaunch)
        {
            DetectarCaminhosTdsVsCodeAuto(exigirServers, exigirLaunch);

            bool okServers = !exigirServers || (!string.IsNullOrWhiteSpace(_tdsServersJsonPath) && File.Exists(_tdsServersJsonPath));
            bool okLaunch = !exigirLaunch || (!string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) && File.Exists(_tdsLaunchJsonPath));

            if (okServers && okLaunch)
                return true;

            return AbrirModalConfigurarPastasTdsVsCode(true);
        }

        private bool AbrirModalConfigurarPastasTdsVsCode(bool isPromptWhenMissing = false)
        {
            List<string> serversCandidates = DescobrirCandidatosArquivoTds("servers.json");
            List<string> launchCandidates = DescobrirCandidatosArquivoTds("launch.json");

            Window dlg = new Window();
            dlg.Title = "Configurar Pastas do TDS VSCode";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 620;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            bool confirmed = false;

            StackPanel body = new StackPanel { Margin = new Thickness(20) };

            TextBlock intro = new TextBlock();
            intro.Text = isPromptWhenMissing
                ? "Não foi possível localizar automaticamente ambos os arquivos do TDS VSCode. Selecione ou informe abaixo as pastas/arquivos de servers.json e launch.json:"
                : "Informe ou selecione as pastas/arquivos utilizados pelo TOTVS Developer Studio no VS Code:";
            intro.Foreground = UiTheme.TextSecondary;
            intro.FontSize = 12;
            intro.TextWrapping = TextWrapping.Wrap;
            intro.Margin = new Thickness(0, 0, 0, 14);
            body.Children.Add(intro);

            // 1. servers.json ComboBox + Procurar
            body.Children.Add(new TextBlock
            {
                Text = "Pasta ou arquivo servers.json (Servidores TDS):",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            DockPanel srvRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            ComboBox cmbServers = new ComboBox { IsEditable = true, Height = 32, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12 };
            foreach (string c in serversCandidates) cmbServers.Items.Add(c);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string defSrv = Path.Combine(userProfile, ".totvsls", "servers.json");
            if (!serversCandidates.Any(x => string.Equals(x, defSrv, StringComparison.OrdinalIgnoreCase)))
                cmbServers.Items.Add(defSrv);
            cmbServers.Text = !string.IsNullOrWhiteSpace(_tdsServersJsonPath) ? _tdsServersJsonPath : (serversCandidates.Count > 0 ? serversCandidates[0] : defSrv);

            Button btnBrowseSrv = UiTheme.CreateActionButton("Procurar...", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBrowseSrv.Height = 32;
            btnBrowseSrv.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseSrv.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Selecionar servers.json do TDS VSCode";
                ofd.Filter = "servers.json (*.json)|*.json|Todos os arquivos (*.*)|*.*";
                ofd.CheckFileExists = false;
                ofd.FileName = "servers.json";
                try
                {
                    string initDir = Path.GetDirectoryName(NormalizarCaminhoArquivoTds(cmbServers.Text, "servers.json"));
                    if (!string.IsNullOrEmpty(initDir) && Directory.Exists(initDir)) ofd.InitialDirectory = initDir;
                }
                catch { }
                if (ofd.ShowDialog(dlg) == true)
                    cmbServers.Text = ofd.FileName;
            };
            DockPanel.SetDock(btnBrowseSrv, Dock.Right);
            srvRow.Children.Add(btnBrowseSrv);
            srvRow.Children.Add(cmbServers);
            body.Children.Add(srvRow);

            // 2. launch.json ComboBox + Procurar
            body.Children.Add(new TextBlock
            {
                Text = "Pasta ou arquivo launch.json (Debug VSCode — pasta .vscode do projeto):",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            DockPanel launchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            ComboBox cmbLaunch = new ComboBox { IsEditable = true, Height = 32, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12 };
            foreach (string c in launchCandidates) cmbLaunch.Items.Add(c);
            cmbLaunch.Text = !string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) ? _tdsLaunchJsonPath : (launchCandidates.Count > 0 ? launchCandidates[0] : "");

            Button btnBrowseLaunch = UiTheme.CreateActionButton("Procurar...", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBrowseLaunch.Height = 32;
            btnBrowseLaunch.Margin = new Thickness(8, 0, 0, 0);
            btnBrowseLaunch.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Selecionar launch.json do VSCode";
                ofd.Filter = "launch.json (*.json)|*.json|Todos os arquivos (*.*)|*.*";
                ofd.CheckFileExists = false;
                ofd.FileName = "launch.json";
                try
                {
                    string initDir = Path.GetDirectoryName(NormalizarCaminhoArquivoTds(cmbLaunch.Text, "launch.json"));
                    if (!string.IsNullOrEmpty(initDir) && Directory.Exists(initDir)) ofd.InitialDirectory = initDir;
                }
                catch { }
                if (ofd.ShowDialog(dlg) == true)
                    cmbLaunch.Text = ofd.FileName;
            };
            DockPanel.SetDock(btnBrowseLaunch, Dock.Right);
            launchRow.Children.Add(btnBrowseLaunch);
            launchRow.Children.Add(cmbLaunch);
            body.Children.Add(launchRow);

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Salvar Caminhos", "#059669", "#10B981");
            btnSave.Click += delegate
            {
                string sPath = NormalizarCaminhoArquivoTds(cmbServers.Text, "servers.json");
                string lPath = NormalizarCaminhoArquivoTds(cmbLaunch.Text, "launch.json");
                if (string.IsNullOrWhiteSpace(sPath) && string.IsNullOrWhiteSpace(lPath))
                {
                    StyledDialog.Info(dlg, "Caminhos Vazios", "Informe ao menos um dos caminhos (servers.json ou launch.json).");
                    return;
                }

                _tdsServersJsonPath = sPath;
                _tdsLaunchJsonPath = lPath;
                SalvarTdsVsCodePathsAppData();
                confirmed = true;
                dlg.Close();
            };

            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            body.Children.Add(footer);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(
                dlg,
                "Pastas do TDS VSCode (servers.json e launch.json)",
                body,
                UiTheme.CreateVsCodeServerIcon(UiTheme.AccentLightBlue, 16));
            dlg.ShowDialog();

            if (confirmed && _currentTab == HubActiveTab.TdsVsCode)
                RenderizarConteudoTdsVsCode();

            return confirmed;
        }

        // =====================================================================
        // SNAPSHOTS / HISTORICO PARA DESFAZER ALTERACOES EM SERVERS / LAUNCH
        // =====================================================================
        private string ObterPastaSnapshotTds(string kind)
        {
            string dir = Path.Combine(_appDataDir, "tds_snapshots", kind);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        private void SalvarSnapshotTdsJson(string kind, string sourceFilePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath)) return;
                string dir = ObterPastaSnapshotTds(kind);
                string dest = Path.Combine(dir, string.Format("{0}_{1}.json", kind, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")));
                File.Copy(sourceFilePath, dest, true);

                FileInfo[] files = new DirectoryInfo(dir).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ToArray();
                for (int i = 15; i < files.Length; i++)
                {
                    try { files[i].Delete(); } catch { }
                }
            }
            catch { }
        }

        private void AbrirModalHistoricoTdsVsCode()
        {
            Window dlg = new Window();
            dlg.Title = "Histórico / Desfazer — TDS VSCode";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 640;
            dlg.Height = 480;
            dlg.MinWidth = 520;
            dlg.MinHeight = 360;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel topTabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            string selectedKind = "servers";

            Button btnTabSrv = UiTheme.CreateActionButton("servers.json", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnTabSrv.Margin = new Thickness(0, 0, 8, 0);
            Button btnTabLaunch = UiTheme.CreateActionButton("launch.json", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            topTabs.Children.Add(btnTabSrv);
            topTabs.Children.Add(btnTabLaunch);
            Grid.SetRow(topTabs, 0);
            root.Children.Add(topTabs);

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            StackPanel listPanel = new StackPanel();
            sv.Content = listPanel;
            Grid.SetRow(sv, 1);
            root.Children.Add(sv);

            Action renderHistory = null;
            renderHistory = delegate
            {
                listPanel.Children.Clear();
                btnTabSrv.Background = UiTheme.BrushFromHex(selectedKind == "servers" ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                btnTabLaunch.Background = UiTheme.BrushFromHex(selectedKind == "launch" ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);

                string dir = ObterPastaSnapshotTds(selectedKind);
                string targetFile = (selectedKind == "servers") ? _tdsServersJsonPath : _tdsLaunchJsonPath;
                FileInfo[] snaps = Directory.Exists(dir)
                    ? new DirectoryInfo(dir).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ToArray()
                    : new FileInfo[0];

                if (snaps.Length == 0)
                {
                    listPanel.Children.Add(new TextBlock
                    {
                        Text = string.Format("Nenhum backup automático encontrado ainda para {0}.json.\nOs backups são salvos automaticamente antes de qualquer alteração feita pelo TOTVSHub.", selectedKind),
                        Foreground = UiTheme.TextMuted,
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(4, 14, 4, 0)
                    });
                    return;
                }

                foreach (FileInfo fi in snaps)
                {
                    FileInfo captured = fi;
                    Border row = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12, 8, 12, 8),
                        Margin = new Thickness(0, 0, 0, 6)
                    };

                    DockPanel dp = new DockPanel();
                    Button btnRest = UiTheme.CreateActionButton("Restaurar", "#059669", "#10B981");
                    btnRest.Padding = new Thickness(10, 5, 10, 5);
                    btnRest.FontSize = 11.5;
                    btnRest.Click += delegate
                    {
                        if (string.IsNullOrWhiteSpace(targetFile))
                        {
                            StyledDialog.Info(dlg, "Caminho Não Configurado", "Configure o caminho do arquivo antes de restaurar.");
                            return;
                        }
                        if (!StyledDialog.AskYesNo(dlg, "Restaurar Snapshot",
                            string.Format("Deseja restaurar '{0}' para o estado salvo em {1:dd/MM/yyyy HH:mm:ss}?", Path.GetFileName(targetFile), captured.LastWriteTime),
                            "Um backup da versão atual será guardado antes de sobrescrever."))
                            return;

                        try
                        {
                            SalvarSnapshotTdsJson(selectedKind, targetFile);
                            string parentDir = Path.GetDirectoryName(targetFile);
                            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                                Directory.CreateDirectory(parentDir);
                            File.Copy(captured.FullName, targetFile, true);
                            RegistrarUsoFuncionalidade("restaurou historico TDS VSCode"); NotificarWindows("TDS VSCode Restaurado", Path.GetFileName(targetFile) + " restaurado com sucesso.");
                            if (_currentTab == HubActiveTab.TdsVsCode) RenderizarConteudoTdsVsCode();
                            StyledDialog.Info(dlg, "Restaurado com Sucesso", "Arquivo restaurado para o snapshot selecionado!");
                            renderHistory();
                        }
                        catch (Exception ex)
                        {
                            StyledDialog.Info(dlg, "Erro ao Restaurar", ex.Message);
                        }
                    };
                    DockPanel.SetDock(btnRest, Dock.Right);
                    dp.Children.Add(btnRest);

                    StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    info.Children.Add(new TextBlock
                    {
                        Text = captured.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss"),
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12.5,
                        FontWeight = FontWeights.SemiBold
                    });
                    info.Children.Add(new TextBlock
                    {
                        Text = string.Format("{0}  •  {1:N0} bytes", captured.Name, captured.Length),
                        Foreground = UiTheme.TextMuted,
                        FontSize = 10.5
                    });
                    dp.Children.Add(info);
                    row.Child = dp;
                    listPanel.Children.Add(row);
                }
            };

            btnTabSrv.Click += delegate { selectedKind = "servers"; renderHistory(); };
            btnTabLaunch.Click += delegate { selectedKind = "launch"; renderHistory(); };

            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.HorizontalAlignment = HorizontalAlignment.Right;
            btnClose.Margin = new Thickness(0, 10, 0, 0);
            btnClose.Click += delegate { dlg.Close(); };
            Grid.SetRow(btnClose, 2);
            root.Children.Add(btnClose);

            renderHistory();
            dlg.Content = UiTheme.WrapWithStandardModalChrome(
                dlg,
                "Histórico / Desfazer — TDS VSCode",
                root,
                UiTheme.CreateHistoryRestoreIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        // =====================================================================
        // LEITURA / ESCRITA SEGURA DE SERVERS.JSON E LAUNCH.JSON
        // =====================================================================
        private static string GerarIdAleatorioTds()
        {
            const string chars = "abcdefghijklmnopqrstuvwxyz0123456789";
            Random rnd = new Random(Guid.NewGuid().GetHashCode());
            char[] buf = new char[30];
            for (int i = 0; i < buf.Length; i++)
                buf[i] = chars[rnd.Next(chars.Length)];
            return new string(buf);
        }

        private Dictionary<string, object> LerJsonDicionario(string filePath)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = 20 * 1024 * 1024;
            if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    Dictionary<string, object> parsed = js.Deserialize<Dictionary<string, object>>(raw);
                    if (parsed != null) return parsed;
                }
            }
            return new Dictionary<string, object>();
        }

        private void GravarJsonDicionario(string kind, string filePath, Dictionary<string, object> rootObj)
        {
            SalvarSnapshotTdsJson(kind, filePath);
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = 20 * 1024 * 1024;
            string formatted = PrettyPrintJson(js.Serialize(rootObj));
            File.WriteAllText(filePath, formatted, Encoding.UTF8);
        }

        private List<Dictionary<string, object>> ObterListaConfiguracoes(Dictionary<string, object> rootObj)
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            if (rootObj == null || !rootObj.ContainsKey("configurations") || rootObj["configurations"] == null)
                return result;

            ArrayList arr = rootObj["configurations"] as ArrayList;
            if (arr != null)
            {
                foreach (object o in arr)
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    if (d != null) result.Add(d);
                }
            }
            else if (rootObj["configurations"] is object[])
            {
                foreach (object o in (object[])rootObj["configurations"])
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    if (d != null) result.Add(d);
                }
            }
            return result;
        }

        // =====================================================================
        // ACAO 1 DO APPSERVER: ADICIONAR SERVIDOR AO VSCODE (servers.json)
        // =====================================================================
        private void AdicionarServidorAoVsCode(AmbienteInfo amb)
        {
            if (amb == null) return;
            if (!GarantirCaminhosTdsVsCode(true, false)) return;
            if (string.IsNullOrWhiteSpace(_tdsServersJsonPath))
            {
                StyledDialog.Info(this, "TDS VSCode", "Caminho do servers.json não informado.");
                return;
            }

            try
            {
                int tcpPort = 1234;
                if (!string.IsNullOrWhiteSpace(amb.TcpPort))
                    int.TryParse(amb.TcpPort.Trim(), out tcpPort);

                string envName = !string.IsNullOrWhiteSpace(amb.NomeIni) ? amb.NomeIni.Trim() : (amb.PastaBase ?? "PROTHEUS");
                string buildVer = !string.IsNullOrWhiteSpace(amb.BinaryVersion) ? amb.BinaryVersion.Trim() : "7.00.240223P";

                Dictionary<string, object> rootObj = LerJsonDicionario(_tdsServersJsonPath);
                if (!rootObj.ContainsKey("version")) rootObj["version"] = "0.2.2";
                if (!rootObj.ContainsKey("includes")) rootObj["includes"] = new string[] { "" };
                if (!rootObj.ContainsKey("permissions"))
                {
                    Dictionary<string, object> perms = new Dictionary<string, object>();
                    perms["authorizationtoken"] = "";
                    rootObj["permissions"] = perms;
                }
                if (!rootObj.ContainsKey("connectedServer"))
                    rootObj["connectedServer"] = new Dictionary<string, object>();

                List<Dictionary<string, object>> configs = ObterListaConfiguracoes(rootObj);

                // Reaproveita a pasta de include mais comum ja usada pelo usuario
                string defaultInclude = @"C:\TOTVS\include";
                foreach (Dictionary<string, object> existing in configs)
                {
                    if (existing.ContainsKey("includes") && existing["includes"] is ArrayList)
                    {
                        ArrayList incArr = (ArrayList)existing["includes"];
                        if (incArr.Count > 0 && incArr[0] != null && !string.IsNullOrWhiteSpace(incArr[0].ToString()))
                        {
                            defaultInclude = incArr[0].ToString();
                            break;
                        }
                    }
                }

                Dictionary<string, object> match = configs.FirstOrDefault(c =>
                    string.Equals(GetDictString(c, "name"), envName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(GetDictString(c, "environment"), envName, StringComparison.OrdinalIgnoreCase));

                bool updated = (match != null);
                if (match == null)
                {
                    match = new Dictionary<string, object>();
                    match["id"] = GerarIdAleatorioTds();
                    match["type"] = "totvs_server_protheus";
                    match["name"] = envName;
                    match["port"] = tcpPort;
                    match["address"] = "localhost";
                    match["buildVersion"] = buildVer;
                    match["secure"] = false;
                    match["includes"] = new string[] { defaultInclude };
                    match["environments"] = new string[] { envName };
                    match["username"] = "admin";
                    match["environment"] = envName;
                    configs.Add(match);
                }
                else
                {
                    match["name"] = envName;
                    match["port"] = tcpPort;
                    match["address"] = "localhost";
                    match["buildVersion"] = buildVer;
                    match["environment"] = envName;
                    match["environments"] = new string[] { envName };
                }

                rootObj["configurations"] = configs;
                GravarJsonDicionario("servers", _tdsServersJsonPath, rootObj);

                if (_currentTab == HubActiveTab.TdsVsCode)
                    RenderizarConteudoTdsVsCode();

                RegistrarUsoFuncionalidade("adicionou servidor ao VSCode"); NotificarWindows("Servidor Adicionado ao VSCode",
                    string.Format("{0} (localhost:{1}) {2} no servers.json.", envName, tcpPort, updated ? "atualizado" : "adicionado"));

                StyledDialog.Info(this,
                    "Servidor no TDS VSCode",
                    string.Format("Ambiente '{0}' {1} com sucesso no servers.json!", envName, updated ? "atualizado" : "adicionado"),
                    string.Format("• Arquivo: {0}\n• Endereço: localhost:{1}\n• Ambiente: {2}\n• Build: {3}",
                        _tdsServersJsonPath, tcpPort, envName, buildVer));
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Atualizar servers.json", "Não foi possível gravar o servidor no TDS VSCode.", ex.Message);
            }
        }

        // =====================================================================
        // ACAO DO APPSERVER: ATUALIZAR FONTES (SYNC servers.json + ABRIR VSCODE)
        // =====================================================================
        private static string _cachedVsCodeExePath = null;

        private static string LocalizarExecutavelVsCode()
        {
            if (!string.IsNullOrEmpty(_cachedVsCodeExePath) && File.Exists(_cachedVsCodeExePath))
                return _cachedVsCodeExePath;

            List<string> candidates = new List<string>();
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localApp))
                    candidates.Add(Path.Combine(localApp, @"Programs\Microsoft VS Code\Code.exe"));
            }
            catch { }

            candidates.Add(@"C:\Program Files\Microsoft VS Code\Code.exe");
            candidates.Add(@"C:\Program Files (x86)\Microsoft VS Code\Code.exe");

            for (int i = 0; i < candidates.Count; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    _cachedVsCodeExePath = candidates[i];
                    return _cachedVsCodeExePath;
                }
            }

            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] dirs = pathEnv.Split(';');
                for (int i = 0; i < dirs.Length; i++)
                {
                    string d = (dirs[i] ?? "").Trim().Trim('"');
                    if (string.IsNullOrEmpty(d) || d.StartsWith(@"\\")) continue;
                    string cExe = Path.Combine(d, "Code.exe");
                    if (File.Exists(cExe)) { _cachedVsCodeExePath = cExe; return _cachedVsCodeExePath; }
                    string cCmd = Path.Combine(d, "code.cmd");
                    if (File.Exists(cCmd)) { _cachedVsCodeExePath = cCmd; return _cachedVsCodeExePath; }
                }
            }
            catch { }

            return null;
        }

        private void AtualizarFontesVsCode(AmbienteInfo amb)
        {
            if (amb == null) return;

            int tcpPort = 1234;
            if (!string.IsNullOrWhiteSpace(amb.TcpPort))
                int.TryParse(amb.TcpPort.Trim(), out tcpPort);

            string envName = !string.IsNullOrWhiteSpace(amb.NomeIni) ? amb.NomeIni.Trim() : (amb.PastaBase ?? "PROTHEUS");

            // Executa descoberta de servers.json, leitura/gravacao, busca do Code.exe e abertura totalmente em background para nunca travar a UI
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (string.IsNullOrWhiteSpace(_tdsServersJsonPath) || !File.Exists(_tdsServersJsonPath))
                    DetectarCaminhosTdsVsCodeAuto(true, false);

                string serversPath = _tdsServersJsonPath;
                if (string.IsNullOrWhiteSpace(serversPath) || !File.Exists(serversPath))
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (AbrirModalConfigurarPastasTdsVsCode(true) && !string.IsNullOrWhiteSpace(_tdsServersJsonPath) && File.Exists(_tdsServersJsonPath))
                            AtualizarFontesVsCode(amb);
                    }));
                    return;
                }

                string errMsg = null;
                bool vscodeMissing = false;

                try
                {
                    Dictionary<string, object> rootObj = LerJsonDicionario(serversPath);
                    if (!rootObj.ContainsKey("version")) rootObj["version"] = "0.2.2";
                    if (!rootObj.ContainsKey("includes")) rootObj["includes"] = new string[] { "" };
                    if (!rootObj.ContainsKey("permissions"))
                    {
                        Dictionary<string, object> perms = new Dictionary<string, object>();
                        perms["authorizationtoken"] = "";
                        rootObj["permissions"] = perms;
                    }
                    if (!rootObj.ContainsKey("connectedServer"))
                        rootObj["connectedServer"] = new Dictionary<string, object>();

                    List<Dictionary<string, object>> configs = ObterListaConfiguracoes(rootObj);

                    string defaultInclude = @"C:\TOTVS\include";
                    foreach (Dictionary<string, object> existing in configs)
                    {
                        if (existing.ContainsKey("includes") && existing["includes"] is ArrayList)
                        {
                            ArrayList incArr = (ArrayList)existing["includes"];
                            if (incArr.Count > 0 && incArr[0] != null && !string.IsNullOrWhiteSpace(incArr[0].ToString()))
                            {
                                defaultInclude = incArr[0].ToString();
                                break;
                            }
                        }
                    }

                    Dictionary<string, object> match = configs.FirstOrDefault(c =>
                        string.Equals(GetDictString(c, "name"), envName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(GetDictString(c, "environment"), envName, StringComparison.OrdinalIgnoreCase));

                    string serverId;
                    if (match == null)
                    {
                        serverId = GerarIdAleatorioTds();
                        match = new Dictionary<string, object>();
                        match["id"] = serverId;
                        match["type"] = "totvs_server_protheus";
                        match["name"] = envName;
                        match["port"] = tcpPort;
                        match["address"] = "localhost";
                        match["buildVersion"] = "";
                        match["secure"] = false;
                        match["includes"] = new string[] { defaultInclude };
                        match["environments"] = new string[] { envName };
                        match["username"] = "admin";
                        match["environment"] = envName;
                        configs.Add(match);
                    }
                    else
                    {
                        serverId = GetDictString(match, "id");
                        if (string.IsNullOrWhiteSpace(serverId))
                        {
                            serverId = GerarIdAleatorioTds();
                            match["id"] = serverId;
                        }
                        match["name"] = envName;
                        match["port"] = tcpPort;
                        match["address"] = "localhost";
                        match["environment"] = envName;
                        match["environments"] = new string[] { envName };
                    }

                    rootObj["configurations"] = configs;
                    rootObj["lastConnectedServer"] = serverId;

                    GravarJsonDicionario("servers", serversPath, rootObj);

                    string vscodeExe = LocalizarExecutavelVsCode();
                    if (string.IsNullOrEmpty(vscodeExe))
                    {
                        vscodeMissing = true;
                    }
                    else
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        if (vscodeExe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
                        {
                            psi.FileName = "cmd.exe";
                            psi.Arguments = string.Format("/c \"{0}\"", vscodeExe);
                            psi.UseShellExecute = false;
                            psi.CreateNoWindow = true;
                            psi.WindowStyle = ProcessWindowStyle.Hidden;
                        }
                        else
                        {
                            psi.FileName = vscodeExe;
                            psi.UseShellExecute = true;
                            psi.WorkingDirectory = Path.GetDirectoryName(vscodeExe);
                        }
                        Process.Start(psi);
                    }
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_currentTab == HubActiveTab.TdsVsCode)
                        RenderizarConteudoTdsVsCode();

                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Erro ao Abrir VS Code", "Não foi possível preparar o TDS-VSCode ou iniciar o VS Code.", errMsg);
                    }
                    else if (vscodeMissing)
                    {
                        RegistrarUsoFuncionalidade("atualizou fontes no VSCode");
                        StyledDialog.Info(this,
                            "VS Code não encontrado",
                            string.Format("O ambiente '{0}' já foi preenchido e definido como ativo no servers.json do TDS-VSCode!", envName),
                            "Porém não encontramos o executável Code.exe automaticamente. Abra o Visual Studio Code manualmente e a extensão TOTVS já carregará o servidor configurado.");
                    }
                    else
                    {
                        RegistrarUsoFuncionalidade("atualizou fontes no VSCode");
                        NotificarWindows("VS Code Aberto — Atualizar Fontes",
                            string.Format("Ambiente {0} (localhost:{1}) pré-selecionado no TDS-VSCode.", envName, tcpPort));
                    }
                }));
            });
        }

        // =====================================================================
        // ACAO 2 DO APPSERVER: CONFIGURAR DEBUG VSCODE (launch.json)
        // =====================================================================
        private void ConfigurarDebugVsCode(AmbienteInfo amb)
        {
            if (amb == null) return;
            if (!GarantirCaminhosTdsVsCode(false, true)) return;
            if (string.IsNullOrWhiteSpace(_tdsLaunchJsonPath))
            {
                StyledDialog.Info(this, "Debug VSCode", "Caminho do launch.json não informado.");
                return;
            }

            string envName = !string.IsNullOrWhiteSpace(amb.NomeIni) ? amb.NomeIni.Trim() : (amb.PastaBase ?? "PROTHEUS");

            Dictionary<string, object> existingDraft = new Dictionary<string, object>();
            existingDraft["type"] = "totvs_language_web_debug";
            existingDraft["request"] = "launch";
            existingDraft["name"] = envName;
            existingDraft["program"] = "${command:AskForProgramName}";
            existingDraft["isMultiSession"] = true;
            existingDraft["enableTableSync"] = true;
            existingDraft["enableMultiThread"] = true;
            existingDraft["smartclientUrl"] = "";

            AbrirModalEditarLaunchConfig(existingDraft, true);
        }

        private void AbrirModalEditarLaunchConfig(Dictionary<string, object> draft, bool upsertByName)
        {
            Window dlg = new Window();
            dlg.Title = "Configurar Debug VSCode (launch.json)";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 540;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            string originalName = GetDictString(draft, "name");

            StackPanel body = new StackPanel { Margin = new Thickness(20) };

            body.Children.Add(new TextBlock { Text = "Nome da configuração (name):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtName = new TextBox { Text = originalName, Background = UiTheme.BgInput, Foreground = UiTheme.TextPrimary, CaretBrush = UiTheme.TextPrimary, BorderBrush = UiTheme.BorderSubtle, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 10) };
            body.Children.Add(txtName);

            body.Children.Add(new TextBlock { Text = "Tipo (type):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            ComboBox cmbType = new ComboBox { IsEditable = true, Height = 30, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
            cmbType.Items.Add("totvs_language_web_debug");
            cmbType.Items.Add("totvs_language_debug");
            cmbType.Items.Add("totvs_tdsreplay_debug");
            string curType = GetDictString(draft, "type");
            cmbType.Text = string.IsNullOrEmpty(curType) ? "totvs_language_web_debug" : curType;
            body.Children.Add(cmbType);

            body.Children.Add(new TextBlock { Text = "SmartClient / WebApp URL (opcional — deixe vazio para servidores locais):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtUrl = new TextBox { Text = GetDictString(draft, "smartclientUrl"), Background = UiTheme.BgInput, Foreground = UiTheme.TextPrimary, CaretBrush = UiTheme.TextPrimary, BorderBrush = UiTheme.BorderSubtle, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 12) };
            body.Children.Add(txtUrl);

            CheckBox chkMultiSession = new CheckBox
            {
                Content = "isMultiSession",
                IsChecked = !draft.ContainsKey("isMultiSession") || Convert.ToBoolean(draft["isMultiSession"]),
                Foreground = UiTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkTableSync = new CheckBox
            {
                Content = "enableTableSync",
                IsChecked = !draft.ContainsKey("enableTableSync") || Convert.ToBoolean(draft["enableTableSync"]),
                Foreground = UiTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkMultiThread = new CheckBox
            {
                Content = "enableMultiThread",
                IsChecked = draft.ContainsKey("enableMultiThread") && Convert.ToBoolean(draft["enableMultiThread"]),
                Foreground = UiTheme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 14)
            };
            body.Children.Add(chkMultiSession);
            body.Children.Add(chkTableSync);
            body.Children.Add(chkMultiThread);

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Salvar no launch.json", "#059669", "#10B981");
            btnSave.Click += delegate
            {
                string cfgName = (txtName.Text ?? "").Trim();
                if (string.IsNullOrEmpty(cfgName))
                {
                    StyledDialog.Info(dlg, "Campo Obrigatório", "Informe o nome da configuração de debug.");
                    return;
                }

                try
                {
                    Dictionary<string, object> rootObj = LerJsonDicionario(_tdsLaunchJsonPath);
                    if (!rootObj.ContainsKey("version")) rootObj["version"] = "0.2.0";
                    List<Dictionary<string, object>> configs = ObterListaConfiguracoes(rootObj);

                    string matchKey = upsertByName ? cfgName : originalName;
                    Dictionary<string, object> target = configs.FirstOrDefault(c =>
                        string.Equals(GetDictString(c, "name"), matchKey, StringComparison.OrdinalIgnoreCase));

                    bool updated = (target != null);
                    if (target == null)
                    {
                        target = new Dictionary<string, object>();
                        configs.Add(target);
                    }

                    target["type"] = string.IsNullOrWhiteSpace(cmbType.Text) ? "totvs_language_web_debug" : cmbType.Text.Trim();
                    target["request"] = "launch";
                    target["name"] = cfgName;
                    if (!target.ContainsKey("program"))
                        target["program"] = "${command:AskForProgramName}";
                    target["isMultiSession"] = (chkMultiSession.IsChecked == true);
                    target["enableTableSync"] = (chkTableSync.IsChecked == true);
                    if (chkMultiThread.IsChecked == true)
                        target["enableMultiThread"] = true;
                    else
                        target.Remove("enableMultiThread");

                    string urlVal = (txtUrl.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(urlVal))
                        target["smartclientUrl"] = urlVal;
                    else
                        target.Remove("smartclientUrl");

                    rootObj["configurations"] = configs;
                    GravarJsonDicionario("launch", _tdsLaunchJsonPath, rootObj);

                    dlg.Close();
                    if (_currentTab == HubActiveTab.TdsVsCode)
                        RenderizarConteudoTdsVsCode();

                    RegistrarUsoFuncionalidade("configurou debug VSCode"); NotificarWindows("Debug VSCode Salvo", string.Format("Configuração '{0}' salva no launch.json.", cfgName));
                    StyledDialog.Info(this, "Debug VSCode Configurado",
                        string.Format("Configuração '{0}' {1} com sucesso no launch.json!", cfgName, updated ? "atualizada" : "adicionada"),
                        "Arquivo: " + _tdsLaunchJsonPath);
                }
                catch (Exception ex)
                {
                    StyledDialog.Info(dlg, "Erro ao Gravar launch.json", ex.Message);
                }
            };
            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            body.Children.Add(footer);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(
                dlg,
                "Configurar Debug VSCode (launch.json)",
                body,
                UiTheme.CreateVsCodeDebugIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        private void AbrirEscolhaTipoNovoServidorTds()
        {
            if (!GarantirCaminhosTdsVsCode(true, false)) return;

            Window dlg = new Window();
            dlg.Title = "Novo Servidor TDS (servers.json)";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 540;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            StackPanel body = new StackPanel { Margin = new Thickness(20) };
            body.Children.Add(new TextBlock
            {
                Text = "Como deseja adicionar o novo servidor ao servers.json?",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 14)
            });

            Grid cardsGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int chosenMode = 0; // 1 = ambiente cadastrado, 2 = manual

            Func<string, string, UIElement, Action, Border> makeChoiceCard = delegate(string title, string desc, UIElement icon, Action onClick)
            {
                Border c = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16, 16, 16, 16),
                    Cursor = Cursors.Hand
                };
                StackPanel sp = new StackPanel();
                Border icCircle = new Border
                {
                    Width = 38,
                    Height = 38,
                    CornerRadius = new CornerRadius(19),
                    Background = UiTheme.TagBg,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = icon
                };
                sp.Children.Add(icCircle);
                sp.Children.Add(new TextBlock
                {
                    Text = title,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 5)
                });
                sp.Children.Add(new TextBlock
                {
                    Text = desc,
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                });
                c.Child = sp;

                c.MouseEnter += delegate
                {
                    c.BorderBrush = UiTheme.AccentLightBlue;
                    c.Background = UiTheme.BgInput;
                };
                c.MouseLeave += delegate
                {
                    c.BorderBrush = UiTheme.BorderSubtle;
                    c.Background = UiTheme.BgCard;
                };
                c.MouseLeftButtonUp += delegate { onClick(); };
                return c;
            };

            Border cardFromEnv = makeChoiceCard(
                "Incluir por ambiente cadastrado",
                "Seleciona um AppServer do TOTVSHub e preenche nome, porta TCP, ambiente e localhost automaticamente.",
                UiTheme.CreateVsCodeServerIcon(UiTheme.AccentLightBlue, 18),
                delegate { chosenMode = 1; dlg.Close(); });
            Grid.SetColumn(cardFromEnv, 0);
            cardsGrid.Children.Add(cardFromEnv);

            Border cardManual = makeChoiceCard(
                "Incluir manualmente",
                "Formulário em branco (somente localhost e include se localizado) para preencher livremente.",
                UiTheme.CreatePencilIcon(UiTheme.TextSecondary, 17),
                delegate { chosenMode = 2; dlg.Close(); });
            Grid.SetColumn(cardManual, 2);
            cardsGrid.Children.Add(cardManual);

            body.Children.Add(cardsGrid);

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.HorizontalAlignment = HorizontalAlignment.Right;
            btnCancel.Click += delegate { dlg.Close(); };
            body.Children.Add(btnCancel);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body, UiTheme.CreateVsCodeServerIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();

            if (chosenMode == 1)
                AbrirModalEditarServerConfig(new Dictionary<string, object>(), true, true);
            else if (chosenMode == 2)
                AbrirModalEditarServerConfig(new Dictionary<string, object>(), true, false);
        }

        private void AbrirModalEditarServerConfig(Dictionary<string, object> draft, bool isNew, bool fromRegisteredEnv = false)
        {
            Window dlg = new Window();
            dlg.Title = isNew
                ? (fromRegisteredEnv ? "Novo Servidor por Ambiente (servers.json)" : "Novo Servidor Manual (servers.json)")
                : "Editar Servidor TDS (servers.json)";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 540;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            string originalId = GetDictString(draft, "id");
            string originalName = GetDictString(draft, "name");
            string detectedInclude = DetectarPastaIncludeExistenteTds();

            StackPanel body = new StackPanel { Margin = new Thickness(20) };

            ComboBox cmbEnvSource = null;
            if (isNew && fromRegisteredEnv)
            {
                List<AmbienteInfo> envList = (_ambientes ?? new List<AmbienteInfo>())
                    .Where(a => a != null && !_hiddenDirs.Contains(a.AppDir) &&
                                (!_ignoreOldFolders || string.IsNullOrEmpty(a.AppDir) || a.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) < 0))
                    .OrderBy(a => a.NomeIni)
                    .ToList();

                body.Children.Add(new TextBlock
                {
                    Text = "Ambiente cadastrado no TOTVSHub:",
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 4)
                });
                cmbEnvSource = new ComboBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
                foreach (AmbienteInfo a in envList)
                {
                    cmbEnvSource.Items.Add(new ComboBoxItem
                    {
                        Content = string.Format("{0}  ({1}  •  TCP {2})", a.NomeIni, a.PastaBase, string.IsNullOrEmpty(a.TcpPort) ? "-" : a.TcpPort),
                        Tag = a
                    });
                }
                body.Children.Add(cmbEnvSource);
            }

            body.Children.Add(new TextBlock { Text = "Nome do servidor (name):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtName = new TextBox
            {
                Text = isNew ? "" : originalName,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };
            body.Children.Add(txtName);

            Grid hostPortGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            hostPortGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            hostPortGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            hostPortGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel spAddr = new StackPanel();
            spAddr.Children.Add(new TextBlock { Text = "Endereço (address):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtAddr = new TextBox
            {
                Text = isNew ? "localhost" : (string.IsNullOrEmpty(GetDictString(draft, "address")) ? "localhost" : GetDictString(draft, "address")),
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6)
            };
            spAddr.Children.Add(txtAddr);
            Grid.SetColumn(spAddr, 0);
            hostPortGrid.Children.Add(spAddr);

            StackPanel spPort = new StackPanel();
            spPort.Children.Add(new TextBlock { Text = "Porta TCP (port):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtPort = new TextBox
            {
                Text = isNew ? "" : GetDictString(draft, "port"),
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6)
            };
            spPort.Children.Add(txtPort);
            Grid.SetColumn(spPort, 2);
            hostPortGrid.Children.Add(spPort);
            body.Children.Add(hostPortGrid);

            body.Children.Add(new TextBlock { Text = "Ambiente (environment):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtEnv = new TextBox
            {
                Text = isNew ? "" : GetDictString(draft, "environment"),
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8)
            };
            body.Children.Add(txtEnv);

            string existingInc = "";
            if (!isNew && draft.ContainsKey("includes") && draft["includes"] is ArrayList)
            {
                List<string> incs = new List<string>();
                foreach (object o in (ArrayList)draft["includes"])
                    if (o != null && !string.IsNullOrWhiteSpace(o.ToString())) incs.Add(o.ToString().Trim());
                existingInc = string.Join(";", incs.ToArray());
            }
            else if (isNew)
            {
                existingInc = detectedInclude; // somente se localizado
            }

            body.Children.Add(new TextBlock { Text = "Includes (pasta de arquivos .ch — separe múltiplas por ;):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
            DockPanel incDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            TextBox txtIncludes = new TextBox
            {
                Text = existingInc,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6)
            };
            Button btnPickInc = UiTheme.CreateActionButton(UiTheme.CreateFolderIcon(Brushes.White, 14), UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnPickInc.Width = 34;
            btnPickInc.Height = 32;
            btnPickInc.Padding = new Thickness(0);
            btnPickInc.Margin = new Thickness(6, 0, 0, 0);
            btnPickInc.ToolTip = "Selecionar pasta de includes (.ch)";
            btnPickInc.Click += delegate
            {
                string initial = (txtIncludes.Text ?? "").Split(';').FirstOrDefault(x => Directory.Exists(x.Trim()));
                string picked = SelecionarPastaModerna("Selecione a pasta de includes (.ch)", initial ?? @"C:\TOTVS");
                if (!string.IsNullOrWhiteSpace(picked) && Directory.Exists(picked))
                    txtIncludes.Text = picked;
            };
            DockPanel.SetDock(btnPickInc, Dock.Right);
            incDock.Children.Add(btnPickInc);
            incDock.Children.Add(txtIncludes);
            body.Children.Add(incDock);

            // Se modo por ambiente cadastrado, preencher automaticamente ao trocar no ComboBox
            if (cmbEnvSource != null)
            {
                Action applySelectedEnv = delegate
                {
                    ComboBoxItem cbi = cmbEnvSource.SelectedItem as ComboBoxItem;
                    AmbienteInfo a = cbi != null ? cbi.Tag as AmbienteInfo : null;
                    if (a == null) return;
                    string envName = !string.IsNullOrWhiteSpace(a.NomeIni) ? a.NomeIni.Trim() : (a.PastaBase ?? "");
                    txtName.Text = envName;
                    txtAddr.Text = "localhost";
                    txtPort.Text = (a.TcpPort ?? "").Trim();
                    txtEnv.Text = envName;
                    if (string.IsNullOrWhiteSpace(txtIncludes.Text) && !string.IsNullOrWhiteSpace(detectedInclude))
                        txtIncludes.Text = detectedInclude;
                };
                cmbEnvSource.SelectionChanged += delegate { applySelectedEnv(); };
                if (cmbEnvSource.Items.Count > 0)
                    cmbEnvSource.SelectedIndex = 0;
            }

            bool isSec = false;
            if (!isNew && draft.ContainsKey("secure") && draft["secure"] != null)
            {
                string sv = draft["secure"].ToString().ToLowerInvariant();
                isSec = (sv == "true" || sv == "1");
            }
            CheckBox chkSecure = new CheckBox { Content = "Conexão Segura (secure / SSL)", IsChecked = isSec, Foreground = UiTheme.TextPrimary, Margin = new Thickness(0, 0, 0, 14) };
            body.Children.Add(chkSecure);

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Salvar Servidor", "#059669", "#10B981");
            btnSave.Click += delegate
            {
                string nameVal = (txtName.Text ?? "").Trim();
                int portVal = 0;
                int.TryParse((txtPort.Text ?? "").Trim(), out portVal);
                if (string.IsNullOrEmpty(nameVal) || portVal <= 0)
                {
                    StyledDialog.Info(dlg, "Campos Inválidos", "Informe o nome do servidor e uma porta TCP numérica válida.");
                    return;
                }

                try
                {
                    Dictionary<string, object> rootObj = LerJsonDicionario(_tdsServersJsonPath);
                    if (!rootObj.ContainsKey("version")) rootObj["version"] = "0.2.2";
                    List<Dictionary<string, object>> configs = ObterListaConfiguracoes(rootObj);

                    Dictionary<string, object> target = null;
                    if (!isNew)
                    {
                        target = configs.FirstOrDefault(c =>
                            (!string.IsNullOrEmpty(originalId) && string.Equals(GetDictString(c, "id"), originalId, StringComparison.OrdinalIgnoreCase)) ||
                            string.Equals(GetDictString(c, "name"), originalName, StringComparison.OrdinalIgnoreCase));
                    }

                    if (target == null)
                    {
                        target = new Dictionary<string, object>();
                        target["id"] = GerarIdAleatorioTds();
                        target["type"] = "totvs_server_protheus";
                        target["username"] = "admin";
                        target["buildVersion"] = "";
                        configs.Add(target);
                    }

                    target["name"] = nameVal;
                    target["address"] = string.IsNullOrWhiteSpace(txtAddr.Text) ? "localhost" : txtAddr.Text.Trim();
                    target["port"] = portVal;
                    target["secure"] = (chkSecure.IsChecked == true);

                    string envVal = (txtEnv.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(envVal))
                    {
                        target["environment"] = envVal;
                        target["environments"] = new string[] { envVal };
                    }

                    string[] incParts = (txtIncludes.Text ?? "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToArray();
                    target["includes"] = incParts;

                    rootObj["configurations"] = configs;
                    GravarJsonDicionario("servers", _tdsServersJsonPath, rootObj);
                    RegistrarUsoFuncionalidade(isNew ? "adicionou servidor ao VSCode" : "editou servidor VSCode");

                    dlg.Close();
                    if (_currentTab == HubActiveTab.TdsVsCode) RenderizarConteudoTdsVsCode();
                }
                catch (Exception ex)
                {
                    StyledDialog.Info(dlg, "Erro ao Salvar", ex.Message);
                }
            };
            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            body.Children.Add(footer);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(
                dlg,
                dlg.Title,
                body,
                UiTheme.CreateVsCodeServerIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        // =====================================================================
        // ABA TDS VSCODE (A DIREITA DE LICENSE)
        // =====================================================================
        private void ShowTdsVsCodeView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.TdsVsCode;
            DetectarCaminhosTdsVsCodeAuto();

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.TdsVsCode);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border toolbar = BuildTdsVsCodeToolbar();
            Grid.SetRow(toolbar, 1);
            rootGrid.Children.Add(toolbar);

            Border divider = new Border();
            divider.Height = 3;
            divider.Background = UiTheme.BorderSubtle;
            divider.Margin = new Thickness(20, 0, 20, 6);
            Grid.SetRow(divider, 2);
            rootGrid.Children.Add(divider);

            // Divisao 50% / 50%: Esquerda = servers.json | Direita = launch.json
            Grid splitGrid = new Grid();
            splitGrid.Margin = new Thickness(20, 4, 20, 16);
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Painel Esquerdo: servers.json
            Border leftPane = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12)
            };
            Grid leftGrid = new Grid();
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel srvHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel srvHeaderBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(srvHeaderBtns, Dock.Right);

            Button btnNewSrv = UiTheme.CreateActionButton("+ Novo", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnNewSrv.Height = 26;
            btnNewSrv.Padding = new Thickness(10, 0, 10, 0);
            btnNewSrv.Margin = new Thickness(0, 0, 6, 0);
            btnNewSrv.FontSize = 11;
            btnNewSrv.ToolTip = "Adicionar novo servidor em servers.json";
            btnNewSrv.Click += delegate
            {
                AbrirEscolhaTipoNovoServidorTds();
            };
            srvHeaderBtns.Children.Add(btnNewSrv);

            Button btnOpenSrvJson = UiTheme.CreateActionButton("Abrir JSON", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnOpenSrvJson.Height = 26;
            btnOpenSrvJson.Padding = new Thickness(10, 0, 10, 0);
            btnOpenSrvJson.FontSize = 11;
            btnOpenSrvJson.Click += delegate
            {
                if (!string.IsNullOrWhiteSpace(_tdsServersJsonPath) && File.Exists(_tdsServersJsonPath))
                    try { Process.Start(_tdsServersJsonPath); } catch { }
                else
                    AbrirModalConfigurarPastasTdsVsCode(true);
            };
            srvHeaderBtns.Children.Add(btnOpenSrvJson);
            srvHeader.Children.Add(srvHeaderBtns);

            srvHeader.Children.Add(new TextBlock
            {
                Text = "servers.json",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetRow(srvHeader, 0);
            leftGrid.Children.Add(srvHeader);

            ScrollViewer svLeft = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _tdsServersListPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            svLeft.Content = _tdsServersListPanel;
            Grid.SetRow(svLeft, 1);
            leftGrid.Children.Add(svLeft);
            leftPane.Child = leftGrid;
            Grid.SetColumn(leftPane, 0);
            splitGrid.Children.Add(leftPane);

            // Painel Direito: launch.json
            Border rightPane = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12)
            };
            Grid rightGrid = new Grid();
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel launchHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel launchHeaderBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(launchHeaderBtns, Dock.Right);

            Button btnNewLaunch = UiTheme.CreateActionButton("+ Novo", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnNewLaunch.Height = 26;
            btnNewLaunch.Padding = new Thickness(10, 0, 10, 0);
            btnNewLaunch.Margin = new Thickness(0, 0, 6, 0);
            btnNewLaunch.FontSize = 11;
            btnNewLaunch.ToolTip = "Adicionar nova configuração de debug em launch.json";
            btnNewLaunch.Click += delegate
            {
                if (!GarantirCaminhosTdsVsCode(false, true)) return;
                AbrirModalEditarLaunchConfig(new Dictionary<string, object>(), true);
            };
            launchHeaderBtns.Children.Add(btnNewLaunch);

            Button btnOpenLaunchJson = UiTheme.CreateActionButton("Abrir JSON", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnOpenLaunchJson.Height = 26;
            btnOpenLaunchJson.Padding = new Thickness(10, 0, 10, 0);
            btnOpenLaunchJson.FontSize = 11;
            btnOpenLaunchJson.Click += delegate
            {
                if (!string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) && File.Exists(_tdsLaunchJsonPath))
                    try { Process.Start(_tdsLaunchJsonPath); } catch { }
                else
                    AbrirModalConfigurarPastasTdsVsCode(true);
            };
            launchHeaderBtns.Children.Add(btnOpenLaunchJson);
            launchHeader.Children.Add(launchHeaderBtns);

            launchHeader.Children.Add(new TextBlock
            {
                Text = "launch.json",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetRow(launchHeader, 0);
            rightGrid.Children.Add(launchHeader);

            ScrollViewer svRight = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _tdsLaunchListPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            svRight.Content = _tdsLaunchListPanel;
            Grid.SetRow(svRight, 1);
            rightGrid.Children.Add(svRight);
            rightPane.Child = rightGrid;
            Grid.SetColumn(rightPane, 2);
            splitGrid.Children.Add(rightPane);

            Grid.SetRow(splitGrid, 3);
            rootGrid.Children.Add(splitGrid);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.TdsVsCode, rootGrid);

            RenderizarConteudoTdsVsCode();
        }

        private Border BuildTdsVsCodeToolbar()
        {
            Border toolbar = new Border();
            toolbar.Padding = new Thickness(20, 14, 20, 10);
            toolbar.Background = UiTheme.BgWindow;

            Grid toolGrid = new Grid();
            toolGrid.Height = 34;
            toolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            toolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button btnFolder = UiTheme.CreateActionButton(
                UiTheme.CreateFolderIcon(Brushes.White, 16),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnFolder.Width = 38;
            btnFolder.Height = 34;
            btnFolder.Padding = new Thickness(0);
            btnFolder.Margin = new Thickness(0, 0, 10, 0);
            btnFolder.ToolTip = "Configurar caminhos de servers.json e launch.json";
            btnFolder.Click += delegate { AbrirModalConfigurarPastasTdsVsCode(false); };
            Grid.SetColumn(btnFolder, 0);
            toolGrid.Children.Add(btnFolder);

            Border searchContainer = new Border();
            searchContainer.Background = UiTheme.BgHeader;
            searchContainer.BorderBrush = UiTheme.BorderSubtle;
            searchContainer.BorderThickness = new Thickness(1);
            searchContainer.CornerRadius = new CornerRadius(8);
            searchContainer.Padding = new Thickness(12, 7, 12, 7);
            searchContainer.Margin = new Thickness(0, 0, 10, 0);

            DockPanel searchDock = new DockPanel();
            UIElement lupaIcon = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(lupaIcon, Dock.Left);
            searchDock.Children.Add(lupaIcon);

            Grid searchInner = new Grid();
            TextBlock searchPlaceholder = new TextBlock();
            searchPlaceholder.Text = "Filtrar servidores (servers.json) ou configurações de debug (launch.json)...";
            searchPlaceholder.Foreground = UiTheme.TextMuted;
            searchPlaceholder.FontSize = 13;
            searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            searchPlaceholder.IsHitTestVisible = false;

            TextBox txtSearch = new TextBox();
            txtSearch.Background = Brushes.Transparent;
            txtSearch.Foreground = UiTheme.TextPrimary;
            txtSearch.CaretBrush = UiTheme.TextPrimary;
            txtSearch.BorderThickness = new Thickness(0);
            txtSearch.FontSize = 13;
            txtSearch.VerticalAlignment = VerticalAlignment.Center;
            txtSearch.Text = _tdsFilterText ?? "";
            searchPlaceholder.Visibility = string.IsNullOrEmpty(txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            txtSearch.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                _tdsFilterText = txtSearch.Text;
                RenderizarConteudoTdsVsCode();
            };

            searchInner.Children.Add(searchPlaceholder);
            searchInner.Children.Add(txtSearch);
            searchDock.Children.Add(searchInner);
            searchContainer.Child = searchDock;
            Grid.SetColumn(searchContainer, 1);
            toolGrid.Children.Add(searchContainer);

            StackPanel rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            StackPanel histBtnContent = new StackPanel { Orientation = Orientation.Horizontal };
            histBtnContent.Children.Add(UiTheme.CreateHistoryRestoreIcon(UiTheme.AccentLightBlue, 13));
            histBtnContent.Children.Add(new TextBlock { Text = "Desfazer / Histórico", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            Button btnHist = UiTheme.CreateActionButton(histBtnContent, UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnHist.Height = 34;
            btnHist.Padding = new Thickness(11, 0, 11, 0);
            btnHist.Margin = new Thickness(0, 0, 8, 0);
            btnHist.ToolTip = "Visualizar histórico automático e desfazer alterações em servers.json ou launch.json";
            btnHist.Click += delegate { AbrirModalHistoricoTdsVsCode(); };
            rightTools.Children.Add(btnHist);

            _btnTdsToggleHidden = UiTheme.CreateActionButton(_tdsShowingHidden ? "👁 Ativos" : "👁 Ocultos", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            _btnTdsToggleHidden.Width = 100;
            _btnTdsToggleHidden.Height = 34;
            _btnTdsToggleHidden.Margin = new Thickness(0, 0, 8, 0);
            _btnTdsToggleHidden.ToolTip = "Alternar entre servidores/debugs ativos e ocultos no TDS VSCode";
            _btnTdsToggleHidden.Click += delegate
            {
                _tdsShowingHidden = !_tdsShowingHidden;
                _btnTdsToggleHidden.Content = _tdsShowingHidden ? "👁 Ativos" : "👁 Ocultos";
                RenderizarConteudoTdsVsCode();
            };
            rightTools.Children.Add(_btnTdsToggleHidden);

            System.Windows.Shapes.Path spinIcon = (System.Windows.Shapes.Path)UiTheme.CreateThinRefreshIcon(UiTheme.AccentLightBlue);
            Button btnReload = UiTheme.CreateFramelessIconButton(spinIcon, "Recarregar servers.json e launch.json");
            btnReload.Click += delegate
            {
                RotateTransform rt = spinIcon.RenderTransform as RotateTransform;
                if (rt == null) { rt = new RotateTransform(0); spinIcon.RenderTransform = rt; }
                DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(650));
                spin.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
                rt.BeginAnimation(RotateTransform.AngleProperty, spin);
                DetectarCaminhosTdsVsCodeAuto();
                _tdsLastUpdatedTime = DateTime.Now;
                RenderizarConteudoTdsVsCode();
            };
            rightTools.Children.Add(btnReload);

            Grid.SetColumn(rightTools, 2);
            toolGrid.Children.Add(rightTools);

            StackPanel toolbarWrapper = new StackPanel();
            toolbarWrapper.Children.Add(toolGrid);

            DockPanel infoBar = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            StackPanel rightStatsStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rightStatsStack, Dock.Right);

            _tdsLastUpdateLabel = new TextBlock
            {
                Foreground = UiTheme.TextMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _tdsLastUpdatedTime)
            };
            _tdsStatsLabel = new TextBlock
            {
                Foreground = UiTheme.TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            rightStatsStack.Children.Add(_tdsLastUpdateLabel);
            rightStatsStack.Children.Add(_tdsStatsLabel);

            _tdsFolderLabel = new TextBlock
            {
                Foreground = UiTheme.TextMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            infoBar.Children.Add(rightStatsStack);
            infoBar.Children.Add(_tdsFolderLabel);
            toolbarWrapper.Children.Add(infoBar);

            toolbar.Child = toolbarWrapper;
            return toolbar;
        }

        private void RenderizarConteudoTdsVsCode()
        {
            if (_tdsServersListPanel == null || _tdsLaunchListPanel == null) return;
            _tdsServersListPanel.Children.Clear();
            _tdsLaunchListPanel.Children.Clear();

            string srvDisplay = (!string.IsNullOrWhiteSpace(_tdsServersJsonPath) && File.Exists(_tdsServersJsonPath)) ? _tdsServersJsonPath : "Não localizado";
            string launchDisplay = (!string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) && File.Exists(_tdsLaunchJsonPath)) ? _tdsLaunchJsonPath : "Não localizado";

            if (_tdsFolderLabel != null)
                _tdsFolderLabel.Text = string.Format("servers.json: {0}   |   launch.json: {1}", srvDisplay, launchDisplay);
            if (_tdsLastUpdateLabel != null)
                _tdsLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _tdsLastUpdatedTime);

            string filter = (_tdsFilterText ?? "").Trim().ToLowerInvariant();
            int totalServers = 0;
            int totalLaunch = 0;

            // =================================================================
            // ESQUERDA (50%): SERVERS.JSON
            // =================================================================
            if (string.IsNullOrWhiteSpace(_tdsServersJsonPath) || !File.Exists(_tdsServersJsonPath))
            {
                _tdsServersListPanel.Children.Add(CriarBannerTdsNaoEncontrado("servers.json não localizado automaticamente. Clique abaixo para configurar a pasta/arquivo."));
            }
            else
            {
                try
                {
                    Dictionary<string, object> srvRoot = LerJsonDicionario(_tdsServersJsonPath);
                    List<Dictionary<string, object>> srvConfigs = ObterListaConfiguracoes(srvRoot);
                    totalServers = srvConfigs.Count;

                    foreach (Dictionary<string, object> cfg in srvConfigs)
                    {
                        Dictionary<string, object> capCfg = cfg;
                        string name = GetDictString(capCfg, "name");
                        string addr = GetDictString(capCfg, "address");
                        string port = GetDictString(capCfg, "port");
                        string env = GetDictString(capCfg, "environment");
                        string build = GetDictString(capCfg, "buildVersion");

                        string srvKey = !string.IsNullOrEmpty(GetDictString(capCfg, "id")) ? GetDictString(capCfg, "id") : name;
                        bool isHiddenSrv = _hiddenTdsServers.Contains(srvKey);
                        if (_tdsShowingHidden != isHiddenSrv) continue;

                        if (!string.IsNullOrEmpty(filter))
                        {
                            string blob = (name + " " + addr + " " + port + " " + env + " " + build).ToLowerInvariant();
                            if (!blob.Contains(filter)) continue;
                        }

                        Border card = new Border
                        {
                            Background = UiTheme.BgCard,
                            BorderBrush = UiTheme.BorderSubtle,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(9),
                            Padding = new Thickness(12, 9, 12, 9),
                            Margin = new Thickness(0, 0, 0, 7)
                        };

                        DockPanel dp = new DockPanel();
                        StackPanel rowBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
                        DockPanel.SetDock(rowBtns, Dock.Right);

                        Button btnEdit = UiTheme.CreateActionButton("Editar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                        btnEdit.Height = 25; btnEdit.Padding = new Thickness(9, 0, 9, 0); btnEdit.FontSize = 10.5; btnEdit.Margin = new Thickness(0, 0, 5, 0);
                        btnEdit.Click += delegate { AbrirModalEditarServerConfig(capCfg, false); };

                        Button btnDel = UiTheme.CreateActionButton("Remover", "#7F1D1D", "#DC2626");
                        btnDel.Height = 25; btnDel.Padding = new Thickness(9, 0, 9, 0); btnDel.FontSize = 10.5;
                        btnDel.Click += delegate
                        {
                            if (!StyledDialog.AskYesNo(this, "Remover Servidor",
                                string.Format("Remover '{0}' do servers.json?", name),
                                "Um backup automático será salvo para desfazer se precisar."))
                                return;
                            try
                            {
                                Dictionary<string, object> r = LerJsonDicionario(_tdsServersJsonPath);
                                List<Dictionary<string, object>> list = ObterListaConfiguracoes(r);
                                string targetId = GetDictString(capCfg, "id");
                                list.RemoveAll(x => (!string.IsNullOrEmpty(targetId) && string.Equals(GetDictString(x, "id"), targetId, StringComparison.OrdinalIgnoreCase)) ||
                                                    string.Equals(GetDictString(x, "name"), name, StringComparison.OrdinalIgnoreCase));
                                r["configurations"] = list;
                                GravarJsonDicionario("servers", _tdsServersJsonPath, r);
                                RenderizarConteudoTdsVsCode();
                            }
                            catch (Exception ex) { StyledDialog.Info(this, "Erro", ex.Message); }
                        };

                        Button btnHideSrv = UiTheme.CreateActionButton(
                            isHiddenSrv ? UiTheme.CreateEyeIcon(UiTheme.AccentAmber, 12) : UiTheme.CreateEyeOffIcon(UiTheme.TextSecondary, 12),
                            UiTheme.NeutralBtnHex,
                            UiTheme.NeutralBtnHoverHex);
                        btnHideSrv.Width = 28; btnHideSrv.Height = 25; btnHideSrv.Padding = new Thickness(0); btnHideSrv.Margin = new Thickness(0, 0, 5, 0);
                        btnHideSrv.ToolTip = isHiddenSrv ? "Desocultar servidor no TDS VSCode" : "Ocultar servidor no TDS VSCode (independente dos ambientes)";
                        btnHideSrv.Click += delegate
                        {
                            if (_hiddenTdsServers.Contains(srvKey)) _hiddenTdsServers.Remove(srvKey);
                            else _hiddenTdsServers.Add(srvKey);
                            SalvarOcultosTdsVsCodeAppData();
                            RenderizarConteudoTdsVsCode();
                        };

                        rowBtns.Children.Add(btnHideSrv);
                        rowBtns.Children.Add(btnEdit);
                        rowBtns.Children.Add(btnDel);
                        dp.Children.Add(rowBtns);

                        StackPanel left = new StackPanel();
                        left.Children.Add(new TextBlock
                        {
                            Text = string.IsNullOrEmpty(name) ? "(sem nome)" : name,
                            Foreground = UiTheme.TextPrimary,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        });

                        WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
                        pills.Children.Add(CreateMetaPill("Endereço", addr + ":" + port));
                        if (!string.IsNullOrEmpty(env)) pills.Children.Add(CreateMetaPill("Ambiente", env));
                        if (!string.IsNullOrEmpty(build)) pills.Children.Add(CreateMetaPill("Build", build));
                        if (capCfg.ContainsKey("secure") && capCfg["secure"] != null)
                        {
                            string sStr = capCfg["secure"].ToString().ToLowerInvariant();
                            if (sStr == "true" || sStr == "1")
                                pills.Children.Add(CreateMetaPill("SSL", "Sim"));
                        }
                        left.Children.Add(pills);

                        dp.Children.Add(left);
                        card.Child = dp;
                        _tdsServersListPanel.Children.Add(card);
                    }
                }
                catch (Exception ex)
                {
                    _tdsServersListPanel.Children.Add(new TextBlock { Text = "Erro ao ler servers.json: " + ex.Message, Foreground = UiTheme.AccentRed, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });
                }
            }

            // =================================================================
            // DIREITA (50%): LAUNCH.JSON
            // =================================================================
            if (string.IsNullOrWhiteSpace(_tdsLaunchJsonPath) || !File.Exists(_tdsLaunchJsonPath))
            {
                _tdsLaunchListPanel.Children.Add(CriarBannerTdsNaoEncontrado("launch.json não localizado automaticamente. Clique abaixo para configurar a pasta .vscode do seu projeto."));
            }
            else
            {
                try
                {
                    Dictionary<string, object> launchRoot = LerJsonDicionario(_tdsLaunchJsonPath);
                    List<Dictionary<string, object>> launchConfigs = ObterListaConfiguracoes(launchRoot);
                    totalLaunch = launchConfigs.Count;

                    foreach (Dictionary<string, object> cfg in launchConfigs)
                    {
                        Dictionary<string, object> capCfg = cfg;
                        string name = GetDictString(capCfg, "name");
                        string type = GetDictString(capCfg, "type");
                        string url = GetDictString(capCfg, "smartclientUrl");

                        string launchKey = name;
                        bool isHiddenLaunch = _hiddenTdsLaunches.Contains(launchKey);
                        if (_tdsShowingHidden != isHiddenLaunch) continue;

                        if (!string.IsNullOrEmpty(filter))
                        {
                            string blob = (name + " " + type + " " + url).ToLowerInvariant();
                            if (!blob.Contains(filter)) continue;
                        }

                        Border card = new Border
                        {
                            Background = UiTheme.BgCard,
                            BorderBrush = UiTheme.BorderSubtle,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(9),
                            Padding = new Thickness(12, 9, 12, 9),
                            Margin = new Thickness(0, 0, 0, 7)
                        };

                        DockPanel dp = new DockPanel();
                        StackPanel rowBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
                        DockPanel.SetDock(rowBtns, Dock.Right);

                        Button btnEdit = UiTheme.CreateActionButton("Editar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                        btnEdit.Height = 25; btnEdit.Padding = new Thickness(9, 0, 9, 0); btnEdit.FontSize = 10.5; btnEdit.Margin = new Thickness(0, 0, 5, 0);
                        btnEdit.Click += delegate { AbrirModalEditarLaunchConfig(capCfg, false); };

                        Button btnDel = UiTheme.CreateActionButton("Remover", "#7F1D1D", "#DC2626");
                        btnDel.Height = 25; btnDel.Padding = new Thickness(9, 0, 9, 0); btnDel.FontSize = 10.5;
                        btnDel.Click += delegate
                        {
                            if (!StyledDialog.AskYesNo(this, "Remover Configuração de Debug",
                                string.Format("Remover '{0}' do launch.json?", name),
                                "Um backup automático será salvo para desfazer se precisar."))
                                return;
                            try
                            {
                                Dictionary<string, object> r = LerJsonDicionario(_tdsLaunchJsonPath);
                                List<Dictionary<string, object>> list = ObterListaConfiguracoes(r);
                                list.RemoveAll(x => string.Equals(GetDictString(x, "name"), name, StringComparison.OrdinalIgnoreCase));
                                r["configurations"] = list;
                                GravarJsonDicionario("launch", _tdsLaunchJsonPath, r);
                                RenderizarConteudoTdsVsCode();
                            }
                            catch (Exception ex) { StyledDialog.Info(this, "Erro", ex.Message); }
                        };

                        Button btnHideLaunch = UiTheme.CreateActionButton(
                            isHiddenLaunch ? UiTheme.CreateEyeIcon(UiTheme.AccentAmber, 12) : UiTheme.CreateEyeOffIcon(UiTheme.TextSecondary, 12),
                            UiTheme.NeutralBtnHex,
                            UiTheme.NeutralBtnHoverHex);
                        btnHideLaunch.Width = 28; btnHideLaunch.Height = 25; btnHideLaunch.Padding = new Thickness(0); btnHideLaunch.Margin = new Thickness(0, 0, 5, 0);
                        btnHideLaunch.ToolTip = isHiddenLaunch ? "Desocultar debug no TDS VSCode" : "Ocultar debug no TDS VSCode (independente dos ambientes)";
                        btnHideLaunch.Click += delegate
                        {
                            if (_hiddenTdsLaunches.Contains(launchKey)) _hiddenTdsLaunches.Remove(launchKey);
                            else _hiddenTdsLaunches.Add(launchKey);
                            SalvarOcultosTdsVsCodeAppData();
                            RenderizarConteudoTdsVsCode();
                        };

                        rowBtns.Children.Add(btnHideLaunch);
                        rowBtns.Children.Add(btnEdit);
                        rowBtns.Children.Add(btnDel);
                        dp.Children.Add(rowBtns);

                        StackPanel left = new StackPanel();
                        left.Children.Add(new TextBlock
                        {
                            Text = string.IsNullOrEmpty(name) ? "(sem nome)" : name,
                            Foreground = UiTheme.TextPrimary,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        });

                        WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
                        if (!string.IsNullOrEmpty(type)) pills.Children.Add(CreateMetaPill("Type", type));
                        if (!string.IsNullOrEmpty(url)) pills.Children.Add(CreateMetaPill("URL", url));
                        if (capCfg.ContainsKey("isMultiSession") && Convert.ToBoolean(capCfg["isMultiSession"]))
                            pills.Children.Add(CreateMetaPill("MultiSession", "Sim"));
                        if (capCfg.ContainsKey("enableTableSync") && Convert.ToBoolean(capCfg["enableTableSync"]))
                            pills.Children.Add(CreateMetaPill("TableSync", "Sim"));
                        if (capCfg.ContainsKey("enableMultiThread") && Convert.ToBoolean(capCfg["enableMultiThread"]))
                            pills.Children.Add(CreateMetaPill("MultiThread", "Sim"));
                        left.Children.Add(pills);

                        dp.Children.Add(left);
                        card.Child = dp;
                        _tdsLaunchListPanel.Children.Add(card);
                    }
                }
                catch (Exception ex)
                {
                    _tdsLaunchListPanel.Children.Add(new TextBlock { Text = "Erro ao ler launch.json: " + ex.Message, Foreground = UiTheme.AccentRed, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });
                }
            }

            if (_btnTdsToggleHidden != null)
                _btnTdsToggleHidden.Content = _tdsShowingHidden ? "👁 Ativos" : "👁 Ocultos";
            if (_tdsStatsLabel != null)
            {
                int hiddenTot = _hiddenTdsServers.Count + _hiddenTdsLaunches.Count;
                _tdsStatsLabel.Text = hiddenTot > 0
                    ? string.Format("{0} servidores • {1} debugs ({2} ocultos)", totalServers, totalLaunch, hiddenTot)
                    : string.Format("{0} servidores • {1} debugs", totalServers, totalLaunch);
            }
        }

        private Border CriarBannerTdsNaoEncontrado(string msg)
        {
            Border b = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel dp = new DockPanel();
            Button btnCfg = UiTheme.CreateActionButton("Configurar Pastas", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnCfg.Click += delegate { AbrirModalConfigurarPastasTdsVsCode(false); };
            DockPanel.SetDock(btnCfg, Dock.Right);
            dp.Children.Add(btnCfg);

            TextBlock t = new TextBlock
            {
                Text = msg,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            dp.Children.Add(t);
            b.Child = dp;
            return b;
        }
    }
}
