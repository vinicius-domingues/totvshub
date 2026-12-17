using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private class BaseAmbienteInfo
        {
            public string Name;
            public string FullPath;
            public bool HasProtheusFolder;
            public bool HasTecFolder;
            public List<string> Subfolders;
            public List<string> IniFiles;
            public List<AmbienteInfo> AppServers;
            public DateTime LastWriteTime;
            public string PrimaryBinaryVersion;
            public string PrimaryRpoSummary;
            public int RunningAppServersCount;

            public BaseAmbienteInfo()
            {
                Subfolders = new List<string>();
                IniFiles = new List<string>();
                AppServers = new List<AmbienteInfo>();
            }
        }

        private class FolderDiffEntry
        {
            public string RelativePath;
            public bool IsDirectory;
            public bool HasA;
            public bool HasB;
            public long SizeA;
            public long SizeB;
            public DateTime TimeA;
            public DateTime TimeB;
            public string FullPathA;
            public string FullPathB;
            public int Priority; // 0 = Diferente (Vermelho), 1 = Ausente no 1o (Amarelo), 2 = Ausente no 2o (Azul), 3 = Igual
        }

        private List<BaseAmbienteInfo> _baseAmbientes = new List<BaseAmbienteInfo>();
        private HashSet<string> _hiddenBaseEnvDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _favoriteBaseEnvDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _baseEnvNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private string _hiddenBaseEnvPrefPath;
        private string _favoriteBaseEnvPrefPath;
        private string _notesBaseEnvPrefPath;

        private bool _showingHiddenBaseEnvs = false;
        private bool _isBaseEnvsCardsMode = false;

        private ScrollViewer _baseEnvsScrollViewer;
        private Panel _baseEnvsCardsContainer;
        private TextBox _baseEnvsSearchBox;
        private TextBlock _baseEnvsPlaceholderText;
        private TextBlock _baseEnvsRootPathLabel;
        private TextBlock _baseEnvsLastUpdateLabel;
        private TextBlock _baseEnvsStatsLabel;
        private Button _btnToggleHiddenBaseEnvs;

        private void InicializarAmbientesFullConfig()
        {
            _hiddenBaseEnvPrefPath = Path.Combine(_appDataDir, "ocultos_ambientes.txt");
            _favoriteBaseEnvPrefPath = Path.Combine(_appDataDir, "favoritos_ambientes.txt");
            _notesBaseEnvPrefPath = Path.Combine(_appDataDir, "notas_ambientes.txt");

            _hiddenBaseEnvDirs.Clear();
            try
            {
                if (File.Exists(_hiddenBaseEnvPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_hiddenBaseEnvPrefPath, Encoding.UTF8))
                    {
                        string t = NormalizePath(line);
                        if (!string.IsNullOrEmpty(t)) _hiddenBaseEnvDirs.Add(t);
                    }
                }
            }
            catch { }

            _favoriteBaseEnvDirs.Clear();
            try
            {
                if (File.Exists(_favoriteBaseEnvPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_favoriteBaseEnvPrefPath, Encoding.UTF8))
                    {
                        string t = NormalizePath(line);
                        if (!string.IsNullOrEmpty(t)) _favoriteBaseEnvDirs.Add(t);
                    }
                }
            }
            catch { }

            _baseEnvNotes.Clear();
            try
            {
                if (File.Exists(_notesBaseEnvPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_notesBaseEnvPrefPath, Encoding.UTF8))
                    {
                        int sep = line.IndexOf('|');
                        if (sep > 0)
                        {
                            string key = NormalizePath(line.Substring(0, sep));
                            string val = line.Substring(sep + 1).Replace("\\n", "\n");
                            if (!string.IsNullOrEmpty(key) && !string.IsNullOrWhiteSpace(val))
                                _baseEnvNotes[key] = val;
                        }
                    }
                }
            }
            catch { }
        }

        private void SalvarOcultosBaseEnv()
        {
            try
            {
                if (!string.IsNullOrEmpty(_hiddenBaseEnvPrefPath))
                    File.WriteAllLines(_hiddenBaseEnvPrefPath, _hiddenBaseEnvDirs.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarFavoritosBaseEnv()
        {
            try
            {
                if (!string.IsNullOrEmpty(_favoriteBaseEnvPrefPath))
                    File.WriteAllLines(_favoriteBaseEnvPrefPath, _favoriteBaseEnvDirs.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarNotasBaseEnv()
        {
            try
            {
                if (string.IsNullOrEmpty(_notesBaseEnvPrefPath)) return;
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> kv in _baseEnvNotes)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                    {
                        string enc = kv.Value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\\n");
                        lines.Add(kv.Key + "|" + enc);
                    }
                }
                File.WriteAllLines(_notesBaseEnvPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void RecarregarListaAmbientesCompletos()
        {
            List<BaseAmbienteInfo> found = new List<BaseAmbienteInfo>();
            try
            {
                if (!string.IsNullOrEmpty(_rootPath) && Directory.Exists(_rootPath))
                {
                    string normRoot = NormalizePath(_rootPath);
                    string[] subDirs = Directory.GetDirectories(normRoot);

                    List<BaseAmbienteInfo> candidatosEstruturados = new List<BaseAmbienteInfo>();
                    List<BaseAmbienteInfo> todosCandidatos = new List<BaseAmbienteInfo>();

                    foreach (string dir in subDirs)
                    {
                        string normDir = NormalizePath(dir);
                        string name = Path.GetFileName(normDir);
                        if (string.IsNullOrEmpty(name)) continue;

                        if (_ignoreOldFolders && name.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        BaseAmbienteInfo info = new BaseAmbienteInfo();
                        info.Name = name;
                        info.FullPath = normDir;
                        try { info.LastWriteTime = Directory.GetLastWriteTime(normDir); }
                        catch { info.LastWriteTime = DateTime.MinValue; }

                        try
                        {
                            string[] children = Directory.GetDirectories(normDir);
                            foreach (string c in children)
                            {
                                string cName = Path.GetFileName(c.TrimEnd('\\'));
                                if (string.IsNullOrEmpty(cName)) continue;
                                if (_ignoreOldFolders && cName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                                    continue;
                                info.Subfolders.Add(cName);
                                if (string.Equals(cName, "protheus", StringComparison.OrdinalIgnoreCase))
                                    info.HasProtheusFolder = true;
                                else if (string.Equals(cName, "tec", StringComparison.OrdinalIgnoreCase))
                                    info.HasTecFolder = true;
                            }
                            info.Subfolders.Sort(StringComparer.OrdinalIgnoreCase);
                        }
                        catch { }

                        // Vincula AppServers ja escaneados que pertencem a este ambiente
                        string prefix = normDir + "\\";
                        if (_ambientes != null)
                        {
                            foreach (AmbienteInfo amb in _ambientes)
                            {
                                if (amb == null || string.IsNullOrEmpty(amb.AppDir)) continue;
                                string normApp = NormalizePath(amb.AppDir);
                                if (string.Equals(normApp, normDir, StringComparison.OrdinalIgnoreCase) ||
                                    normApp.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    info.AppServers.Add(amb);
                                    if (!string.IsNullOrEmpty(amb.IniPath) && File.Exists(amb.IniPath))
                                    {
                                        if (!info.IniFiles.Contains(amb.IniPath, StringComparer.OrdinalIgnoreCase))
                                            info.IniFiles.Add(amb.IniPath);
                                    }
                                    if (amb.State == EnvRunState.Active)
                                        info.RunningAppServersCount++;
                                    if (string.IsNullOrEmpty(info.PrimaryBinaryVersion) && !string.IsNullOrEmpty(amb.BinaryVersion))
                                        info.PrimaryBinaryVersion = amb.BinaryVersion;
                                    if (string.IsNullOrEmpty(info.PrimaryRpoSummary) && !string.IsNullOrEmpty(amb.RpoSummary))
                                        info.PrimaryRpoSummary = amb.RpoSummary;
                                }
                            }
                        }

                        // Caso nao tenha AppServer na lista mas haja appserver.ini dentro da pasta
                        if (info.IniFiles.Count == 0)
                        {
                            ColetarInisAmbiente(normDir, 0, 3, _ignoreOldFolders, info.IniFiles);
                        }

                        todosCandidatos.Add(info);
                        if (info.HasProtheusFolder || info.HasTecFolder || info.AppServers.Count > 0 || info.IniFiles.Count > 0)
                        {
                            candidatosEstruturados.Add(info);
                        }
                    }

                    found = candidatosEstruturados.Count > 0 ? candidatosEstruturados : todosCandidatos;
                }
            }
            catch { }

            _baseAmbientes = found.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void ColetarInisAmbiente(string dir, int depth, int maxDepth, bool ignoreOld, List<string> results)
        {
            if (depth > maxDepth || string.IsNullOrEmpty(dir)) return;
            try
            {
                string folderName = Path.GetFileName(dir.TrimEnd('\\'));
                if (depth > 0 && ignoreOld && !string.IsNullOrEmpty(folderName) &&
                    folderName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                    return;

                string ini = Path.Combine(dir, "appserver.ini");
                if (File.Exists(ini))
                {
                    if (!results.Contains(ini, StringComparer.OrdinalIgnoreCase))
                        results.Add(ini);
                }

                foreach (string sub in Directory.GetDirectories(dir))
                {
                    ColetarInisAmbiente(sub, depth + 1, maxDepth, ignoreOld, results);
                }
            }
            catch { }
        }

        private void ShowBaseAmbientesView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.BasesAmbientes;

            RecarregarListaAmbientesCompletos();

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.BasesAmbientes);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            // Toolbar padronizada (igual AppServer / DBAccess / License)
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
            btnFolder.ToolTip = "Selecionar Pasta Base de Ambientes";
            btnFolder.Click += delegate { SelecionarPastaBase(); };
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
            _baseEnvsPlaceholderText = new TextBlock();
            _baseEnvsPlaceholderText.Text = "Filtrar ambientes por nome, caminho, subpasta (protheus/tec) ou comentário...";
            _baseEnvsPlaceholderText.Foreground = UiTheme.TextMuted;
            _baseEnvsPlaceholderText.FontSize = 13;
            _baseEnvsPlaceholderText.VerticalAlignment = VerticalAlignment.Center;
            _baseEnvsPlaceholderText.IsHitTestVisible = false;

            _baseEnvsSearchBox = new TextBox();
            _baseEnvsSearchBox.Background = Brushes.Transparent;
            _baseEnvsSearchBox.Foreground = UiTheme.TextPrimary;
            _baseEnvsSearchBox.CaretBrush = UiTheme.TextPrimary;
            _baseEnvsSearchBox.BorderThickness = new Thickness(0);
            _baseEnvsSearchBox.FontSize = 13;
            _baseEnvsSearchBox.VerticalAlignment = VerticalAlignment.Center;
            _baseEnvsSearchBox.TextChanged += delegate
            {
                _baseEnvsPlaceholderText.Visibility = string.IsNullOrEmpty(_baseEnvsSearchBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                RenderizarCardsAmbientesCompletos();
            };

            searchInner.Children.Add(_baseEnvsPlaceholderText);
            searchInner.Children.Add(_baseEnvsSearchBox);
            searchDock.Children.Add(searchInner);
            searchContainer.Child = searchDock;
            Grid.SetColumn(searchContainer, 1);
            toolGrid.Children.Add(searchContainer);

            StackPanel rightTools = new StackPanel();
            rightTools.Orientation = Orientation.Horizontal;
            rightTools.VerticalAlignment = VerticalAlignment.Center;

            Button btnCmdPalette = UiTheme.CreateActionButton("⌘ Ctrl+K", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCmdPalette.Height = 34;
            btnCmdPalette.Padding = new Thickness(10, 0, 10, 0);
            btnCmdPalette.Margin = new Thickness(0, 0, 10, 0);
            btnCmdPalette.FontSize = 11.5;
            btnCmdPalette.ToolTip = "Command Palette (Ctrl+K)";
            btnCmdPalette.Click += delegate { AbrirCommandPalette(); };
            rightTools.Children.Add(btnCmdPalette);

            Border toggleSegmented = UiTheme.CreateViewModeSegmentedToggle(_isBaseEnvsCardsMode, delegate(bool isCards)
            {
                _isBaseEnvsCardsMode = isCards;
                RenderizarCardsAmbientesCompletos();
            });
            toggleSegmented.Margin = new Thickness(0, 0, 10, 0);
            rightTools.Children.Add(toggleSegmented);

            _btnToggleHiddenBaseEnvs = UiTheme.CreateActionButton("👁 Ocultos", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            _btnToggleHiddenBaseEnvs.Width = 104;
            _btnToggleHiddenBaseEnvs.Height = 34;
            _btnToggleHiddenBaseEnvs.Margin = new Thickness(0, 0, 10, 0);
            _btnToggleHiddenBaseEnvs.ToolTip = "Alternar entre ambientes ativos e ocultos";
            _btnToggleHiddenBaseEnvs.Click += delegate
            {
                _showingHiddenBaseEnvs = !_showingHiddenBaseEnvs;
                RenderizarCardsAmbientesCompletos();
            };
            rightTools.Children.Add(_btnToggleHiddenBaseEnvs);

            System.Windows.Shapes.Path reloadIcon = UiTheme.CreateThinRefreshIcon(UiTheme.AccentLightBlue);
            Button btnReload = UiTheme.CreateFramelessIconButton(reloadIcon, "Atualizar lista de ambientes agora");
            btnReload.Click += delegate
            {
                CarregarAmbientesAsync(true);
                RecarregarListaAmbientesCompletos();
                RenderizarCardsAmbientesCompletos();
            };
            rightTools.Children.Add(btnReload);

            Grid.SetColumn(rightTools, 2);
            toolGrid.Children.Add(rightTools);

            StackPanel toolbarWrapper = new StackPanel();
            toolbarWrapper.Children.Add(toolGrid);

            DockPanel infoBar = new DockPanel();
            infoBar.Margin = new Thickness(0, 10, 0, 0);

            StackPanel rightStatsStack = new StackPanel();
            rightStatsStack.Orientation = Orientation.Horizontal;
            rightStatsStack.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(rightStatsStack, Dock.Right);

            _baseEnvsLastUpdateLabel = new TextBlock();
            _baseEnvsLastUpdateLabel.Foreground = UiTheme.TextMuted;
            _baseEnvsLastUpdateLabel.FontSize = 12;
            _baseEnvsLastUpdateLabel.VerticalAlignment = VerticalAlignment.Center;
            _baseEnvsLastUpdateLabel.Margin = new Thickness(0, 0, 10, 0);
            _baseEnvsLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _lastUpdatedTime);

            _baseEnvsStatsLabel = new TextBlock();
            _baseEnvsStatsLabel.Foreground = UiTheme.TextPrimary;
            _baseEnvsStatsLabel.FontSize = 12;
            _baseEnvsStatsLabel.FontWeight = FontWeights.SemiBold;
            _baseEnvsStatsLabel.VerticalAlignment = VerticalAlignment.Center;

            rightStatsStack.Children.Add(_baseEnvsLastUpdateLabel);
            rightStatsStack.Children.Add(_baseEnvsStatsLabel);

            _baseEnvsRootPathLabel = new TextBlock();
            _baseEnvsRootPathLabel.Foreground = UiTheme.TextMuted;
            _baseEnvsRootPathLabel.FontSize = 12;
            _baseEnvsRootPathLabel.VerticalAlignment = VerticalAlignment.Center;
            _baseEnvsRootPathLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            _baseEnvsRootPathLabel.Text = "Diretório: " + _rootPath;

            infoBar.Children.Add(rightStatsStack);
            infoBar.Children.Add(_baseEnvsRootPathLabel);
            toolbarWrapper.Children.Add(infoBar);

            toolbar.Child = toolbarWrapper;
            Grid.SetRow(toolbar, 1);
            rootGrid.Children.Add(toolbar);

            // Body com ScrollViewer
            _baseEnvsScrollViewer = new ScrollViewer();
            _baseEnvsScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _baseEnvsScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _baseEnvsScrollViewer.Padding = new Thickness(20, 4, 20, 20);
            _baseEnvsScrollViewer.Background = UiTheme.BgWindow;

            _baseEnvsCardsContainer = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            _baseEnvsScrollViewer.Content = _baseEnvsCardsContainer;

            Grid.SetRow(_baseEnvsScrollViewer, 2);
            rootGrid.Children.Add(_baseEnvsScrollViewer);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.BasesAmbientes, rootGrid);

            RenderizarCardsAmbientesCompletos();
        }

        private void RenderizarCardsAmbientesCompletos()
        {
            if (_baseEnvsCardsContainer == null) return;

            if (_baseEnvsRootPathLabel != null)
                _baseEnvsRootPathLabel.Text = "Diretório: " + _rootPath;
            if (_baseEnvsLastUpdateLabel != null)
                _baseEnvsLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _lastUpdatedTime);

            if (_isBaseEnvsCardsMode)
            {
                if (!(_baseEnvsCardsContainer is UniformGrid))
                {
                    UniformGrid ug = new UniformGrid();
                    ug.Columns = (ActualWidth >= 1080) ? 2 : 1;
                    ug.VerticalAlignment = VerticalAlignment.Top;
                    _baseEnvsCardsContainer = ug;
                    if (_baseEnvsScrollViewer != null) _baseEnvsScrollViewer.Content = _baseEnvsCardsContainer;
                }
            }
            else
            {
                if (!(_baseEnvsCardsContainer is StackPanel))
                {
                    StackPanel sp = new StackPanel();
                    sp.VerticalAlignment = VerticalAlignment.Top;
                    _baseEnvsCardsContainer = sp;
                    if (_baseEnvsScrollViewer != null) _baseEnvsScrollViewer.Content = _baseEnvsCardsContainer;
                }
            }

            if (_btnToggleHiddenBaseEnvs != null)
            {
                _btnToggleHiddenBaseEnvs.Content = _showingHiddenBaseEnvs ? "👁 Ativos" : "👁 Ocultos";
                _btnToggleHiddenBaseEnvs.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
            }

            _baseEnvsCardsContainer.Children.Clear();

            string filtro = (_baseEnvsSearchBox != null && _baseEnvsSearchBox.Text != null)
                ? _baseEnvsSearchBox.Text.Trim().ToLowerInvariant()
                : "";

            List<BaseAmbienteInfo> ordenados = _baseAmbientes
                .OrderBy(b => _favoriteBaseEnvDirs.Contains(b.FullPath) ? 0 : 1)
                .ThenBy(b => b.RunningAppServersCount > 0 ? 0 : 1)
                .ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int visiveis = 0;
            int ativosCount = 0;
            int ocultosCount = 0;

            foreach (BaseAmbienteInfo env in ordenados)
            {
                bool isHidden = _hiddenBaseEnvDirs.Contains(env.FullPath);
                if (isHidden) ocultosCount++;
                else ativosCount++;

                if (_showingHiddenBaseEnvs != isHidden)
                    continue;

                string nota = null;
                _baseEnvNotes.TryGetValue(env.FullPath, out nota);

                if (!string.IsNullOrEmpty(filtro))
                {
                    bool match =
                        (env.Name != null && env.Name.ToLowerInvariant().Contains(filtro)) ||
                        (env.FullPath != null && env.FullPath.ToLowerInvariant().Contains(filtro)) ||
                        (!string.IsNullOrEmpty(nota) && nota.ToLowerInvariant().Contains(filtro)) ||
                        env.Subfolders.Any(s => s.ToLowerInvariant().Contains(filtro)) ||
                        env.AppServers.Any(a => !string.IsNullOrEmpty(a.NomeIni) && a.NomeIni.ToLowerInvariant().Contains(filtro));
                    if (!match) continue;
                }

                visiveis++;
                _baseEnvsCardsContainer.Children.Add(CriarCardAmbienteCompleto(env, isHidden, nota));
            }

            if (visiveis == 0)
            {
                Border emptyBox = new Border();
                emptyBox.Background = UiTheme.BgCard;
                emptyBox.BorderBrush = UiTheme.BorderSubtle;
                emptyBox.BorderThickness = new Thickness(1);
                emptyBox.CornerRadius = new CornerRadius(12);
                emptyBox.Padding = new Thickness(30);
                emptyBox.Margin = new Thickness(0, 10, 0, 0);

                TextBlock emptyTxt = new TextBlock();
                emptyTxt.Text = _showingHiddenBaseEnvs
                    ? "Nenhum ambiente oculto no momento."
                    : (Directory.Exists(_rootPath)
                        ? "Nenhuma pasta de ambiente encontrada em " + _rootPath
                        : "A pasta configurada não existe: " + _rootPath);
                emptyTxt.Foreground = UiTheme.TextPrimary;
                emptyTxt.FontSize = 14;
                emptyTxt.HorizontalAlignment = HorizontalAlignment.Center;
                emptyBox.Child = emptyTxt;
                _baseEnvsCardsContainer.Children.Add(emptyBox);
            }

            if (_baseEnvsStatsLabel != null)
            {
                _baseEnvsStatsLabel.Text = _showingHiddenBaseEnvs
                    ? string.Format("{0} oculto(s)", ocultosCount)
                    : string.Format("{0} ambiente(s)", ativosCount);
            }
        }

        private Border CriarCardAmbienteCompleto(BaseAmbienteInfo env, bool isHidden, string notaCard)
        {
            bool isPinned = _favoriteBaseEnvDirs.Contains(env.FullPath);
            bool hasRunning = env.RunningAppServersCount > 0;

            Border card = new Border();
            card.Background = UiTheme.BgCard;
            card.BorderBrush = hasRunning ? UiTheme.AccentGreen : UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(16, 14, 16, 14);
            card.HorizontalAlignment = HorizontalAlignment.Stretch;
            card.VerticalAlignment = VerticalAlignment.Top;
            card.Margin = _isBaseEnvsCardsMode ? new Thickness(0, 0, 10, 10) : new Thickness(0, 0, 0, 10);

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Coluna 0: Badge de estrutura/status + botao abrir pasta
            StackPanel leftCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Width = 104,
                Margin = new Thickness(0, 0, 16, 0)
            };

            Border statusBadge = new Border
            {
                Width = 104,
                Height = 26,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6, 3, 6, 3),
                BorderThickness = new Thickness(1),
                Background = hasRunning
                    ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#052E16" : "#DCFCE7")
                    : UiTheme.TagBg,
                BorderBrush = hasRunning ? UiTheme.AccentGreen : UiTheme.BorderSubtle
            };

            StackPanel statusInner = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            statusInner.Children.Add(new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = hasRunning ? UiTheme.AccentGreen : UiTheme.AccentLightBlue,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            statusInner.Children.Add(new TextBlock
            {
                Text = hasRunning ? "ATIVO" : "AMBIENTE",
                Foreground = hasRunning ? UiTheme.AccentGreen : UiTheme.TextSecondary,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            statusBadge.Child = statusInner;
            leftCol.Children.Add(statusBadge);

            Button btnOpenFolder = UiTheme.CreateActionButton(
                UiTheme.CreateFolderIcon(UiTheme.TextSecondary, 13),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnOpenFolder.Width = 104;
            btnOpenFolder.Height = 26;
            btnOpenFolder.Padding = new Thickness(0);
            btnOpenFolder.Margin = new Thickness(0, 6, 0, 0);
            btnOpenFolder.ToolTip = "Abrir pasta do ambiente no Windows Explorer";
            btnOpenFolder.Click += delegate
            {
                try
                {
                    if (Directory.Exists(env.FullPath))
                        Process.Start("explorer.exe", env.FullPath);
                }
                catch { }
            };
            leftCol.Children.Add(btnOpenFolder);

            Grid.SetRow(leftCol, 0);
            Grid.SetColumn(leftCol, 0);
            cardGrid.Children.Add(leftCol);

            // Coluna 1: Info do ambiente
            StackPanel infoCol = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };

            WrapPanel titleWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock lblName = new TextBlock
            {
                Text = env.Name,
                Foreground = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex),
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleWrap.Children.Add(lblName);

            if (isPinned)
            {
                Border pinBadge = new Border
                {
                    Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#422006" : "#FEF3C7"),
                    BorderBrush = UiTheme.AccentAmber,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                pinBadge.Child = new TextBlock
                {
                    Text = "FIXADO",
                    Foreground = UiTheme.AccentAmber,
                    FontSize = 9,
                    FontWeight = FontWeights.Bold
                };
                titleWrap.Children.Add(pinBadge);
            }

            infoCol.Children.Add(titleWrap);

            // Caminho com icone de copiar colado logo a direita do texto
            Grid pathRow = new Grid { Margin = new Thickness(0, 3, 0, 6), HorizontalAlignment = HorizontalAlignment.Left };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lblPath = new TextBlock
            {
                Text = env.FullPath,
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = env.FullPath
            };
            Grid.SetColumn(lblPath, 0);
            pathRow.Children.Add(lblPath);

            Button btnCopyPath = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateCopyIcon(UiTheme.TextMuted, 12),
                "Copiar caminho da pasta");
            btnCopyPath.Padding = new Thickness(3, 1, 3, 1);
            btnCopyPath.Margin = new Thickness(5, 0, 0, 0);
            btnCopyPath.VerticalAlignment = VerticalAlignment.Center;
            btnCopyPath.Click += delegate
            {
                try { Clipboard.SetText(env.FullPath); } catch { }
            };
            Grid.SetColumn(btnCopyPath, 1);
            pathRow.Children.Add(btnCopyPath);

            infoCol.Children.Add(pathRow);

            // Pills de estrutura (protheus / tec / appservers / binario / RPO)
            WrapPanel pillsWrap = new WrapPanel { Orientation = Orientation.Horizontal };

            if (env.HasProtheusFolder)
                pillsWrap.Children.Add(CriarPillEstrutura("protheus", true));
            if (env.HasTecFolder)
                pillsWrap.Children.Add(CriarPillEstrutura("tec", true));

            foreach (string extraSub in env.Subfolders)
            {
                if (string.Equals(extraSub, "protheus", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(extraSub, "tec", StringComparison.OrdinalIgnoreCase))
                    continue;
                pillsWrap.Children.Add(CriarPillEstrutura(extraSub, false));
            }

            if (env.AppServers.Count > 0)
            {
                string appVal = env.RunningAppServersCount > 0
                    ? string.Format("{0} ({1} ativo)", env.AppServers.Count, env.RunningAppServersCount)
                    : env.AppServers.Count.ToString();
                pillsWrap.Children.Add(CreateMetaPill("AppServers", appVal));
            }

            if (!string.IsNullOrEmpty(env.PrimaryBinaryVersion))
                pillsWrap.Children.Add(CreateMetaPill("Binário", env.PrimaryBinaryVersion));

            if (!string.IsNullOrEmpty(env.PrimaryRpoSummary))
                pillsWrap.Children.Add(CreateMetaPill("RPO", env.PrimaryRpoSummary));

            infoCol.Children.Add(pillsWrap);

            Grid.SetRow(infoCol, 0);
            Grid.SetColumn(infoCol, 1);
            cardGrid.Children.Add(infoCol);

            // Coluna 2: Acoes principais (Comparar ambiente + Clonar ambiente)
            StackPanel actionsCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };

            Button btnCompare = CriarBotaoAcaoCardAmbiente(
                "Comparar ambiente",
                UiTheme.CreateDiffIcon(Brushes.White, 13),
                UiTheme.PrimaryBlueHex,
                UiTheme.PrimaryBlueHoverHex);
            btnCompare.Margin = new Thickness(0, 0, 0, 6);
            btnCompare.ToolTip = "Comparar todas as pastas e arquivos entre dois ambientes";
            btnCompare.Click += delegate { AbrirModalCompararAmbienteCompleto(env); };
            actionsCol.Children.Add(btnCompare);

            Button btnClone = CriarBotaoAcaoCardAmbiente(
                "Clonar ambiente",
                UiTheme.CreateCloneIcon(UiTheme.TextPrimary, 13),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnClone.ToolTip = "Clonar ambiente completo (protheus + tec) atualizando nome e caminhos no appserver.ini";
            btnClone.Click += delegate { AbrirWizardClonarAmbienteCompleto(env); };
            actionsCol.Children.Add(btnClone);

            Grid.SetRow(actionsCol, 0);
            Grid.SetColumn(actionsCol, 2);
            cardGrid.Children.Add(actionsCol);

            // Coluna 3: Menu de 3 pontos (Comentar, Fixar, Ocultar, Abrir Explorer)
            StackPanel dotsCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button btnDots = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateThreeDotsIcon(UiTheme.TextSecondary, 16),
                "Mais opções");
            btnDots.HorizontalAlignment = HorizontalAlignment.Right;

            ContextMenu menuDots = UiTheme.CreateDarkContextMenu();

            menuDots.Items.Add(CriarMenuItemCardComNew(
                "base_env_comentario",
                "Comentário",
                UiTheme.CreateCommentBubbleIcon(UiTheme.TextSecondary, 14),
                delegate { EditarNotaAmbienteCompleto(env); }));

            menuDots.Items.Add(CriarMenuItemCardComNew(
                "base_env_comparar",
                "Comparar ambiente",
                UiTheme.CreateDiffIcon(UiTheme.AccentLightBlue, 14),
                delegate { AbrirModalCompararAmbienteCompleto(env); }));

            menuDots.Items.Add(CriarMenuItemCardComNew(
                "base_env_clonar",
                "Clonar ambiente",
                UiTheme.CreateCloneIcon(UiTheme.TextSecondary, 14),
                delegate { AbrirWizardClonarAmbienteCompleto(env); }));

            menuDots.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });

            menuDots.Items.Add(CriarMenuItemCardComNew(
                "base_env_pin",
                isPinned ? "Desafixar do topo" : "Fixar no topo",
                UiTheme.CreatePinIcon(isPinned ? UiTheme.AccentAmber : UiTheme.TextSecondary, 14),
                delegate
                {
                    if (_favoriteBaseEnvDirs.Contains(env.FullPath))
                        _favoriteBaseEnvDirs.Remove(env.FullPath);
                    else
                        _favoriteBaseEnvDirs.Add(env.FullPath);
                    SalvarFavoritosBaseEnv();
                    RenderizarCardsAmbientesCompletos();
                }));

            menuDots.Items.Add(CriarMenuItemCardComNew(
                "base_env_ocultar",
                isHidden ? "Exibir ambiente" : "Ocultar ambiente",
                UiTheme.CreateEyeIcon(UiTheme.TextSecondary, 14),
                delegate
                {
                    if (_hiddenBaseEnvDirs.Contains(env.FullPath))
                        _hiddenBaseEnvDirs.Remove(env.FullPath);
                    else
                        _hiddenBaseEnvDirs.Add(env.FullPath);
                    SalvarOcultosBaseEnv();
                    RenderizarCardsAmbientesCompletos();
                }));

            btnDots.Click += delegate
            {
                menuDots.PlacementTarget = btnDots;
                menuDots.IsOpen = true;
            };
            dotsCol.Children.Add(btnDots);

            Grid.SetRow(dotsCol, 0);
            Grid.SetColumn(dotsCol, 3);
            cardGrid.Children.Add(dotsCol);

            // Linha 1: Comentario inline do card (se existir)
            if (!string.IsNullOrWhiteSpace(notaCard))
            {
                Border noteBanner = new Border
                {
                    Background = UiTheme.TagBg,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 10, 0, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = "Clique para editar comentário"
                };
                noteBanner.MouseLeftButtonUp += delegate { EditarNotaAmbienteCompleto(env); };

                DockPanel noteDock = new DockPanel();
                UIElement noteIco = UiTheme.CreateCommentBubbleIcon(UiTheme.AccentLightBlue, 13);
                FrameworkElement noteIcoFe = noteIco as FrameworkElement;
                if (noteIcoFe != null)
                {
                    noteIcoFe.Margin = new Thickness(0, 0, 8, 0);
                    noteIcoFe.VerticalAlignment = VerticalAlignment.Center;
                }
                DockPanel.SetDock(noteIco, Dock.Left);
                noteDock.Children.Add(noteIco);

                noteDock.Children.Add(new TextBlock
                {
                    Text = notaCard,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                });

                noteBanner.Child = noteDock;
                Grid.SetRow(noteBanner, 1);
                Grid.SetColumn(noteBanner, 0);
                Grid.SetColumnSpan(noteBanner, 4);
                cardGrid.Children.Add(noteBanner);
            }

            card.Child = cardGrid;
            return card;
        }

        private static Border CriarPillEstrutura(string folderName, bool isCore)
        {
            Border pill = new Border
            {
                Background = isCore
                    ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#0C4A6E" : "#E0F2FE")
                    : UiTheme.TagBg,
                BorderBrush = isCore ? UiTheme.AccentLightBlue : UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 5, 4)
            };
            pill.Child = new TextBlock
            {
                Text = folderName,
                Foreground = isCore ? UiTheme.AccentLightBlue : UiTheme.TextSecondary,
                FontSize = 10,
                FontWeight = isCore ? FontWeights.Bold : FontWeights.SemiBold
            };
            return pill;
        }

        private static Button CriarBotaoAcaoCardAmbiente(string label, UIElement icon, string bgHex, string hoverHex)
        {
            StackPanel content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (icon != null)
            {
                FrameworkElement fe = icon as FrameworkElement;
                if (fe != null)
                {
                    fe.Margin = new Thickness(0, 0, 7, 0);
                    fe.VerticalAlignment = VerticalAlignment.Center;
                }
                content.Children.Add(icon);
            }
            content.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button btn = UiTheme.CreateActionButton(content, bgHex, hoverHex);
            btn.MinWidth = 154;
            btn.Height = 30;
            btn.Padding = new Thickness(12, 0, 12, 0);
            return btn;
        }

        private void EditarNotaAmbienteCompleto(BaseAmbienteInfo env)
        {
            if (env == null) return;
            string atual = "";
            _baseEnvNotes.TryGetValue(env.FullPath, out atual);

            Window dlg = new Window();
            dlg.Title = "Comentário - " + env.Name;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 460;
            dlg.Height = 280;
            dlg.MinWidth = 380;
            dlg.MinHeight = 230;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            g.Children.Add(new TextBlock
            {
                Text = "Comentário para o ambiente " + env.Name + ":",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            TextBox txtNote = new TextBox
            {
                Text = atual ?? "",
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12.5
            };
            Grid.SetRow(txtNote, 1);
            g.Children.Add(txtNote);

            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            Button btnClear = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClear.Padding = new Thickness(12, 6, 12, 6);
            btnClear.Margin = new Thickness(0, 0, 8, 0);
            btnClear.Click += delegate
            {
                _baseEnvNotes.Remove(env.FullPath);
                SalvarNotasBaseEnv();
                RenderizarCardsAmbientesCompletos();
                dlg.Close();
            };
            btnRow.Children.Add(btnClear);

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Padding = new Thickness(12, 6, 12, 6);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };
            btnRow.Children.Add(btnCancel);

            Button btnSave = UiTheme.CreateActionButton("Salvar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSave.Padding = new Thickness(16, 6, 16, 6);
            btnSave.Click += delegate
            {
                string val = (txtNote.Text ?? "").Trim();
                if (string.IsNullOrEmpty(val))
                    _baseEnvNotes.Remove(env.FullPath);
                else
                    _baseEnvNotes[env.FullPath] = val;
                SalvarNotasBaseEnv();
                RenderizarCardsAmbientesCompletos();
                dlg.Close();
            };
            btnRow.Children.Add(btnSave);

            Grid.SetRow(btnRow, 2);
            g.Children.Add(btnRow);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, "Comentário - " + env.Name, g, UiTheme.CreateCommentBubbleIcon(UiTheme.AccentLightBlue, 15));
            dlg.Loaded += delegate { txtNote.Focus(); txtNote.CaretIndex = txtNote.Text.Length; };
            dlg.ShowDialog();
        }

        // =====================================================================
        // COMPARADOR COMPLETO DE AMBIENTES (PASTAS E ARQUIVOS: protheus + tec)
        // =====================================================================
        private void AbrirModalCompararAmbienteCompleto(BaseAmbienteInfo initialEnv = null)
        {
            List<BaseAmbienteInfo> validos = _baseAmbientes
                .Where(b => b != null && Directory.Exists(b.FullPath) && !_hiddenBaseEnvDirs.Contains(b.FullPath))
                .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (validos.Count < 2)
            {
                StyledDialog.Info(this, "Comparar ambiente", "São necessários pelo menos 2 ambientes visíveis para comparar pastas e arquivos.");
                return;
            }

            Window dlg = new Window();
            dlg.Title = "Comparar ambiente (Pastas e Arquivos)";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 1020;
            dlg.Height = 700;
            dlg.MinWidth = 760;
            dlg.MinHeight = 520;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Selectors A vs B
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Search & filters
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Vertical legend
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 3: Diff rows
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4: Footer

            // Linha 0: Selectors
            Grid selGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            ComboBox cmbA = new ComboBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
            ComboBox cmbB = new ComboBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
            foreach (BaseAmbienteInfo b in validos)
            {
                cmbA.Items.Add(new ComboBoxItem { Content = b.Name + "  (" + b.FullPath + ")", Tag = b });
                cmbB.Items.Add(new ComboBoxItem { Content = b.Name + "  (" + b.FullPath + ")", Tag = b });
            }

            int idxA = initialEnv != null
                ? validos.FindIndex(x => string.Equals(x.FullPath, initialEnv.FullPath, StringComparison.OrdinalIgnoreCase))
                : 0;
            if (idxA < 0) idxA = 0;
            int idxB = (idxA == 0) ? 1 : 0;
            cmbA.SelectedIndex = idxA;
            cmbB.SelectedIndex = idxB;

            Grid.SetColumn(cmbA, 0);
            selGrid.Children.Add(cmbA);

            TextBlock vsLbl = new TextBlock
            {
                Text = "  vs  ",
                Foreground = UiTheme.AccentLightBlue,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            Grid.SetColumn(vsLbl, 1);
            selGrid.Children.Add(vsLbl);

            Grid.SetColumn(cmbB, 2);
            selGrid.Children.Add(cmbB);

            Grid.SetRow(selGrid, 0);
            g.Children.Add(selGrid);

            // Linha 1: Busca + Checkboxes + Tipo
            Grid filterRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border searchWrap = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 10, 0)
            };
            DockPanel searchDock = new DockPanel();
            UIElement searchIco = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(searchIco, Dock.Left);
            searchDock.Children.Add(searchIco);

            Grid searchInner = new Grid();
            TextBlock searchHint = new TextBlock
            {
                Text = "Filtrar por caminho, pasta ou arquivo (ex: appserver.ini, apo, rpo, system)...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            TextBox txtSearch = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            searchInner.Children.Add(searchHint);
            searchInner.Children.Add(txtSearch);
            searchDock.Children.Add(searchInner);
            searchWrap.Child = searchDock;
            Grid.SetColumn(searchWrap, 0);
            filterRow.Children.Add(searchWrap);

            ComboBox cmbType = new ComboBox { Width = 128, Height = 30, Margin = new Thickness(0, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center };
            cmbType.Items.Add(new ComboBoxItem { Content = "Pastas e arquivos", Tag = "all" });
            cmbType.Items.Add(new ComboBoxItem { Content = "Somente arquivos", Tag = "files" });
            cmbType.Items.Add(new ComboBoxItem { Content = "Somente pastas", Tag = "dirs" });
            cmbType.SelectedIndex = 0;
            Grid.SetColumn(cmbType, 1);
            filterRow.Children.Add(cmbType);

            CheckBox chkIgnoreLogsOld = new CheckBox
            {
                Content = "Ignorar .log / .old",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(chkIgnoreLogsOld, 2);
            filterRow.Children.Add(chkIgnoreLogsOld);

            CheckBox chkOnlyDiff = new CheckBox
            {
                Content = "Somente diferenças",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chkOnlyDiff, 3);
            filterRow.Children.Add(chkOnlyDiff);

            Grid.SetRow(filterRow, 1);
            g.Children.Add(filterRow);

            // Linha 2: Legenda vertical padronizada (bolinhas coloridas)
            Border legendBox = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel legendStack = new StackPanel { Orientation = Orientation.Vertical };
            legendStack.Children.Add(CriarItemLegendaDiff("#EF4444", "Diferente (vermelho)"));
            legendStack.Children.Add(CriarItemLegendaDiff("#F59E0B", "Ausente no primeiro ambiente (amarelo)"));
            legendStack.Children.Add(CriarItemLegendaDiff("#38BDF8", "Ausente no segundo ambiente (azul)"));
            legendStack.Children.Add(CriarItemLegendaDiff("#64748B", "Igual"));
            legendBox.Child = legendStack;
            Grid.SetRow(legendBox, 2);
            g.Children.Add(legendBox);

            // Linha 3: ScrollViewer dos resultados
            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            StackPanel rowsPanel = new StackPanel();
            sv.Content = rowsPanel;
            Grid.SetRow(sv, 3);
            g.Children.Add(sv);

            // Linha 4: Footer
            DockPanel footerDock = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.Padding = new Thickness(16, 7, 16, 7);
            btnClose.Click += delegate { dlg.Close(); };
            DockPanel.SetDock(btnClose, Dock.Right);
            footerDock.Children.Add(btnClose);

            TextBlock lblStatus = new TextBlock
            {
                Text = "Preparando comparação...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            footerDock.Children.Add(lblStatus);

            Grid.SetRow(footerDock, 4);
            g.Children.Add(footerDock);

            List<FolderDiffEntry> cachedEntries = new List<FolderDiffEntry>();
            int scanGeneration = 0;

            Action renderFilteredRows = delegate
            {
                rowsPanel.Children.Clear();
                string q = (txtSearch.Text ?? "").Trim().ToLowerInvariant();
                searchHint.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

                bool onlyDiff = chkOnlyDiff.IsChecked == true;
                ComboBoxItem typeItem = cmbType.SelectedItem as ComboBoxItem;
                string typeTag = typeItem != null && typeItem.Tag != null ? typeItem.Tag.ToString() : "all";

                List<FolderDiffEntry> list = new List<FolderDiffEntry>();
                foreach (FolderDiffEntry e in cachedEntries)
                {
                    if (onlyDiff && e.Priority == 3) continue;
                    if (typeTag == "files" && e.IsDirectory) continue;
                    if (typeTag == "dirs" && !e.IsDirectory) continue;
                    if (!string.IsNullOrEmpty(q) && e.RelativePath.ToLowerInvariant().IndexOf(q) < 0) continue;
                    list.Add(e);
                }

                if (list.Count == 0)
                {
                    rowsPanel.Children.Add(new TextBlock
                    {
                        Text = onlyDiff
                            ? "Nenhuma diferença encontrada entre os dois ambientes para o filtro atual."
                            : "Nenhum item encontrado para o filtro atual.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 12.5,
                        Margin = new Thickness(6, 12, 6, 0)
                    });
                    lblStatus.Text = "Nenhum item exibido.";
                    return;
                }

                int maxRender = 400;
                int shown = 0;
                foreach (FolderDiffEntry e in list)
                {
                    if (shown >= maxRender) break;
                    shown++;

                    FolderDiffEntry cap = e;
                    string dotHex = "#64748B";
                    Brush bgBrush = UiTheme.BgCard;
                    Brush borderBrush = UiTheme.BorderSubtle;
                    if (cap.Priority == 0)
                    {
                        dotHex = "#EF4444";
                        bgBrush = UiTheme.BrushFromHex(UiTheme.IsDark ? "#3B1219" : "#FEE2E2");
                        borderBrush = UiTheme.BrushFromHex("#EF4444");
                    }
                    else if (cap.Priority == 1)
                    {
                        dotHex = "#F59E0B";
                        bgBrush = UiTheme.BrushFromHex(UiTheme.IsDark ? "#3B2809" : "#FEF3C7");
                        borderBrush = UiTheme.BrushFromHex("#F59E0B");
                    }
                    else if (cap.Priority == 2)
                    {
                        dotHex = "#38BDF8";
                        bgBrush = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0C2D48" : "#E0F2FE");
                        borderBrush = UiTheme.BrushFromHex("#38BDF8");
                    }

                    Border row = new Border
                    {
                        Background = bgBrush,
                        BorderBrush = borderBrush,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 0, 4)
                    };

                    Grid rg = new Grid();
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // dot
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // PASTA / ARQ
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) }); // Relative path
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) }); // A info
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) }); // B info
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Ver diff button

                    Border dot = new Border
                    {
                        Width = 8,
                        Height = 8,
                        CornerRadius = new CornerRadius(4),
                        Background = UiTheme.BrushFromHex(dotHex),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    Grid.SetColumn(dot, 0);
                    rg.Children.Add(dot);

                    Border kindPill = new Border
                    {
                        Background = cap.IsDirectory ? UiTheme.BrushFromHex("#0C4A6E") : UiTheme.TagBg,
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(5, 1, 5, 1),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    kindPill.Child = new TextBlock
                    {
                        Text = cap.IsDirectory ? "PASTA" : "ARQ",
                        Foreground = cap.IsDirectory ? UiTheme.AccentLightBlue : UiTheme.TextMuted,
                        FontSize = 9,
                        FontWeight = FontWeights.Bold
                    };
                    Grid.SetColumn(kindPill, 1);
                    rg.Children.Add(kindPill);

                    TextBlock tPath = new TextBlock
                    {
                        Text = cap.RelativePath,
                        Foreground = UiTheme.AccentLightBlue,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 10, 0)
                    };
                    Grid.SetColumn(tPath, 2);
                    rg.Children.Add(tPath);

                    string textA = cap.HasA
                        ? (cap.IsDirectory ? "Presente" : string.Format("{0}  •  {1:dd/MM/yy HH:mm}", FormatarTamanhoRpo(cap.SizeA), cap.TimeA))
                        : "(ausente)";
                    string textB = cap.HasB
                        ? (cap.IsDirectory ? "Presente" : string.Format("{0}  •  {1:dd/MM/yy HH:mm}", FormatarTamanhoRpo(cap.SizeB), cap.TimeB))
                        : "(ausente)";

                    TextBlock tA = new TextBlock
                    {
                        Text = textA,
                        Foreground = cap.HasA ? UiTheme.TextPrimary : UiTheme.TextMuted,
                        FontSize = 11,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 10, 0)
                    };
                    Grid.SetColumn(tA, 3);
                    rg.Children.Add(tA);

                    TextBlock tB = new TextBlock
                    {
                        Text = textB,
                        Foreground = cap.HasB ? UiTheme.TextPrimary : UiTheme.TextMuted,
                        FontSize = 11,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    Grid.SetColumn(tB, 4);
                    rg.Children.Add(tB);

                    if (!cap.IsDirectory && cap.Priority == 0 && cap.HasA && cap.HasB && EhArquivoTextoComparavel(cap.RelativePath))
                    {
                        Button btnView = UiTheme.CreateActionButton("Ver diff", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                        btnView.Height = 22;
                        btnView.FontSize = 10;
                        btnView.Padding = new Thickness(8, 0, 8, 0);
                        btnView.VerticalAlignment = VerticalAlignment.Center;
                        btnView.Click += delegate
                        {
                            AbrirModalDiffConteudoArquivo(dlg, cap.RelativePath, cap.FullPathA, cap.FullPathB);
                        };
                        Grid.SetColumn(btnView, 5);
                        rg.Children.Add(btnView);
                    }

                    row.Child = rg;
                    rowsPanel.Children.Add(row);
                }

                if (list.Count > maxRender)
                {
                    rowsPanel.Children.Add(new TextBlock
                    {
                        Text = string.Format("Exibindo os primeiros {0} itens de {1}. Use o campo de busca acima para refinar.", maxRender, list.Count),
                        Foreground = UiTheme.AccentAmber,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(4, 8, 4, 4)
                    });
                }

                lblStatus.Text = string.Format("Exibindo {0} item(ns) comparados.", shown);
            };

            Action runAsyncCompare = delegate
            {
                ComboBoxItem ia = cmbA.SelectedItem as ComboBoxItem;
                ComboBoxItem ib = cmbB.SelectedItem as ComboBoxItem;
                BaseAmbienteInfo a = ia != null ? ia.Tag as BaseAmbienteInfo : null;
                BaseAmbienteInfo b = ib != null ? ib.Tag as BaseAmbienteInfo : null;
                if (a == null || b == null) return;

                bool ignoreLogsOld = chkIgnoreLogsOld.IsChecked == true;
                int myGen = ++scanGeneration;

                rowsPanel.Children.Clear();
                rowsPanel.Children.Add(new TextBlock
                {
                    Text = string.Format("Comparando todas as pastas e arquivos de '{0}' vs '{1}'...", a.Name, b.Name),
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 12.5,
                    Margin = new Thickness(6, 14, 6, 0)
                });
                lblStatus.Text = "Analisando diretórios e arquivos em segundo plano...";

                ThreadPool.QueueUserWorkItem(delegate
                {
                    List<FolderDiffEntry> computed = CompararPastasCompleta(a.FullPath, b.FullPath, ignoreLogsOld);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (myGen != scanGeneration) return;
                        cachedEntries = computed;
                        renderFilteredRows();
                    }));
                });
            };

            cmbA.SelectionChanged += delegate { runAsyncCompare(); };
            cmbB.SelectionChanged += delegate { runAsyncCompare(); };
            chkIgnoreLogsOld.Checked += delegate { runAsyncCompare(); };
            chkIgnoreLogsOld.Unchecked += delegate { runAsyncCompare(); };
            chkOnlyDiff.Checked += delegate { renderFilteredRows(); };
            chkOnlyDiff.Unchecked += delegate { renderFilteredRows(); };
            cmbType.SelectionChanged += delegate { renderFilteredRows(); };
            txtSearch.TextChanged += delegate { renderFilteredRows(); };

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, "Comparar ambiente", g, UiTheme.CreateDiffIcon(UiTheme.AccentLightBlue, 15));
            runAsyncCompare();
            RegistrarUsoFuncionalidade("comparou ambiente completo");
            dlg.ShowDialog();
        }

        private static bool EhArquivoTextoComparavel(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".ini" || ext == ".txt" || ext == ".json" || ext == ".xml" ||
                   ext == ".cfg" || ext == ".bat" || ext == ".cmd" || ext == ".ps1" ||
                   ext == ".prw" || ext == ".tlpp" || ext == ".ch" || ext == ".csv" || ext == ".log";
        }

        private static List<FolderDiffEntry> CompararPastasCompleta(string rootA, string rootB, bool ignoreLogsAndOld)
        {
            Dictionary<string, string> dirsA = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> dirsB = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, FileInfo> filesA = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, FileInfo> filesB = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);

            MapearDiretorioRecursivo(rootA, rootA, ignoreLogsAndOld, dirsA, filesA);
            MapearDiretorioRecursivo(rootB, rootB, ignoreLogsAndOld, dirsB, filesB);

            List<FolderDiffEntry> results = new List<FolderDiffEntry>();

            // Pastas
            HashSet<string> allDirs = new HashSet<string>(dirsA.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (string k in dirsB.Keys) allDirs.Add(k);

            foreach (string rel in allDirs)
            {
                string pa, pb;
                bool hasA = dirsA.TryGetValue(rel, out pa);
                bool hasB = dirsB.TryGetValue(rel, out pb);
                int prio = (hasA && hasB) ? 3 : (!hasA ? 1 : 2);
                results.Add(new FolderDiffEntry
                {
                    RelativePath = rel,
                    IsDirectory = true,
                    HasA = hasA,
                    HasB = hasB,
                    FullPathA = pa,
                    FullPathB = pb,
                    Priority = prio
                });
            }

            // Arquivos
            HashSet<string> allFiles = new HashSet<string>(filesA.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (string k in filesB.Keys) allFiles.Add(k);

            foreach (string rel in allFiles)
            {
                FileInfo fa, fb;
                bool hasA = filesA.TryGetValue(rel, out fa);
                bool hasB = filesB.TryGetValue(rel, out fb);

                int prio;
                if (!hasA && hasB) prio = 1; // Ausente no 1o (Amarelo)
                else if (hasA && !hasB) prio = 2; // Ausente no 2o (Azul)
                else
                {
                    bool equal = ArquivosSaoIguais(fa, fb);
                    prio = equal ? 3 : 0; // 0 = Diferente (Vermelho), 3 = Igual
                }

                results.Add(new FolderDiffEntry
                {
                    RelativePath = rel,
                    IsDirectory = false,
                    HasA = hasA,
                    HasB = hasB,
                    SizeA = hasA ? fa.Length : 0,
                    SizeB = hasB ? fb.Length : 0,
                    TimeA = hasA ? fa.LastWriteTime : DateTime.MinValue,
                    TimeB = hasB ? fb.LastWriteTime : DateTime.MinValue,
                    FullPathA = hasA ? fa.FullName : null,
                    FullPathB = hasB ? fb.FullName : null,
                    Priority = prio
                });
            }

            return results
                .OrderBy(e => e.Priority)
                .ThenBy(e => e.IsDirectory ? 0 : 1)
                .ThenBy(e => e.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void MapearDiretorioRecursivo(
            string rootPath,
            string currentDir,
            bool ignoreLogsAndOld,
            Dictionary<string, string> dirsMap,
            Dictionary<string, FileInfo> filesMap)
        {
            if (string.IsNullOrEmpty(currentDir) || !Directory.Exists(currentDir)) return;

            string normRoot = NormalizePath(rootPath);
            try
            {
                foreach (string file in Directory.GetFiles(currentDir))
                {
                    string fileName = Path.GetFileName(file);
                    if (ignoreLogsAndOld)
                    {
                        if (fileName.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ||
                            fileName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;
                    }
                    string rel = ObterCaminhoRelativoSeguro(normRoot, file);
                    if (!string.IsNullOrEmpty(rel))
                    {
                        try { filesMap[rel] = new FileInfo(file); } catch { }
                    }
                }

                foreach (string sub in Directory.GetDirectories(currentDir))
                {
                    string subName = Path.GetFileName(sub);
                    if (ignoreLogsAndOld && !string.IsNullOrEmpty(subName) &&
                        subName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    string relDir = ObterCaminhoRelativoSeguro(normRoot, sub);
                    if (!string.IsNullOrEmpty(relDir))
                        dirsMap[relDir] = sub;

                    MapearDiretorioRecursivo(normRoot, sub, ignoreLogsAndOld, dirsMap, filesMap);
                }
            }
            catch { }
        }

        private static string ObterCaminhoRelativoSeguro(string root, string fullPath)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(fullPath)) return "";
            string normFull = NormalizePath(fullPath);
            if (normFull.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return normFull.Substring(root.Length).TrimStart('\\', '/');
            }
            return normFull;
        }

        private static bool ArquivosSaoIguais(FileInfo a, FileInfo b)
        {
            if (a == null || b == null) return false;
            if (a.Length != b.Length) return false;
            if (a.Length == 0) return true;

            try
            {
                const long SmallThreshold = 5 * 1024 * 1024; // 5 MB
                using (FileStream fsA = new FileStream(a.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (FileStream fsB = new FileStream(b.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (a.Length <= SmallThreshold || Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds) > 2)
                    {
                        byte[] bufA = new byte[65536];
                        byte[] bufB = new byte[65536];
                        while (true)
                        {
                            int rA = fsA.Read(bufA, 0, bufA.Length);
                            int rB = fsB.Read(bufB, 0, bufB.Length);
                            if (rA != rB) return false;
                            if (rA == 0) return true;
                            for (int i = 0; i < rA; i++)
                            {
                                if (bufA[i] != bufB[i]) return false;
                            }
                        }
                    }
                    else
                    {
                        // Arquivo grande com tamanho e data iguais: amostra inicio, meio e fim (64KB cada)
                        long[] offsets = new long[]
                        {
                            0,
                            Math.Max(0, (a.Length / 2) - 32768),
                            Math.Max(0, a.Length - 65536)
                        };
                        byte[] bufA = new byte[65536];
                        byte[] bufB = new byte[65536];
                        foreach (long off in offsets)
                        {
                            fsA.Seek(off, SeekOrigin.Begin);
                            fsB.Seek(off, SeekOrigin.Begin);
                            int rA = fsA.Read(bufA, 0, bufA.Length);
                            int rB = fsB.Read(bufB, 0, bufB.Length);
                            if (rA != rB) return false;
                            for (int i = 0; i < rA; i++)
                            {
                                if (bufA[i] != bufB[i]) return false;
                            }
                        }
                        return true;
                    }
                }
            }
            catch
            {
                return a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc;
            }
        }

        private void AbrirModalDiffConteudoArquivo(Window owner, string relPath, string pathA, string pathB)
        {
            Window dlg = new Window();
            dlg.Title = "Diferenças do arquivo - " + relPath;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = owner ?? this;
            dlg.Width = 920;
            dlg.Height = 620;
            dlg.MinWidth = 680;
            dlg.MinHeight = 420;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(16) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel leg = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 10) };
            leg.Children.Add(CriarItemLegendaDiff("#EF4444", "Diferente (vermelho)"));
            leg.Children.Add(CriarItemLegendaDiff("#F59E0B", "Ausente no primeiro ambiente (amarelo)"));
            leg.Children.Add(CriarItemLegendaDiff("#38BDF8", "Ausente no segundo ambiente (azul)"));
            Grid.SetRow(leg, 0);
            g.Children.Add(leg);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel rows = new StackPanel();
            sv.Content = rows;
            Grid.SetRow(sv, 1);
            g.Children.Add(sv);

            try
            {
                if (relPath.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
                {
                    Dictionary<string, string> mapA = ExtrairMapaFlatIni(pathA);
                    Dictionary<string, string> mapB = ExtrairMapaFlatIni(pathB);
                    List<DiffRowEntry> entries = new List<DiffRowEntry>();
                    foreach (string k in mapA.Keys.Union(mapB.Keys, StringComparer.OrdinalIgnoreCase))
                    {
                        string va, vb;
                        bool ha = mapA.TryGetValue(k, out va);
                        bool hb = mapB.TryGetValue(k, out vb);
                        bool eq = ha && hb && string.Equals(va ?? "", vb ?? "", StringComparison.OrdinalIgnoreCase);
                        if (eq) continue;
                        int prio = (ha && hb) ? 0 : (!ha ? 1 : 2);
                        entries.Add(new DiffRowEntry { Key = k, ValA = va, ValB = vb, HasA = ha, HasB = hb, Priority = prio });
                    }

                    foreach (DiffRowEntry e in entries.OrderBy(x => x.Priority).ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                    {
                        string hex = e.Priority == 0 ? "#EF4444" : (e.Priority == 1 ? "#F59E0B" : "#38BDF8");
                        Border b = new Border
                        {
                            Background = UiTheme.BgCard,
                            BorderBrush = UiTheme.BrushFromHex(hex),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(5),
                            Padding = new Thickness(10, 6, 10, 6),
                            Margin = new Thickness(0, 0, 0, 4)
                        };
                        Grid rg = new Grid();
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                        TextBlock tk = new TextBlock { Text = e.Key, Foreground = UiTheme.AccentLightBlue, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
                        TextBlock ta = new TextBlock { Text = e.HasA ? e.ValA : "(ausente)", Foreground = e.HasA ? UiTheme.TextPrimary : UiTheme.TextMuted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
                        TextBlock tb = new TextBlock { Text = e.HasB ? e.ValB : "(ausente)", Foreground = e.HasB ? UiTheme.TextPrimary : UiTheme.TextMuted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
                        Grid.SetColumn(tk, 0); Grid.SetColumn(ta, 1); Grid.SetColumn(tb, 2);
                        rg.Children.Add(tk); rg.Children.Add(ta); rg.Children.Add(tb);
                        b.Child = rg;
                        rows.Children.Add(b);
                    }
                }
                else
                {
                    string[] linesA = File.ReadAllLines(pathA, Encoding.Default);
                    string[] linesB = File.ReadAllLines(pathB, Encoding.Default);
                    int max = Math.Min(Math.Max(linesA.Length, linesB.Length), 600);
                    for (int i = 0; i < max; i++)
                    {
                        bool ha = i < linesA.Length;
                        bool hb = i < linesB.Length;
                        string la = ha ? linesA[i] : "";
                        string lb = hb ? linesB[i] : "";
                        if (ha && hb && string.Equals(la, lb, StringComparison.Ordinal)) continue;

                        string hex = (ha && hb) ? "#EF4444" : (!ha ? "#F59E0B" : "#38BDF8");
                        Border b = new Border
                        {
                            Background = UiTheme.BgCard,
                            BorderBrush = UiTheme.BrushFromHex(hex),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(5),
                            Padding = new Thickness(8, 4, 8, 4),
                            Margin = new Thickness(0, 0, 0, 3)
                        };
                        Grid rg = new Grid();
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                        TextBlock tl = new TextBlock { Text = "L" + (i + 1), Foreground = UiTheme.TextMuted, FontSize = 11, Margin = new Thickness(0, 0, 8, 0) };
                        TextBlock ta = new TextBlock { Text = ha ? la : "(ausente)", Foreground = ha ? UiTheme.TextPrimary : UiTheme.TextMuted, FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
                        TextBlock tb = new TextBlock { Text = hb ? lb : "(ausente)", Foreground = hb ? UiTheme.TextPrimary : UiTheme.TextMuted, FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap };
                        Grid.SetColumn(tl, 0); Grid.SetColumn(ta, 1); Grid.SetColumn(tb, 2);
                        rg.Children.Add(tl); rg.Children.Add(ta); rg.Children.Add(tb);
                        b.Child = rg;
                        rows.Children.Add(b);
                    }
                }
            }
            catch (Exception ex)
            {
                rows.Children.Add(new TextBlock { Text = "Erro ao ler arquivo: " + ex.Message, Foreground = UiTheme.AccentRed, FontSize = 12 });
            }

            if (rows.Children.Count == 0)
            {
                rows.Children.Add(new TextBlock { Text = "Nenhuma diferença textual encontrada (pode diferir apenas por espaços/encoding).", Foreground = UiTheme.TextMuted, FontSize = 12 });
            }

            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.HorizontalAlignment = HorizontalAlignment.Right;
            btnClose.Padding = new Thickness(16, 7, 16, 7);
            btnClose.Margin = new Thickness(0, 10, 0, 0);
            btnClose.Click += delegate { dlg.Close(); };
            Grid.SetRow(btnClose, 2);
            g.Children.Add(btnClose);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, "Diferenças - " + relPath, g, UiTheme.CreateDiffIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        // =====================================================================
        // WIZARD CLONAR AMBIENTE COMPLETO (protheus + tec + appserver.ini)
        // =====================================================================
        private void AbrirWizardClonarAmbienteCompleto(BaseAmbienteInfo origem)
        {
            if (origem == null || string.IsNullOrEmpty(origem.FullPath) || !Directory.Exists(origem.FullPath))
                return;

            string parentRoot = Path.GetDirectoryName(NormalizePath(origem.FullPath));
            string defaultNewName = origem.Name + "_clone";
            string detectedOldEnvName = origem.Name;
            if (origem.AppServers != null && origem.AppServers.Count > 0 && !string.IsNullOrWhiteSpace(origem.AppServers[0].NomeIni))
            {
                detectedOldEnvName = origem.AppServers[0].NomeIni.Trim();
            }

            Window dlg = new Window();
            dlg.Title = "Clonar ambiente - " + origem.Name;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 610;
            dlg.Height = 560;
            dlg.MinWidth = 500;
            dlg.MinHeight = 460;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid g = new Grid { Margin = new Thickness(20) };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel st = new StackPanel();

            st.Children.Add(new TextBlock
            {
                Text = "Clonar ambiente completo: " + origem.Name,
                Foreground = UiTheme.TextPrimary,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            st.Children.Add(new TextBlock
            {
                Text = "Copia toda a estrutura do ambiente (protheus, tec e demais pastas) e atualiza automaticamente o nome do ambiente, caminhos (SourcePath, RPOCustom, RootPath, InstallPath) e logs (ConsoleFile) em todos os appserver.ini encontrados.",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            st.Children.Add(new TextBlock
            {
                Text = "Nome do novo ambiente (nova pasta em " + parentRoot + "):",
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            TextBox txtNewFolder = new TextBox
            {
                Text = defaultNewName,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 10)
            };
            st.Children.Add(txtNewFolder);

            st.Children.Add(new TextBlock
            {
                Text = "Nome do ambiente no appserver.ini (seção [ENV]):",
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            TextBox txtNewEnv = new TextBox
            {
                Text = defaultNewName,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            st.Children.Add(txtNewEnv);

            bool envManuallyEdited = false;
            txtNewEnv.GotKeyboardFocus += delegate { envManuallyEdited = true; };
            txtNewFolder.TextChanged += delegate
            {
                if (!envManuallyEdited)
                    txtNewEnv.Text = txtNewFolder.Text;
            };

            // Preview box das substituicoes no INI
            Border previewBox = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel prevStack = new StackPanel();
            prevStack.Children.Add(new TextBlock
            {
                Text = "O que será atualizado automaticamente:",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            });
            TextBlock lblPreview = new TextBlock
            {
                Foreground = UiTheme.TextSecondary,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap
            };
            prevStack.Children.Add(lblPreview);
            previewBox.Child = prevStack;
            st.Children.Add(previewBox);

            CheckBox chkUpdatePaths = new CheckBox
            {
                Content = "Atualizar caminhos de pasta e logs (SOURCEPATH, RPOCUSTOM, ROOTPATH, InstallPath, ConsoleFile)",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkUpdateEnvName = new CheckBox
            {
                Content = "Atualizar seção [ambiente], ENVIRONMENT, App_Environment e SpecialKey",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkUpdateDbAlias = new CheckBox
            {
                Content = "Atualizar também DBAlias e [TopConnect] Alias para o novo nome",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkSkipLogs = new CheckBox
            {
                Content = "Ignorar arquivos .log existentes na cópia (cria pasta logs vazia)",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };
            CheckBox chkSkipOld = new CheckBox
            {
                Content = "Ignorar subpastas .old na cópia",
                IsChecked = true,
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 12)
            };

            st.Children.Add(chkUpdatePaths);
            st.Children.Add(chkUpdateEnvName);
            st.Children.Add(chkUpdateDbAlias);
            st.Children.Add(chkSkipLogs);
            st.Children.Add(chkSkipOld);

            Action refreshPreview = delegate
            {
                string nf = (txtNewFolder.Text ?? "").Trim();
                string ne = (txtNewEnv.Text ?? "").Trim();
                if (string.IsNullOrEmpty(nf)) nf = "<nova_pasta>";
                if (string.IsNullOrEmpty(ne)) ne = nf;
                string destPreview = Path.Combine(parentRoot, nf);
                lblPreview.Text = string.Format(
                    "• Pasta destino: {0}\n• Caminhos INI: {1}\\...  →  {0}\\...\n• Seção INI: [{2}]  →  [{3}]\n• Arquivos appserver.ini detectados: {4}",
                    destPreview,
                    origem.FullPath,
                    detectedOldEnvName,
                    ne,
                    origem.IniFiles.Count);
            };
            txtNewFolder.TextChanged += delegate { refreshPreview(); };
            txtNewEnv.TextChanged += delegate { refreshPreview(); };
            refreshPreview();

            // Barra de progresso (oculta ate iniciar)
            StackPanel progressPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 6) };
            TextBlock lblProgress = new TextBlock
            {
                Text = "Calculando arquivos...",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 4)
            };
            ProgressBar pbClone = new ProgressBar
            {
                Height = 10,
                Minimum = 0,
                Maximum = 100,
                Foreground = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex),
                Background = UiTheme.BgInput
            };
            progressPanel.Children.Add(lblProgress);
            progressPanel.Children.Add(pbClone);
            st.Children.Add(progressPanel);

            sv.Content = st;
            Grid.SetRow(sv, 0);
            g.Children.Add(sv);

            // Botoes
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Padding = new Thickness(14, 8, 14, 8);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };
            btnRow.Children.Add(btnCancel);

            Button btnClone = UiTheme.CreateActionButton("Clonar ambiente", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnClone.Padding = new Thickness(16, 8, 16, 8);
            btnClone.Click += delegate
            {
                string newFolderName = (txtNewFolder.Text ?? "").Trim();
                string newEnvName = (txtNewEnv.Text ?? "").Trim();
                if (string.IsNullOrEmpty(newFolderName) || string.IsNullOrEmpty(newEnvName))
                {
                    StyledDialog.Info(dlg, "Campos Obrigatórios", "Informe o nome da nova pasta e o nome do ambiente.");
                    return;
                }
                if (newFolderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    StyledDialog.Info(dlg, "Nome Inválido", "O nome da pasta contém caracteres inválidos para o Windows.");
                    return;
                }

                string destDir = Path.Combine(parentRoot, newFolderName);
                if (Directory.Exists(destDir))
                {
                    StyledDialog.Info(dlg, "Pasta Já Existe", "Já existe uma pasta com esse nome:\n" + destDir);
                    return;
                }

                bool doPaths = chkUpdatePaths.IsChecked == true;
                bool doEnvName = chkUpdateEnvName.IsChecked == true;
                bool doDbAlias = chkUpdateDbAlias.IsChecked == true;
                bool skipLogs = chkSkipLogs.IsChecked == true;
                bool skipOld = chkSkipOld.IsChecked == true;

                btnClone.IsEnabled = false;
                btnCancel.IsEnabled = false;
                txtNewFolder.IsEnabled = false;
                txtNewEnv.IsEnabled = false;
                progressPanel.Visibility = Visibility.Visible;
                pbClone.IsIndeterminate = true;
                lblProgress.Text = "Mapeando arquivos do ambiente...";

                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        List<string> allDirsToCreate = new List<string>();
                        List<string> allFilesToCopy = new List<string>();
                        ColetarItensParaCloneCompleto(origem.FullPath, skipLogs, skipOld, allDirsToCreate, allFilesToCopy);

                        int totalFiles = allFilesToCopy.Count;
                        string normSrc = NormalizePath(origem.FullPath);
                        string normDst = NormalizePath(destDir);

                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            pbClone.IsIndeterminate = false;
                            pbClone.Maximum = Math.Max(1, totalFiles);
                            pbClone.Value = 0;
                            lblProgress.Text = string.Format("Criando pastas e copiando {0} arquivo(s)...", totalFiles);
                        }));

                        if (!Directory.Exists(normDst)) Directory.CreateDirectory(normDst);
                        foreach (string srcSub in allDirsToCreate)
                        {
                            string relSub = ObterCaminhoRelativoSeguro(normSrc, srcSub);
                            if (!string.IsNullOrEmpty(relSub))
                            {
                                string targetSub = Path.Combine(normDst, relSub);
                                if (!Directory.Exists(targetSub))
                                    Directory.CreateDirectory(targetSub);
                            }
                        }

                        int copied = 0;
                        DateTime lastUiTick = DateTime.UtcNow;
                        foreach (string srcFile in allFilesToCopy)
                        {
                            string relFile = ObterCaminhoRelativoSeguro(normSrc, srcFile);
                            string targetFile = Path.Combine(normDst, relFile);
                            string targetParent = Path.GetDirectoryName(targetFile);
                            if (!string.IsNullOrEmpty(targetParent) && !Directory.Exists(targetParent))
                                Directory.CreateDirectory(targetParent);

                            File.Copy(srcFile, targetFile, true);
                            copied++;

                            if (copied == totalFiles || (DateTime.UtcNow - lastUiTick).TotalMilliseconds >= 120)
                            {
                                lastUiTick = DateTime.UtcNow;
                                int snapCopied = copied;
                                string snapName = Path.GetFileName(srcFile);
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    pbClone.Value = snapCopied;
                                    lblProgress.Text = string.Format("Copiando ({0}/{1}): {2}", snapCopied, totalFiles, snapName);
                                }));
                            }
                        }

                        // Atualiza todos os appserver.ini encontrados dentro do clone
                        List<string> clonedInis = new List<string>();
                        ColetarInisAmbiente(normDst, 0, 4, skipOld, clonedInis);
                        int updatedInis = 0;

                        foreach (string iniPath in clonedInis)
                        {
                            AtualizarIniCloneCompleto(
                                iniPath,
                                normSrc,
                                normDst,
                                origem.Name,
                                detectedOldEnvName,
                                newEnvName,
                                doPaths,
                                doEnvName,
                                doDbAlias);
                            updatedInis++;
                        }

                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            dlg.Close();
                            RegistrarUsoFuncionalidade("clonou ambiente completo");
                            NotificarWindows("Ambiente Clonado", string.Format("Ambiente '{0}' clonado com sucesso ({1} arquivos).", newFolderName, copied));
                            CarregarAmbientesAsync(true);
                            RecarregarListaAmbientesCompletos();
                            RenderizarCardsAmbientesCompletos();
                            StyledDialog.Info(this, "Ambiente Clonado com Sucesso",
                                string.Format("Ambiente completo '{0}' criado em:\n{1}", newFolderName, normDst),
                                string.Format("• Arquivos copiados: {0}\n• appserver.ini atualizados: {1}\n• Novo nome no INI: [{2}]",
                                    copied, updatedInis, newEnvName));
                        }));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            btnClone.IsEnabled = true;
                            btnCancel.IsEnabled = true;
                            txtNewFolder.IsEnabled = true;
                            txtNewEnv.IsEnabled = true;
                            progressPanel.Visibility = Visibility.Collapsed;
                            StyledDialog.Info(dlg, "Erro ao Clonar Ambiente", "Não foi possível concluir a clonagem:\n" + ex.Message);
                        }));
                    }
                });
            };
            btnRow.Children.Add(btnClone);

            Grid.SetRow(btnRow, 1);
            g.Children.Add(btnRow);

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, "Clonar ambiente - " + origem.Name, g, UiTheme.CreateCloneIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        private static void ColetarItensParaCloneCompleto(string dir, bool skipLogs, bool skipOld, List<string> dirsOut, List<string> filesOut)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    if (skipLogs && file.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                        continue;
                    filesOut.Add(file);
                }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string subName = Path.GetFileName(sub);
                    if (skipOld && !string.IsNullOrEmpty(subName) &&
                        subName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    dirsOut.Add(sub);
                    ColetarItensParaCloneCompleto(sub, skipLogs, skipOld, dirsOut, filesOut);
                }
            }
            catch { }
        }

        private static string ReplaceIgnoreCase(string input, string oldValue, string newValue)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(oldValue))
                return input;
            return Regex.Replace(input, Regex.Escape(oldValue), newValue != null ? newValue.Replace("$", "$$") : "", RegexOptions.IgnoreCase);
        }

        private static void AtualizarIniCloneCompleto(
            string iniPath,
            string oldRootPath,
            string newRootPath,
            string oldFolderName,
            string detectedOldEnvName,
            string newEnvName,
            bool updatePaths,
            bool updateEnvName,
            bool updateDbAlias)
        {
            if (!File.Exists(iniPath)) return;

            string[] lines = File.ReadAllLines(iniPath, Encoding.Default);

            // Detecta o nome exato da secao principal deste appserver.ini (se houver)
            string localEnvSecName = null;
            string currentSecScan = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string tr = lines[i].Trim();
                if (tr.StartsWith("[") && tr.EndsWith("]") && tr.Length > 2)
                {
                    currentSecScan = tr.Substring(1, tr.Length - 2).Trim();
                }
                else if (!string.IsNullOrEmpty(currentSecScan) && !tr.StartsWith(";"))
                {
                    int eq = tr.IndexOf('=');
                    if (eq > 0)
                    {
                        string k = tr.Substring(0, eq).Trim();
                        if (string.Equals(k, "SourcePath", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "RootPath", StringComparison.OrdinalIgnoreCase))
                        {
                            localEnvSecName = currentSecScan;
                            break;
                        }
                    }
                }
            }

            if (string.IsNullOrEmpty(localEnvSecName))
                localEnvSecName = !string.IsNullOrEmpty(detectedOldEnvName) ? detectedOldEnvName : oldFolderName;

            string oldRootSlash = oldRootPath.Replace('\\', '/');
            string newRootSlash = newRootPath.Replace('\\', '/');

            string currentSec = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                // 1. Atualiza caminhos completos em qualquer linha (ativa ou comentada)
                if (updatePaths)
                {
                    line = ReplaceIgnoreCase(line, oldRootPath, newRootPath);
                    line = ReplaceIgnoreCase(line, oldRootSlash, newRootSlash);
                    trimmed = line.Trim();
                }

                // 2. Cabecalho de secao [NomeAmbiente]
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]") && trimmed.Length > 2)
                {
                    string secName = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    currentSec = secName;

                    if (updateEnvName &&
                        (string.Equals(secName, localEnvSecName, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(secName, oldFolderName, StringComparison.OrdinalIgnoreCase)))
                    {
                        line = "[" + newEnvName + "]";
                        currentSec = newEnvName;
                    }

                    lines[i] = line;
                    continue;
                }

                // 3. Linha comentada ;App_Environment=nomeAntigo
                if (trimmed.StartsWith(";"))
                {
                    if (updateEnvName)
                    {
                        string uncommented = trimmed.TrimStart(';').Trim();
                        int eqC = uncommented.IndexOf('=');
                        if (eqC > 0)
                        {
                            string ck = uncommented.Substring(0, eqC).Trim();
                            string cv = uncommented.Substring(eqC + 1).Trim();
                            if (string.Equals(ck, "App_Environment", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ck, "ENVIRONMENT", StringComparison.OrdinalIgnoreCase))
                            {
                                if (string.Equals(cv, localEnvSecName, StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(cv, oldFolderName, StringComparison.OrdinalIgnoreCase))
                                {
                                    int eqLine = line.IndexOf('=');
                                    if (eqLine > 0)
                                        line = line.Substring(0, eqLine + 1) + newEnvName;
                                }
                            }
                        }
                    }
                    lines[i] = line;
                    continue;
                }

                // 4. Chave = Valor ativa
                int eqIdx = line.IndexOf('=');
                if (eqIdx > 0)
                {
                    string key = line.Substring(0, eqIdx).Trim();
                    string val = line.Substring(eqIdx + 1).Trim();
                    string prefix = line.Substring(0, eqIdx + 1);

                    if (updateEnvName)
                    {
                        if (string.Equals(key, "ENVIRONMENT", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(key, "App_Environment", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(val, localEnvSecName, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(val, oldFolderName, StringComparison.OrdinalIgnoreCase))
                            {
                                line = prefix + newEnvName;
                            }
                        }
                        else if (string.Equals(key, "SpecialKey", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrEmpty(val))
                            {
                                string updatedSk = val;
                                if (!string.IsNullOrEmpty(localEnvSecName) && val.IndexOf(localEnvSecName, StringComparison.OrdinalIgnoreCase) >= 0)
                                    updatedSk = ReplaceIgnoreCase(val, localEnvSecName, newEnvName);
                                else if (!string.IsNullOrEmpty(oldFolderName) && val.IndexOf(oldFolderName, StringComparison.OrdinalIgnoreCase) >= 0)
                                    updatedSk = ReplaceIgnoreCase(val, oldFolderName, newEnvName);
                                else
                                    updatedSk = newEnvName;
                                line = prefix + updatedSk;
                            }
                        }
                    }

                    if (updateDbAlias)
                    {
                        if (string.Equals(key, "DBAlias", StringComparison.OrdinalIgnoreCase) ||
                            (string.Equals(currentSec, "TopConnect", StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(key, "Alias", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (string.Equals(val, localEnvSecName, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(val, oldFolderName, StringComparison.OrdinalIgnoreCase))
                            {
                                line = prefix + newEnvName;
                            }
                        }
                    }

                    // Garante que a pasta apontada por ConsoleFile exista no ambiente clonado
                    if (updatePaths && string.Equals(key, "ConsoleFile", StringComparison.OrdinalIgnoreCase))
                    {
                        string newConsoleVal = line.Substring(eqIdx + 1).Trim();
                        try
                        {
                            if (!string.IsNullOrEmpty(newConsoleVal))
                            {
                                string logDirToEnsure = newConsoleVal.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
                                    ? Path.GetDirectoryName(newConsoleVal)
                                    : newConsoleVal;
                                if (!string.IsNullOrEmpty(logDirToEnsure) && !Directory.Exists(logDirToEnsure))
                                    Directory.CreateDirectory(logDirToEnsure);
                            }
                        }
                        catch { }
                    }
                }

                lines[i] = line;
            }

            File.WriteAllLines(iniPath, lines, Encoding.Default);
        }

        private static UIElement CreateTabLayersIcon(Brush strokeOrFill, double size = 14)
        {
            Canvas canvas = new Canvas();
            canvas.Width = size;
            canvas.Height = size;

            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 7,1.5 L 13,4.8 L 7,8.1 L 1,4.8 Z M 1,8.2 L 7,11.4 L 13,8.2 M 1,10.8 L 7,14 L 13,10.8");
            path.Stroke = strokeOrFill;
            path.StrokeThickness = 1.35;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            canvas.Children.Add(path);
            return canvas;
        }
    }
}
