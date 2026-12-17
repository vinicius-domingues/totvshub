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
        private StackPanel _licenseContentPanel;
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

        private void DetectarEndpointLicenseDosInis()
        {
            string host = null;
            int port = 5555;

            if (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.LicenseServer))
            {
                host = _dbAccessConfig.LicenseServer.Trim();
                int pDb;
                if (int.TryParse(_dbAccessConfig.LicensePort, out pDb) && pDb > 0)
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

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            sv.Padding = new Thickness(20, 4, 20, 18);

            _licenseContentPanel = new StackPanel();
            _licenseContentPanel.VerticalAlignment = VerticalAlignment.Top;
            sv.Content = _licenseContentPanel;
            Grid.SetRow(sv, 3);
            rootGrid.Children.Add(sv);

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
            searchPlaceholder.Text = "Filtrar host, porta, serviço ou ambientes usando License Server...";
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
            pills.Children.Add(CreateMetaPill("Host", _licenseDetectedHost));
            pills.Children.Add(CreateMetaPill("Porta", _licenseDetectedPort.ToString()));
            if (_licensePortOpen && _licenseLatencyMs >= 0)
                pills.Children.Add(CreateMetaPill("Latência", _licenseLatencyMs + "ms"));
            if (!string.IsNullOrEmpty(_licenseServiceName))
                pills.Children.Add(CreateMetaPill("Serviço", _licenseServiceName));
            if (!string.IsNullOrEmpty(_licenseBinaryVersion))
                pills.Children.Add(CreateMetaPill("Binário", _licenseBinaryVersion));
            if (_licensePid > 0)
            {
                pills.Children.Add(CreateMetaPill("PID", _licensePid.ToString()));
                pills.Children.Add(CreateMetaPill("CPU", string.Format("{0:0.0}%", _licenseCpu)));
                pills.Children.Add(CreateMetaPill("RAM", string.Format("{0} MB", _licenseRamMb)));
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
            _licenseContentPanel.Children.Add(mainCard);

            // Lista de servicos/ambientes que apontam para License Server
            string filter = (_licenseFilterText ?? "").Trim().ToLowerInvariant();

            TextBlock lblClients = new TextBlock();
            lblClients.Text = "Ambientes e Serviços usando License Server";
            lblClients.Foreground = UiTheme.TextPrimary;
            lblClients.FontSize = 13.5;
            lblClients.FontWeight = FontWeights.Bold;
            lblClients.Margin = new Thickness(0, 4, 0, 10);
            _licenseContentPanel.Children.Add(lblClients);

            if (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.LicenseServer))
            {
                string ep = _dbAccessConfig.LicenseServer + ":" + _dbAccessConfig.LicensePort;
                string fPath = _dbAccessConfig.FolderPath ?? "";
                if (string.IsNullOrEmpty(filter) ||
                    "dbaccess".Contains(filter) ||
                    ep.ToLowerInvariant().Contains(filter) ||
                    fPath.ToLowerInvariant().Contains(filter))
                {
                    _licenseContentPanel.Children.Add(CriarLinhaConsumidorLicense("DBAccess", ep, fPath));
                }
            }

            if (_ambientes != null)
            {
                foreach (AmbienteInfo amb in _ambientes.Where(a => !_hiddenDirs.Contains(a.AppDir)).OrderBy(a => a.NomeIni))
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
                        string ep = string.Format("{0}:{1}", h ?? "127.0.0.1", p ?? "5555");
                        string aPath = amb.AppDir ?? "";
                        if (string.IsNullOrEmpty(filter) ||
                            (amb.NomeIni ?? "").ToLowerInvariant().Contains(filter) ||
                            ep.ToLowerInvariant().Contains(filter) ||
                            aPath.ToLowerInvariant().Contains(filter))
                        {
                            _licenseContentPanel.Children.Add(CriarLinhaConsumidorLicense(amb.NomeIni, ep, aPath));
                        }
                    }
                }
            }
        }

        private Border CriarLinhaConsumidorLicense(string nome, string endpoint, string path)
        {
            Border b = new Border();
            b.Background = UiTheme.BgCard;
            b.BorderBrush = UiTheme.BorderSubtle;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(14, 10, 14, 10);
            b.Margin = new Thickness(0, 0, 0, 6);

            DockPanel dp = new DockPanel();
            TextBlock right = new TextBlock();
            right.Text = endpoint;
            right.Foreground = UiTheme.AccentLightBlue;
            right.FontSize = 12;
            right.FontWeight = FontWeights.SemiBold;
            right.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(right, Dock.Right);
            dp.Children.Add(right);

            StackPanel left = new StackPanel();
            TextBlock t1 = new TextBlock { Text = nome, Foreground = UiTheme.TextPrimary, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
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
