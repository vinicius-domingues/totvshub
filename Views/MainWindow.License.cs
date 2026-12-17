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
            ThreadPool.QueueUserWorkItem(delegate
            {
                TestarStatusLicenseSync();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_currentTab == HubActiveTab.License && _licenseContentPanel != null)
                        RenderizarConteudoLicense();
                }));
            });
        }

        private void ShowLicenseView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.License;

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.License);
            Border topBar = BuildTopWindowBar(titleLeft);
            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            Border toolbar = new Border();
            toolbar.Background = UiTheme.BgHeader;
            toolbar.BorderBrush = UiTheme.BorderSubtle;
            toolbar.BorderThickness = new Thickness(0, 0, 0, 1);
            toolbar.Padding = new Thickness(20, 10, 20, 10);

            DockPanel tbDock = new DockPanel();

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(rightBtns, Dock.Right);

            Button btnPickFolder = UiTheme.CreateActionButton(
                UiTheme.CreateFolderIcon(Brushes.White, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnPickFolder.Content = "Informar Pasta Local";
            btnPickFolder.Padding = new Thickness(12, 6, 12, 6);
            btnPickFolder.Margin = new Thickness(0, 0, 8, 0);
            btnPickFolder.Click += delegate
            {
                string picked = SelecionarPastaModerna("Selecione a pasta local do TOTVS License Server", _licenseLocalFolder);
                if (!string.IsNullOrWhiteSpace(picked) && Directory.Exists(picked))
                {
                    _licenseLocalFolder = NormalizePath(picked);
                    SalvarLicensePathAppData(_licenseLocalFolder);
                    AtualizarEstadoLicenseAsync();
                }
            };
            rightBtns.Children.Add(btnPickFolder);

            Button btnRefresh = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateThinRefreshIcon(UiTheme.AccentLightBlue),
                "Testar conectividade e atualizar status do License Server");
            btnRefresh.Click += delegate { AtualizarEstadoLicenseAsync(); };
            rightBtns.Children.Add(btnRefresh);

            tbDock.Children.Add(rightBtns);

            StackPanel leftInfo = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftInfo.Children.Add(UiTheme.CreateKeyIcon(UiTheme.AccentLightBlue, 16));
            TextBlock tbTitle = new TextBlock();
            tbTitle.Text = "TOTVS License Server";
            tbTitle.Foreground = UiTheme.TextPrimary;
            tbTitle.FontSize = 14;
            tbTitle.FontWeight = FontWeights.Bold;
            tbTitle.Margin = new Thickness(8, 0, 0, 0);
            tbTitle.VerticalAlignment = VerticalAlignment.Center;
            leftInfo.Children.Add(tbTitle);
            tbDock.Children.Add(leftInfo);

            toolbar.Child = tbDock;
            Grid.SetRow(toolbar, 1);
            root.Children.Add(toolbar);

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.Padding = new Thickness(24, 18, 24, 18);

            _licenseContentPanel = new StackPanel();
            _licenseContentPanel.MaxWidth = 980;
            sv.Content = _licenseContentPanel;
            Grid.SetRow(sv, 2);
            root.Children.Add(sv);

            _pageHost.Content = root;
            RegistrarAbaEmCache(HubActiveTab.License, root);

            RenderizarConteudoLicense();
            AtualizarEstadoLicenseAsync();
        }

        private void RenderizarConteudoLicense()
        {
            if (_licenseContentPanel == null) return;
            _licenseContentPanel.Children.Clear();

            // Card Principal do License Server
            Border mainCard = new Border();
            mainCard.Background = UiTheme.BgCard;
            mainCard.BorderBrush = _licensePortOpen ? UiTheme.AccentGreen : UiTheme.BorderSubtle;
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
            lblName.Text = string.Format("License Server  ({0}:{1})", _licenseDetectedHost, _licenseDetectedPort);
            lblName.Foreground = UiTheme.TextPrimary;
            lblName.FontSize = 16;
            lblName.FontWeight = FontWeights.Bold;
            lblName.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(lblName);

            Border modePill = new Border();
            modePill.Background = _licenseIsLocal ? UiTheme.BrushFromHex("#0C4A6E") : UiTheme.BrushFromHex("#3B0764");
            modePill.CornerRadius = new CornerRadius(5);
            modePill.Padding = new Thickness(8, 2, 8, 2);
            modePill.Margin = new Thickness(10, 0, 0, 0);
            modePill.VerticalAlignment = VerticalAlignment.Center;
            TextBlock modeTxt = new TextBlock();
            modeTxt.Text = _licenseIsLocal ? "LOCAL" : "REMOTO (.ini)";
            modeTxt.Foreground = Brushes.White;
            modeTxt.FontSize = 10;
            modeTxt.FontWeight = FontWeights.Bold;
            modePill.Child = modeTxt;
            titleRow.Children.Add(modePill);

            Border statusPill = new Border();
            statusPill.Background = _licensePortOpen ? UiTheme.BrushFromHex("#052E16") : UiTheme.BrushFromHex("#450A0A");
            statusPill.BorderBrush = _licensePortOpen ? UiTheme.AccentGreen : UiTheme.AccentRed;
            statusPill.BorderThickness = new Thickness(1);
            statusPill.CornerRadius = new CornerRadius(5);
            statusPill.Padding = new Thickness(8, 2, 8, 2);
            statusPill.Margin = new Thickness(8, 0, 0, 0);
            statusPill.VerticalAlignment = VerticalAlignment.Center;
            TextBlock statusTxt = new TextBlock();
            statusTxt.Text = _licensePortOpen
                ? string.Format("● Online ({0}ms)", _licenseLatencyMs >= 0 ? _licenseLatencyMs : 0)
                : "○ Inacessível";
            statusTxt.Foreground = _licensePortOpen ? UiTheme.AccentGreen : UiTheme.AccentRed;
            statusTxt.FontSize = 10.5;
            statusTxt.FontWeight = FontWeights.SemiBold;
            statusPill.Child = statusTxt;
            titleRow.Children.Add(statusPill);

            infoStack.Children.Add(titleRow);

            TextBlock lblFolder = new TextBlock();
            lblFolder.Text = !string.IsNullOrEmpty(_licenseLocalFolder)
                ? "Pasta local monitorada: " + _licenseLocalFolder
                : (_licenseIsLocal
                    ? "License Server local detectado — clique em 'Informar Pasta Local' para monitorar versão do binário, logs e controle do serviço."
                    : "License Server configurado em host remoto via dbaccess.ini / appserver.ini (monitoramento de porta TCP ativo).");
            lblFolder.Foreground = UiTheme.TextSecondary;
            lblFolder.FontSize = 12;
            lblFolder.TextWrapping = TextWrapping.Wrap;
            lblFolder.Margin = new Thickness(0, 0, 0, 10);
            infoStack.Children.Add(lblFolder);

            WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal };
            pills.Children.Add(CreateMetaPill("Host", _licenseDetectedHost));
            pills.Children.Add(CreateMetaPill("Porta", _licenseDetectedPort.ToString()));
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

            // Acoes locais (Iniciar/Parar/Logs/Explorer) quando local
            StackPanel actionCol = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            if (_licenseIsLocal)
            {
                StackPanel powerRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 8) };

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

                actionCol.Children.Add(powerRow);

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

                    actionCol.Children.Add(toolsRow);
                }
            }
            Grid.SetColumn(actionCol, 1);
            cardGrid.Children.Add(actionCol);

            mainCard.Child = cardGrid;
            _licenseContentPanel.Children.Add(mainCard);

            // Lista de servicos/ambientes que apontam para License Server
            TextBlock lblClients = new TextBlock();
            lblClients.Text = "Ambientes e Serviços usando License Server";
            lblClients.Foreground = UiTheme.TextPrimary;
            lblClients.FontSize = 13.5;
            lblClients.FontWeight = FontWeights.Bold;
            lblClients.Margin = new Thickness(0, 4, 0, 10);
            _licenseContentPanel.Children.Add(lblClients);

            if (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.LicenseServer))
            {
                _licenseContentPanel.Children.Add(CriarLinhaConsumidorLicense(
                    "DBAccess",
                    _dbAccessConfig.LicenseServer + ":" + _dbAccessConfig.LicensePort,
                    _dbAccessConfig.FolderPath ?? ""));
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
                        _licenseContentPanel.Children.Add(CriarLinhaConsumidorLicense(
                            amb.NomeIni,
                            string.Format("{0}:{1}", h ?? "127.0.0.1", p ?? "5555"),
                            amb.AppDir ?? ""));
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
