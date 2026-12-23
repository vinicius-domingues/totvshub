using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
        // ====================================================================
        //  BACKUP (.bak) — LAYOUT 20% HISTORICO | 40% BANCOS | 40% BACKUPS DO BANCO
        // ====================================================================
        private List<SsmsBackupHistoryEntry> _ssmsAllBackupEntries = new List<SsmsBackupHistoryEntry>();
        private string _ssmsSelectedBackupDb = "";
        private string _ssmsBackupDbFilter = "";
        private StackPanel _ssmsBackupDbCardsPanel;
        private StackPanel _ssmsBackupSelectedDbListPanel;
        private TextBlock _ssmsBackupSelectedDbTitle;
        private TextBlock _ssmsBackupSelectedDbSub;
        private TextBlock _ssmsBackupDbCountText;
        private bool _ssmsRestoreRunning = false;

        // ====================================================================
        //  FACILITADORES SSMS (PROTHEUS)
        // ====================================================================
        private bool _ssmsFacilitatorsLoaded = false;
        private bool _ssmsFacilitatorProtheusEnabled = false;
        private string _ssmsFacilitatorLastTable = "SA1010";
        private string _ssmsFacilitatorLastSuffix = "";
        private bool _ssmsFacilitatorRemoveDeleted = true;
        private Border _ssmsFacilitatorsBarHost;

        private string ObterCaminhoSsmsFacilitatorsPref()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_facilitators.txt") : null;
        }

        private void CarregarPreferenciasFacilitadoresSsms()
        {
            if (_ssmsFacilitatorsLoaded) return;
            _ssmsFacilitatorsLoaded = true;
            try
            {
                string p = ObterCaminhoSsmsFacilitatorsPref();
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string ln = (raw ?? "").Trim();
                        if (ln.StartsWith("PROTHEUS=", StringComparison.OrdinalIgnoreCase))
                            _ssmsFacilitatorProtheusEnabled = string.Equals(ln.Substring(9).Trim(), "1", StringComparison.OrdinalIgnoreCase);
                        else if (ln.StartsWith("LAST_TABLE=", StringComparison.OrdinalIgnoreCase))
                            _ssmsFacilitatorLastTable = ln.Substring(11).Trim();
                        else if (ln.StartsWith("LAST_SUFFIX=", StringComparison.OrdinalIgnoreCase))
                            _ssmsFacilitatorLastSuffix = ln.Substring(12).Trim();
                        else if (ln.StartsWith("REMOVE_DELETED=", StringComparison.OrdinalIgnoreCase))
                            _ssmsFacilitatorRemoveDeleted = !string.Equals(ln.Substring(15).Trim(), "0", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
        }

        private void SalvarPreferenciasFacilitadoresSsms()
        {
            try
            {
                string p = ObterCaminhoSsmsFacilitatorsPref();
                if (string.IsNullOrEmpty(p)) return;
                List<string> lines = new List<string>
                {
                    "PROTHEUS=" + (_ssmsFacilitatorProtheusEnabled ? "1" : "0"),
                    "LAST_TABLE=" + (_ssmsFacilitatorLastTable ?? ""),
                    "LAST_SUFFIX=" + (_ssmsFacilitatorLastSuffix ?? ""),
                    "REMOVE_DELETED=" + (_ssmsFacilitatorRemoveDeleted ? "1" : "0")
                };
                File.WriteAllLines(p, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private static bool BackupPertenceAoBanco(SsmsBackupHistoryEntry entry, string dbName)
        {
            if (entry == null || string.IsNullOrWhiteSpace(dbName)) return false;
            string db = dbName.Trim();
            if (!string.IsNullOrWhiteSpace(entry.Database) &&
                string.Equals(entry.Database.Trim(), db, StringComparison.OrdinalIgnoreCase))
                return true;

            string fn = Path.GetFileNameWithoutExtension(entry.FileName ?? "");
            if (string.IsNullOrWhiteSpace(fn)) return false;
            if (string.Equals(fn, db, StringComparison.OrdinalIgnoreCase)) return true;
            if (fn.StartsWith(db + "_", StringComparison.OrdinalIgnoreCase) ||
                fn.StartsWith(db + "-", StringComparison.OrdinalIgnoreCase) ||
                fn.StartsWith(db + ".", StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        private void ShowSsmsBackupViewV2()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.SsmsBackup;
            if (!string.Equals(_ssmsLastFeature, "backup", StringComparison.OrdinalIgnoreCase))
            {
                _ssmsLastFeature = "backup";
                SalvarSsmsConexaoPref();
            }

            if (string.IsNullOrWhiteSpace(_ssmsSelectedBackupDb))
                _ssmsSelectedBackupDb = !string.IsNullOrWhiteSpace(_ssmsDatabase) ? _ssmsDatabase : (_ssmsOnlineDatabases.FirstOrDefault() ?? "master");

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // SubNav SSMS
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Barra pasta / progresso
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 20% | 40% | 40%

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border subNav = CriarBarraNavegacaoSsms(SsmsViewMode.SsmsBackup, null);
            Grid.SetRow(subNav, 1);
            rootGrid.Children.Add(subNav);

            // Barra de configuracao da pasta de backup + progresso global
            Border configStrip = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 9, 18, 9)
            };
            StackPanel stripStack = new StackPanel();

            DockPanel topTools = new DockPanel();
            StackPanel rightStrip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _ssmsBackupCompressionChk = new CheckBox
            {
                Content = "Compressão (.bak)",
                IsChecked = true,
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
                ToolTip = "Usa WITH COMPRESSION ao gerar backups"
            };
            rightStrip.Children.Add(_ssmsBackupCompressionChk);

            Button btnPickDir = UiTheme.CreateActionButton("📁 Alterar pasta", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnPickDir.Height = 28; btnPickDir.FontSize = 11; btnPickDir.Padding = new Thickness(10, 0, 10, 0); btnPickDir.Margin = new Thickness(0, 0, 6, 0);
            rightStrip.Children.Add(btnPickDir);

            Button btnOpenDir = UiTheme.CreateActionButton("Abrir pasta", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnOpenDir.Height = 28; btnOpenDir.FontSize = 11; btnOpenDir.Padding = new Thickness(10, 0, 10, 0); btnOpenDir.Margin = new Thickness(0, 0, 6, 0);
            rightStrip.Children.Add(btnOpenDir);

            Button btnRefreshAll = UiTheme.CreateActionButton("↻ Atualizar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnRefreshAll.Height = 28; btnRefreshAll.FontSize = 11; btnRefreshAll.Padding = new Thickness(11, 0, 11, 0);
            rightStrip.Children.Add(btnRefreshAll);

            DockPanel.SetDock(rightStrip, Dock.Right);
            topTools.Children.Add(rightStrip);

            DockPanel leftFolder = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            TextBlock lblFolder = new TextBlock
            {
                Text = "Pasta de Backups:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(lblFolder, Dock.Left);
            leftFolder.Children.Add(lblFolder);

            _ssmsBackupFolderBox = new TextBox
            {
                Height = 28,
                FontSize = 11.5,
                Text = _ssmsBackupFolder ?? DefaultSqlBackupFolder,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            leftFolder.Children.Add(_ssmsBackupFolderBox);
            topTools.Children.Add(leftFolder);
            stripStack.Children.Add(topTools);

            _ssmsBackupProgressBar = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Foreground = UiTheme.AccentGreen,
                Margin = new Thickness(0, 8, 0, 4),
                Visibility = Visibility.Collapsed
            };
            stripStack.Children.Add(_ssmsBackupProgressBar);

            _ssmsBackupStatusText = new TextBlock
            {
                Text = "Selecione um banco no centro para ver seus backups à direita, gerar novo .bak ou restaurar.",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0)
            };
            stripStack.Children.Add(_ssmsBackupStatusText);

            configStrip.Child = stripStack;
            Grid.SetRow(configStrip, 2);
            rootGrid.Children.Add(configStrip);

            btnPickDir.Click += delegate
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                string initial = Directory.Exists(_ssmsBackupFolderBox.Text) ? _ssmsBackupFolderBox.Text : DetectarPastaBackupPadraoLocal();
                string picked = NativeWin32.PickFolderModern(hwnd, "Selecionar pasta de backup do SQL Server", initial);
                if (!string.IsNullOrEmpty(picked))
                {
                    _ssmsBackupFolderBox.Text = picked;
                    _ssmsBackupFolder = picked;
                    SalvarSsmsConexaoPref();
                    CarregarHistoricoBackupsSsmsV2Async();
                }
            };
            btnOpenDir.Click += delegate
            {
                string dir = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) AbrirNoExplorer(dir);
                else StyledDialog.Info(this, "Pasta não encontrada", "A pasta informada não existe nesta máquina.", dir);
            };
            btnRefreshAll.Click += delegate
            {
                _ssmsBackupFolder = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder);
                SalvarSsmsConexaoPref();
                CarregarHistoricoBackupsSsmsV2Async();
            };

            // =================================================================
            // CORPO PRINCIPAL: 20% HISTORICO | 40% BANCOS (CARDS) | 40% BACKUPS DO BANCO
            // =================================================================
            Grid body = new Grid { Margin = new Thickness(16, 12, 16, 14) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20, GridUnitType.Star), MinWidth = 210 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40, GridUnitType.Star), MinWidth = 300 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40, GridUnitType.Star), MinWidth = 300 });

            // COLUNA 1 (20%): HISTORICO GERAL
            Border colHist = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10)
            };
            Grid histG = new Grid();
            histG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histG.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel histHead = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            histHead.Children.Add(new TextBlock
            {
                Text = "Histórico",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold
            });
            _ssmsBackupHistoryCountText = new TextBlock
            {
                Text = "Carregando...",
                Foreground = UiTheme.TextMuted,
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 0)
            };
            histHead.Children.Add(_ssmsBackupHistoryCountText);
            Grid.SetRow(histHead, 0);
            histG.Children.Add(histHead);

            ScrollViewer histScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _ssmsBackupHistoryListPanel = new StackPanel();
            histScroll.Content = _ssmsBackupHistoryListPanel;
            Grid.SetRow(histScroll, 1);
            histG.Children.Add(histScroll);
            colHist.Child = histG;
            Grid.SetColumn(colHist, 0);
            body.Children.Add(colHist);

            // COLUNA 2 (40%): BANCOS MAPEADOS (CARDS)
            Border colDbs = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12)
            };
            Grid dbsG = new Grid();
            dbsG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            dbsG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            dbsG.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel dbsHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _ssmsBackupDbCountText = new TextBlock
            {
                Text = string.Format("{0} bancos", _ssmsOnlineDatabases.Count),
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_ssmsBackupDbCountText, Dock.Right);
            dbsHead.Children.Add(_ssmsBackupDbCountText);
            dbsHead.Children.Add(new TextBlock
            {
                Text = "Bancos Mapeados",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetRow(dbsHead, 0);
            dbsG.Children.Add(dbsHead);

            Border dbSearchBorder = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4, 8, 4),
                Height = 30,
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel dbSearchDp = new DockPanel();
            UIElement sIco = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(sIco, Dock.Left);
            dbSearchDp.Children.Add(sIco);
            Grid dbSearchInner = new Grid();
            TextBlock dbSearchPh = new TextBlock
            {
                Text = "Filtrar banco de dados...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            TextBox dbSearchBox = new TextBox
            {
                Text = _ssmsBackupDbFilter ?? "",
                Background = Brushes.Transparent,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            dbSearchPh.Visibility = string.IsNullOrEmpty(dbSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            dbSearchBox.TextChanged += delegate
            {
                dbSearchPh.Visibility = string.IsNullOrEmpty(dbSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _ssmsBackupDbFilter = dbSearchBox.Text;
                RenderizarCardsBancosBackupSsms();
            };
            dbSearchInner.Children.Add(dbSearchPh);
            dbSearchInner.Children.Add(dbSearchBox);
            dbSearchDp.Children.Add(dbSearchInner);
            dbSearchBorder.Child = dbSearchDp;
            Grid.SetRow(dbSearchBorder, 1);
            dbsG.Children.Add(dbSearchBorder);

            ScrollViewer dbsScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _ssmsBackupDbCardsPanel = new StackPanel();
            dbsScroll.Content = _ssmsBackupDbCardsPanel;
            Grid.SetRow(dbsScroll, 2);
            dbsG.Children.Add(dbsScroll);
            colDbs.Child = dbsG;
            Grid.SetColumn(colDbs, 2);
            body.Children.Add(colDbs);

            // COLUNA 3 (40%): BACKUPS DO BANCO SELECIONADO (COM RESTAURAR E DELETAR COM CONFIRMACAO DUPLA)
            Border colSelected = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12)
            };
            Grid selG = new Grid();
            selG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            selG.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel selHead = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            _ssmsBackupSelectedDbTitle = new TextBlock
            {
                Text = "Backups do Banco",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.Bold
            };
            selHead.Children.Add(_ssmsBackupSelectedDbTitle);
            _ssmsBackupSelectedDbSub = new TextBlock
            {
                Text = "Clique em um banco ao lado para visualizar seus arquivos .bak",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            };
            selHead.Children.Add(_ssmsBackupSelectedDbSub);
            Grid.SetRow(selHead, 0);
            selG.Children.Add(selHead);

            ScrollViewer selScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _ssmsBackupSelectedDbListPanel = new StackPanel();
            selScroll.Content = _ssmsBackupSelectedDbListPanel;
            Grid.SetRow(selScroll, 1);
            selG.Children.Add(selScroll);
            colSelected.Child = selG;
            Grid.SetColumn(colSelected, 4);
            body.Children.Add(colSelected);

            Grid.SetRow(body, 3);
            rootGrid.Children.Add(body);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);
            RenderizarCardsBancosBackupSsms();
            CarregarHistoricoBackupsSsmsV2Async();
        }

        private void CarregarHistoricoBackupsSsmsV2Async()
        {
            string folder = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder) ?? "";
            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);

            if (_ssmsBackupHistoryCountText != null)
                _ssmsBackupHistoryCountText.Text = "Carregando backups...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<SsmsBackupHistoryEntry> entries = new List<SsmsBackupHistoryEntry>();
                HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 1. Arquivos fisicos .bak na pasta selecionada
                try
                {
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    {
                        foreach (string file in Directory.GetFiles(folder, "*.bak", SearchOption.TopDirectoryOnly))
                        {
                            try
                            {
                                FileInfo fi = new FileInfo(file);
                                SsmsBackupHistoryEntry e = new SsmsBackupHistoryEntry();
                                e.FileName = fi.Name;
                                e.FullPath = fi.FullName;
                                e.SizeBytes = fi.Length;
                                e.SortDate = fi.LastWriteTime;
                                e.Timestamp = fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm");
                                e.BackupType = "Full";
                                e.Source = "Disco";
                                e.Database = Path.GetFileNameWithoutExtension(fi.Name);
                                entries.Add(e);
                                seenPaths.Add(NormalizePath(fi.FullName));
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                // 2. Historico msdb + atualiza lista de bancos online caso necessario
                List<string> freshDbs = new List<string>();
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        using (SqlCommand cmdDb = new SqlCommand("SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY CASE WHEN name IN ('master','tempdb','model','msdb') THEN 1 ELSE 0 END, name;", conn))
                        {
                            cmdDb.CommandTimeout = 6;
                            using (SqlDataReader dr = cmdDb.ExecuteReader())
                            {
                                while (dr.Read())
                                {
                                    if (!dr.IsDBNull(0)) freshDbs.Add(dr.GetString(0));
                                }
                            }
                        }

                        string sql = @"
                            SELECT TOP 80
                                bs.database_name,
                                bs.backup_finish_date,
                                CAST(ISNULL(bs.compressed_backup_size, bs.backup_size) AS BIGINT) AS size_bytes,
                                bs.type,
                                bmf.physical_device_name
                            FROM msdb.dbo.backupset bs
                            INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                            WHERE bs.backup_finish_date IS NOT NULL
                            ORDER BY bs.backup_finish_date DESC;";

                        using (SqlCommand cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 8;
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                while (rdr.Read())
                                {
                                    string db = rdr.IsDBNull(0) ? "-" : rdr.GetString(0);
                                    DateTime dt = rdr.IsDBNull(1) ? DateTime.MinValue : rdr.GetDateTime(1);
                                    long sz = rdr.IsDBNull(2) ? 0L : Convert.ToInt64(rdr.GetValue(2));
                                    string tCode = rdr.IsDBNull(3) ? "D" : rdr.GetString(3).Trim();
                                    string devPath = rdr.IsDBNull(4) ? "" : rdr.GetString(4).Trim();

                                    string typeLabel = tCode == "D" ? "Full" : (tCode == "I" ? "Diferencial" : (tCode == "L" ? "Log" : tCode));
                                    string normDev = !string.IsNullOrEmpty(devPath) ? NormalizePath(devPath) : "";

                                    if (!string.IsNullOrEmpty(normDev) && seenPaths.Contains(normDev))
                                    {
                                        SsmsBackupHistoryEntry existing = entries.FirstOrDefault(x => string.Equals(NormalizePath(x.FullPath), normDev, StringComparison.OrdinalIgnoreCase));
                                        if (existing != null)
                                        {
                                            existing.Database = db;
                                            existing.BackupType = typeLabel;
                                            existing.Source = "Disco + SQL";
                                        }
                                        continue;
                                    }

                                    SsmsBackupHistoryEntry e = new SsmsBackupHistoryEntry();
                                    e.Database = db;
                                    e.SortDate = dt;
                                    e.Timestamp = dt > DateTime.MinValue ? dt.ToString("dd/MM/yyyy HH:mm") : "-";
                                    e.SizeBytes = sz;
                                    e.BackupType = typeLabel;
                                    e.FullPath = devPath;
                                    e.FileName = !string.IsNullOrEmpty(devPath) ? Path.GetFileName(devPath) : (db + ".bak");
                                    e.Source = File.Exists(devPath) ? "Disco + SQL" : "SQL (msdb)";
                                    entries.Add(e);
                                }
                            }
                        }
                    }
                }
                catch { }

                entries = entries.OrderByDescending(x => x.SortDate).Take(120).ToList();

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (freshDbs.Count > 0)
                        _ssmsOnlineDatabases = freshDbs;

                    _ssmsAllBackupEntries = entries;

                    if (string.IsNullOrWhiteSpace(_ssmsSelectedBackupDb) ||
                        (!_ssmsOnlineDatabases.Any(d => string.Equals(d, _ssmsSelectedBackupDb, StringComparison.OrdinalIgnoreCase)) && _ssmsOnlineDatabases.Count > 0))
                    {
                        string firstUserDb = _ssmsOnlineDatabases.FirstOrDefault(d =>
                            !string.Equals(d, "master", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(d, "tempdb", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(d, "model", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(d, "msdb", StringComparison.OrdinalIgnoreCase));
                        _ssmsSelectedBackupDb = firstUserDb ?? _ssmsOnlineDatabases.FirstOrDefault() ?? "master";
                    }

                    RenderizarColunaHistoricoBackupsSsms();
                    RenderizarCardsBancosBackupSsms();
                    RenderizarBackupsDoBancoSelecionadoSsms();
                }));
            });
        }

        private void RenderizarColunaHistoricoBackupsSsms()
        {
            if (_ssmsBackupHistoryListPanel == null) return;
            _ssmsBackupHistoryListPanel.Children.Clear();

            long totalBytes = _ssmsAllBackupEntries.Sum(x => x.SizeBytes);
            if (_ssmsBackupHistoryCountText != null)
            {
                _ssmsBackupHistoryCountText.Text = string.Format("{0} registro(s) • {1}",
                    _ssmsAllBackupEntries.Count, FormatarPesoBackup(totalBytes));
            }

            if (_ssmsAllBackupEntries.Count == 0)
            {
                _ssmsBackupHistoryListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhum backup encontrado.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(2, 6, 2, 0)
                });
                return;
            }

            foreach (SsmsBackupHistoryEntry e in _ssmsAllBackupEntries.Take(40))
            {
                SsmsBackupHistoryEntry cap = e;
                Border row = new Border
                {
                    Background = UiTheme.BgInput,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand,
                    ToolTip = cap.FullPath
                };
                row.MouseEnter += delegate { row.BorderBrush = UiTheme.AccentLightBlue; };
                row.MouseLeave += delegate { row.BorderBrush = UiTheme.BorderSubtle; };
                row.MouseLeftButtonUp += delegate
                {
                    if (!string.IsNullOrWhiteSpace(cap.Database))
                    {
                        _ssmsSelectedBackupDb = cap.Database;
                        RenderizarCardsBancosBackupSsms();
                        RenderizarBackupsDoBancoSelecionadoSsms();
                    }
                };

                StackPanel sp = new StackPanel();
                DockPanel top = new DockPanel();
                TextBlock sz = new TextBlock
                {
                    Text = FormatarPesoBackup(cap.SizeBytes),
                    Foreground = UiTheme.AccentGreen,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(sz, Dock.Right);
                top.Children.Add(sz);

                top.Children.Add(new TextBlock
                {
                    Text = cap.Database,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(top);

                sp.Children.Add(new TextBlock
                {
                    Text = cap.FileName,
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 10,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                sp.Children.Add(new TextBlock
                {
                    Text = cap.Timestamp + " • " + cap.BackupType,
                    Foreground = UiTheme.TextMuted,
                    FontSize = 9.5,
                    Margin = new Thickness(0, 1, 0, 0)
                });

                row.Child = sp;
                _ssmsBackupHistoryListPanel.Children.Add(row);
            }
        }

        private void RenderizarCardsBancosBackupSsms()
        {
            if (_ssmsBackupDbCardsPanel == null) return;
            _ssmsBackupDbCardsPanel.Children.Clear();

            string f = (_ssmsBackupDbFilter ?? "").Trim().ToLowerInvariant();
            List<string> dbs = _ssmsOnlineDatabases
                .Where(d => string.IsNullOrEmpty(f) || d.ToLowerInvariant().Contains(f))
                .ToList();

            if (_ssmsBackupDbCountText != null)
                _ssmsBackupDbCountText.Text = string.Format("{0} banco(s)", dbs.Count);

            if (dbs.Count == 0)
            {
                _ssmsBackupDbCardsPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhum banco mapeado encontrado para o filtro atual.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 12,
                    Margin = new Thickness(4, 10, 4, 0)
                });
                return;
            }

            foreach (string db in dbs)
            {
                string capDb = db;
                bool isSelected = string.Equals(capDb, _ssmsSelectedBackupDb, StringComparison.OrdinalIgnoreCase);
                List<SsmsBackupHistoryEntry> dbBackups = _ssmsAllBackupEntries.Where(x => BackupPertenceAoBanco(x, capDb)).ToList();
                SsmsBackupHistoryEntry latest = dbBackups.FirstOrDefault();

                Border card = new Border
                {
                    Background = isSelected ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#13233A" : "#E0F2FE") : UiTheme.BgWindow,
                    BorderBrush = isSelected ? UiTheme.AccentLightBlue : UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(isSelected ? 1.6 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 8),
                    Cursor = Cursors.Hand
                };

                Grid cg = new Grid();
                cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                DockPanel top = new DockPanel();
                Border cntPill = new Border
                {
                    Background = UiTheme.TagBg,
                    BorderBrush = dbBackups.Count > 0 ? UiTheme.AccentGreen : UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(7, 2, 7, 2),
                    VerticalAlignment = VerticalAlignment.Center
                };
                cntPill.Child = new TextBlock
                {
                    Text = string.Format("{0} .bak", dbBackups.Count),
                    Foreground = dbBackups.Count > 0 ? UiTheme.AccentGreen : UiTheme.TextMuted,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(cntPill, Dock.Right);
                top.Children.Add(cntPill);

                StackPanel nameCol = new StackPanel();
                nameCol.Children.Add(new TextBlock
                {
                    Text = capDb,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                nameCol.Children.Add(new TextBlock
                {
                    Text = latest != null
                        ? string.Format("Último backup: {0} ({1})", latest.Timestamp, FormatarPesoBackup(latest.SizeBytes))
                        : "Nenhum backup registrado ainda",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 10.5,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                top.Children.Add(nameCol);

                Grid.SetRow(top, 0);
                cg.Children.Add(top);

                // Acoes do card: Realizar backup | Voltar backup
                StackPanel btnRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 9, 0, 0)
                };

                Button btnDoBackup = UiTheme.CreateActionButton("💾 Realizar backup", "#059669", "#10B981");
                btnDoBackup.Height = 28;
                btnDoBackup.FontSize = 11;
                btnDoBackup.Padding = new Thickness(10, 0, 10, 0);
                btnDoBackup.Margin = new Thickness(0, 0, 8, 0);
                btnDoBackup.Click += delegate(object s, RoutedEventArgs ev)
                {
                    ev.Handled = true;
                    _ssmsSelectedBackupDb = capDb;
                    RenderizarCardsBancosBackupSsms();
                    RenderizarBackupsDoBancoSelecionadoSsms();
                    ExecutarBackupBancoDiretoSsmsAsync(capDb);
                };
                btnRow.Children.Add(btnDoBackup);

                Button btnRestoreBackup = UiTheme.CreateActionButton("↺ Voltar backup", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnRestoreBackup.Height = 28;
                btnRestoreBackup.FontSize = 11;
                btnRestoreBackup.Padding = new Thickness(10, 0, 10, 0);
                btnRestoreBackup.Click += delegate(object s, RoutedEventArgs ev)
                {
                    ev.Handled = true;
                    _ssmsSelectedBackupDb = capDb;
                    RenderizarCardsBancosBackupSsms();
                    RenderizarBackupsDoBancoSelecionadoSsms();
                    AbrirFluxoVoltarBackupBanco(capDb);
                };
                btnRow.Children.Add(btnRestoreBackup);

                Grid.SetRow(btnRow, 1);
                cg.Children.Add(btnRow);

                card.Child = cg;
                card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
                {
                    if (OrigemDentroDeBotao(ev.OriginalSource as DependencyObject, card))
                        return;
                    _ssmsSelectedBackupDb = capDb;
                    RenderizarCardsBancosBackupSsms();
                    RenderizarBackupsDoBancoSelecionadoSsms();
                };

                _ssmsBackupDbCardsPanel.Children.Add(card);
            }
        }

        private void RenderizarBackupsDoBancoSelecionadoSsms()
        {
            if (_ssmsBackupSelectedDbListPanel == null) return;
            _ssmsBackupSelectedDbListPanel.Children.Clear();

            string db = _ssmsSelectedBackupDb ?? "";
            if (string.IsNullOrWhiteSpace(db))
            {
                if (_ssmsBackupSelectedDbTitle != null) _ssmsBackupSelectedDbTitle.Text = "Backups do Banco";
                if (_ssmsBackupSelectedDbSub != null) _ssmsBackupSelectedDbSub.Text = "Clique em um banco ao lado para listar seus backups.";
                return;
            }

            List<SsmsBackupHistoryEntry> list = _ssmsAllBackupEntries.Where(x => BackupPertenceAoBanco(x, db)).ToList();
            long totalBytes = list.Sum(x => x.SizeBytes);

            if (_ssmsBackupSelectedDbTitle != null)
                _ssmsBackupSelectedDbTitle.Text = "Backups de " + db;
            if (_ssmsBackupSelectedDbSub != null)
                _ssmsBackupSelectedDbSub.Text = string.Format("{0} arquivo(s) encontrados • Peso somado: {1}", list.Count, FormatarPesoBackup(totalBytes));

            if (list.Count == 0)
            {
                _ssmsBackupSelectedDbListPanel.Children.Add(new TextBlock
                {
                    Text = string.Format("O banco [{0}] ainda não possui backups (.bak) listados na pasta configurada ou no histórico msdb.\n\nUse \"💾 Realizar backup\" no card do banco para gerar um novo arquivo.", db),
                    Foreground = UiTheme.TextMuted,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 12, 4, 0)
                });
                return;
            }

            foreach (SsmsBackupHistoryEntry item in list)
            {
                SsmsBackupHistoryEntry cap = item;
                bool existsOnDisk = !string.IsNullOrEmpty(cap.FullPath) && File.Exists(cap.FullPath);

                Border row = new Border
                {
                    Background = UiTheme.BgWindow,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                StackPanel sp = new StackPanel();

                DockPanel top = new DockPanel();
                Border sizePill = new Border
                {
                    Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5"),
                    BorderBrush = UiTheme.AccentGreen,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 2, 8, 2),
                    VerticalAlignment = VerticalAlignment.Center
                };
                sizePill.Child = new TextBlock
                {
                    Text = FormatarPesoBackup(cap.SizeBytes),
                    Foreground = UiTheme.IsDark ? UiTheme.BrushFromHex("#6EE7B7") : UiTheme.BrushFromHex("#047857"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(sizePill, Dock.Right);
                top.Children.Add(sizePill);

                top.Children.Add(new TextBlock
                {
                    Text = cap.FileName,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });
                sp.Children.Add(top);

                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}  •  {1}  •  {2}", cap.Timestamp, cap.BackupType, existsOnDisk ? "Disponível em disco" : cap.Source),
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 10.5,
                    Margin = new Thickness(0, 3, 0, 0)
                });

                if (!string.IsNullOrEmpty(cap.FullPath))
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = cap.FullPath,
                        Foreground = UiTheme.TextMuted,
                        FontSize = 10,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = cap.FullPath,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                StackPanel actions = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 8, 0, 0)
                };

                Button btnRestoreThis = UiTheme.CreateActionButton("↺ Voltar este backup", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnRestoreThis.Height = 26;
                btnRestoreThis.FontSize = 10.5;
                btnRestoreThis.Padding = new Thickness(10, 0, 10, 0);
                btnRestoreThis.Margin = new Thickness(0, 0, 8, 0);
                btnRestoreThis.IsEnabled = !string.IsNullOrEmpty(cap.FullPath);
                btnRestoreThis.Click += delegate
                {
                    ExecutarRestoreBancoSsmsAsync(db, cap.FullPath);
                };
                actions.Children.Add(btnRestoreThis);

                Button btnDeleteBak = UiTheme.CreateActionButton("🗑 Deletar backup", "#991B1B", "#DC2626");
                btnDeleteBak.Height = 26;
                btnDeleteBak.FontSize = 10.5;
                btnDeleteBak.Padding = new Thickness(10, 0, 10, 0);
                btnDeleteBak.ToolTip = existsOnDisk
                    ? "Excluir permanentemente este arquivo .bak do disco (confirmação dupla)"
                    : "Arquivo físico não encontrado localmente para exclusão";
                btnDeleteBak.Click += delegate
                {
                    ConfirmarEDeletarBackupDuplo(cap);
                };
                actions.Children.Add(btnDeleteBak);

                sp.Children.Add(actions);
                row.Child = sp;
                _ssmsBackupSelectedDbListPanel.Children.Add(row);
            }
        }

        private void ConfirmarEDeletarBackupDuplo(SsmsBackupHistoryEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.FullPath))
            {
                StyledDialog.Info(this, "Deletar Backup", "Este registro não possui caminho físico de arquivo .bak.");
                return;
            }
            if (!File.Exists(entry.FullPath))
            {
                StyledDialog.Info(this,
                    "Arquivo não encontrado em disco",
                    "Este registro existe apenas no histórico do SQL Server (msdb) ou já foi removido do disco.",
                    entry.FullPath);
                return;
            }

            // Confirmacao 1 de 2
            bool firstConfirm = StyledDialog.AskYesNo(
                this,
                "Deletar Backup (Confirmação 1/2)",
                string.Format("Deseja deletar permanentemente o backup \"{0}\"?", entry.FileName),
                string.Format("• Banco: {0}\n• Tamanho: {1}\n• Data: {2}\n• Caminho: {3}\n\nEsta ação removerá o arquivo .bak do disco.",
                    entry.Database, FormatarPesoBackup(entry.SizeBytes), entry.Timestamp, entry.FullPath),
                "Continuar",
                "Cancelar");

            if (!firstConfirm) return;

            // Confirmacao 2 de 2 (dupla com toggle explicito)
            StyledDialog.DialogChoice secondConfirm = StyledDialog.AskWithToggle(
                this,
                "Confirmar Exclusão Definitiva (Confirmação 2/2)",
                string.Format("Atenção: o arquivo \"{0}\" será apagado definitivamente!", entry.FileName),
                "Marque a confirmação abaixo para liberar a exclusão permanente do backup (.bak). Não será possível desfazer.",
                "Sim, tenho certeza que desejo deletar este backup",
                false,
                "Deletar definitivamente",
                "#DC2626",
                "#EF4444");

            if (secondConfirm != StyledDialog.DialogChoice.Yes)
                return;

            try
            {
                File.Delete(entry.FullPath);
                RegistrarUsoFuncionalidade("deletou backup .bak no SSMS");
                RegistrarEventoHistoricoMonitoramento("Pastas", entry.Database ?? "SSMS",
                    string.Format("Backup deletado permanentemente: {0} ({1}).", entry.FileName, FormatarPesoBackup(entry.SizeBytes)));
                NotificarWindows("Backup Deletado", string.Format("Arquivo {0} removido com sucesso.", entry.FileName));
                CarregarHistoricoBackupsSsmsV2Async();
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Deletar Backup", "Não foi possível apagar o arquivo .bak.", ex.Message);
            }
        }

        private void ExecutarBackupBancoDiretoSsmsAsync(string dbName)
        {
            if (_ssmsBackupRunning || _ssmsRestoreRunning)
            {
                StyledDialog.Info(this, "Operação em Andamento", "Aguarde a conclusão do backup/restauração atual.");
                return;
            }

            string folder = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder) ?? DefaultSqlBackupFolder;
            folder = folder.TrimEnd('\\');
            string fileName = GerarNomeSugeridoBackup(dbName);
            string fullBakPath = Path.Combine(folder, fileName);
            bool useCompression = (_ssmsBackupCompressionChk != null && _ssmsBackupCompressionChk.IsChecked == true);

            bool confirm = StyledDialog.AskYesNo(
                this,
                "Realizar Backup (.bak)",
                string.Format("Deseja gerar um backup completo do banco [{0}] agora?", dbName),
                string.Format("• Arquivo destino:\n  {0}\n• Compressão: {1}", fullBakPath, useCompression ? "Ativada" : "Desativada"),
                "Iniciar Backup",
                "Cancelar");
            if (!confirm) return;

            _ssmsDatabase = dbName;
            _ssmsBackupFolder = folder;
            SalvarSsmsConexaoPref();

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);

            _ssmsBackupRunning = true;
            if (_ssmsBackupProgressBar != null)
            {
                _ssmsBackupProgressBar.Visibility = Visibility.Visible;
                _ssmsBackupProgressBar.IsIndeterminate = true;
                _ssmsBackupProgressBar.Value = 0;
            }
            if (_ssmsBackupStatusText != null)
            {
                _ssmsBackupStatusText.Foreground = UiTheme.AccentLightBlue;
                _ssmsBackupStatusText.Text = string.Format("Gerando backup de [{0}] em {1}...", dbName, fullBakPath);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                string err = null;
                try
                {
                    try { if (!Directory.Exists(folder)) Directory.CreateDirectory(folder); } catch { }
                    string safeDb = dbName.Replace("]", "]]");
                    string safePath = fullBakPath.Replace("'", "''");
                    string sqlWithComp = string.Format("BACKUP DATABASE [{0}] TO DISK = N'{1}' WITH COPY_ONLY, INIT, COMPRESSION, STATS = 5;", safeDb, safePath);
                    string sqlNoComp = string.Format("BACKUP DATABASE [{0}] TO DISK = N'{1}' WITH COPY_ONLY, INIT, STATS = 5;", safeDb, safePath);

                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.InfoMessage += delegate(object s, SqlInfoMessageEventArgs args)
                        {
                            Match pm = Regex.Match(args.Message ?? "", @"(\d{1,3})\s+percent", RegexOptions.IgnoreCase);
                            if (pm.Success)
                            {
                                int pct;
                                if (int.TryParse(pm.Groups[1].Value, out pct))
                                {
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        if (_ssmsBackupProgressBar != null)
                                        {
                                            _ssmsBackupProgressBar.IsIndeterminate = false;
                                            _ssmsBackupProgressBar.Value = Math.Min(100, Math.Max(0, pct));
                                        }
                                        if (_ssmsBackupStatusText != null)
                                            _ssmsBackupStatusText.Text = string.Format("Backup de [{0}] em andamento: {1}%...", dbName, pct);
                                    }));
                                }
                            }
                        };
                        conn.Open();
                        try
                        {
                            using (SqlCommand cmd = new SqlCommand(useCompression ? sqlWithComp : sqlNoComp, conn))
                            {
                                cmd.CommandTimeout = 0;
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (SqlException sqlEx)
                        {
                            if (useCompression && sqlEx.Message.IndexOf("COMPRESSION", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                using (SqlCommand cmd2 = new SqlCommand(sqlNoComp, conn))
                                {
                                    cmd2.CommandTimeout = 0;
                                    cmd2.ExecuteNonQuery();
                                }
                            }
                            else throw;
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }
                sw.Stop();
                long finalSize = 0;
                try { if (File.Exists(fullBakPath)) finalSize = new FileInfo(fullBakPath).Length; } catch { }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsBackupRunning = false;
                    if (!string.IsNullOrEmpty(err))
                    {
                        if (_ssmsBackupProgressBar != null) _ssmsBackupProgressBar.Visibility = Visibility.Collapsed;
                        if (_ssmsBackupStatusText != null)
                        {
                            _ssmsBackupStatusText.Foreground = UiTheme.AccentRed;
                            _ssmsBackupStatusText.Text = "Erro no backup: " + err;
                        }
                        StyledDialog.Info(this, "Erro no Backup (.bak)", "Falha ao gerar backup de [" + dbName + "].", err);
                        return;
                    }

                    if (_ssmsBackupProgressBar != null) { _ssmsBackupProgressBar.IsIndeterminate = false; _ssmsBackupProgressBar.Value = 100; }
                    string szStr = finalSize > 0 ? FormatarPesoBackup(finalSize) : "-";
                    if (_ssmsBackupStatusText != null)
                    {
                        _ssmsBackupStatusText.Foreground = UiTheme.AccentGreen;
                        _ssmsBackupStatusText.Text = string.Format("✓ Backup de [{0}] concluído em {1:0.0}s ({2})!", dbName, sw.Elapsed.TotalSeconds, szStr);
                    }
                    RegistrarUsoFuncionalidade("realizou backup no SSMS integrado");
                    RegistrarEventoHistoricoMonitoramento("Pastas", dbName, string.Format("Backup gerado: {0} ({1}).", fileName, szStr));
                    NotificarWindows("Backup Concluído", string.Format("Backup de {0} gerado ({1}).", dbName, szStr));
                    CarregarHistoricoBackupsSsmsV2Async();
                }));
            });
        }

        private void AbrirFluxoVoltarBackupBanco(string dbName)
        {
            List<SsmsBackupHistoryEntry> dbBaks = _ssmsAllBackupEntries
                .Where(x => BackupPertenceAoBanco(x, dbName) && !string.IsNullOrEmpty(x.FullPath))
                .ToList();

            if (dbBaks.Count > 0)
            {
                Window dlg = new Window();
                dlg.Title = "Voltar Backup — " + dbName;
                dlg.Width = 560;
                dlg.SizeToContent = SizeToContent.Height;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                dlg.Owner = this;
                dlg.Background = UiTheme.BgWindow;

                Border shell = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(18) };
                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("Escolha qual arquivo .bak deseja restaurar em [{0}]:", dbName),
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                ComboBox cmbBak = new ComboBox { Height = 32, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
                foreach (SsmsBackupHistoryEntry b in dbBaks)
                    cmbBak.Items.Add(string.Format("{0}  ({1} • {2})", b.FileName, FormatarPesoBackup(b.SizeBytes), b.Timestamp));
                cmbBak.SelectedIndex = 0;
                sp.Children.Add(cmbBak);

                string chosenPath = null;
                bool browseOther = false;

                DockPanel footer = new DockPanel();
                Button btnBrowse = UiTheme.CreateActionButton("Selecionar outro .bak...", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnBrowse.Height = 30; btnBrowse.Padding = new Thickness(12, 0, 12, 0);
                btnBrowse.Click += delegate { browseOther = true; dlg.Close(); };
                DockPanel.SetDock(btnBrowse, Dock.Left);
                footer.Children.Add(btnBrowse);

                StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnCancel.Height = 30; btnCancel.Padding = new Thickness(12, 0, 12, 0); btnCancel.Margin = new Thickness(0, 0, 8, 0);
                btnCancel.Click += delegate { dlg.Close(); };

                Button btnGo = UiTheme.CreateActionButton("↺ Voltar backup", "#D97706", "#F59E0B");
                btnGo.Height = 30; btnGo.Padding = new Thickness(14, 0, 14, 0);
                btnGo.Click += delegate
                {
                    if (cmbBak.SelectedIndex >= 0 && cmbBak.SelectedIndex < dbBaks.Count)
                        chosenPath = dbBaks[cmbBak.SelectedIndex].FullPath;
                    dlg.Close();
                };
                rightBtns.Children.Add(btnCancel);
                rightBtns.Children.Add(btnGo);
                footer.Children.Add(rightBtns);
                sp.Children.Add(footer);

                shell.Child = sp;
                dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
                dlg.ShowDialog();

                if (!string.IsNullOrEmpty(chosenPath))
                {
                    ExecutarRestoreBancoSsmsAsync(dbName, chosenPath);
                    return;
                }
                if (!browseOther) return;
            }

            Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
            ofd.Title = "Selecionar arquivo .bak para restaurar em " + dbName;
            ofd.Filter = "Backup SQL Server (*.bak)|*.bak|Todos os arquivos (*.*)|*.*";
            string initDir = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder);
            if (!string.IsNullOrEmpty(initDir) && Directory.Exists(initDir)) ofd.InitialDirectory = initDir;
            if (ofd.ShowDialog(this) == true && !string.IsNullOrEmpty(ofd.FileName))
                ExecutarRestoreBancoSsmsAsync(dbName, ofd.FileName);
        }

        private void ExecutarRestoreBancoSsmsAsync(string dbName, string bakPath)
        {
            if (_ssmsBackupRunning || _ssmsRestoreRunning)
            {
                StyledDialog.Info(this, "Operação em Andamento", "Aguarde a conclusão da operação atual.");
                return;
            }

            StyledDialog.DialogChoice confirm = StyledDialog.AskWithToggle(
                this,
                "Confirmar Restauração de Backup",
                string.Format("Deseja voltar o backup para o banco [{0}]?", dbName),
                string.Format("• Arquivo .bak:\n  {0}\n\nATENÇÃO: Conexões ativas no banco [{1}] serão desconectadas (SINGLE_USER WITH ROLLBACK IMMEDIATE) e os dados atuais serão substituídos (WITH REPLACE).", bakPath, dbName),
                "Sim, desejo sobrescrever o banco atual com este backup",
                false,
                "Restaurar banco",
                "#D97706",
                "#F59E0B");

            if (confirm != StyledDialog.DialogChoice.Yes) return;

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);
            _ssmsRestoreRunning = true;
            if (_ssmsBackupProgressBar != null)
            {
                _ssmsBackupProgressBar.Visibility = Visibility.Visible;
                _ssmsBackupProgressBar.IsIndeterminate = true;
                _ssmsBackupProgressBar.Value = 0;
            }
            if (_ssmsBackupStatusText != null)
            {
                _ssmsBackupStatusText.Foreground = UiTheme.AccentAmber;
                _ssmsBackupStatusText.Text = string.Format("Restaurando [{0}] a partir de {1}...", dbName, Path.GetFileName(bakPath));
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                string err = null;
                try
                {
                    string safeDb = dbName.Replace("]", "]]");
                    string safePath = bakPath.Replace("'", "''");
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.InfoMessage += delegate(object s, SqlInfoMessageEventArgs args)
                        {
                            Match pm = Regex.Match(args.Message ?? "", @"(\d{1,3})\s+percent", RegexOptions.IgnoreCase);
                            if (pm.Success)
                            {
                                int pct;
                                if (int.TryParse(pm.Groups[1].Value, out pct))
                                {
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        if (_ssmsBackupProgressBar != null)
                                        {
                                            _ssmsBackupProgressBar.IsIndeterminate = false;
                                            _ssmsBackupProgressBar.Value = Math.Min(100, Math.Max(0, pct));
                                        }
                                        if (_ssmsBackupStatusText != null)
                                            _ssmsBackupStatusText.Text = string.Format("Restaurando [{0}]: {1}%...", dbName, pct);
                                    }));
                                }
                            }
                        };
                        conn.Open();
                        try
                        {
                            using (SqlCommand cmdSingle = new SqlCommand(string.Format("ALTER DATABASE [{0}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;", safeDb), conn))
                            {
                                cmdSingle.CommandTimeout = 60;
                                cmdSingle.ExecuteNonQuery();
                            }

                            using (SqlCommand cmdRest = new SqlCommand(string.Format("RESTORE DATABASE [{0}] FROM DISK = N'{1}' WITH REPLACE, RECOVERY, STATS = 5;", safeDb, safePath), conn))
                            {
                                cmdRest.CommandTimeout = 0;
                                cmdRest.ExecuteNonQuery();
                            }
                        }
                        finally
                        {
                            try
                            {
                                using (SqlCommand cmdMulti = new SqlCommand(string.Format("ALTER DATABASE [{0}] SET MULTI_USER;", safeDb), conn))
                                {
                                    cmdMulti.CommandTimeout = 60;
                                    cmdMulti.ExecuteNonQuery();
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }
                sw.Stop();

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsRestoreRunning = false;
                    if (!string.IsNullOrEmpty(err))
                    {
                        if (_ssmsBackupProgressBar != null) _ssmsBackupProgressBar.Visibility = Visibility.Collapsed;
                        if (_ssmsBackupStatusText != null)
                        {
                            _ssmsBackupStatusText.Foreground = UiTheme.AccentRed;
                            _ssmsBackupStatusText.Text = "Erro ao restaurar backup: " + err;
                        }
                        StyledDialog.Info(this, "Erro na Restauração", "Não foi possível restaurar o banco [" + dbName + "].", err);
                        return;
                    }

                    if (_ssmsBackupProgressBar != null) { _ssmsBackupProgressBar.IsIndeterminate = false; _ssmsBackupProgressBar.Value = 100; }
                    if (_ssmsBackupStatusText != null)
                    {
                        _ssmsBackupStatusText.Foreground = UiTheme.AccentGreen;
                        _ssmsBackupStatusText.Text = string.Format("✓ Banco [{0}] restaurado com sucesso em {1:0.0}s!", dbName, sw.Elapsed.TotalSeconds);
                    }
                    RegistrarUsoFuncionalidade("restaurou backup .bak no SSMS integrado");
                    RegistrarEventoHistoricoMonitoramento("Serviço", dbName, string.Format("Backup restaurado com sucesso: {0}.", Path.GetFileName(bakPath)));
                    NotificarWindows("Restauração Concluída", string.Format("Banco {0} restaurado com sucesso!", dbName));
                    CarregarHistoricoBackupsSsmsV2Async();
                }));
            });
        }

        // ====================================================================
        //  ITEM 4: FACILITADORES SQL (PROTHEUS) NO SSMS QUERIES
        // ====================================================================
        private class SsmsFacilitatorDef
        {
            public string Id;
            public string Label;
            public bool IsDictionary;
            public string InputPromptLabel;
            public string InputPlaceholder;

            public SsmsFacilitatorDef(string id, string label, bool isDict, string promptLbl, string ph)
            {
                Id = id;
                Label = label;
                IsDictionary = isDict;
                InputPromptLabel = promptLbl;
                InputPlaceholder = ph;
            }
        }

        private static List<SsmsFacilitatorDef> ObterFacilitadoresProtheus()
        {
            return new List<SsmsFacilitatorDef>
            {
                // Metadados SQL Server
                new SsmsFacilitatorDef("triggers", "Gatilhos", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),
                new SsmsFacilitatorDef("indexes", "Índices", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),
                new SsmsFacilitatorDef("columns", "Colunas", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),
                new SsmsFacilitatorDef("keys", "Chaves", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),
                new SsmsFacilitatorDef("constraints", "Restrições", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),
                new SsmsFacilitatorDef("stats", "Estatísticas", false, "Nome da tabela no SQL Server:", "Ex: SA1010"),

                // Dicionario Protheus
                new SsmsFacilitatorDef("six", "SIX (Índices)", true, "Tabela / Alias Protheus:", "Ex: SA1 ou SA1010"),
                new SsmsFacilitatorDef("sx1", "SX1 (Perguntes)", true, "Grupo de Perguntes (X1_GRUPO):", "Ex: MTR430 ou FIN040"),
                new SsmsFacilitatorDef("sx2", "SX2 (Tabelas)", true, "Tabela / Alias Protheus (X2_CHAVE):", "Ex: SA1 ou SB1"),
                new SsmsFacilitatorDef("sx3", "SX3 (Campos)", true, "Tabela / Alias Protheus (X3_ARQUIVO):", "Ex: SA1 ou SC5"),
                new SsmsFacilitatorDef("sx5", "SX5 (Tabelas genéricas)", true, "Código da Tabela Genérica (X5_TABELA):", "Ex: 12, 01, 02"),
                new SsmsFacilitatorDef("sx6", "SX6 (Parâmetros)", true, "Nome ou trecho do Parâmetro (X6_VAR):", "Ex: MV_LOCALIZ ou MV_"),
                new SsmsFacilitatorDef("sx7", "SX7 (Gatilhos)", true, "Tabela ou Campo origem (X7_CAMPO):", "Ex: SA1 ou A1_COD"),
                new SsmsFacilitatorDef("sx9", "SX9 (Relacionamentos)", true, "Tabela / Alias (X9_DOM / X9_CDOM):", "Ex: SA1 ou SC5"),
                new SsmsFacilitatorDef("sxa", "SXA (Abas)", true, "Tabela / Alias Protheus (XA_ALIAS):", "Ex: SA1 ou SB1"),
                new SsmsFacilitatorDef("sxb", "SXB (Consultas padrão)", true, "Código da Consulta Padrão (XB_ALIAS):", "Ex: SA1 ou SB1")
            };
        }

        private void AbrirModalAdicionarFacilitadoresSsms()
        {
            CarregarPreferenciasFacilitadoresSsms();

            Window dlg = new Window();
            dlg.Title = "Adicionar Facilitadores";
            dlg.Width = 460;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Owner = this;
            dlg.Background = UiTheme.BgWindow;

            Border shell = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(18) };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "Pacotes de Facilitadores SQL",
                Foreground = UiTheme.TextPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold
            });
            sp.Children.Add(new TextBlock
            {
                Text = "Ative pacotes de tags rápidas abaixo da barra Executar (F5) para montar consultas prontas de estrutura e dicionário.",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 14)
            });

            Border protCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 14)
            };
            CheckBox chkProtheus = new CheckBox
            {
                IsChecked = _ssmsFacilitatorProtheusEnabled,
                Foreground = UiTheme.TextPrimary,
                VerticalContentAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand
            };
            StackPanel chkSp = new StackPanel { Margin = new Thickness(6, -1, 0, 0) };
            chkSp.Children.Add(new TextBlock
            {
                Text = "Protheus (Estrutura SQL + Dicionário SIX / SX1 a SXB)",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold
            });
            chkSp.Children.Add(new TextBlock
            {
                Text = "Adiciona tags rápidas para Gatilhos, Índices, Colunas, Chaves, Restrições, Estatísticas e dicionário completo (SIX, SX1, SX2, SX3, SX5, SX6, SX7, SX9, SXA e SXB) com flag automática de D_E_L_E_T_ = ''.",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });
            chkProtheus.Content = chkSp;
            protCard.Child = chkProtheus;
            sp.Children.Add(protCard);

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 30; btnCancel.Padding = new Thickness(12, 0, 12, 0); btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Aplicar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSave.Height = 30; btnSave.Padding = new Thickness(16, 0, 16, 0);
            btnSave.Click += delegate
            {
                _ssmsFacilitatorProtheusEnabled = (chkProtheus.IsChecked == true);
                SalvarPreferenciasFacilitadoresSsms();
                RenderizarBarraFacilitadoresSsms();
                RegistrarUsoFuncionalidade(_ssmsFacilitatorProtheusEnabled ? "ativou facilitadores Protheus no SSMS" : "desativou facilitadores Protheus no SSMS");
                dlg.Close();
            };
            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            sp.Children.Add(footer);

            shell.Child = sp;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();
        }

        private void RenderizarBarraFacilitadoresSsms()
        {
            if (_ssmsFacilitatorsBarHost == null) return;
            CarregarPreferenciasFacilitadoresSsms();

            if (!_ssmsFacilitatorProtheusEnabled)
            {
                _ssmsFacilitatorsBarHost.Child = null;
                _ssmsFacilitatorsBarHost.Visibility = Visibility.Collapsed;
                return;
            }

            WrapPanel wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            TextBlock lblGrp = new TextBlock
            {
                Text = "Protheus:",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 4)
            };
            wrap.Children.Add(lblGrp);

            foreach (SsmsFacilitatorDef def in ObterFacilitadoresProtheus())
            {
                SsmsFacilitatorDef cap = def;
                string accentHex = cap.IsDictionary ? "#10B981" : "#38BDF8";
                Brush accentBrush = UiTheme.BrushFromHex(accentHex);

                Border tag = new Border
                {
                    Background = UiTheme.TagBg,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(0, 0, 5, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = "Clique para informar a tabela e montar a query de " + cap.Label
                };
                TextBlock txt = new TextBlock
                {
                    Text = cap.Label,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold
                };
                tag.Child = txt;
                tag.MouseEnter += delegate { tag.BorderBrush = accentBrush; txt.Foreground = accentBrush; };
                tag.MouseLeave += delegate { tag.BorderBrush = UiTheme.BorderSubtle; txt.Foreground = UiTheme.TextPrimary; };
                tag.MouseLeftButtonUp += delegate { AbrirModalMontarQueryFacilitador(cap); };
                wrap.Children.Add(tag);
            }

            _ssmsFacilitatorsBarHost.Child = wrap;
            _ssmsFacilitatorsBarHost.Visibility = Visibility.Visible;
        }

        private string DetectarSufixoDicionarioNoBancoAtual()
        {
            if (!string.IsNullOrWhiteSpace(_ssmsFacilitatorLastSuffix))
                return _ssmsFacilitatorLastSuffix;
            try
            {
                string curDb = (_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(_ssmsDbCombo.Text)) ? _ssmsDbCombo.Text.Trim() : _ssmsDatabase;
                string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, curDb, _ssmsEncryptionMode, _ssmsTrustServerCert);
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();
                    using (SqlCommand cmd = new SqlCommand("SELECT TOP 1 name FROM sys.tables WHERE name LIKE 'SX2%' AND LEN(name) >= 6 ORDER BY name;", conn))
                    {
                        cmd.CommandTimeout = 3;
                        object o = cmd.ExecuteScalar();
                        if (o != null && o != DBNull.Value)
                        {
                            string t = o.ToString().Trim();
                            if (t.Length > 3)
                            {
                                _ssmsFacilitatorLastSuffix = t.Substring(3);
                                return _ssmsFacilitatorLastSuffix;
                            }
                        }
                    }
                }
            }
            catch { }
            return "990";
        }

        private void AbrirModalMontarQueryFacilitador(SsmsFacilitatorDef def)
        {
            string detectedSuffix = def.IsDictionary ? DetectarSufixoDicionarioNoBancoAtual() : "";

            Window dlg = new Window();
            dlg.Title = "Facilitador Protheus — " + def.Label;
            dlg.Width = 460;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Owner = this;
            dlg.Background = UiTheme.BgWindow;

            Border shell = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(18) };
            StackPanel sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = def.Label,
                Foreground = UiTheme.TextPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold
            });
            sp.Children.Add(new TextBlock
            {
                Text = def.InputPromptLabel,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 5)
            });

            TextBox txtTable = new TextBox
            {
                Text = _ssmsFacilitatorLastTable ?? "",
                Height = 32,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = def.InputPlaceholder
            };
            sp.Children.Add(txtTable);

            sp.Children.Add(new TextBlock
            {
                Text = def.InputPlaceholder,
                Foreground = UiTheme.TextMuted,
                FontSize = 10.5,
                Margin = new Thickness(0, 3, 0, 10)
            });

            TextBox txtSuffix = null;
            if (def.IsDictionary)
            {
                DockPanel sufDock = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                TextBlock lblSuf = new TextBlock
                {
                    Text = "Sufixo da empresa no dicionário (ex: 990, 010):",
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                DockPanel.SetDock(lblSuf, Dock.Left);
                sufDock.Children.Add(lblSuf);

                txtSuffix = new TextBox
                {
                    Text = detectedSuffix,
                    Width = 84,
                    Height = 28,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 12,
                    Background = UiTheme.BgInput,
                    Foreground = UiTheme.TextPrimary,
                    CaretBrush = UiTheme.AccentLightBlue,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    TextAlignment = TextAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(txtSuffix, Dock.Right);
                sufDock.Children.Add(txtSuffix);
                sp.Children.Add(sufDock);
            }

            // Flag marcada por padrao: Retirada deletados (D_E_L_E_T_ = '')
            CheckBox chkRetirarDeletados = new CheckBox
            {
                IsChecked = _ssmsFacilitatorRemoveDeleted,
                Content = "Retirada deletados (acrescenta D_E_L_E_T_ = '')",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 14),
                Cursor = Cursors.Hand
            };
            sp.Children.Add(chkRetirarDeletados);

            bool shouldRun = false;
            bool confirmed = false;

            Action<bool> apply = delegate(bool runNow)
            {
                string rawVal = (txtTable.Text ?? "").Trim();
                if (string.IsNullOrEmpty(rawVal) && !def.IsDictionary)
                {
                    StyledDialog.Info(dlg, "Informe a tabela", "Digite o nome da tabela para montar a consulta.");
                    return;
                }
                _ssmsFacilitatorLastTable = rawVal;
                if (txtSuffix != null && !string.IsNullOrWhiteSpace(txtSuffix.Text))
                    _ssmsFacilitatorLastSuffix = txtSuffix.Text.Trim();
                _ssmsFacilitatorRemoveDeleted = (chkRetirarDeletados.IsChecked == true);
                SalvarPreferenciasFacilitadoresSsms();

                string suffix = txtSuffix != null ? (txtSuffix.Text ?? "").Trim() : "";
                string sql = GerarSqlFacilitadorProtheus(def.Id, rawVal, suffix, _ssmsFacilitatorRemoveDeleted);
                if (_ssmsEditorBox != null)
                {
                    _ssmsEditorBox.Text = sql;
                    _ssmsLastEditorText = sql;
                }
                confirmed = true;
                shouldRun = runNow;
                dlg.Close();
            };

            txtTable.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.Key == Key.Enter) { ev.Handled = true; apply(false); }
            };

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 30; btnCancel.Padding = new Thickness(12, 0, 12, 0); btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnMount = UiTheme.CreateActionButton("Montar Query", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnMount.Height = 30; btnMount.Padding = new Thickness(14, 0, 14, 0); btnMount.Margin = new Thickness(0, 0, 8, 0);
            btnMount.Click += delegate { apply(false); };

            Button btnMountRun = UiTheme.CreateActionButton("▶ Montar e Executar", "#059669", "#10B981");
            btnMountRun.Height = 30; btnMountRun.Padding = new Thickness(14, 0, 14, 0);
            btnMountRun.Click += delegate { apply(true); };

            footer.Children.Add(btnCancel);
            footer.Children.Add(btnMount);
            footer.Children.Add(btnMountRun);
            sp.Children.Add(footer);

            shell.Child = sp;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.Loaded += delegate { txtTable.Focus(); txtTable.SelectAll(); };
            dlg.ShowDialog();

            if (confirmed && shouldRun)
                ExecutarQueriesSsmsAsync();
        }

        private static string GerarSqlFacilitadorProtheus(string id, string rawInput, string suffix, bool removeDeleted)
        {
            string input = (rawInput ?? "").Trim().Replace("'", "''");
            string upper = input.ToUpperInvariant();
            string alias3 = upper.Length >= 3 ? upper.Substring(0, 3) : upper;

            // Se o usuario digitou uma tabela fisica como SA1010 e nao informou sufixo, aproveita '010'
            string empSuffix = (suffix ?? "").Trim();
            if (string.IsNullOrEmpty(empSuffix))
            {
                if (upper.Length == 6 && char.IsDigit(upper[3]) && char.IsDigit(upper[4]) && char.IsDigit(upper[5]))
                    empSuffix = upper.Substring(3, 3);
                else
                    empSuffix = "990";
            }

            string delAnd = removeDeleted ? "\r\n   AND D_E_L_E_T_ = ''" : "";
            string delWhere = removeDeleted ? "\r\n WHERE D_E_L_E_T_ = ''" : "";

            switch ((id ?? "").ToLowerInvariant())
            {
                case "triggers":
                    return string.Format(
@"-- Gatilhos (Triggers) SQL Server da tabela {0}
SELECT
    t.name AS TriggerName,
    OBJECT_NAME(t.parent_id) AS TableName,
    CASE WHEN t.is_disabled = 1 THEN 'DESATIVADO' ELSE 'ATIVO' END AS Status,
    t.is_instead_of_trigger AS InsteadOf,
    t.create_date,
    t.modify_date,
    OBJECT_DEFINITION(t.object_id) AS Definition
FROM sys.triggers t
WHERE t.parent_id = OBJECT_ID('{0}')
ORDER BY t.name;", upper);

                case "indexes":
                    return string.Format(
@"-- Índices SQL Server da tabela {0}
SELECT
    i.name AS IndexName,
    i.type_desc AS IndexType,
    i.is_primary_key AS IsPK,
    i.is_unique AS IsUnique,
    i.is_disabled AS IsDisabled,
    STUFF((
        SELECT ', ' + c.name + CASE WHEN ic.is_descending_key = 1 THEN ' DESC' ELSE '' END
        FROM sys.index_columns ic
        INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0
        ORDER BY ic.key_ordinal
        FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS KeyColumns,
    STUFF((
        SELECT ', ' + c.name
        FROM sys.index_columns ic
        INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 1
        ORDER BY ic.index_column_id
        FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS IncludedColumns
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID('{0}')
  AND i.name IS NOT NULL
ORDER BY i.is_primary_key DESC, i.name;", upper);

                case "columns":
                    return string.Format(
@"-- Colunas SQL Server da tabela {0}
SELECT
    c.column_id AS Ordem,
    c.name AS Coluna,
    ty.name AS Tipo,
    c.max_length AS TamanhoBytes,
    c.precision AS Precisao,
    c.scale AS Escala,
    c.is_nullable AS AceitaNull,
    c.is_identity AS IdentityCol,
    dc.definition AS ValorPadrao
FROM sys.columns c
INNER JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
WHERE c.object_id = OBJECT_ID('{0}')
ORDER BY c.column_id;", upper);

                case "keys":
                    return string.Format(
@"-- Chaves (PK, Unique e Foreign Keys) da tabela {0}
SELECT
    kc.name AS KeyName,
    kc.type_desc AS KeyType,
    OBJECT_NAME(kc.parent_object_id) AS TableName,
    NULL AS ReferencedTable
FROM sys.key_constraints kc
WHERE kc.parent_object_id = OBJECT_ID('{0}')
UNION ALL
SELECT
    fk.name AS KeyName,
    'FOREIGN_KEY_CONSTRAINT' AS KeyType,
    OBJECT_NAME(fk.parent_object_id) AS TableName,
    OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys fk
WHERE fk.parent_object_id = OBJECT_ID('{0}')
   OR fk.referenced_object_id = OBJECT_ID('{0}')
ORDER BY KeyType, KeyName;", upper);

                case "constraints":
                    return string.Format(
@"-- Restrições (CHECK e DEFAULT) da tabela {0}
SELECT
    cc.name AS ConstraintName,
    'CHECK' AS Tipo,
    COL_NAME(cc.parent_object_id, cc.parent_column_id) AS Coluna,
    cc.definition AS Definicao,
    cc.is_disabled AS Desativada
FROM sys.check_constraints cc
WHERE cc.parent_object_id = OBJECT_ID('{0}')
UNION ALL
SELECT
    dc.name AS ConstraintName,
    'DEFAULT' AS Tipo,
    COL_NAME(dc.parent_object_id, dc.parent_column_id) AS Coluna,
    dc.definition AS Definicao,
    0 AS Desativada
FROM sys.default_constraints dc
WHERE dc.parent_object_id = OBJECT_ID('{0}')
ORDER BY Tipo, ConstraintName;", upper);

                case "stats":
                    return string.Format(
@"-- Estatísticas SQL Server da tabela {0}
SELECT
    s.name AS StatsName,
    s.auto_created AS AutoCreated,
    s.user_created AS UserCreated,
    sp.last_updated AS UltimaAtualizacao,
    sp.rows AS Linhas,
    sp.rows_sampled AS LinhasAmostradas,
    sp.modification_counter AS ModificacoesDesdeUltimaColeta
FROM sys.stats s
CROSS APPLY sys.dm_db_stats_properties(s.object_id, s.stats_id) sp
WHERE s.object_id = OBJECT_ID('{0}')
ORDER BY sp.last_updated DESC;", upper);

                case "six":
                    return string.Format(
@"-- Dicionário Protheus: SIX (Índices)
SELECT INDICE, ORDEM, CHAVE, DESCRICAO, NICKNAME, SHOWPESQ, PROPRI
FROM SIX{0}
{1}
ORDER BY INDICE, ORDEM;",
                        empSuffix,
                        string.IsNullOrEmpty(alias3)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE INDICE = '{0}'{1}", alias3, delAnd));

                case "sx1":
                    return string.Format(
@"-- Dicionário Protheus: SX1 (Perguntes)
SELECT X1_GRUPO, X1_ORDEM, X1_PERGUNT, X1_VARIAVL, X1_TIPO, X1_TAMANHO, X1_DECIMAL, X1_GSC, X1_F3, X1_CNT01, X1_DEF01, X1_DEF02
FROM SX1{0}
{1}
ORDER BY X1_GRUPO, X1_ORDEM;",
                        empSuffix,
                        string.IsNullOrEmpty(upper)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE X1_GRUPO LIKE '{0}%'{1}", upper, delAnd));

                case "sx2":
                    return string.Format(
@"-- Dicionário Protheus: SX2 (Tabelas)
SELECT X2_CHAVE, X2_ARQUIVO, X2_NOME, X2_MODO, X2_MODOUN, X2_MODOEMP, X2_UNICO
FROM SX2{0}
{1}
ORDER BY X2_CHAVE;",
                        empSuffix,
                        string.IsNullOrEmpty(alias3)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE X2_CHAVE = '{0}'{1}", alias3, delAnd));

                case "sx3":
                    return string.Format(
@"-- Dicionário Protheus: SX3 (Campos)
SELECT X3_ARQUIVO, X3_ORDEM, X3_CAMPO, X3_TIPO, X3_TAMANHO, X3_DECIMAL, X3_TITULO, X3_DESCRIC, X3_PICTURE, X3_VALID, X3_F3, X3_RELACAO, X3_CONTEXT, X3_OBRIGAT
FROM SX3{0}
{1}
ORDER BY X3_ARQUIVO, X3_ORDEM;",
                        empSuffix,
                        string.IsNullOrEmpty(alias3)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE X3_ARQUIVO = '{0}'{1}", alias3, delAnd));

                case "sx5":
                    return string.Format(
@"-- Dicionário Protheus: SX5 (Tabelas Genéricas)
SELECT X5_FILIAL, X5_TABELA, X5_CHAVE, X5_DESCRI
FROM SX5{0}
{1}
ORDER BY X5_TABELA, X5_CHAVE;",
                        empSuffix,
                        string.IsNullOrEmpty(upper)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE X5_TABELA = '{0}'{1}", upper, delAnd));

                case "sx6":
                    return string.Format(
@"-- Dicionário Protheus: SX6 (Parâmetros)
SELECT X6_FIL, X6_VAR, X6_TIPO, X6_DESCRIC, X6_DESC1, X6_DESC2, X6_CONTEUD
FROM SX6{0}
{1}
ORDER BY X6_VAR, X6_FIL;",
                        empSuffix,
                        string.IsNullOrEmpty(upper)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE X6_VAR LIKE '%{0}%'{1}", upper, delAnd));

                case "sx7":
                    string sx7Cond;
                    if (string.IsNullOrEmpty(upper))
                    {
                        sx7Cond = removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "";
                    }
                    else if (upper.Contains("_"))
                    {
                        sx7Cond = string.Format("WHERE X7_CAMPO = '{0}'{1}", upper, delAnd);
                    }
                    else
                    {
                        // Se digitou alias de tabela (ex: SA1 -> prefixo A1_, ou Z01 -> Z01_)
                        string fieldPrefix = (alias3.Length == 3 && alias3[0] == 'S') ? (alias3.Substring(1) + "_") : (alias3 + "_");
                        sx7Cond = string.Format("WHERE (X7_CAMPO LIKE '{0}%' OR X7_ALIAS = '{1}'){2}", fieldPrefix, alias3, delAnd);
                    }
                    return string.Format(
@"-- Dicionário Protheus: SX7 (Gatilhos)
SELECT X7_CAMPO, X7_SEQUENC, X7_REGRA, X7_CDOMIN, X7_TIPO, X7_SEEK, X7_ALIAS, X7_ORDEM, X7_CHAVE, X7_CONDIC
FROM SX7{0}
{1}
ORDER BY X7_CAMPO, X7_SEQUENC;", empSuffix, sx7Cond);

                case "sx9":
                    return string.Format(
@"-- Dicionário Protheus: SX9 (Relacionamentos)
SELECT X9_DOM, X9_IDENT, X9_CDOM, X9_EXPDOM, X9_EXPCDOM, X9_PROPRI, X9_LIGDOM, X9_LIGCDOM, X9_ENABLE
FROM SX9{0}
{1}
ORDER BY X9_DOM, X9_CDOM;",
                        empSuffix,
                        string.IsNullOrEmpty(alias3)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE (X9_DOM = '{0}' OR X9_CDOM = '{0}'){1}", alias3, delAnd));

                case "sxa":
                    return string.Format(
@"-- Dicionário Protheus: SXA (Abas / Pastas Cadastrais)
SELECT XA_ALIAS, XA_ORDEM, XA_DESCRIC, XA_PROPRI, XA_AGRUP, XA_TIPO
FROM SXA{0}
{1}
ORDER BY XA_ALIAS, XA_ORDEM;",
                        empSuffix,
                        string.IsNullOrEmpty(alias3)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE XA_ALIAS = '{0}'{1}", alias3, delAnd));

                case "sxb":
                    return string.Format(
@"-- Dicionário Protheus: SXB (Consultas Padrão / F3)
SELECT XB_ALIAS, XB_TIPO, XB_SEQ, XB_COLUNA, XB_DESCRI, XB_CONTEM
FROM SXB{0}
{1}
ORDER BY XB_ALIAS, XB_TIPO, XB_SEQ;",
                        empSuffix,
                        string.IsNullOrEmpty(upper)
                            ? (removeDeleted ? "WHERE D_E_L_E_T_ = ''" : "")
                            : string.Format("WHERE XB_ALIAS LIKE '{0}%'{1}", upper, delAnd));

                default:
                    return string.Format("SELECT TOP 100 * FROM {0}{1};", upper, delWhere);
            }
        }
    }
}
