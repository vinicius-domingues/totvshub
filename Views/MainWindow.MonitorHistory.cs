using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
        public class MonitorHistoryEntry
        {
            public string Timestamp { get; set; }
            public string Category { get; set; } // "Lock", "Recursos", "Log", "Serviço", "Pastas"
            public string Source { get; set; }
            public string Message { get; set; }
        }

        private class OverviewLogAlertItem
        {
            public string Severity { get; set; } // "ERROR", "WARNING", "TAG"
            public string MatchedTag { get; set; }
            public string ServiceName { get; set; }
            public string FolderPath { get; set; }
            public int Pid { get; set; }
            public string TypeHint { get; set; }
            public string FileName { get; set; }
            public string LineText { get; set; }
            public string TimeLabel { get; set; }
        }

        // Preferencias: botoes nativos ocultos (Item 18), tags de log (Item 20), filtros de nome de log (Item 21)
        private HashSet<string> _hiddenCardButtons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<string> _configuredLogTags = new List<string> { "THREAD ERROR", "ERROR", "WARNING", "DBError", "FATAL" };
        private bool _logAutoIncludeTxtLog = true;
        private List<string> _logIncludeNamePatterns = new List<string>();
        private List<string> _logExcludeNamePatterns = new List<string>();

        // Historico de monitoramento (Item 23)
        private readonly object _monitorHistoryLock = new object();
        private List<MonitorHistoryEntry> _monitorHistory = new List<MonitorHistoryEntry>();
        private StackPanel _overviewHistoryListPanel;
        private TextBlock _overviewHistoryCountText;
        private string _overviewHistoryFilter = "Todos";
        private Dictionary<string, DateTime> _resourceSpikeCooldown = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, DateTime> _logTagEventCooldown = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> _prevRunningStatesForHistory = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        // Setor Erros e Avisos em Monitoramento (Item 14 / atras do 3o terco de logs)
        private bool _overviewShowingTagsPane = false;
        private StackPanel _overviewAlertsListPanel;
        private TextBlock _overviewAlertsCountText;
        private string _overviewAlertsSeverityFilter = "Todos"; // "Todos", "ERROR", "WARNING"
        private bool _overviewAlertsScanning = false;
        private List<OverviewLogAlertItem> _overviewAlertsCache = new List<OverviewLogAlertItem>();
        private string _overviewHistorySearchText = "";

        private string ObterCaminhoHiddenCardButtons()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "hidden_card_buttons.txt") : null;
        }

        private string ObterCaminhoLogTagsPref()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "log_tags.txt") : null;
        }

        private string ObterCaminhoLogNameFiltersPref()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "log_name_filters.txt") : null;
        }

        private string ObterCaminhoMonitorHistory()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "monitor_history.json") : null;
        }

        private static List<string> ObterLogTagsPadrao()
        {
            return new List<string> { "THREAD ERROR", "ERROR", "WARNING", "DBError", "FATAL" };
        }

        private void CarregarPreferenciasExtrasHub()
        {
            // 1. Botoes nativos ocultos dos cards
            _hiddenCardButtons.Clear();
            try
            {
                string p = ObterCaminhoHiddenCardButtons();
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string k = (line ?? "").Trim();
                        if (!string.IsNullOrEmpty(k)) _hiddenCardButtons.Add(k);
                    }
                }
            }
            catch { }

            // 2. Tags monitoradas nos logs
            try
            {
                string p = ObterCaminhoLogTagsPref();
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    List<string> loaded = File.ReadAllLines(p, Encoding.UTF8)
                        .Select(x => (x ?? "").Trim())
                        .Where(x => !string.IsNullOrEmpty(x))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (loaded.Count > 0)
                        _configuredLogTags = loaded;
                }
            }
            catch { }

            // 3. Filtros de nome de logs (entra / sai)
            _logAutoIncludeTxtLog = true;
            _logIncludeNamePatterns.Clear();
            _logExcludeNamePatterns.Clear();
            try
            {
                string p = ObterCaminhoLogNameFiltersPref();
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string line = (raw ?? "").Trim();
                        if (string.IsNullOrEmpty(line)) continue;
                        if (line.StartsWith("AUTO=", StringComparison.OrdinalIgnoreCase))
                        {
                            _logAutoIncludeTxtLog = !string.Equals(line.Substring(5).Trim(), "0", StringComparison.OrdinalIgnoreCase);
                        }
                        else if (line.StartsWith("IN=", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = line.Substring(3).Trim();
                            if (!string.IsNullOrEmpty(v) && !_logIncludeNamePatterns.Any(x => string.Equals(x, v, StringComparison.OrdinalIgnoreCase)))
                                _logIncludeNamePatterns.Add(v);
                        }
                        else if (line.StartsWith("OUT=", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = line.Substring(4).Trim();
                            if (!string.IsNullOrEmpty(v) && !_logExcludeNamePatterns.Any(x => string.Equals(x, v, StringComparison.OrdinalIgnoreCase)))
                                _logExcludeNamePatterns.Add(v);
                        }
                    }
                }
            }
            catch { }

            // 4. Historico de Monitoramento
            CarregarHistoricoMonitoramento();
        }

        private void SalvarHiddenCardButtonsAppData()
        {
            try
            {
                string p = ObterCaminhoHiddenCardButtons();
                if (!string.IsNullOrEmpty(p))
                    File.WriteAllLines(p, _hiddenCardButtons.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarLogTagsAppData()
        {
            try
            {
                string p = ObterCaminhoLogTagsPref();
                if (!string.IsNullOrEmpty(p))
                    File.WriteAllLines(p, _configuredLogTags.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarLogNameFiltersAppData()
        {
            try
            {
                string p = ObterCaminhoLogNameFiltersPref();
                if (string.IsNullOrEmpty(p)) return;
                List<string> lines = new List<string>();
                lines.Add("AUTO=" + (_logAutoIncludeTxtLog ? "1" : "0"));
                foreach (string inc in _logIncludeNamePatterns)
                    if (!string.IsNullOrWhiteSpace(inc)) lines.Add("IN=" + inc.Trim());
                foreach (string exc in _logExcludeNamePatterns)
                    if (!string.IsNullOrWhiteSpace(exc)) lines.Add("OUT=" + exc.Trim());
                File.WriteAllLines(p, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void CarregarHistoricoMonitoramento()
        {
            try
            {
                string p = ObterCaminhoMonitorHistory();
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) return;
                JavaScriptSerializer js = new JavaScriptSerializer();
                List<MonitorHistoryEntry> list = js.Deserialize<List<MonitorHistoryEntry>>(File.ReadAllText(p, Encoding.UTF8));
                if (list != null)
                {
                    lock (_monitorHistoryLock)
                    {
                        _monitorHistory = list.Take(250).ToList();
                    }
                }
            }
            catch { }
        }

        private void SalvarHistoricoMonitoramentoAsync()
        {
            List<MonitorHistoryEntry> snap;
            lock (_monitorHistoryLock)
            {
                snap = _monitorHistory.Take(250).ToList();
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string p = ObterCaminhoMonitorHistory();
                    if (string.IsNullOrEmpty(p)) return;
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    File.WriteAllText(p, js.Serialize(snap), Encoding.UTF8);
                }
                catch { }
            });
        }

        public void RegistrarEventoHistoricoMonitoramento(string category, string source, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            MonitorHistoryEntry entry = new MonitorHistoryEntry
            {
                Timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                Category = string.IsNullOrWhiteSpace(category) ? "Evento" : category.Trim(),
                Source = string.IsNullOrWhiteSpace(source) ? "TOTVSHub" : source.Trim(),
                Message = message.Trim()
            };

            lock (_monitorHistoryLock)
            {
                _monitorHistory.Insert(0, entry);
                if (_monitorHistory.Count > 250)
                    _monitorHistory.RemoveRange(250, _monitorHistory.Count - 250);
            }

            SalvarHistoricoMonitoramentoAsync();

            if (Dispatcher != null)
            {
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                {
                    if (_currentTab == HubActiveTab.Historico)
                        RenderizarHistoricoMonitoramento();
                }));
            }
        }

        private void VerificarPicosRecursosEParadasParaHistorico(List<OverviewServiceItem> ativos)
        {
            DateTime now = DateTime.Now;
            HashSet<string> runningKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (OverviewServiceItem item in ativos)
            {
                string key = item.TypeHint + ":" + item.Name;
                runningKeys.Add(key);
                _prevRunningStatesForHistory[key] = true;

                // Pico de CPU >= 75% ou RAM >= 2048 MB (com cooldown de 3 minutos por servico)
                if (item.CpuPercent >= 75.0)
                {
                    string cdKey = "cpu:" + key;
                    DateTime last;
                    if (!_resourceSpikeCooldown.TryGetValue(cdKey, out last) || (now - last).TotalMinutes >= 3)
                    {
                        _resourceSpikeCooldown[cdKey] = now;
                        RegistrarEventoHistoricoMonitoramento("Recursos", item.Name,
                            string.Format("Pico elevado de CPU detectado: {0:0.0}% (PID {1}).", item.CpuPercent, item.Pid));
                    }
                }
                if (item.RamMb >= 2048)
                {
                    string cdKey = "ram:" + key;
                    DateTime last;
                    if (!_resourceSpikeCooldown.TryGetValue(cdKey, out last) || (now - last).TotalMinutes >= 3)
                    {
                        _resourceSpikeCooldown[cdKey] = now;
                        RegistrarEventoHistoricoMonitoramento("Recursos", item.Name,
                            string.Format("Consumo elevado de RAM detectado: {0} MB ({1:0.0} GB, PID {2}).", item.RamMb, item.RamMb / 1024.0, item.Pid));
                    }
                }
            }

            // Detecta instancias (AppServer, DBAccess, SmartView) que estavam ativas e pararam
            List<string> trackedKeys = _prevRunningStatesForHistory.Keys.ToList();
            foreach (string key in trackedKeys)
            {
                if (_prevRunningStatesForHistory[key] && !runningKeys.Contains(key))
                {
                    _prevRunningStatesForHistory[key] = false;
                    int sep = key.IndexOf(':');
                    string svcType = sep > 0 ? key.Substring(0, sep) : "Instância";
                    string svcName = sep > 0 ? key.Substring(sep + 1) : key;
                    RegistrarEventoHistoricoMonitoramento("Serviço", svcName,
                        string.Format("Instância ({0}) parada / encerrada.", svcType));
                }
            }
        }

        // =====================================================================
        // ITEM 14: SETOR DE ERROS E AVISOS (ERROR / WARNING / TAGS) SEM FLUFF
        // =====================================================================
        private Border CriarPainelErrosAvisosOverview(bool embeddedInLogsPane = false)
        {
            Border panel = new Border();
            panel.Background = embeddedInLogsPane ? UiTheme.BrushFromHex("#0B0F19") : UiTheme.BgCard;
            panel.BorderBrush = UiTheme.BorderSubtle;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(embeddedInLogsPane ? 6 : 10);
            panel.Padding = new Thickness(12, 10, 12, 10);

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

            StackPanel filters = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            string[] sevOpts = new string[] { "Todos", "ERROR", "WARNING" };
            List<Button> sevBtns = new List<Button>();
            Action refreshBtnStyles = delegate
            {
                foreach (Button b in sevBtns)
                {
                    string v = b.Tag as string ?? "Todos";
                    bool active = string.Equals(_overviewAlertsSeverityFilter, v, StringComparison.OrdinalIgnoreCase);
                    string bg = !active ? UiTheme.NeutralBtnHex : (v == "ERROR" ? "#DC2626" : (v == "WARNING" ? "#D97706" : UiTheme.PrimaryBlueHex));
                    b.Background = UiTheme.BrushFromHex(bg);
                }
            };
            foreach (string opt in sevOpts)
            {
                string cap = opt;
                Button bf = UiTheme.CreateActionButton(cap, UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                bf.Tag = cap;
                bf.Height = 24;
                bf.FontSize = 10.5;
                bf.Padding = new Thickness(8, 0, 8, 0);
                bf.Margin = new Thickness(4, 0, 0, 0);
                bf.Click += delegate
                {
                    _overviewAlertsSeverityFilter = cap;
                    refreshBtnStyles();
                    RenderizarSetorErrosAvisosOverview();
                };
                sevBtns.Add(bf);
                filters.Children.Add(bf);
            }
            refreshBtnStyles();
            DockPanel.SetDock(filters, Dock.Right);
            top.Children.Add(filters);

            StackPanel titleSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleSp.Children.Add(new TextBlock
            {
                Text = "Erros e Avisos",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            _overviewAlertsCountText = new TextBlock
            {
                Text = "0 registros",
                FontSize = 11,
                Foreground = UiTheme.TextMuted,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleSp.Children.Add(_overviewAlertsCountText);
            top.Children.Add(titleSp);

            Grid.SetRow(top, 0);
            g.Children.Add(top);

            ScrollViewer sc = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            if (!embeddedInLogsPane) sc.MaxHeight = 220;
            _overviewAlertsListPanel = new StackPanel();
            sc.Content = _overviewAlertsListPanel;
            Grid.SetRow(sc, 1);
            g.Children.Add(sc);

            panel.Child = g;
            return panel;
        }

        private static readonly Regex _rxLogTime = new Regex(
            @"(?:\b\d{8}\s+|\b\d{2}/\d{2}/\d{2,4}\s+|\b\d{4}-\d{2}-\d{2}[T\s]|^|\[|\s)([01]\d|2[0-3]):([0-5]\d):([0-5]\d)(?:\.\d+)?",
            RegexOptions.Compiled);

        private static string ExtrairHorarioLinhaLog(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            Match m = _rxLogTime.Match(line);
            if (m.Success)
                return m.Groups[1].Value + ":" + m.Groups[2].Value + ":" + m.Groups[3].Value;
            return null;
        }

        private void AtualizarSetorErrosAvisosOverviewAsync()
        {
            if (_overviewAlertsScanning || _overviewAlertsListPanel == null) return;
            _overviewAlertsScanning = true;

            List<OverviewServiceItem> ativos = ObterServicosAtivos();
            List<string> tags = (_configuredLogTags ?? ObterLogTagsPadrao()).ToList();

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<OverviewLogAlertItem> found = new List<OverviewLogAlertItem>();
                try
                {
                    foreach (OverviewServiceItem svc in ativos)
                    {
                        if (string.IsNullOrEmpty(svc.FolderPath) || !Directory.Exists(svc.FolderPath)) continue;
                        List<string> files = DescobrirArquivosDeLog(svc.FolderPath, svc.TypeHint).Take(2).ToList();
                        foreach (string logFile in files)
                        {
                            try
                            {
                                FileInfo fi = new FileInfo(logFile);
                                if (!fi.Exists || fi.Length == 0) continue;
                                long bytesToRead = Math.Min(fi.Length, 192 * 1024);
                                string chunk;
                                using (FileStream fs = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                                {
                                    fs.Seek(fi.Length - bytesToRead, SeekOrigin.Begin);
                                    byte[] buf = new byte[bytesToRead];
                                    int read = fs.Read(buf, 0, buf.Length);
                                    chunk = Encoding.Default.GetString(buf, 0, read);
                                }

                                string[] lines = chunk.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                string fallbackTime = fi.LastWriteTime.ToString("HH:mm:ss");
                                string[] lineTimes = new string[lines.Length];
                                string lastKnownTime = null;
                                for (int idx = 0; idx < lines.Length; idx++)
                                {
                                    string parsedTime = ExtrairHorarioLinhaLog(lines[idx]);
                                    if (!string.IsNullOrEmpty(parsedTime))
                                        lastKnownTime = parsedTime;
                                    lineTimes[idx] = lastKnownTime ?? fallbackTime;
                                }

                                for (int i = lines.Length - 1; i >= 0 && found.Count < 80; i--)
                                {
                                    string ln = lines[i].Trim();
                                    if (ln.Length < 4) continue;

                                    bool isErr = ln.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                 ln.IndexOf("THREAD ERROR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                 ln.IndexOf("FATAL", StringComparison.OrdinalIgnoreCase) >= 0;
                                    bool isWarn = !isErr && (ln.IndexOf("WARNING", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                             ln.IndexOf("[WARN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                             ln.IndexOf(" WARN ", StringComparison.OrdinalIgnoreCase) >= 0);

                                    string matchedTag = isErr ? "ERROR" : (isWarn ? "WARNING" : null);
                                    if (matchedTag == null)
                                    {
                                        foreach (string t in tags)
                                        {
                                            if (!string.IsNullOrWhiteSpace(t) && ln.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                                            {
                                                matchedTag = t;
                                                break;
                                            }
                                        }
                                    }

                                    if (matchedTag != null)
                                    {
                                        string sev = isErr ? "ERROR" : (isWarn ? "WARNING" : (matchedTag.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0 ? "WARNING" : "ERROR"));
                                        found.Add(new OverviewLogAlertItem
                                        {
                                            Severity = sev,
                                            MatchedTag = matchedTag,
                                            ServiceName = svc.Name,
                                            FolderPath = svc.FolderPath,
                                            Pid = svc.Pid,
                                            TypeHint = svc.TypeHint,
                                            FileName = Path.GetFileName(logFile),
                                            LineText = ln.Length > 260 ? (ln.Substring(0, 260) + "...") : ln,
                                            TimeLabel = lineTimes[i]
                                        });
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                {
                    _overviewAlertsCache = found;
                    _overviewAlertsScanning = false;
                    RenderizarSetorErrosAvisosOverview();
                }));
            });
        }

        private void RenderizarSetorErrosAvisosOverview()
        {
            if (_overviewAlertsListPanel == null) return;
            _overviewAlertsListPanel.Children.Clear();

            int totalErr = _overviewAlertsCache.Count(x => x.Severity == "ERROR");
            int totalWarn = _overviewAlertsCache.Count(x => x.Severity == "WARNING");

            if (_overviewAlertsCountText != null)
                _overviewAlertsCountText.Text = string.Format("{0} ERROR  •  {1} WARNING", totalErr, totalWarn);

            List<OverviewLogAlertItem> filtered = _overviewAlertsCache.Where(x =>
                string.Equals(_overviewAlertsSeverityFilter, "Todos", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Severity, _overviewAlertsSeverityFilter, StringComparison.OrdinalIgnoreCase))
                .Take(40)
                .ToList();

            if (filtered.Count == 0)
            {
                _overviewAlertsListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhuma ocorrência de ERROR ou WARNING nos logs dos serviços ativos.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(2, 6, 2, 6)
                });
                return;
            }

            foreach (OverviewLogAlertItem item in filtered)
            {
                OverviewLogAlertItem cap = item;
                bool isErr = cap.Severity == "ERROR";
                Brush badgeColor = isErr ? UiTheme.AccentRed : UiTheme.AccentAmber;
                Brush rowBg = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0D1320" : "#F8FAFC");

                Border row = new Border
                {
                    Background = rowBg,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand,
                    ToolTip = "Clique para abrir o log completo filtrado por " + cap.MatchedTag
                };

                DockPanel dp = new DockPanel();
                Border sevPill = new Border
                {
                    Background = UiTheme.BrushFromHex(isErr ? "#7F1D1D" : "#451A03"),
                    BorderBrush = badgeColor,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                sevPill.Child = new TextBlock
                {
                    Text = cap.MatchedTag.ToUpperInvariant(),
                    Foreground = isErr ? Brushes.White : UiTheme.AccentAmber,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(sevPill, Dock.Left);
                dp.Children.Add(sevPill);

                if (!string.IsNullOrWhiteSpace(cap.TimeLabel))
                {
                    TextBlock timeTb = new TextBlock
                    {
                        Text = cap.TimeLabel,
                        Foreground = UiTheme.TextMuted,
                        FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, 0, 8, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    DockPanel.SetDock(timeTb, Dock.Left);
                    dp.Children.Add(timeTb);
                }

                TextBlock svcMeta = new TextBlock
                {
                    Text = string.Format("{0} • {1}", cap.ServiceName, cap.FileName),
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(svcMeta, Dock.Left);
                dp.Children.Add(svcMeta);

                TextBlock lineTb = new TextBlock
                {
                    Text = cap.LineText,
                    Foreground = UiTheme.TextPrimary,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 11,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dp.Children.Add(lineTb);

                row.Child = dp;
                row.MouseLeftButtonUp += delegate
                {
                    AbrirTelaCompletaLogs(cap.ServiceName, cap.FolderPath, cap.Pid, cap.TypeHint, cap.MatchedTag);
                };
                _overviewAlertsListPanel.Children.Add(row);
            }
        }

        // =====================================================================
        // TELA DEDICADA DE HISTORICO (ABA/MENU ABAIXO DE MONITORAMENTO)
        // =====================================================================
        public void ShowHistoricoMonitoramentoView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Historico;
            PararOverviewTimer();

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Historico);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border headerBorder = new Border();
            headerBorder.Padding = new Thickness(20, 12, 20, 10);
            headerBorder.Background = UiTheme.BgHeader;
            headerBorder.BorderBrush = UiTheme.BorderSubtle;
            headerBorder.BorderThickness = new Thickness(0, 0, 0, 1);

            DockPanel headerDock = new DockPanel();
            StackPanel headerLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            headerLeft.Children.Add(new TextBlock
            {
                Text = "Histórico",
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary
            });
            headerLeft.Children.Add(new TextBlock
            {
                Text = "Registro cronológico de locks no banco, picos de CPU/RAM, tags/erros nos logs, paradas de instâncias e alterações em pastas",
                FontSize = 11.5,
                Foreground = UiTheme.TextMuted,
                Margin = new Thickness(0, 2, 0, 0)
            });

            Border searchWrap = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 4, 10, 4),
                Width = 280,
                Height = 30,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel searchDp = new DockPanel();
            UIElement sIcon = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(sIcon, Dock.Left);
            searchDp.Children.Add(sIcon);
            Grid sInner = new Grid();
            TextBlock sPh = new TextBlock
            {
                Text = "Filtrar eventos no histórico...",
                Foreground = UiTheme.TextMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            TextBox sBox = new TextBox
            {
                Text = _overviewHistorySearchText ?? "",
                Background = Brushes.Transparent,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            sPh.Visibility = string.IsNullOrEmpty(sBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            sBox.TextChanged += delegate
            {
                sPh.Visibility = string.IsNullOrEmpty(sBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _overviewHistorySearchText = sBox.Text;
                RenderizarHistoricoMonitoramento();
            };
            sInner.Children.Add(sPh);
            sInner.Children.Add(sBox);
            searchDp.Children.Add(sInner);
            searchWrap.Child = searchDp;
            DockPanel.SetDock(searchWrap, Dock.Right);
            headerDock.Children.Add(searchWrap);
            headerDock.Children.Add(headerLeft);
            headerBorder.Child = headerDock;

            Grid.SetRow(headerBorder, 1);
            rootGrid.Children.Add(headerBorder);

            Border histPanel = CriarPainelHistoricoMonitoramento(true);
            histPanel.Margin = new Thickness(20, 14, 20, 16);
            Grid.SetRow(histPanel, 2);
            rootGrid.Children.Add(histPanel);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Historico, rootGrid);
            RenderizarHistoricoMonitoramento();
        }

        private Border CriarPainelHistoricoMonitoramento(bool fullPage = false)
        {
            Border panel = new Border();
            panel.Background = UiTheme.BgCard;
            panel.BorderBrush = UiTheme.BorderSubtle;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(10);
            panel.Padding = new Thickness(16, 12, 16, 12);

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            StackPanel rightBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            string[] cats = new string[] { "Todos", "Lock", "Recursos", "Log", "Serviço", "Pastas" };
            List<Button> catBtns = new List<Button>();
            Action refreshCatStyles = delegate
            {
                foreach (Button b in catBtns)
                {
                    string v = b.Tag as string ?? "Todos";
                    bool active = string.Equals(_overviewHistoryFilter, v, StringComparison.OrdinalIgnoreCase);
                    b.Background = UiTheme.BrushFromHex(active ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                }
            };
            foreach (string c in cats)
            {
                string cap = c;
                Button b = UiTheme.CreateActionButton(cap, UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                b.Tag = cap;
                b.Height = 24;
                b.FontSize = 10.5;
                b.Padding = new Thickness(8, 0, 8, 0);
                b.Margin = new Thickness(4, 0, 0, 0);
                b.Click += delegate
                {
                    _overviewHistoryFilter = cap;
                    refreshCatStyles();
                    RenderizarHistoricoMonitoramento();
                };
                catBtns.Add(b);
                rightBar.Children.Add(b);
            }
            refreshCatStyles();

            Button btnClearHist = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, "#DC2626");
            btnClearHist.Height = 24;
            btnClearHist.FontSize = 10.5;
            btnClearHist.Padding = new Thickness(9, 0, 9, 0);
            btnClearHist.Margin = new Thickness(10, 0, 0, 0);
            btnClearHist.Click += delegate
            {
                lock (_monitorHistoryLock) { _monitorHistory.Clear(); }
                SalvarHistoricoMonitoramentoAsync();
                RenderizarHistoricoMonitoramento();
            };
            rightBar.Children.Add(btnClearHist);

            DockPanel.SetDock(rightBar, Dock.Right);
            head.Children.Add(rightBar);

            StackPanel leftTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftTitle.Children.Add(new TextBlock
            {
                Text = "Histórico de Eventos do Monitoramento",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            _overviewHistoryCountText = new TextBlock
            {
                Text = "0 eventos",
                FontSize = 11,
                Foreground = UiTheme.TextMuted,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            leftTitle.Children.Add(_overviewHistoryCountText);
            head.Children.Add(leftTitle);

            Grid.SetRow(head, 0);
            g.Children.Add(head);

            ScrollViewer sc = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            if (!fullPage) sc.MaxHeight = 210;
            _overviewHistoryListPanel = new StackPanel();
            sc.Content = _overviewHistoryListPanel;
            Grid.SetRow(sc, 1);
            g.Children.Add(sc);

            panel.Child = g;
            return panel;
        }

        private void RenderizarHistoricoMonitoramento()
        {
            if (_overviewHistoryListPanel == null) return;
            _overviewHistoryListPanel.Children.Clear();

            List<MonitorHistoryEntry> snap;
            lock (_monitorHistoryLock)
            {
                snap = _monitorHistory.ToList();
            }

            string qHist = (_overviewHistorySearchText ?? "").Trim().ToLowerInvariant();
            List<MonitorHistoryEntry> filtered = snap.Where(e =>
                (string.Equals(_overviewHistoryFilter, "Todos", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(e.Category, _overviewHistoryFilter, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrEmpty(qHist) ||
                 (e.Message ?? "").ToLowerInvariant().Contains(qHist) ||
                 (e.Source ?? "").ToLowerInvariant().Contains(qHist) ||
                 (e.Category ?? "").ToLowerInvariant().Contains(qHist) ||
                 (e.Timestamp ?? "").ToLowerInvariant().Contains(qHist)))
                .Take(200)
                .ToList();

            if (_overviewHistoryCountText != null)
                _overviewHistoryCountText.Text = string.Format("{0} {1}", filtered.Count, filtered.Count == 1 ? "evento" : "eventos");

            if (filtered.Count == 0)
            {
                _overviewHistoryListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhum evento registrado ainda (locks de banco, picos de CPU/RAM, erros de log, paradas de instância ou alterações de pastas).",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(2, 6, 2, 6)
                });
                return;
            }

            foreach (MonitorHistoryEntry e in filtered)
            {
                string catColorHex = "#38BDF8";
                if (string.Equals(e.Category, "Lock", StringComparison.OrdinalIgnoreCase)) catColorHex = "#EF4444";
                else if (string.Equals(e.Category, "Recursos", StringComparison.OrdinalIgnoreCase)) catColorHex = "#F59E0B";
                else if (string.Equals(e.Category, "Log", StringComparison.OrdinalIgnoreCase)) catColorHex = "#F97316";
                else if (string.Equals(e.Category, "Serviço", StringComparison.OrdinalIgnoreCase)) catColorHex = "#A855F7";
                else if (string.Equals(e.Category, "Pastas", StringComparison.OrdinalIgnoreCase)) catColorHex = "#10B981";

                Brush catBrush = UiTheme.BrushFromHex(catColorHex);

                Border row = new Border
                {
                    Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0D1320" : "#F8FAFC"),
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };

                DockPanel dp = new DockPanel();

                TextBlock tsTxt = new TextBlock
                {
                    Text = e.Timestamp,
                    Foreground = UiTheme.TextMuted,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                DockPanel.SetDock(tsTxt, Dock.Left);
                dp.Children.Add(tsTxt);

                Border catPill = new Border
                {
                    Background = UiTheme.TagBg,
                    BorderBrush = catBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                catPill.Child = new TextBlock
                {
                    Text = e.Category.ToUpperInvariant(),
                    Foreground = catBrush,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(catPill, Dock.Left);
                dp.Children.Add(catPill);

                TextBlock srcTxt = new TextBlock
                {
                    Text = "[" + e.Source + "]",
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(srcTxt, Dock.Left);
                dp.Children.Add(srcTxt);

                TextBlock msgTxt = new TextBlock
                {
                    Text = e.Message,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dp.Children.Add(msgTxt);

                row.Child = dp;
                _overviewHistoryListPanel.Children.Add(row);
            }
        }
    }
}
