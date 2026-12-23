using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private string _licenseLocalFolder = "";
        private string _licenseDetectedHost = "127.0.0.1";
        private int _licenseDetectedPort = 5555;
        private bool _licenseIsLocal = true;
        private bool _licensePortOpen = false;
        private long _licenseLatencyMs = -1;
        private int _licensePid = 0;
        private string _licenseServiceName = null;
        private string _licenseBinaryVersion = null;
        private double _licenseCpu = 0;
        private long _licenseRamMb = 0;
        private TimeSpan _licenseLastCpuTime = TimeSpan.Zero;
        private DateTime _licenseLastCpuSample = DateTime.MinValue;
        private Grid _licenseContentPanel;
        private TextBlock _licenseFolderLabel;
        private TextBlock _licenseLastUpdateLabel;
        private TextBlock _licenseStatsLabel;
        private DateTime _licenseLastUpdatedTime = DateTime.Now;
        private string _licenseFilterText = "";
        private bool _licenseIsChecking = false;
        private bool _licenseHasCheckedOnce = false;

        private void InicializarLicenseConfig()
        {
            try
            {
                if (!string.IsNullOrEmpty(_licensePathPrefPath) && File.Exists(_licensePathPrefPath))
                {
                    string saved = File.ReadAllText(_licensePathPrefPath, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved))
                        _licenseLocalFolder = NormalizePath(saved);
                }
            }
            catch { }

            DetectarEndpointLicenseDosInis();
        }

        private void SalvarLicensePathAppData(string folder)
        {
            try
            {
                if (!string.IsNullOrEmpty(_licensePathPrefPath))
                    File.WriteAllText(_licensePathPrefPath, (folder ?? "").Trim(), Encoding.UTF8);
            }
            catch { }
        }

        private bool LerLicenseDoDbAccessIni(out string host, out string port, out string secaoOrigem, out string iniPathUsado)
        {
            host = null;
            port = null;
            secaoOrigem = null;
            iniPathUsado = null;

            string iniPath = null;
            if (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.IniPath) && File.Exists(_dbAccessConfig.IniPath))
            {
                iniPath = _dbAccessConfig.IniPath;
            }
            else if (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.FolderPath))
            {
                string cand = Path.Combine(_dbAccessConfig.FolderPath, "dbaccess.ini");
                if (File.Exists(cand)) iniPath = cand;
            }

            if (string.IsNullOrEmpty(iniPath) || !File.Exists(iniPath))
                return false;

            iniPathUsado = iniPath;
            try
            {
                List<IniSection> secs = ParseIniFile(iniPath);

                // 1. Verifica [LICENSECLIENT] ou [License] ativo no dbaccess.ini
                IniSection licSec = secs.FirstOrDefault(s => !s.IsCommented &&
                    (string.Equals((s.Name ?? "").Trim(), "LICENSECLIENT", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals((s.Name ?? "").Trim(), "License", StringComparison.OrdinalIgnoreCase)));
                if (licSec != null)
                {
                    IniEntry eHost = licSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                        (string.Equals((e.Key ?? "").Trim(), "Server", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals((e.Key ?? "").Trim(), "LicenseServer", StringComparison.OrdinalIgnoreCase)));
                    IniEntry ePort = licSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                        (string.Equals((e.Key ?? "").Trim(), "Port", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals((e.Key ?? "").Trim(), "LicensePort", StringComparison.OrdinalIgnoreCase)));
                    if (eHost != null && !string.IsNullOrWhiteSpace(eHost.Value))
                    {
                        host = eHost.Value.Trim();
                        port = (ePort != null && !string.IsNullOrWhiteSpace(ePort.Value)) ? ePort.Value.Trim() : "5555";
                        secaoOrigem = "[" + licSec.Name.Trim() + "]";
                        return true;
                    }
                }

                // 2. Verifica [General] -> LicenseServer / LicensePort ativo no dbaccess.ini
                IniSection genSec = secs.FirstOrDefault(s => !s.IsCommented &&
                    string.Equals((s.Name ?? "").Trim(), "General", StringComparison.OrdinalIgnoreCase));
                if (genSec != null)
                {
                    IniEntry eHost = genSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                        string.Equals((e.Key ?? "").Trim(), "LicenseServer", StringComparison.OrdinalIgnoreCase));
                    IniEntry ePort = genSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                        string.Equals((e.Key ?? "").Trim(), "LicensePort", StringComparison.OrdinalIgnoreCase));
                    if (eHost != null && !string.IsNullOrWhiteSpace(eHost.Value))
                    {
                        host = eHost.Value.Trim();
                        port = (ePort != null && !string.IsNullOrWhiteSpace(ePort.Value)) ? ePort.Value.Trim() : "5555";
                        secaoOrigem = "[General]";
                        return true;
                    }
                }
            }
            catch { }

            return false;
        }

        private void DetectarEndpointLicenseDosInis()
        {
            string host = null;
            int port = 5555;

            string dbHost, dbPort, dbSec, dbIni;
            if (LerLicenseDoDbAccessIni(out dbHost, out dbPort, out dbSec, out dbIni))
            {
                host = dbHost;
                int pDb;
                if (int.TryParse(dbPort, out pDb) && pDb > 0)
                    port = pDb;
            }

            if (string.IsNullOrWhiteSpace(host) && _ambientes != null)
            {
                foreach (AmbienteInfo amb in _ambientes)
                {
                    if (amb == null || amb.IniSectionsMap == null) continue;
                    Dictionary<string, string> sec;
                    if (amb.IniSectionsMap.TryGetValue("LICENSECLIENT", out sec))
                    {
                        string sHost, sPort;
                        if (sec.TryGetValue("Server", out sHost) && !string.IsNullOrWhiteSpace(sHost))
                        {
                            host = sHost.Trim();
                            int pAmb;
                            if (sec.TryGetValue("Port", out sPort) && int.TryParse(sPort.Trim(), out pAmb) && pAmb > 0)
                                port = pAmb;
                            break;
                        }
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(host))
                host = "127.0.0.1";

            _licenseDetectedHost = host;
            _licenseDetectedPort = port > 0 ? port : 5555;
            _licenseIsLocal =
                string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(host, Environment.MachineName, StringComparison.OrdinalIgnoreCase);

            if (_licenseIsLocal && string.IsNullOrEmpty(_licenseLocalFolder))
            {
                string[] guesses = new string[]
                {
                    @"C:\TOTVS\license",
                    @"C:\TOTVS\TOTVSLicense",
                    @"C:\TOTVS\LicenseServer",
                    @"C:\totvs\license\bin\appserver",
                    @"D:\TOTVS\license"
                };
                foreach (string g in guesses)
                {
                    if (Directory.Exists(g))
                    {
                        _licenseLocalFolder = NormalizePath(g);
                        break;
                    }
                }
            }
        }

        private string LocalizarExecutavelLicense()
        {
            if (string.IsNullOrEmpty(_licenseLocalFolder) || !Directory.Exists(_licenseLocalFolder))
                return null;

            string[] names = new string[] { "appserver.exe", "license.exe", "totvslicense.exe" };
            foreach (string n in names)
            {
                string direct = Path.Combine(_licenseLocalFolder, n);
                if (File.Exists(direct)) return direct;
            }
            string subBin = Path.Combine(_licenseLocalFolder, "bin", "appserver", "appserver.exe");
            if (File.Exists(subBin)) return subBin;

            try
            {
                string[] exes = Directory.GetFiles(_licenseLocalFolder, "*.exe", SearchOption.TopDirectoryOnly);
                if (exes.Length > 0) return exes[0];
            }
            catch { }
            return null;
        }

        private void TestarStatusLicenseSync()
        {
            DetectarEndpointLicenseDosInis();

            // 1. Teste de conectividade TCP no License Server
            bool open = false;
            long latency = -1;
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(_licenseDetectedHost, _licenseDetectedPort, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(1200, false))
                    {
                        client.EndConnect(ar);
                        open = true;
                        latency = sw.ElapsedMilliseconds;
                    }
                }
            }
            catch { }

            _licensePortOpen = open;
            _licenseLatencyMs = latency;

            // 2. Se for local, le versao do binario, servico e PID/CPU/RAM
            string exePath = LocalizarExecutavelLicense();
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                _licenseBinaryVersion = LerVersaoBinarioArquivo(exePath);
            }
            else
            {
                _licenseBinaryVersion = null;
            }

            _licenseServiceName = null;
            _licensePid = 0;

            if (_licenseIsLocal)
            {
                try
                {
                    using (ManagementObjectSearcher svcSearcher = new ManagementObjectSearcher(
                        "SELECT Name, PathName, State, ProcessId FROM Win32_Service WHERE Name LIKE '%license%' OR DisplayName LIKE '%license%' OR PathName LIKE '%license%'"))
                    {
                        foreach (ManagementObject obj in svcSearcher.Get())
                        {
                            string svcName = obj["Name"] != null ? obj["Name"].ToString() : "";
                            string pathName = obj["PathName"] != null ? obj["PathName"].ToString() : "";
                            if (!string.IsNullOrEmpty(svcName))
                            {
                                if (string.IsNullOrEmpty(_licenseLocalFolder) ||
                                    pathName.IndexOf(_licenseLocalFolder, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    svcName.IndexOf("totvs", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    _licenseServiceName = svcName;
                                    int pidObj = obj["ProcessId"] != null ? Convert.ToInt32(obj["ProcessId"]) : 0;
                                    if (pidObj > 0) _licensePid = pidObj;
                                    break;
                                }
                            }
                        }
                    }
                }
                catch { }

                if (_licensePid <= 0 && _licensePortOpen)
                {
                    _licensePid = NativeWin32.GetProcessIdByTcpPort(_licenseDetectedPort);
                }

                if (_licensePid > 0)
                {
                    double cpu;
                    long ram;
                    NativeWin32.GetProcessCpuAndRam(_licensePid, ref _licenseLastCpuTime, ref _licenseLastCpuSample, out cpu, out ram);
                    _licenseCpu = cpu;
                    _licenseRamMb = ram;
                }
                else
                {
                    _licenseCpu = 0;
                    _licenseRamMb = 0;
                }
            }
        }

        private void AtualizarEstadoLicenseAsync()
        {
            if (_licenseIsChecking) return;
            _licenseIsChecking = true;
            if (_currentTab == HubActiveTab.License && _licenseContentPanel != null && !_licenseHasCheckedOnce)
                RenderizarConteudoLicense();

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    TestarStatusLicenseSync();
                }
                finally
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _licenseIsChecking = false;
                        _licenseHasCheckedOnce = true;
                        _licenseLastUpdatedTime = DateTime.Now;
                        if (_currentTab == HubActiveTab.License && _licenseContentPanel != null)
                            RenderizarConteudoLicense();
                    }));
                }
            });
        }

        private void ShowLicenseView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.License;

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar padrao
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Divider
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.License);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border toolbar = BuildLicenseToolbar();
            Grid.SetRow(toolbar, 1);
            rootGrid.Children.Add(toolbar);

            Border divider = new Border();
            divider.Height = 3;
            divider.Background = UiTheme.BorderSubtle;
            divider.Margin = new Thickness(20, 0, 20, 6);
            Grid.SetRow(divider, 2);
            rootGrid.Children.Add(divider);

            _licenseContentPanel = new Grid();
            _licenseContentPanel.Margin = new Thickness(20, 4, 20, 16);
            Grid.SetRow(_licenseContentPanel, 3);
            rootGrid.Children.Add(_licenseContentPanel);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.License, rootGrid);

            RenderizarConteudoLicense();
            AtualizarEstadoLicenseAsync();
        }

        private Border BuildLicenseToolbar()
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
            btnFolder.ToolTip = "Selecionar pasta local do TOTVS License Server";
            btnFolder.Click += delegate
            {
                string picked = SelecionarPastaModerna("Selecione a pasta local do TOTVS License Server", _licenseLocalFolder);
                if (!string.IsNullOrWhiteSpace(picked) && Directory.Exists(picked))
                {
                    _licenseLocalFolder = NormalizePath(picked);
                    SalvarLicensePathAppData(_licenseLocalFolder);
                    AtualizarEstadoLicenseAsync();
                }
            };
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
            searchPlaceholder.Text = "Filtrar host, porta, serviço, SpecialKey ou ambientes...";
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
            txtSearch.Text = _licenseFilterText ?? "";
            searchPlaceholder.Visibility = string.IsNullOrEmpty(txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            txtSearch.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                _licenseFilterText = txtSearch.Text;
                RenderizarConteudoLicense();
            };

            searchInner.Children.Add(searchPlaceholder);
            searchInner.Children.Add(txtSearch);
            searchDock.Children.Add(searchInner);
            searchContainer.Child = searchDock;
            Grid.SetColumn(searchContainer, 1);
            toolGrid.Children.Add(searchContainer);

            StackPanel rightTools = new StackPanel();
            rightTools.Orientation = Orientation.Horizontal;
            rightTools.VerticalAlignment = VerticalAlignment.Center;

            System.Windows.Shapes.Path spinIcon = (System.Windows.Shapes.Path)UiTheme.CreateThinRefreshIcon(UiTheme.AccentLightBlue);
            Button btnReload = UiTheme.CreateFramelessIconButton(spinIcon, "Testar conectividade e atualizar status do License Server");
            btnReload.Click += delegate
            {
                RotateTransform rt = spinIcon.RenderTransform as RotateTransform;
                if (rt == null) { rt = new RotateTransform(0); spinIcon.RenderTransform = rt; }
                DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(650));
                spin.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
                rt.BeginAnimation(RotateTransform.AngleProperty, spin);
                AtualizarEstadoLicenseAsync();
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

            _licenseLastUpdateLabel = new TextBlock();
            _licenseLastUpdateLabel.Foreground = UiTheme.TextMuted;
            _licenseLastUpdateLabel.FontSize = 12;
            _licenseLastUpdateLabel.VerticalAlignment = VerticalAlignment.Center;
            _licenseLastUpdateLabel.Margin = new Thickness(0, 0, 10, 0);
            _licenseLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _licenseLastUpdatedTime);

            _licenseStatsLabel = new TextBlock();
            _licenseStatsLabel.Foreground = UiTheme.TextPrimary;
            _licenseStatsLabel.FontSize = 12;
            _licenseStatsLabel.FontWeight = FontWeights.SemiBold;
            _licenseStatsLabel.VerticalAlignment = VerticalAlignment.Center;
            _licenseStatsLabel.Text = _licensePortOpen ? "Online" : "Offline";

            rightStatsStack.Children.Add(_licenseLastUpdateLabel);
            rightStatsStack.Children.Add(_licenseStatsLabel);

            _licenseFolderLabel = new TextBlock();
            _licenseFolderLabel.Foreground = UiTheme.TextMuted;
            _licenseFolderLabel.FontSize = 12;
            _licenseFolderLabel.VerticalAlignment = VerticalAlignment.Center;
            _licenseFolderLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            AtualizarTextoBarraInfoLicense();

            infoBar.Children.Add(rightStatsStack);
            infoBar.Children.Add(_licenseFolderLabel);
            toolbarWrapper.Children.Add(infoBar);

            toolbar.Child = toolbarWrapper;
            return toolbar;
        }

        private void AtualizarTextoBarraInfoLicense()
        {
            bool avaliando = (!_licenseHasCheckedOnce || _licenseIsChecking);

            if (_licenseFolderLabel != null)
            {
                if (avaliando && !_licenseHasCheckedOnce)
                    _licenseFolderLabel.Text = "Diretório: Avaliando arquivos .ini e verificando se o License Server é remoto ou local...";
                else if (!string.IsNullOrEmpty(_licenseLocalFolder))
                    _licenseFolderLabel.Text = "Diretório: " + _licenseLocalFolder;
                else if (!_licenseIsLocal)
                    _licenseFolderLabel.Text = string.Format("Diretório: Remoto ({0}:{1})", _licenseDetectedHost, _licenseDetectedPort);
                else
                    _licenseFolderLabel.Text = "Diretório: Não informado (clique na pasta para selecionar)";
            }

            if (_licenseLastUpdateLabel != null)
            {
                _licenseLastUpdateLabel.Text = avaliando && !_licenseHasCheckedOnce
                    ? "Avaliando configurações...  •"
                    : string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _licenseLastUpdatedTime);
            }

            if (_licenseStatsLabel != null)
            {
                if (avaliando && !_licenseHasCheckedOnce)
                {
                    _licenseStatsLabel.Text = "Verificando...";
                    _licenseStatsLabel.Foreground = UiTheme.AccentLightBlue;
                }
                else
                {
                    _licenseStatsLabel.Text = _licensePortOpen
                        ? string.Format("Online ({0}ms)", _licenseLatencyMs >= 0 ? _licenseLatencyMs : 0)
                        : "Offline";
                    _licenseStatsLabel.Foreground = _licensePortOpen ? UiTheme.AccentGreen : UiTheme.TextSecondary;
                }
            }
        }

        private void RenderizarConteudoLicense()
        {
            if (_licenseContentPanel == null) return;
            _licenseContentPanel.Children.Clear();
            _licenseContentPanel.RowDefinitions.Clear();
            _licenseContentPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Card Principal License Server
            _licenseContentPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 50/50 Ambientes | SpecialKey
            AtualizarTextoBarraInfoLicense();

            bool avaliandoInicial = (!_licenseHasCheckedOnce || (_licenseIsChecking && !_licensePortOpen));

            // Card Principal do License Server
            Border mainCard = new Border();
            mainCard.Background = UiTheme.BgCard;
            mainCard.BorderBrush = avaliandoInicial ? UiTheme.AccentLightBlue : (_licensePortOpen ? UiTheme.AccentGreen : UiTheme.BorderSubtle);
            mainCard.BorderThickness = new Thickness(1);
            mainCard.CornerRadius = new CornerRadius(12);
            mainCard.Padding = new Thickness(18, 16, 18, 16);
            mainCard.Margin = new Thickness(0, 0, 0, 16);

            Grid cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel infoStack = new StackPanel();

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            TextBlock lblName = new TextBlock();
            lblName.Text = avaliandoInicial
                ? "License Server"
                : (_licenseIsLocal ? "License Server Local" : "License Server Remoto");
            lblName.Foreground = UiTheme.TextPrimary;
            lblName.FontSize = 16;
            lblName.FontWeight = FontWeights.Bold;
            lblName.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(lblName);
            infoStack.Children.Add(titleRow);

            TextBlock lblFolder = new TextBlock();
            lblFolder.Text = avaliandoInicial
                ? "Avaliando todos os arquivos .ini (DBAccess e AppServers) e verificando se o License Server é remoto ou local..."
                : (!string.IsNullOrEmpty(_licenseLocalFolder)
                    ? "Pasta local monitorada: " + _licenseLocalFolder
                    : (_licenseIsLocal
                        ? "License Server local detectado — clique no ícone de pasta acima para monitorar versão do binário, logs e controle do serviço."
                        : string.Format("Monitoramento de porta TCP ativo em {0}:{1}.", _licenseDetectedHost, _licenseDetectedPort)));
            lblFolder.Foreground = UiTheme.TextSecondary;
            lblFolder.FontSize = 12;
            lblFolder.TextWrapping = TextWrapping.Wrap;
            lblFolder.Margin = new Thickness(0, 0, 0, 10);
            infoStack.Children.Add(lblFolder);

            WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal };
            pills.Children.Add(CreateMetaPill("Host", _licenseDetectedHost, false));
            pills.Children.Add(CreateMetaPill("Porta", _licenseDetectedPort.ToString(), false));
            if (_licensePortOpen && _licenseLatencyMs >= 0)
                pills.Children.Add(CreateMetaPill("Latência", _licenseLatencyMs + "ms", false));
            if (!string.IsNullOrEmpty(_licenseServiceName))
                pills.Children.Add(CreateMetaPill("Serviço", _licenseServiceName, false));
            if (!string.IsNullOrEmpty(_licenseBinaryVersion))
                pills.Children.Add(CreateMetaPill("Binário", _licenseBinaryVersion, false));
            if (_licensePid > 0)
            {
                pills.Children.Add(CreateMetaPill("PID", _licensePid.ToString(), false));
                pills.Children.Add(CreateMetaPill("CPU", string.Format("{0:0.0}%", _licenseCpu), false));
                pills.Children.Add(CreateMetaPill("RAM", string.Format("{0} MB", _licenseRamMb), false));
            }
            infoStack.Children.Add(pills);

            Grid.SetColumn(infoStack, 0);
            cardGrid.Children.Add(infoStack);

            // Coluna direita: ONLINE / OFFLINE alinhado no canto superior direito + acoes locais abaixo
            StackPanel rightCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(14, 0, 0, 0)
            };

            Border statusPill = new Border();
            statusPill.Background = avaliandoInicial
                ? UiTheme.BrushFromHex("#0C4A6E")
                : (_licensePortOpen ? UiTheme.BrushFromHex("#052E16") : UiTheme.BrushFromHex("#450A0A"));
            statusPill.BorderBrush = avaliandoInicial
                ? UiTheme.AccentLightBlue
                : (_licensePortOpen ? UiTheme.AccentGreen : UiTheme.AccentRed);
            statusPill.BorderThickness = new Thickness(1);
            statusPill.CornerRadius = new CornerRadius(6);
            statusPill.Padding = new Thickness(10, 3, 10, 3);
            statusPill.HorizontalAlignment = HorizontalAlignment.Right;
            statusPill.Margin = new Thickness(0, 0, 0, 10);
            statusPill.ToolTip = avaliandoInicial
                ? "Avaliando configurações dos .ini e testando conexão com o License Server..."
                : (_licensePortOpen
                    ? string.Format("Respondendo em {0}:{1} ({2}ms)", _licenseDetectedHost, _licenseDetectedPort, _licenseLatencyMs >= 0 ? _licenseLatencyMs : 0)
                    : string.Format("Porta {0}:{1} inacessível", _licenseDetectedHost, _licenseDetectedPort));

            StackPanel statusSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border statusDot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = avaliandoInicial
                    ? UiTheme.AccentLightBlue
                    : (_licensePortOpen ? UiTheme.AccentGreen : UiTheme.AccentRed),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            TextBlock statusTxt = new TextBlock();
            statusTxt.Text = avaliandoInicial ? "AVALIANDO..." : (_licensePortOpen ? "ONLINE" : "OFFLINE");
            statusTxt.Foreground = avaliandoInicial
                ? UiTheme.AccentLightBlue
                : (_licensePortOpen ? UiTheme.AccentGreen : UiTheme.AccentRed);
            statusTxt.FontSize = 10.5;
            statusTxt.FontWeight = FontWeights.Bold;
            statusTxt.VerticalAlignment = VerticalAlignment.Center;
            statusSp.Children.Add(statusDot);
            statusSp.Children.Add(statusTxt);
            statusPill.Child = statusSp;
            rightCol.Children.Add(statusPill);

            if (!avaliandoInicial && _licenseIsLocal)
            {
                StackPanel powerRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 6) };

                Button btnStartLic = UiTheme.CreateActionButton(UiTheme.CreatePlayIcon(Brushes.White, 13), "#059669", "#10B981");
                btnStartLic.Width = 34; btnStartLic.Height = 28; btnStartLic.Padding = new Thickness(0); btnStartLic.Margin = new Thickness(0, 0, 6, 0);
                btnStartLic.ToolTip = "Iniciar License Server";
                btnStartLic.Click += delegate { IniciarOuPararLicenseAsync(true); };
                powerRow.Children.Add(btnStartLic);

                Button btnStopLic = UiTheme.CreateActionButton(UiTheme.CreateStopXIcon(Brushes.White, 13), "#DC2626", "#EF4444");
                btnStopLic.Width = 34; btnStopLic.Height = 28; btnStopLic.Padding = new Thickness(0);
                btnStopLic.ToolTip = "Parar License Server";
                btnStopLic.Click += delegate { IniciarOuPararLicenseAsync(false); };
                powerRow.Children.Add(btnStopLic);

                rightCol.Children.Add(powerRow);

                if (!string.IsNullOrEmpty(_licenseLocalFolder) && Directory.Exists(_licenseLocalFolder))
                {
                    StackPanel toolsRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

                    Button btnLicLogs = UiTheme.CreateActionButton(UiTheme.CreateHistoryIcon(UiTheme.TextSecondary, 13), UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnLicLogs.Width = 34; btnLicLogs.Height = 28; btnLicLogs.Padding = new Thickness(0); btnLicLogs.Margin = new Thickness(0, 0, 6, 0);
                    btnLicLogs.ToolTip = "Logs e Monitoramento do License Server";
                    btnLicLogs.Click += delegate
                    {
                        AbrirTelaCompletaLogs("License Server", _licenseLocalFolder, _licensePid, "license");
                    };
                    toolsRow.Children.Add(btnLicLogs);

                    Button btnLicExp = UiTheme.CreateActionButton(UiTheme.CreateOpenExplorerIcon(UiTheme.TextSecondary, 13), UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnLicExp.Width = 34; btnLicExp.Height = 28; btnLicExp.Padding = new Thickness(0);
                    btnLicExp.ToolTip = "Abrir pasta do License Server";
                    btnLicExp.Click += delegate { AbrirNoExplorer(_licenseLocalFolder); };
                    toolsRow.Children.Add(btnLicExp);

                    rightCol.Children.Add(toolsRow);
                }
            }

            Grid.SetColumn(rightCol, 1);
            cardGrid.Children.Add(rightCol);

            mainCard.Child = cardGrid;
            Grid.SetRow(mainCard, 0);
            _licenseContentPanel.Children.Add(mainCard);

            // Divisao 50% / 50%: Esquerda = Ambientes e DBAccess usando License | Direita = SpecialKey
            string filter = (_licenseFilterText ?? "").Trim().ToLowerInvariant();

            Grid splitGrid = new Grid();
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            splitGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border leftPane = ConstruirPainelAmbientesLicense(filter);
            Grid.SetColumn(leftPane, 0);
            splitGrid.Children.Add(leftPane);

            Border rightPane = ConstruirPainelSpecialKeysLicense(filter);
            Grid.SetColumn(rightPane, 2);
            splitGrid.Children.Add(rightPane);

            Grid.SetRow(splitGrid, 1);
            _licenseContentPanel.Children.Add(splitGrid);
        }

        private Border ConstruirPainelAmbientesLicense(string filter)
        {
            Border pane = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12)
            };

            Grid paneGrid = new Grid();
            paneGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            paneGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel listPanel = new StackPanel();
            int consumidoresAtivos = 0;

            // 1. Validacao explicita do dbaccess.ini (verifica [LICENSECLIENT] e [General] > LicenseServer ativos)
            string dbHost, dbPort, dbSec, dbIniPath;
            bool dbUsaLicense = LerLicenseDoDbAccessIni(out dbHost, out dbPort, out dbSec, out dbIniPath);

            if (dbUsaLicense)
            {
                consumidoresAtivos++;
                string ep = string.Format("{0}:{1}", dbHost, string.IsNullOrEmpty(dbPort) ? "5555" : dbPort);
                string labelDb = string.Format("DBAccess  •  dbaccess.ini {0}", dbSec);
                if (string.IsNullOrEmpty(filter) ||
                    "dbaccess".Contains(filter) ||
                    "dbaccess.ini".Contains(filter) ||
                    ep.ToLowerInvariant().Contains(filter) ||
                    (dbIniPath ?? "").ToLowerInvariant().Contains(filter))
                {
                    listPanel.Children.Add(CriarLinhaConsumidorLicense(labelDb, ep, dbIniPath ?? "", true));
                }
            }
            else if (!string.IsNullOrEmpty(dbIniPath))
            {
                if (string.IsNullOrEmpty(filter) ||
                    "dbaccess".Contains(filter) ||
                    "dbaccess.ini".Contains(filter))
                {
                    listPanel.Children.Add(CriarLinhaConsumidorLicense(
                        "DBAccess  •  dbaccess.ini",
                        "Não utiliza LicenseServer",
                        dbIniPath,
                        false));
                }
            }

            // 2. Todos os AppServers nao ocultos que configuram [LICENSECLIENT]
            if (_ambientes != null)
            {
                IEnumerable<AmbienteInfo> envs = _ambientes
                    .Where(a => a != null &&
                                !_hiddenDirs.Contains(a.AppDir) &&
                                (!_ignoreOldFolders || string.IsNullOrEmpty(a.AppDir) || a.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) < 0))
                    .OrderBy(a => a.NomeIni, StringComparer.OrdinalIgnoreCase);

                foreach (AmbienteInfo amb in envs)
                {
                    string h = null, p = null;
                    Dictionary<string, string> sec;
                    if (amb.IniSectionsMap != null && amb.IniSectionsMap.TryGetValue("LICENSECLIENT", out sec))
                    {
                        sec.TryGetValue("Server", out h);
                        sec.TryGetValue("Port", out p);
                    }
                    if (!string.IsNullOrWhiteSpace(h) || !string.IsNullOrWhiteSpace(p))
                    {
                        consumidoresAtivos++;
                        string ep = string.Format("{0}:{1}", string.IsNullOrWhiteSpace(h) ? "127.0.0.1" : h.Trim(), string.IsNullOrWhiteSpace(p) ? "5555" : p.Trim());
                        string aPath = amb.AppDir ?? "";
                        if (string.IsNullOrEmpty(filter) ||
                            (amb.NomeIni ?? "").ToLowerInvariant().Contains(filter) ||
                            ep.ToLowerInvariant().Contains(filter) ||
                            aPath.ToLowerInvariant().Contains(filter))
                        {
                            listPanel.Children.Add(CriarLinhaConsumidorLicense(amb.NomeIni, ep, aPath, true));
                        }
                    }
                }
            }

            if (listPanel.Children.Count == 0)
            {
                listPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhum ambiente ou dbaccess.ini usando License Server encontrado para o filtro atual.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 10, 4, 0)
                });
            }

            DockPanel headDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            Border countPill = new Border
            {
                Background = UiTheme.TagBg,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            countPill.Child = new TextBlock
            {
                Text = string.Format("{0} {1}", consumidoresAtivos, consumidoresAtivos == 1 ? "conectado" : "conectados"),
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold
            };
            DockPanel.SetDock(countPill, Dock.Right);
            headDock.Children.Add(countPill);

            headDock.Children.Add(new TextBlock
            {
                Text = "Ambientes e DBAccess usando License Server",
                Foreground = UiTheme.TextPrimary,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            Grid.SetRow(headDock, 0);
            paneGrid.Children.Add(headDock);

            ScrollViewer svLeft = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            svLeft.Content = listPanel;
            Grid.SetRow(svLeft, 1);
            paneGrid.Children.Add(svLeft);

            pane.Child = paneGrid;
            return pane;
        }

        private Border ConstruirPainelSpecialKeysLicense(string filter)
        {
            Border pane = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12)
            };

            Grid paneGrid = new Grid();
            paneGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            paneGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            List<AmbienteInfo> visiveis = _ambientes != null
                ? _ambientes
                    .Where(a => a != null &&
                                !_hiddenDirs.Contains(a.AppDir) &&
                                (!_ignoreOldFolders || string.IsNullOrEmpty(a.AppDir) || a.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) < 0))
                    .ToList()
                : new List<AmbienteInfo>();

            Dictionary<string, int> keyCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> todasKeysEmUso = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AmbienteInfo a in visiveis)
            {
                string sk = (a.SpecialKey ?? "").Trim();
                if (!string.IsNullOrEmpty(sk))
                {
                    todasKeysEmUso.Add(sk);
                    int c;
                    keyCounts.TryGetValue(sk, out c);
                    keyCounts[sk] = c + 1;
                }
            }

            int dupEnvsCount = visiveis.Count(a =>
            {
                string sk = (a.SpecialKey ?? "").Trim();
                int c;
                return !string.IsNullOrEmpty(sk) && keyCounts.TryGetValue(sk, out c) && c > 1;
            });

            DockPanel headerDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            Border badgeSummary = new Border
            {
                Background = dupEnvsCount > 0 ? UiTheme.BrushFromHex("#450A0A") : UiTheme.BrushFromHex("#052E16"),
                BorderBrush = dupEnvsCount > 0 ? UiTheme.AccentRed : UiTheme.AccentGreen,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock badgeTxt = new TextBlock
            {
                Text = dupEnvsCount > 0
                    ? string.Format("⚠ {0} {1}", dupEnvsCount, dupEnvsCount == 1 ? "duplicada" : "duplicadas")
                    : "✓ Todas únicas",
                Foreground = dupEnvsCount > 0 ? UiTheme.AccentRed : UiTheme.AccentGreen,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold
            };
            badgeSummary.Child = badgeTxt;
            DockPanel.SetDock(badgeSummary, Dock.Right);
            headerDock.Children.Add(badgeSummary);

            TextBlock lblSec = new TextBlock
            {
                Text = string.Format("SpecialKey ({0})", visiveis.Count),
                Foreground = UiTheme.TextPrimary,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            headerDock.Children.Add(lblSec);

            Grid.SetRow(headerDock, 0);
            paneGrid.Children.Add(headerDock);

            StackPanel listPanel = new StackPanel();

            List<AmbienteInfo> ordenados = visiveis
                .OrderBy(a =>
                {
                    string sk = (a.SpecialKey ?? "").Trim();
                    int c;
                    bool isDup = !string.IsNullOrEmpty(sk) && keyCounts.TryGetValue(sk, out c) && c > 1;
                    return isDup ? 0 : (string.IsNullOrEmpty(sk) ? 2 : 1);
                })
                .ThenBy(a => a.SpecialKey ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.NomeIni ?? "", StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (AmbienteInfo amb in ordenados)
            {
                AmbienteInfo capAmb = amb;
                string sk = (capAmb.SpecialKey ?? "").Trim();
                int cnt = 0;
                bool isDup = !string.IsNullOrEmpty(sk) && keyCounts.TryGetValue(sk, out cnt) && cnt > 1;

                if (!string.IsNullOrEmpty(filter))
                {
                    string blob = string.Format("{0} {1} {2} {3}", capAmb.NomeIni ?? "", capAmb.PastaBase ?? "", capAmb.AppDir ?? "", sk).ToLowerInvariant();
                    if (!blob.Contains(filter)) continue;
                }

                Border row = new Border
                {
                    Background = isDup ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#2A1215" : "#FEF2F2") : UiTheme.BgCard,
                    BorderBrush = isDup ? UiTheme.AccentRed : UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                StackPanel rowStack = new StackPanel();

                DockPanel topRow = new DockPanel();
                if (isDup)
                {
                    Button btnFixKey = UiTheme.CreateActionButton("Alterar prefixo", "#D97706", "#F59E0B");
                    btnFixKey.Height = 24;
                    btnFixKey.Padding = new Thickness(9, 0, 9, 0);
                    btnFixKey.FontSize = 10.5;
                    btnFixKey.Margin = new Thickness(8, 0, 0, 0);
                    btnFixKey.ToolTip = "Adicionar algumas letras na frente do SpecialKey para eliminar a duplicidade";
                    btnFixKey.Click += delegate
                    {
                        AbrirModalAlterarPrefixoSpecialKey(capAmb, todasKeysEmUso);
                    };
                    DockPanel.SetDock(btnFixKey, Dock.Right);
                    topRow.Children.Add(btnFixKey);
                }

                string nomeIniClean = (capAmb.NomeIni ?? "").Trim();
                string pastaBaseClean = (capAmb.PastaBase ?? "").Trim();
                string envHeaderText = (!string.IsNullOrEmpty(pastaBaseClean) &&
                    !string.Equals(nomeIniClean, pastaBaseClean, StringComparison.OrdinalIgnoreCase))
                    ? string.Format("{0}  ({1})", nomeIniClean, pastaBaseClean)
                    : (!string.IsNullOrEmpty(nomeIniClean) ? nomeIniClean : pastaBaseClean);

                topRow.Children.Add(new TextBlock
                {
                    Text = envHeaderText,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });
                rowStack.Children.Add(topRow);

                WrapPanel bottomWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                if (isDup)
                {
                    Border dupPill = new Border
                    {
                        Background = UiTheme.BrushFromHex("#7F1D1D"),
                        BorderBrush = UiTheme.AccentRed,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(6, 2, 6, 2),
                        Margin = new Thickness(0, 0, 6, 2),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    dupPill.Child = new TextBlock
                    {
                        Text = string.Format("DUPLICADO ({0}x)", cnt),
                        Foreground = Brushes.White,
                        FontSize = 9,
                        FontWeight = FontWeights.Bold
                    };
                    bottomWrap.Children.Add(dupPill);
                }

                Border keyPill = CreateMetaPill("SpecialKey", string.IsNullOrEmpty(sk) ? "(não definido)" : sk);
                keyPill.Margin = new Thickness(0, 0, 0, 2);
                keyPill.VerticalAlignment = VerticalAlignment.Center;
                if (isDup) keyPill.BorderBrush = UiTheme.AccentRed;
                bottomWrap.Children.Add(keyPill);

                rowStack.Children.Add(bottomWrap);

                row.Child = rowStack;
                listPanel.Children.Add(row);
            }

            if (listPanel.Children.Count == 0)
            {
                listPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhuma base encontrada para o filtro atual.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 12,
                    Margin = new Thickness(4, 10, 4, 0)
                });
            }

            ScrollViewer svRight = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            svRight.Content = listPanel;
            Grid.SetRow(svRight, 1);
            paneGrid.Children.Add(svRight);

            pane.Child = paneGrid;
            return pane;
        }

        private static string SugerirPrefixoUnicoSpecialKey(AmbienteInfo amb, string currentKey, HashSet<string> usedKeys)
        {
            List<string> candidates = new List<string>();

            // Tenta 2-3 letras derivadas do nome do ambiente ou pasta
            string src = !string.IsNullOrWhiteSpace(amb.NomeIni) ? amb.NomeIni : (amb.PastaBase ?? "");
            string lettersOnly = "";
            foreach (char ch in src)
            {
                if (char.IsLetter(ch)) lettersOnly += char.ToUpperInvariant(ch);
            }
            if (lettersOnly.Length >= 2)
                candidates.Add(lettersOnly.Substring(0, Math.Min(3, lettersOnly.Length)) + "_");

            string[] shortPrefixes = new string[] { "A_", "B_", "C_", "D_", "E_", "F_", "G_", "H_", "AA_", "AB_", "AC_", "AD_", "X1_", "X2_", "X3_" };
            foreach (string sp in shortPrefixes) candidates.Add(sp);

            foreach (string pref in candidates)
            {
                string test = pref + currentKey;
                if (usedKeys == null || !usedKeys.Contains(test))
                    return pref;
            }
            return "NEW_";
        }

        private void AbrirModalAlterarPrefixoSpecialKey(AmbienteInfo amb, HashSet<string> usedKeys)
        {
            if (amb == null || string.IsNullOrEmpty(amb.IniPath) || !File.Exists(amb.IniPath)) return;

            string currentKey = (amb.SpecialKey ?? "").Trim();
            string suggestedPrefix = SugerirPrefixoUnicoSpecialKey(amb, currentKey, usedKeys);

            Window dlg = new Window();
            dlg.Title = "Alterar SpecialKey — " + amb.NomeIni;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 500;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.FontFamily = new FontFamily("Segoe UI");

            StackPanel body = new StackPanel { Margin = new Thickness(20) };

            body.Children.Add(new TextBlock
            {
                Text = string.Format("Base: {0} ({1})", amb.NomeIni, amb.PastaBase),
                Foreground = UiTheme.TextPrimary,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            });

            body.Children.Add(new TextBlock
            {
                Text = "Informe algumas letras para colocar na frente do SpecialKey atual e torná-lo único no License Server:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            body.Children.Add(new TextBlock { Text = "SpecialKey atual:", Foreground = UiTheme.TextMuted, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
            Border curBox = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            curBox.Child = new TextBlock { Text = currentKey, Foreground = UiTheme.TextSecondary, FontSize = 12.5, FontFamily = new FontFamily("Consolas") };
            body.Children.Add(curBox);

            body.Children.Add(new TextBlock { Text = "Letras na frente (prefixo):", Foreground = UiTheme.TextPrimary, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            TextBox txtPrefix = new TextBox
            {
                Text = suggestedPrefix,
                MaxLength = 12,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13,
                FontFamily = new FontFamily("Consolas"),
                Margin = new Thickness(0, 0, 0, 12)
            };
            body.Children.Add(txtPrefix);

            Border previewBox = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.AccentGreen,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 16)
            };
            DockPanel prevDock = new DockPanel();
            TextBlock lblPrevStatus = new TextBlock { FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(lblPrevStatus, Dock.Right);
            prevDock.Children.Add(lblPrevStatus);

            StackPanel prevLeft = new StackPanel();
            prevLeft.Children.Add(new TextBlock { Text = "Novo SpecialKey:", Foreground = UiTheme.TextMuted, FontSize = 10.5 });
            TextBlock lblPreviewVal = new TextBlock { Foreground = UiTheme.TextPrimary, FontSize = 13.5, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Consolas") };
            prevLeft.Children.Add(lblPreviewVal);
            prevDock.Children.Add(prevLeft);
            previewBox.Child = prevDock;
            body.Children.Add(previewBox);

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnApply = UiTheme.CreateActionButton("Aplicar alteração", "#059669", "#10B981");

            Action updatePreview = delegate
            {
                string pref = (txtPrefix.Text ?? "").Trim();
                string nextVal = pref + currentKey;
                lblPreviewVal.Text = nextVal;

                bool collision = string.IsNullOrEmpty(pref) || (usedKeys != null && usedKeys.Contains(nextVal));
                if (string.IsNullOrEmpty(pref))
                {
                    previewBox.BorderBrush = UiTheme.AccentAmber;
                    lblPrevStatus.Text = "Informe o prefixo";
                    lblPrevStatus.Foreground = UiTheme.AccentAmber;
                    btnApply.IsEnabled = false;
                }
                else if (collision)
                {
                    previewBox.BorderBrush = UiTheme.AccentRed;
                    lblPrevStatus.Text = "⚠ Já existe em outra base";
                    lblPrevStatus.Foreground = UiTheme.AccentRed;
                    btnApply.IsEnabled = false;
                }
                else
                {
                    previewBox.BorderBrush = UiTheme.AccentGreen;
                    lblPrevStatus.Text = "✓ Único";
                    lblPrevStatus.Foreground = UiTheme.AccentGreen;
                    btnApply.IsEnabled = true;
                }
            };

            txtPrefix.TextChanged += delegate { updatePreview(); };
            updatePreview();

            btnApply.Click += delegate
            {
                string pref = (txtPrefix.Text ?? "").Trim();
                string newKey = pref + currentKey;
                if (string.IsNullOrEmpty(pref)) return;

                try
                {
                    SalvarSnapshotIni(amb);
                    List<IniSection> sections = ParseIniFile(amb.IniPath);

                    IniSection targetSec = sections.FirstOrDefault(sc =>
                        !sc.IsCommented && sc.Entries.Any(e => !e.IsPureComment && !e.IsCommented && string.Equals((e.Key ?? "").Trim(), "SpecialKey", StringComparison.OrdinalIgnoreCase)));
                    if (targetSec == null)
                        targetSec = sections.FirstOrDefault(sc => !sc.IsCommented && string.Equals(sc.Name, amb.NomeIni, StringComparison.OrdinalIgnoreCase));
                    if (targetSec == null && sections.Count > 0)
                        targetSec = sections[0];

                    if (targetSec == null)
                    {
                        StyledDialog.Info(dlg, "Erro", "Não foi possível localizar a seção no appserver.ini.");
                        return;
                    }

                    AtualizarOuAdicionarChave(targetSec, "SpecialKey", newKey);
                    SalvarArquivoIni(amb.IniPath, sections);

                    AtualizarDadosIniAmbiente(amb);
                    if (amb.State == EnvRunState.Active)
                        MarcarNecessitaReinicio(amb);

                    RecalcularAlertas();
                    RenderizarCards();
                    RenderizarConteudoLicense();

                    dlg.Close();
                    RegistrarUsoFuncionalidade("alterou SpecialKey duplicada"); NotificarWindows("SpecialKey Atualizada", string.Format("{0}: {1} -> {2}", amb.NomeIni, currentKey, newKey));
                    StyledDialog.Info(this, "SpecialKey Atualizada",
                        string.Format("SpecialKey de '{0}' alterada com sucesso!", amb.NomeIni),
                        string.Format("Anterior: {0}\nNova: {1}\n\nUm snapshot automático do appserver.ini foi salvo antes da alteração.", currentKey, newKey));
                }
                catch (Exception ex)
                {
                    StyledDialog.Info(dlg, "Erro ao Salvar appserver.ini", ex.Message);
                }
            };

            footer.Children.Add(btnCancel);
            footer.Children.Add(btnApply);
            body.Children.Add(footer);

            dlg.Loaded += delegate
            {
                txtPrefix.Focus();
                txtPrefix.SelectAll();
            };

            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body, UiTheme.CreateKeyIcon(UiTheme.AccentLightBlue, 15));
            dlg.ShowDialog();
        }

        private Border CriarLinhaConsumidorLicense(string nome, string endpoint, string path, bool ativo)
        {
            Border b = new Border();
            b.Background = UiTheme.BgCard;
            b.BorderBrush = ativo ? UiTheme.BorderSubtle : UiTheme.BrushFromHex(UiTheme.IsDark ? "#334155" : "#CBD5E1");
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(12, 9, 12, 9);
            b.Margin = new Thickness(0, 0, 0, 6);
            if (!ativo) b.Opacity = 0.78;

            DockPanel dp = new DockPanel();
            TextBlock right = new TextBlock();
            right.Text = endpoint;
            right.Foreground = ativo ? UiTheme.AccentLightBlue : UiTheme.TextMuted;
            right.FontSize = 11.5;
            right.FontWeight = ativo ? FontWeights.SemiBold : FontWeights.Normal;
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(right, Dock.Right);
            dp.Children.Add(right);

            StackPanel left = new StackPanel();
            TextBlock t1 = new TextBlock { Text = nome, Foreground = UiTheme.TextPrimary, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            TextBlock t2 = new TextBlock { Text = path, Foreground = UiTheme.TextMuted, FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis };
            left.Children.Add(t1);
            left.Children.Add(t2);
            dp.Children.Add(left);

            b.Child = dp;
            return b;
        }

        private void IniciarOuPararLicenseAsync(bool start)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!string.IsNullOrEmpty(_licenseServiceName))
                    {
                        using (ServiceController sc = new ServiceController(_licenseServiceName))
                        {
                            if (start && sc.Status != ServiceControllerStatus.Running)
                            {
                                sc.Start();
                                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(8));
                            }
                            else if (!start && sc.Status != ServiceControllerStatus.Stopped)
                            {
                                sc.Stop();
                                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8));
                            }
                        }
                    }
                    else if (start)
                    {
                        string exe = LocalizarExecutavelLicense();
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(exe);
                            psi.Arguments = "-console";
                            psi.WorkingDirectory = Path.GetDirectoryName(exe);
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                    }
                    else if (!start && _licensePid > 0)
                    {
                        EncerrarPidComForca(_licensePid);
                    }
                    Thread.Sleep(1000);
                    TestarStatusLicenseSync();
                    NotificarWindows(
                        start ? "License Server Iniciado" : "License Server Parado",
                        start ? "Comando de inicialização enviado ao License Server." : "License Server encerrado.");
                }
                catch { }
                finally
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_currentTab == HubActiveTab.License && _licenseContentPanel != null)
                            RenderizarConteudoLicense();
                    }));
                }
            });
        }
    }
}
