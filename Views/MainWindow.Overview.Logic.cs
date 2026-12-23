using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private DispatcherTimer _overviewTimer;
        private string _selectedOverviewServiceId = "";
        private string _selectedOverviewLogPath = "";
        private string _selectedOverviewServiceName = "";
        private string _selectedOverviewHint = "appserver";
        private int _selectedOverviewPid = 0;
        private string _selectedOverviewActiveLogFile = "";
        private bool _overviewAutoScroll = true;
        private string _cachedOverviewLogContent = "";
        private long _overviewLastFileLength = 0;
        private DateTime _overviewLastFileWriteTime = DateTime.MinValue;
        private string _overviewFilterText = "";

        private StackPanel _overviewCardsStack;
        private TextBlock _overviewLogTitle;
        private TextBlock _overviewLogPathText;
        private Border _overviewLogTabsHost;
        private string _overviewLastTabsSignature = "";
        private TextBox _overviewLogConsole;
        private TextBox _overviewSearchBox;
        private Button _overviewAutoScrollBtn;
        private System.Windows.Shapes.Path _overviewTotalCpuArc;
        private TextBlock _overviewTotalCpuCenterText;
        private System.Windows.Shapes.Path _overviewTotalRamArc;
        private TextBlock _overviewTotalRamCenterText;
        private TextBlock _overviewTotalCpuSummaryText;
        private TextBlock _overviewTotalRamSummaryText;
        private TextBlock _overviewTotalCpuDetailsText;
        private TextBlock _overviewTotalRamDetailsText;
        private ColumnDefinition _overviewTotalCpuColFill;
        private ColumnDefinition _overviewTotalCpuColEmpty;
        private ColumnDefinition _overviewTotalRamColFill;
        private ColumnDefinition _overviewTotalRamColEmpty;
        private TextBlock _overviewSummaryAppText;
        private TextBlock _overviewSummaryDbText;
        private TextBlock _overviewSummarySvText;

        private readonly Dictionary<string, Border> _overviewCardBorders = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _overviewPidTexts = new Dictionary<string, TextBlock>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _overviewCpuTexts = new Dictionary<string, TextBlock>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBlock> _overviewRamTexts = new Dictionary<string, TextBlock>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Border> _overviewCpuBars = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Border> _overviewRamBars = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);

        private int _overviewTickCounter = 0;
        private bool _overviewLivePolling = false;

        private void IniciarOverviewTimer()
        {
            PararOverviewTimer();
            _overviewTimer = new DispatcherTimer();
            _overviewTimer.Interval = TimeSpan.FromMilliseconds(1800);
            _overviewTimer.Tick += delegate
            {
                _overviewTickCounter++;
                AtualizarConsumosOverviewLiveAsync();
                CarregarLogOverviewAsync(false);
                if (_overviewTickCounter % 3 == 0)
                    AtualizarSetorErrosAvisosOverviewAsync();
            };
            _overviewTimer.Start();
        }

        private void AtualizarConsumosOverviewLiveAsync()
        {
            if (_overviewLivePolling) return;
            _overviewLivePolling = true;

            List<AmbienteInfo> ambSnap = _ambientes != null ? _ambientes.ToList() : new List<AmbienteInfo>();
            DbAccessConfig dbSnap = _dbAccessConfig;
            int svPidSnap = _smartViewPid;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (dbSnap != null && dbSnap.IsRunning && dbSnap.ProcessId > 0)
                    {
                        TimeSpan lastCpu = dbSnap.LastCpuTime;
                        DateTime lastSample = dbSnap.LastCpuSampleTime;
                        double dbCpu;
                        long dbRam;
                        NativeWin32.GetProcessCpuAndRam(dbSnap.ProcessId, ref lastCpu, ref lastSample, out dbCpu, out dbRam);
                        dbSnap.CpuPercent = dbCpu;
                        dbSnap.RamMb = dbRam;
                        dbSnap.LastCpuTime = lastCpu;
                        dbSnap.LastCpuSampleTime = lastSample;
                    }

                    foreach (AmbienteInfo amb in ambSnap)
                    {
                        if (amb.State == EnvRunState.Active && amb.Pid > 0)
                        {
                            TimeSpan ambCpu = amb.LastCpuTime;
                            DateTime ambSample = amb.LastCpuSampleTime;
                            double aCpu;
                            long aRam;
                            NativeWin32.GetProcessCpuAndRam(amb.Pid, ref ambCpu, ref ambSample, out aCpu, out aRam);
                            amb.CpuPercent = aCpu;
                            amb.RamMb = aRam;
                            amb.LastCpuTime = ambCpu;
                            amb.LastCpuSampleTime = ambSample;
                        }
                    }

                    if (svPidSnap > 0)
                    {
                        double svCpu;
                        long svRam;
                        NativeWin32.GetProcessCpuAndRam(svPidSnap, ref _smartViewLastCpuTime, ref _smartViewLastCpuSampleTime, out svCpu, out svRam);
                        _smartViewCpuPercent = svCpu;
                        _smartViewRamMb = svRam;
                    }
                }
                catch { }
                finally
                {
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                    {
                        try
                        {
                            AplicarConsumosOverviewNaUi();
                        }
                        finally
                        {
                            _overviewLivePolling = false;
                        }
                    }));
                }
            });
        }

        private void AplicarConsumosOverviewNaUi()
        {
            List<OverviewServiceItem> ativos = ObterServicosAtivos();
            VerificarPicosRecursosEParadasParaHistorico(ativos);

            if (ativos.Count != _overviewCardBorders.Count ||
                ativos.Any(a => !_overviewCardBorders.ContainsKey(a.Id)) ||
                _overviewCardBorders.Keys.Any(k => !ativos.Any(a => string.Equals(a.Id, k, StringComparison.OrdinalIgnoreCase))))
            {
                AtualizarListaOverview();
                return;
            }

            double sumCpu = 0;
            long sumRam = 0;

            foreach (OverviewServiceItem item in ativos)
            {
                sumCpu += item.CpuPercent;
                sumRam += item.RamMb;

                TextBlock pidTxt;
                if (_overviewPidTexts.TryGetValue(item.Id, out pidTxt))
                    pidTxt.Text = string.Format("PID: {0}", item.Pid > 0 ? item.Pid.ToString() : "-");

                TextBlock cpuTxt;
                if (_overviewCpuTexts.TryGetValue(item.Id, out cpuTxt))
                    cpuTxt.Text = string.Format("{0:0.0}%", item.CpuPercent);

                Border cpuBar;
                if (_overviewCpuBars.TryGetValue(item.Id, out cpuBar))
                {
                    FrameworkElement cpuParent = cpuBar.Parent as FrameworkElement;
                    double maxCpuW = (cpuParent != null && cpuParent.ActualWidth > 4) ? cpuParent.ActualWidth : 100.0;
                    cpuBar.Width = Math.Max(2, Math.Min(maxCpuW, (item.CpuPercent / 100.0) * maxCpuW));
                }

                TextBlock ramTxt;
                if (_overviewRamTexts.TryGetValue(item.Id, out ramTxt))
                    ramTxt.Text = string.Format("{0} MB", item.RamMb);

                Border ramBar;
                if (_overviewRamBars.TryGetValue(item.Id, out ramBar))
                {
                    FrameworkElement ramParent = ramBar.Parent as FrameworkElement;
                    double maxRamW = (ramParent != null && ramParent.ActualWidth > 4) ? ramParent.ActualWidth : 100.0;
                    ramBar.Width = Math.Max(2, Math.Min(maxRamW, (item.RamMb / 2048.0) * maxRamW));
                }
            }

            AtualizarBordasSelecaoOverview();
            AtualizarGraficosTotais(ativos, sumCpu, sumRam);
        }

        private void PararOverviewTimer()
        {
            if (_overviewTimer != null)
            {
                _overviewTimer.Stop();
                _overviewTimer = null;
            }
        }

        private void AtualizarListaOverview()
        {
            if (_overviewCardsStack == null) return;
            _overviewCardsStack.Children.Clear();
            _overviewCardBorders.Clear();
            _overviewPidTexts.Clear();
            _overviewCpuTexts.Clear();
            _overviewRamTexts.Clear();
            _overviewCpuBars.Clear();
            _overviewRamBars.Clear();

            List<OverviewServiceItem> ativos = ObterServicosAtivos();

            if (ativos.Count == 0)
            {
                _selectedOverviewServiceId = "";
                _selectedOverviewActiveLogFile = "";
                _overviewLastFileLength = 0;
                _overviewLastFileWriteTime = DateTime.MinValue;
                _overviewLastTabsSignature = "";
                if (_overviewLogTabsHost != null) { _overviewLogTabsHost.Child = null; _overviewLogTabsHost.Visibility = Visibility.Collapsed; }
                if (_overviewLogTitle != null) _overviewLogTitle.Text = "Nenhum Serviço Ativo";
                if (_overviewLogPathText != null) { _overviewLogPathText.Text = "Inicie um ambiente ou DBAccess para visualizar consumo e logs em tempo real"; _overviewLogPathText.ToolTip = null; }
                if (_overviewLogConsole != null) _overviewLogConsole.Text = "Aguardando serviços ativos em execução...";

                Border emptyCard = new Border();
                emptyCard.Background = UiTheme.BgCard;
                emptyCard.BorderBrush = UiTheme.BorderSubtle;
                emptyCard.BorderThickness = new Thickness(1);
                emptyCard.CornerRadius = new CornerRadius(10);
                emptyCard.Padding = new Thickness(18);
                emptyCard.Margin = new Thickness(0, 0, 0, 10);

                StackPanel sp = new StackPanel();
                TextBlock txtEmptyTitle = new TextBlock();
                txtEmptyTitle.Text = "Nenhum serviço em execução";
                txtEmptyTitle.FontSize = 14;
                txtEmptyTitle.FontWeight = FontWeights.Bold;
                txtEmptyTitle.Foreground = UiTheme.TextSecondary;
                sp.Children.Add(txtEmptyTitle);

                TextBlock txtEmptyDesc = new TextBlock();
                txtEmptyDesc.Text = "Quando um ambiente do Protheus (AppServer), DBAccess ou SmartView estiver ligado, seu consumo de CPU/RAM e log aparecerão aqui automaticamente.";
                txtEmptyDesc.FontSize = 12;
                txtEmptyDesc.Foreground = UiTheme.TextMuted;
                txtEmptyDesc.TextWrapping = TextWrapping.Wrap;
                txtEmptyDesc.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(txtEmptyDesc);

                emptyCard.Child = sp;
                _overviewCardsStack.Children.Add(emptyCard);

                AtualizarGraficosTotais(ativos, 0, 0);
                return;
            }

            if (string.IsNullOrEmpty(_selectedOverviewServiceId) || !ativos.Any(a => string.Equals(a.Id, _selectedOverviewServiceId, StringComparison.OrdinalIgnoreCase)))
            {
                OverviewServiceItem first = ativos[0];
                _selectedOverviewServiceId = first.Id;
                _selectedOverviewServiceName = first.Name;
                _selectedOverviewLogPath = first.FolderPath;
                _selectedOverviewPid = first.Pid;
                _selectedOverviewHint = first.TypeHint;
            }

            double sumCpu = 0;
            long sumRam = 0;

            foreach (OverviewServiceItem item in ativos)
            {
                sumCpu += item.CpuPercent;
                sumRam += item.RamMb;
                Border card = CriarCardServicoOverview(item);
                _overviewCardsStack.Children.Add(card);
            }

            AtualizarBordasSelecaoOverview();
            AtualizarBordasSelecaoOverview();
            AtualizarGraficosTotais(ativos, sumCpu, sumRam);
        }

        private void AtualizarBordasSelecaoOverview()
        {
            foreach (KeyValuePair<string, Border> kvp in _overviewCardBorders)
            {
                bool isSelected = string.Equals(kvp.Key, _selectedOverviewServiceId, StringComparison.OrdinalIgnoreCase);
                bool hasCrash = _ambientes != null && _ambientes.Any(a => string.Equals("appserver_" + a.NomeIni, kvp.Key, StringComparison.OrdinalIgnoreCase) && a.ThreadErrorCount > 0);
                kvp.Value.BorderBrush = hasCrash ? UiTheme.AccentRed : (isSelected ? UiTheme.AccentLightBlue : UiTheme.BorderSubtle);
                kvp.Value.BorderThickness = isSelected ? new Thickness(2) : new Thickness(1);
                bool hasCrashBg = _ambientes != null && _ambientes.Any(a => string.Equals("appserver_" + a.NomeIni, kvp.Key, StringComparison.OrdinalIgnoreCase) && a.ThreadErrorCount > 0);
                kvp.Value.Background = hasCrashBg ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#2A1215" : "#FEF2F2") : (isSelected ? UiTheme.BrushFromHex("#111827") : UiTheme.BgCard);
            }
        }

        private void AtualizarConsumosOverviewLive()
        {
            List<OverviewServiceItem> ativos = ObterServicosAtivos();

            // Se o conjunto de serviços mudou (ex: DBAccess ligou ou desligou), recria os cards
            if (ativos.Count != _overviewCardBorders.Count ||
                ativos.Any(a => !_overviewCardBorders.ContainsKey(a.Id)) ||
                _overviewCardBorders.Keys.Any(k => !ativos.Any(a => string.Equals(a.Id, k, StringComparison.OrdinalIgnoreCase))))
            {
                AtualizarListaOverview();
                return;
            }

            // Atualiza CPU e RAM ao vivo do DBAccess se estiver em execução
            if (_dbAccessConfig != null && _dbAccessConfig.IsRunning && _dbAccessConfig.ProcessId > 0)
            {
                TimeSpan lastCpu = _dbAccessConfig.LastCpuTime;
                DateTime lastSample = _dbAccessConfig.LastCpuSampleTime;
                double dbCpu;
                long dbRam;
                NativeWin32.GetProcessCpuAndRam(_dbAccessConfig.ProcessId, ref lastCpu, ref lastSample, out dbCpu, out dbRam);
                _dbAccessConfig.CpuPercent = dbCpu;
                _dbAccessConfig.RamMb = dbRam;
                _dbAccessConfig.LastCpuTime = lastCpu;
                _dbAccessConfig.LastCpuSampleTime = lastSample;
            }

            // Atualiza CPU e RAM ao vivo dos AppServers em execução
            if (_ambientes != null)
            {
                foreach (AmbienteInfo amb in _ambientes)
                {
                    if (amb.State == EnvRunState.Active && amb.Pid > 0)
                    {
                        TimeSpan ambCpu = amb.LastCpuTime;
                        DateTime ambSample = amb.LastCpuSampleTime;
                        double aCpu;
                        long aRam;
                        NativeWin32.GetProcessCpuAndRam(amb.Pid, ref ambCpu, ref ambSample, out aCpu, out aRam);
                        amb.CpuPercent = aCpu;
                        amb.RamMb = aRam;
                        amb.LastCpuTime = ambCpu;
                        amb.LastCpuSampleTime = ambSample;
                    }
                }
            }

            // Atualiza CPU e RAM ao vivo do SmartView se estiver em execução
            if (_smartViewPid > 0)
            {
                double svCpu;
                long svRam;
                NativeWin32.GetProcessCpuAndRam(_smartViewPid, ref _smartViewLastCpuTime, ref _smartViewLastCpuSampleTime, out svCpu, out svRam);
                _smartViewCpuPercent = svCpu;
                _smartViewRamMb = svRam;
            }

            ativos = ObterServicosAtivos();
            double sumCpu = 0;
            long sumRam = 0;

            foreach (OverviewServiceItem item in ativos)
            {
                sumCpu += item.CpuPercent;
                sumRam += item.RamMb;

                TextBlock pidTxt;
                if (_overviewPidTexts.TryGetValue(item.Id, out pidTxt))
                    pidTxt.Text = string.Format("PID: {0}", item.Pid > 0 ? item.Pid.ToString() : "-");

                TextBlock cpuTxt;
                if (_overviewCpuTexts.TryGetValue(item.Id, out cpuTxt))
                    cpuTxt.Text = string.Format("{0:0.0}%", item.CpuPercent);

                Border cpuBar;
                if (_overviewCpuBars.TryGetValue(item.Id, out cpuBar))
                {
                    FrameworkElement cpuParent = cpuBar.Parent as FrameworkElement;
                    double maxCpuW = (cpuParent != null && cpuParent.ActualWidth > 4) ? cpuParent.ActualWidth : 100.0;
                    cpuBar.Width = Math.Max(2, Math.Min(maxCpuW, (item.CpuPercent / 100.0) * maxCpuW));
                }

                TextBlock ramTxt;
                if (_overviewRamTexts.TryGetValue(item.Id, out ramTxt))
                    ramTxt.Text = string.Format("{0} MB", item.RamMb);

                Border ramBar;
                if (_overviewRamBars.TryGetValue(item.Id, out ramBar))
                {
                    FrameworkElement ramParent = ramBar.Parent as FrameworkElement;
                    double maxRamW = (ramParent != null && ramParent.ActualWidth > 4) ? ramParent.ActualWidth : 100.0;
                    ramBar.Width = Math.Max(2, Math.Min(maxRamW, (item.RamMb / 2048.0) * maxRamW));
                }
            }

            AtualizarBordasSelecaoOverview();
            AtualizarGraficosTotais(ativos, sumCpu, sumRam);
        }

        private void AtualizarGraficosTotais(List<OverviewServiceItem> ativos, double totalCpu, long totalRamMb)
        {
            if (_overviewTotalCpuSummaryText != null)
                _overviewTotalCpuSummaryText.Text = string.Format("{0:0.0}%", totalCpu);

            double cpuPct = Math.Max(0.5, Math.Min(100.0, totalCpu));
            if (_overviewTotalCpuColFill != null && _overviewTotalCpuColEmpty != null)
            {
                _overviewTotalCpuColFill.Width = new GridLength(cpuPct, GridUnitType.Star);
                _overviewTotalCpuColEmpty.Width = new GridLength(Math.Max(0.01, 100.0 - cpuPct), GridUnitType.Star);
            }

            AtualizarGraficoCircular(_overviewTotalCpuArc, _overviewTotalCpuCenterText, cpuPct, string.Format("{0:0.0}%", totalCpu), 100);

            int appCount = ativos.Count(a => string.Equals(a.TypeHint, "appserver", StringComparison.OrdinalIgnoreCase));
            int dbCount = ativos.Count(a => string.Equals(a.TypeHint, "dbaccess", StringComparison.OrdinalIgnoreCase));
            int svCount = ativos.Count(a => string.Equals(a.TypeHint, "smartview", StringComparison.OrdinalIgnoreCase));

            if (_overviewTotalCpuDetailsText != null)
            {
                _overviewTotalCpuDetailsText.Text = string.Format("{0} serviço{1} ativo{1} consumindo processamento",
                    ativos.Count, ativos.Count == 1 ? "" : "s");
            }

            double ramGb = totalRamMb / 1024.0;
            string ramStr = totalRamMb >= 1024 ? string.Format("{0:0.0} GB", ramGb) : string.Format("{0} MB", totalRamMb);

            if (_overviewTotalRamSummaryText != null)
                _overviewTotalRamSummaryText.Text = ramStr;

            double maxRamRef = Math.Max(4096.0, totalRamMb > 0 ? (double)totalRamMb : 4096.0);
            double ramPct = Math.Max(0.5, Math.Min(100.0, (totalRamMb / maxRamRef) * 100.0));
            if (_overviewTotalRamColFill != null && _overviewTotalRamColEmpty != null)
            {
                _overviewTotalRamColFill.Width = new GridLength(ramPct, GridUnitType.Star);
                _overviewTotalRamColEmpty.Width = new GridLength(Math.Max(0.01, 100.0 - ramPct), GridUnitType.Star);
            }

            AtualizarGraficoCircular(_overviewTotalRamArc, _overviewTotalRamCenterText, ramPct, ramStr, 100);

            if (_overviewTotalRamDetailsText != null)
            {
                _overviewTotalRamDetailsText.Text = string.Format("{0} alocado{1} entre os serviços em execução",
                    ramStr, totalRamMb == 0 ? "" : "s");
            }

            if (_overviewSummaryAppText != null)
            {
                _overviewSummaryAppText.Text = string.Format("{0} ativo{1}", appCount, appCount == 1 ? "" : "s");
                _overviewSummaryAppText.Foreground = appCount > 0 ? UiTheme.AccentLightBlue : UiTheme.TextSecondary;
            }

            if (_overviewSummaryDbText != null)
            {
                _overviewSummaryDbText.Text = dbCount > 0 ? "Ativo" : "Inativo";
                _overviewSummaryDbText.Foreground = dbCount > 0 ? UiTheme.AccentAmber : UiTheme.TextSecondary;
            }

            if (_overviewSummarySvText != null)
            {
                _overviewSummarySvText.Text = svCount > 0 ? string.Format("{0} porta{1}", svCount, svCount == 1 ? "" : "s") : "Inativo";
                _overviewSummarySvText.Foreground = svCount > 0 ? UiTheme.BrushFromHex("#A855F7") : UiTheme.TextSecondary;
            }
        }

        private void AtualizarGraficoCircular(System.Windows.Shapes.Path path, TextBlock textBlock, double percent, string textValue, double size = 100)
        {
            if (textBlock != null) textBlock.Text = textValue;
            if (path == null) return;

            double p = Math.Max(0.01, Math.Min(99.99, percent));
            double angle = p * 3.6;
            double rad = (angle - 90.0) * (Math.PI / 180.0);
            double cx = size / 2.0;
            double cy = size / 2.0;
            double r = (size - 8) / 2.0;
            double ex = cx + r * Math.Cos(rad);
            double ey = cy + r * Math.Sin(rad);

            PathFigure fig = new PathFigure();
            fig.StartPoint = new Point(cx, cy - r);
            fig.Segments.Add(new ArcSegment(new Point(ex, ey), new Size(r, r), 0, angle > 180.0, SweepDirection.Clockwise, true));
            PathGeometry geom = new PathGeometry();
            geom.Figures.Add(fig);
            path.Data = geom;
        }

        private void CarregarLogOverviewAsync(bool forceReload)
        {
            if (string.IsNullOrEmpty(_selectedOverviewServiceId))
                return;

            string targetFolder = _selectedOverviewLogPath;
            string typeHint = _selectedOverviewHint;
            string serviceName = _selectedOverviewServiceName;

            if (string.Equals(typeHint, "smartview", StringComparison.OrdinalIgnoreCase))
            {
                string resolvedSvDir = ObterDiretorioLogsSmartView();
                if (!string.IsNullOrEmpty(resolvedSvDir) && Directory.Exists(resolvedSvDir))
                {
                    targetFolder = resolvedSvDir;
                    _selectedOverviewLogPath = resolvedSvDir;
                }
            }

            if (string.IsNullOrEmpty(targetFolder))
                return;

            string currentSelectedFile = _selectedOverviewActiveLogFile;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> logs = DescobrirArquivosDeLog(targetFolder, typeHint);
                string activeLog = null;
                if (!string.IsNullOrEmpty(currentSelectedFile) &&
                    logs.Any(l => string.Equals(l, currentSelectedFile, StringComparison.OrdinalIgnoreCase)) &&
                    File.Exists(currentSelectedFile))
                {
                    activeLog = currentSelectedFile;
                }
                else
                {
                    activeLog = logs.FirstOrDefault();
                }

                string tabsSig = string.Join("|", logs.ToArray());

                if (string.IsNullOrEmpty(activeLog) || !File.Exists(activeLog))
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_overviewLogTabsHost != null)
                        {
                            _overviewLogTabsHost.Child = null;
                            _overviewLogTabsHost.Visibility = Visibility.Collapsed;
                        }
                        if (_overviewLogTitle != null) _overviewLogTitle.Text = serviceName + " — Nenhum log encontrado";
                        if (_overviewLogPathText != null) _overviewLogPathText.Text = targetFolder;
                        if (_overviewLogConsole != null && forceReload)
                            _overviewLogConsole.Text = "Nenhum arquivo de log (.log, .txt ou texto) encontrado na pasta do serviço.";
                    }));
                    return;
                }

                long len = 0;
                DateTime lastWrite = DateTime.MinValue;
                try
                {
                    FileInfo fi = new FileInfo(activeLog);
                    len = fi.Length;
                    lastWrite = fi.LastWriteTime;
                }
                catch { }

                bool tabsChanged = !string.Equals(tabsSig, _overviewLastTabsSignature, StringComparison.OrdinalIgnoreCase);

                if (!forceReload && !tabsChanged &&
                    string.Equals(activeLog, _selectedOverviewActiveLogFile, StringComparison.OrdinalIgnoreCase) &&
                    len == _overviewLastFileLength &&
                    lastWrite == _overviewLastFileWriteTime)
                    return;

                _selectedOverviewActiveLogFile = activeLog;
                _overviewLastFileLength = len;
                _overviewLastFileWriteTime = lastWrite;
                string content = LerUltimasLinhasArquivo(activeLog, 1200);

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_overviewLogTabsHost != null)
                    {
                        if (logs.Count > 1)
                        {
                            if (tabsChanged || _overviewLogTabsHost.Child == null)
                            {
                                _overviewLastTabsSignature = tabsSig;
                                SolidColorBrush cardBrush = UiTheme.BgCard as SolidColorBrush;
                                Color fadeCol = cardBrush != null ? cardBrush.Color : Color.FromRgb(17, 24, 39);
                                _overviewLogTabsHost.Child = CriarBarraAbasLogsEstiloNotepad(
                                    logs,
                                    delegate { return _selectedOverviewActiveLogFile; },
                                    delegate(string pickedPath)
                                    {
                                        if (!string.Equals(_selectedOverviewActiveLogFile, pickedPath, StringComparison.OrdinalIgnoreCase))
                                        {
                                            _selectedOverviewActiveLogFile = pickedPath;
                                            _overviewLastFileLength = 0;
                                            _overviewLastFileWriteTime = DateTime.MinValue;
                                            CarregarLogOverviewAsync(true);
                                        }
                                    },
                                    false,
                                    UiTheme.BrushFromHex("#0B0F19"),
                                    fadeCol,
                                    "");
                            }
                            _overviewLogTabsHost.Visibility = Visibility.Visible;
                        }
                        else
                        {
                            _overviewLastTabsSignature = tabsSig;
                            _overviewLogTabsHost.Child = null;
                            _overviewLogTabsHost.Visibility = Visibility.Collapsed;
                        }
                    }

                    _cachedOverviewLogContent = content;
                    if (_overviewLogTitle != null)
                        _overviewLogTitle.Text = string.Format("{0} — {1}", serviceName, Path.GetFileName(activeLog));
                    if (_overviewLogPathText != null)
                    {
                        string formattedPathDate = FormatarCaminhoComDataHoraLog(activeLog, lastWrite);
                        _overviewLogPathText.Text = formattedPathDate;
                        _overviewLogPathText.ToolTip = formattedPathDate;
                    }

                    if (!string.IsNullOrEmpty(_overviewFilterText))
                        FiltrarLinhasLogOverview();
                    else if (_overviewLogConsole != null)
                    {
                        double hOffset = _overviewLogConsole.HorizontalOffset;
                        double vOffset = _overviewLogConsole.VerticalOffset;
                        _overviewLogConsole.Text = content;
                        if (_overviewAutoScroll)
                        {
                            _overviewLogConsole.ScrollToVerticalOffset(_overviewLogConsole.ExtentHeight);
                            if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
                        }
                        else
                        {
                            _overviewLogConsole.ScrollToVerticalOffset(vOffset);
                            if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
                        }
                    }
                }));
            });
        }

        private void FiltrarLinhasLogOverview()
        {
            if (_overviewLogConsole == null) return;
            string raw = _cachedOverviewLogContent ?? "";
            double hOffset = _overviewLogConsole.HorizontalOffset;
            double vOffset = _overviewLogConsole.VerticalOffset;

            if (string.IsNullOrEmpty(_overviewFilterText))
            {
                _overviewLogConsole.Text = raw;
                if (_overviewAutoScroll)
                {
                    _overviewLogConsole.ScrollToVerticalOffset(_overviewLogConsole.ExtentHeight);
                    if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
                }
                else
                {
                    _overviewLogConsole.ScrollToVerticalOffset(vOffset);
                    if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
                }
                return;
            }

            string[] lines = raw.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            List<string> filtered = new List<string>();
            string query = _overviewFilterText.Trim().ToLowerInvariant();
            foreach (string line in lines)
            {
                if (line.ToLowerInvariant().Contains(query))
                    filtered.Add(line);
            }
            _overviewLogConsole.Text = string.Join(Environment.NewLine, filtered.ToArray());
            if (_overviewAutoScroll)
            {
                _overviewLogConsole.ScrollToVerticalOffset(_overviewLogConsole.ExtentHeight);
                if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
            }
            else
            {
                _overviewLogConsole.ScrollToVerticalOffset(vOffset);
                if (hOffset > 0) _overviewLogConsole.ScrollToHorizontalOffset(hOffset);
            }
        }

        private List<OverviewServiceItem> ObterServicosAtivos()
        {
            List<OverviewServiceItem> list = new List<OverviewServiceItem>();

            if (_ambientes != null)
            {
                foreach (AmbienteInfo amb in _ambientes)
                {
                    if (amb.State == EnvRunState.Active && !_hiddenDirs.Contains(amb.AppDir))
                    {
                        OverviewServiceItem item = new OverviewServiceItem();
                        item.Id = "appserver_" + amb.NomeIni;
                        item.Name = amb.NomeIni;
                        item.TypeLabel = "AppServer";
                        item.TypeHint = "appserver";
                        item.Port = !string.IsNullOrEmpty(amb.TcpPort) ? amb.TcpPort : amb.WebAppPort;
                        item.Pid = amb.Pid;
                        item.CpuPercent = amb.CpuPercent;
                        item.RamMb = amb.RamMb;
                        item.FolderPath = amb.AppDir;
                        list.Add(item);
                    }
                }
            }

            if (_dbAccessConfig != null && _dbAccessConfig.IsRunning)
            {
                OverviewServiceItem dbItem = new OverviewServiceItem();
                dbItem.Id = "dbaccess_main";
                dbItem.Name = "DBAccess";
                dbItem.TypeLabel = "DBAccess";
                dbItem.TypeHint = "dbaccess";
                dbItem.Port = (_dbAccessConfig.MonitorPort > 0 ? _dbAccessConfig.MonitorPort : 7890).ToString();
                dbItem.Pid = _dbAccessConfig.ProcessId;
                dbItem.CpuPercent = _dbAccessConfig.CpuPercent;
                dbItem.RamMb = _dbAccessConfig.RamMb;
                dbItem.FolderPath = _dbAccessConfig.FolderPath;
                list.Add(dbItem);
            }

            if (_smartViewPort7017 != null && _smartViewPort7019 != null && (_smartViewPort7017.IsOpen || _smartViewPort7019.IsOpen))
            {
                OverviewServiceItem svItem = new OverviewServiceItem();
                svItem.Id = "smartview_main";
                svItem.Name = "SmartView";
                svItem.TypeLabel = "SmartView";
                svItem.TypeHint = "smartview";
                svItem.Port = "7017 / 7019";
                svItem.Pid = _smartViewPid;
                svItem.CpuPercent = _smartViewCpuPercent;
                svItem.RamMb = _smartViewRamMb;
                svItem.FolderPath = ObterDiretorioLogsSmartView();

                if (_smartViewPid > 0 && svItem.RamMb <= 0)
                {
                    double svCpu;
                    long svRam;
                    NativeWin32.GetProcessCpuAndRam(_smartViewPid, ref _smartViewLastCpuTime, ref _smartViewLastCpuSampleTime, out svCpu, out svRam);
                    _smartViewCpuPercent = svCpu;
                    _smartViewRamMb = svRam;
                    svItem.CpuPercent = svCpu;
                    svItem.RamMb = svRam;
                }

                list.Add(svItem);
            }

            return list;
        }

        private class OverviewServiceItem
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string TypeLabel { get; set; }
            public string TypeHint { get; set; }
            public string Port { get; set; }
            public int Pid { get; set; }
            public double CpuPercent { get; set; }
            public long RamMb { get; set; }
            public string FolderPath { get; set; }
        }
    }
}
