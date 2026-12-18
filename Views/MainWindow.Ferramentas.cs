using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private class SsmsHistoryEntry
        {
            public string Timestamp { get; set; }
            public string Server { get; set; }
            public string Database { get; set; }
            public string Sql { get; set; }
            public bool Success { get; set; }
            public string Summary { get; set; }
        }

        private class SsmsParsedBatch
        {
            public List<string> Statements = new List<string>();
            public bool HasUnterminatedTrailingSql = false;
        }

        private class SsmsResultSetInfo
        {
            public string TabTitle;
            public DataTable Table;
            public int QueryIndex;
        }

        private bool _isInSsmsSubView = false;
        private string _ssmsServer = "localhost";
        private bool _ssmsUseSqlAuth = false;
        private string _ssmsUser = "sa";
        private string _ssmsPassword = "";
        private string _ssmsDatabase = "master";
        private bool _ssmsConnected = false;
        private bool _ssmsExecuting = false;
        private SqlCommand _ssmsActiveCommand = null;
        private readonly object _ssmsCmdLock = new object();

        private List<SsmsHistoryEntry> _ssmsHistory = new List<SsmsHistoryEntry>();
        private List<SsmsResultSetInfo> _ssmsLastResults = new List<SsmsResultSetInfo>();
        private string _ssmsLastEditorText = "SELECT TOP 50 name, database_id, state_desc\r\nFROM sys.databases\r\nORDER BY name;";

        private ComboBox _ssmsServerCombo;
        private ComboBox _ssmsAuthCombo;
        private StackPanel _ssmsSqlCredsPanel;
        private TextBox _ssmsUserBox;
        private PasswordBox _ssmsPassBox;
        private ComboBox _ssmsDbCombo;
        private Button _ssmsConnectBtn;
        private Ellipse _ssmsStatusDot;
        private TextBlock _ssmsStatusText;
        private TextBox _ssmsEditorBox;
        private TextBlock _ssmsQueryCountBadgeText;
        private Border _ssmsQueryCountBadge;
        private Button _ssmsRunBtn;
        private Button _ssmsCancelBtn;
        private Button _ssmsExportCsvBtn;
        private TabControl _ssmsResultsTabs;
        private TextBox _ssmsMessagesBox;
        private TextBox _ssmsHistorySearchBox;
        private StackPanel _ssmsHistoryListPanel;
        private TextBlock _ssmsHistoryCountText;

        private string ObterCaminhoSsmsConnPref()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_conn.json") : null;
        }

        private string ObterCaminhoSsmsHistory()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_history.json") : null;
        }

        private void CarregarSsmsPreferenciasEHistorico()
        {
            try
            {
                string connPath = ObterCaminhoSsmsConnPref();
                if (!string.IsNullOrEmpty(connPath) && File.Exists(connPath))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    Dictionary<string, object> d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(connPath, Encoding.UTF8));
                    if (d != null)
                    {
                        if (d.ContainsKey("server") && d["server"] != null && !string.IsNullOrWhiteSpace(d["server"].ToString()))
                            _ssmsServer = d["server"].ToString().Trim();
                        if (d.ContainsKey("useSqlAuth") && d["useSqlAuth"] != null)
                            _ssmsUseSqlAuth = Convert.ToBoolean(d["useSqlAuth"]);
                        if (d.ContainsKey("user") && d["user"] != null)
                            _ssmsUser = d["user"].ToString().Trim();
                        if (d.ContainsKey("database") && d["database"] != null && !string.IsNullOrWhiteSpace(d["database"].ToString()))
                            _ssmsDatabase = d["database"].ToString().Trim();
                    }
                }
            }
            catch { }

            try
            {
                string histPath = ObterCaminhoSsmsHistory();
                if (!string.IsNullOrEmpty(histPath) && File.Exists(histPath))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    js.MaxJsonLength = 10 * 1024 * 1024;
                    List<SsmsHistoryEntry> loaded = js.Deserialize<List<SsmsHistoryEntry>>(File.ReadAllText(histPath, Encoding.UTF8));
                    if (loaded != null)
                        _ssmsHistory = loaded;
                }
            }
            catch { }
        }

        private void SalvarSsmsConexaoPref()
        {
            try
            {
                string connPath = ObterCaminhoSsmsConnPref();
                if (string.IsNullOrEmpty(connPath)) return;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["server"] = _ssmsServer ?? "localhost";
                d["useSqlAuth"] = _ssmsUseSqlAuth;
                d["user"] = _ssmsUser ?? "";
                d["database"] = _ssmsDatabase ?? "master";
                JavaScriptSerializer js = new JavaScriptSerializer();
                File.WriteAllText(connPath, js.Serialize(d), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarSsmsHistorico()
        {
            try
            {
                string histPath = ObterCaminhoSsmsHistory();
                if (string.IsNullOrEmpty(histPath)) return;
                if (_ssmsHistory.Count > 100)
                    _ssmsHistory = _ssmsHistory.Take(100).ToList();
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 10 * 1024 * 1024;
                File.WriteAllText(histPath, js.Serialize(_ssmsHistory), Encoding.UTF8);
            }
            catch { }
        }

        private void ShowFerramentasView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;

            if (_ssmsHistory.Count == 0)
                CarregarSsmsPreferenciasEHistorico();

            if (_isInSsmsSubView)
            {
                ShowSsmsIntegratedView();
                return;
            }

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border subBar = new Border();
            subBar.Background = UiTheme.BgWindow;
            subBar.Padding = new Thickness(20, 16, 20, 10);

            StackPanel headerStack = new StackPanel();
            headerStack.Children.Add(new TextBlock
            {
                Text = "Ferramentas Integradas",
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            headerStack.Children.Add(new TextBlock
            {
                Text = "Utilitários integrados diretamente no TOTVSHub para agilizar o dia a dia no Protheus",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0)
            });
            subBar.Child = headerStack;
            Grid.SetRow(subBar, 1);
            rootGrid.Children.Add(subBar);

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(20, 6, 20, 24)
            };

            WrapPanel toolsWrap = new WrapPanel { Orientation = Orientation.Horizontal };

            // Card principal: SSMS (SQL Server Management Studio integrado)
            Border ssmsCard = new Border();
            ssmsCard.Width = 370;
            ssmsCard.MinHeight = 168;
            ssmsCard.Background = UiTheme.BgCard;
            ssmsCard.BorderBrush = UiTheme.BorderSubtle;
            ssmsCard.BorderThickness = new Thickness(1);
            ssmsCard.CornerRadius = new CornerRadius(12);
            ssmsCard.Padding = new Thickness(18, 16, 18, 16);
            ssmsCard.Margin = new Thickness(0, 0, 14, 14);
            ssmsCard.Cursor = Cursors.Hand;

            Brush ssmsAccent = UiTheme.BrushFromHex("#F59E0B");
            ssmsCard.MouseEnter += delegate
            {
                ssmsCard.BorderBrush = ssmsAccent;
                ssmsCard.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#131C2E" : "#F8FAFC");
            };
            ssmsCard.MouseLeave += delegate
            {
                ssmsCard.BorderBrush = UiTheme.BorderSubtle;
                ssmsCard.Background = UiTheme.BgCard;
            };

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel();

            Border iconBox = new Border();
            iconBox.Width = 48;
            iconBox.Height = 48;
            iconBox.CornerRadius = new CornerRadius(10);
            iconBox.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E1B14" : "#FFFBEB");
            iconBox.BorderBrush = ssmsAccent;
            iconBox.BorderThickness = new Thickness(1.2);
            iconBox.Margin = new Thickness(0, 0, 14, 0);
            iconBox.Child = CriarIconeOficialSsms(30);
            DockPanel.SetDock(iconBox, Dock.Left);
            topRow.Children.Add(iconBox);

            Border statusBadge = new Border();
            statusBadge.Background = _ssmsConnected ? UiTheme.BrushFromHex("#064E3B") : UiTheme.TagBg;
            statusBadge.BorderBrush = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.BorderSubtle;
            statusBadge.BorderThickness = new Thickness(1);
            statusBadge.CornerRadius = new CornerRadius(8);
            statusBadge.Padding = new Thickness(8, 2, 8, 2);
            statusBadge.VerticalAlignment = VerticalAlignment.Top;
            statusBadge.Child = new TextBlock
            {
                Text = _ssmsConnected ? "● Conectado" : "SQL Server",
                Foreground = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.AccentAmber,
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            DockPanel.SetDock(statusBadge, Dock.Right);
            topRow.Children.Add(statusBadge);

            StackPanel titleCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleCol.Children.Add(new TextBlock
            {
                Text = "SSMS — SQL Query Studio",
                Foreground = UiTheme.TextPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold
            });
            titleCol.Children.Add(new TextBlock
            {
                Text = "Microsoft SQL Server integrado",
                Foreground = UiTheme.AccentAmber,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            });
            topRow.Children.Add(titleCol);
            Grid.SetRow(topRow, 0);
            cardGrid.Children.Add(topRow);

            TextBlock desc = new TextBlock
            {
                Text = "Conecte diretamente ao banco de dados SQL Server, execute até 2 queries por vez terminadas em ';' (SELECT, UPDATE, INSERT, DELETE, EXEC, DDL, CTEs) com retorno em grade, mensagens e histórico à esquerda.",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 12)
            };
            Grid.SetRow(desc, 1);
            cardGrid.Children.Add(desc);

            DockPanel footer = new DockPanel();
            TextBlock histSummary = new TextBlock
            {
                Text = string.Format("{0} query(ies) no histórico", _ssmsHistory.Count),
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(histSummary, Dock.Left);
            footer.Children.Add(histSummary);

            TextBlock openTxt = new TextBlock
            {
                Text = "Abrir SSMS →",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(openTxt, Dock.Right);
            footer.Children.Add(openTxt);

            Grid.SetRow(footer, 2);
            cardGrid.Children.Add(footer);

            ssmsCard.Child = cardGrid;
            ssmsCard.MouseLeftButtonUp += delegate
            {
                _isInSsmsSubView = true;
                ShowSsmsIntegratedView();
            };

            toolsWrap.Children.Add(ssmsCard);
            scroll.Content = toolsWrap;
            Grid.SetRow(scroll, 2);
            rootGrid.Children.Add(scroll);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);
        }

        private List<string> ObterServidoresSqlSugeridos()
        {
            List<string> servers = new List<string>();
            Action<string> addUnique = delegate(string s)
            {
                string t = (s ?? "").Trim();
                if (!string.IsNullOrEmpty(t) && !servers.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                    servers.Add(t);
            };

            addUnique(_ssmsServer);
            addUnique("localhost");
            addUnique(@".\SQLEXPRESS");
            addUnique("(local)");
            addUnique("127.0.0.1");

            if (_dbAccessConfig != null && _dbAccessConfig.Environments != null)
            {
                foreach (DbAccessEnvironment env in _dbAccessConfig.Environments)
                {
                    if (env != null && !string.IsNullOrWhiteSpace(env.Server))
                        addUnique(env.Server);
                }
            }
            return servers;
        }

        private string ConstruirConnectionStringSsms(string server, bool useSqlAuth, string user, string pass, string database)
        {
            SqlConnectionStringBuilder csb = new SqlConnectionStringBuilder();
            csb.DataSource = string.IsNullOrWhiteSpace(server) ? "localhost" : server.Trim();
            csb.InitialCatalog = string.IsNullOrWhiteSpace(database) ? "master" : database.Trim();
            csb.ConnectTimeout = 8;
            csb.TrustServerCertificate = true;
            csb.ApplicationName = "TOTVSHub SSMS";
            if (useSqlAuth)
            {
                csb.IntegratedSecurity = false;
                csb.UserID = (user ?? "").Trim();
                csb.Password = pass ?? "";
            }
            else
            {
                csb.IntegratedSecurity = true;
            }
            return csb.ConnectionString;
        }

        private void ShowSsmsIntegratedView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _isInSsmsSubView = true;

            CarregarSsmsPreferenciasEHistorico();

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Connection Bar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: Workspace

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            // Barra de conexao SSMS
            Border connBar = new Border();
            connBar.Background = UiTheme.BgHeader;
            connBar.BorderBrush = UiTheme.BorderSubtle;
            connBar.BorderThickness = new Thickness(0, 0, 0, 1);
            connBar.Padding = new Thickness(16, 8, 16, 8);

            WrapPanel connWrap = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Button btnBackTools = UiTheme.CreateActionButton("← Ferramentas", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBackTools.Height = 28;
            btnBackTools.Padding = new Thickness(10, 0, 10, 0);
            btnBackTools.Margin = new Thickness(0, 2, 12, 2);
            btnBackTools.FontSize = 11;
            btnBackTools.Click += delegate
            {
                _isInSsmsSubView = false;
                if (_ssmsEditorBox != null) _ssmsLastEditorText = _ssmsEditorBox.Text;
                ShowFerramentasView();
            };
            connWrap.Children.Add(btnBackTools);

            StackPanel ssmsTitleMini = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 14, 2) };
            UIElement miniIcon = CriarIconeOficialSsms(20);
            FrameworkElement feMini = miniIcon as FrameworkElement;
            if (feMini != null) feMini.Margin = new Thickness(0, 0, 6, 0);
            ssmsTitleMini.Children.Add(miniIcon);
            ssmsTitleMini.Children.Add(new TextBlock
            {
                Text = "SSMS",
                Foreground = UiTheme.TextPrimary,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            connWrap.Children.Add(ssmsTitleMini);

            // Servidor
            connWrap.Children.Add(new TextBlock
            {
                Text = "Servidor:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 5, 2)
            });
            _ssmsServerCombo = new ComboBox();
            _ssmsServerCombo.IsEditable = true;
            _ssmsServerCombo.Width = 170;
            _ssmsServerCombo.Height = 28;
            _ssmsServerCombo.FontSize = 11.5;
            _ssmsServerCombo.Margin = new Thickness(0, 2, 10, 2);
            foreach (string srv in ObterServidoresSqlSugeridos())
                _ssmsServerCombo.Items.Add(srv);
            _ssmsServerCombo.Text = _ssmsServer;
            connWrap.Children.Add(_ssmsServerCombo);

            // Autenticacao
            connWrap.Children.Add(new TextBlock
            {
                Text = "Auth:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 5, 2)
            });
            _ssmsAuthCombo = new ComboBox();
            _ssmsAuthCombo.Width = 118;
            _ssmsAuthCombo.Height = 28;
            _ssmsAuthCombo.FontSize = 11.5;
            _ssmsAuthCombo.Margin = new Thickness(0, 2, 10, 2);
            _ssmsAuthCombo.Items.Add("Windows Auth");
            _ssmsAuthCombo.Items.Add("SQL Server");
            _ssmsAuthCombo.SelectedIndex = _ssmsUseSqlAuth ? 1 : 0;
            connWrap.Children.Add(_ssmsAuthCombo);

            // Credenciais SQL
            _ssmsSqlCredsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = _ssmsUseSqlAuth ? Visibility.Visible : Visibility.Collapsed,
                Margin = new Thickness(0, 2, 10, 2)
            };
            _ssmsSqlCredsPanel.Children.Add(new TextBlock
            {
                Text = "Usuário:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            _ssmsUserBox = new TextBox
            {
                Width = 90,
                Height = 26,
                FontSize = 11.5,
                Text = _ssmsUser,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(0, 0, 8, 0)
            };
            _ssmsSqlCredsPanel.Children.Add(_ssmsUserBox);

            _ssmsSqlCredsPanel.Children.Add(new TextBlock
            {
                Text = "Senha:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            _ssmsPassBox = new PasswordBox
            {
                Width = 90,
                Height = 26,
                FontSize = 11.5,
                Password = _ssmsPassword,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(6, 3, 6, 3)
            };
            _ssmsSqlCredsPanel.Children.Add(_ssmsPassBox);
            connWrap.Children.Add(_ssmsSqlCredsPanel);

            _ssmsAuthCombo.SelectionChanged += delegate
            {
                _ssmsUseSqlAuth = (_ssmsAuthCombo.SelectedIndex == 1);
                _ssmsSqlCredsPanel.Visibility = _ssmsUseSqlAuth ? Visibility.Visible : Visibility.Collapsed;
            };

            // Botao Conectar
            _ssmsConnectBtn = UiTheme.CreateActionButton("Conectar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            _ssmsConnectBtn.Height = 28;
            _ssmsConnectBtn.Padding = new Thickness(12, 0, 12, 0);
            _ssmsConnectBtn.FontSize = 11.5;
            _ssmsConnectBtn.Margin = new Thickness(0, 2, 12, 2);
            _ssmsConnectBtn.Click += delegate { ConectarBancoSsmsAsync(); };
            connWrap.Children.Add(_ssmsConnectBtn);

            // Banco de dados
            connWrap.Children.Add(new TextBlock
            {
                Text = "Banco:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 5, 2)
            });
            _ssmsDbCombo = new ComboBox();
            _ssmsDbCombo.IsEditable = true;
            _ssmsDbCombo.Width = 175;
            _ssmsDbCombo.Height = 28;
            _ssmsDbCombo.FontSize = 11.5;
            _ssmsDbCombo.Margin = new Thickness(0, 2, 12, 2);
            _ssmsDbCombo.Items.Add(_ssmsDatabase);
            _ssmsDbCombo.Text = _ssmsDatabase;
            _ssmsDbCombo.SelectionChanged += delegate
            {
                if (_ssmsDbCombo.SelectedItem != null)
                {
                    _ssmsDatabase = _ssmsDbCombo.SelectedItem.ToString();
                    SalvarSsmsConexaoPref();
                }
            };
            connWrap.Children.Add(_ssmsDbCombo);

            // Indicador de status
            StackPanel statusSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
            _ssmsStatusDot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.TextMuted,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _ssmsStatusText = new TextBlock
            {
                Text = _ssmsConnected ? ("Conectado (" + _ssmsServer + ")") : "Desconectado",
                Foreground = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.TextMuted,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusSp.Children.Add(_ssmsStatusDot);
            statusSp.Children.Add(_ssmsStatusText);
            connWrap.Children.Add(statusSp);

            connBar.Child = connWrap;
            Grid.SetRow(connBar, 1);
            rootGrid.Children.Add(connBar);

            // Workspace: Esquerda = Historico | Direita = Editor SQL + Resultados
            Grid workspace = new Grid();
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270), MinWidth = 200, MaxWidth = 420 });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // PAINEL ESQUERDO: Historico de Queries
            Border historyPane = new Border();
            historyPane.Background = UiTheme.BgCard;
            historyPane.BorderBrush = UiTheme.BorderSubtle;
            historyPane.BorderThickness = new Thickness(0, 0, 1, 0);

            Grid histGrid = new Grid();
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel histHeader = new DockPanel { Margin = new Thickness(12, 10, 10, 6) };
            Button btnClearHist = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClearHist.Height = 22;
            btnClearHist.FontSize = 10;
            btnClearHist.Padding = new Thickness(8, 0, 8, 0);
            btnClearHist.ToolTip = "Limpar histórico de queries";
            btnClearHist.Click += delegate
            {
                if (_ssmsHistory.Count == 0) return;
                if (StyledDialog.AskYesNo(this, "Limpar Histórico", "Deseja apagar todo o histórico de queries do SSMS?"))
                {
                    _ssmsHistory.Clear();
                    SalvarSsmsHistorico();
                    RenderizarHistoricoSsms();
                }
            };
            DockPanel.SetDock(btnClearHist, Dock.Right);
            histHeader.Children.Add(btnClearHist);

            StackPanel histTitleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            histTitleStack.Children.Add(new TextBlock
            {
                Text = "Histórico de Queries",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold
            });
            _ssmsHistoryCountText = new TextBlock
            {
                Text = "0 execuções",
                Foreground = UiTheme.TextMuted,
                FontSize = 10.5
            };
            histTitleStack.Children.Add(_ssmsHistoryCountText);
            histHeader.Children.Add(histTitleStack);

            Grid.SetRow(histHeader, 0);
            histGrid.Children.Add(histHeader);

            Border histSearchBorder = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(10, 0, 10, 8),
                Padding = new Thickness(8, 4, 8, 4)
            };
            Grid histSearchInner = new Grid();
            TextBlock histPh = new TextBlock
            {
                Text = "Buscar no histórico...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _ssmsHistorySearchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            _ssmsHistorySearchBox.TextChanged += delegate
            {
                histPh.Visibility = string.IsNullOrEmpty(_ssmsHistorySearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                RenderizarHistoricoSsms();
            };
            histSearchInner.Children.Add(histPh);
            histSearchInner.Children.Add(_ssmsHistorySearchBox);
            histSearchBorder.Child = histSearchInner;
            Grid.SetRow(histSearchBorder, 1);
            histGrid.Children.Add(histSearchBorder);

            ScrollViewer histScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(8, 0, 8, 10)
            };
            _ssmsHistoryListPanel = new StackPanel();
            histScroll.Content = _ssmsHistoryListPanel;
            Grid.SetRow(histScroll, 2);
            histGrid.Children.Add(histScroll);

            historyPane.Child = histGrid;
            Grid.SetColumn(historyPane, 0);
            workspace.Children.Add(historyPane);

            GridSplitter vSplitter = new GridSplitter
            {
                Width = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = UiTheme.BorderSubtle,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetColumn(vSplitter, 1);
            workspace.Children.Add(vSplitter);

            // PAINEL DIREITO: Editor SQL (topo) + Resultados (base)
            Grid rightPane = new Grid();
            rightPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star), MinHeight = 120 }); // Editor
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) }); // Splitter
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.25, GridUnitType.Star), MinHeight = 140 }); // Results

            Border editorToolbar = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 6, 12, 6)
            };

            DockPanel tbDock = new DockPanel();

            StackPanel tbLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _ssmsRunBtn = UiTheme.CreateActionButton("▶ Executar (F5)", "#059669", "#10B981");
            _ssmsRunBtn.Height = 28;
            _ssmsRunBtn.Padding = new Thickness(12, 0, 12, 0);
            _ssmsRunBtn.FontSize = 11.5;
            _ssmsRunBtn.FontWeight = FontWeights.Bold;
            _ssmsRunBtn.Margin = new Thickness(0, 0, 8, 0);
            _ssmsRunBtn.ToolTip = "Executar até 2 queries terminadas em ';' (F5 ou Ctrl+Enter). Se houver seleção, executa apenas o trecho selecionado.";
            _ssmsRunBtn.Click += delegate { ExecutarQueriesSsmsAsync(); };
            tbLeft.Children.Add(_ssmsRunBtn);

            _ssmsCancelBtn = UiTheme.CreateActionButton("■ Cancelar", "#DC2626", "#EF4444");
            _ssmsCancelBtn.Height = 28;
            _ssmsCancelBtn.Padding = new Thickness(10, 0, 10, 0);
            _ssmsCancelBtn.FontSize = 11;
            _ssmsCancelBtn.Margin = new Thickness(0, 0, 8, 0);
            _ssmsCancelBtn.IsEnabled = false;
            _ssmsCancelBtn.Opacity = 0.45;
            _ssmsCancelBtn.Click += delegate { CancelarQuerySsms(); };
            tbLeft.Children.Add(_ssmsCancelBtn);

            Button btnClearEditor = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClearEditor.Height = 28;
            btnClearEditor.Padding = new Thickness(10, 0, 10, 0);
            btnClearEditor.FontSize = 11;
            btnClearEditor.Margin = new Thickness(0, 0, 8, 0);
            btnClearEditor.Click += delegate
            {
                if (_ssmsEditorBox != null)
                {
                    _ssmsEditorBox.Text = "";
                    _ssmsEditorBox.Focus();
                }
            };
            tbLeft.Children.Add(btnClearEditor);

            _ssmsExportCsvBtn = UiTheme.CreateActionButton("Exportar CSV", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            _ssmsExportCsvBtn.Height = 28;
            _ssmsExportCsvBtn.Padding = new Thickness(10, 0, 10, 0);
            _ssmsExportCsvBtn.FontSize = 11;
            _ssmsExportCsvBtn.IsEnabled = false;
            _ssmsExportCsvBtn.Opacity = 0.45;
            _ssmsExportCsvBtn.ToolTip = "Exportar a grade de resultado ativa para CSV";
            _ssmsExportCsvBtn.Click += delegate { ExportarResultadoSsmsCsv(); };
            tbLeft.Children.Add(_ssmsExportCsvBtn);

            DockPanel.SetDock(tbLeft, Dock.Left);
            tbDock.Children.Add(tbLeft);

            _ssmsQueryCountBadge = new Border
            {
                Background = UiTheme.TagBg,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            _ssmsQueryCountBadgeText = new TextBlock
            {
                Text = "Máx. 2 queries por vez terminadas em ';'",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            _ssmsQueryCountBadge.Child = _ssmsQueryCountBadgeText;
            DockPanel.SetDock(_ssmsQueryCountBadge, Dock.Right);
            tbDock.Children.Add(_ssmsQueryCountBadge);

            editorToolbar.Child = tbDock;
            Grid.SetRow(editorToolbar, 0);
            rightPane.Children.Add(editorToolbar);

            // Editor SQL
            Border editorBorder = new Border
            {
                Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#080D16" : "#FFFFFF"),
                Padding = new Thickness(10, 8, 10, 8)
            };
            _ssmsEditorBox = new TextBox
            {
                Text = _ssmsLastEditorText,
                Background = Brushes.Transparent,
                Foreground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#E2E8F0" : "#0F172A"),
                CaretBrush = UiTheme.AccentLightBlue,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _ssmsEditorBox.TextChanged += delegate
            {
                _ssmsLastEditorText = _ssmsEditorBox.Text;
                AtualizarContadorQueriesSsms();
            };
            _ssmsEditorBox.SelectionChanged += delegate
            {
                AtualizarContadorQueriesSsms();
            };
            _ssmsEditorBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.F5 || (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control))
                {
                    e.Handled = true;
                    ExecutarQueriesSsmsAsync();
                }
            };
            editorBorder.Child = _ssmsEditorBox;
            Grid.SetRow(editorBorder, 1);
            rightPane.Children.Add(editorBorder);

            GridSplitter hSplitter = new GridSplitter
            {
                Height = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = UiTheme.BorderSubtle,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetRow(hSplitter, 2);
            rightPane.Children.Add(hSplitter);

            // Resultados (TabControl: Resultado 1, Resultado 2, Mensagens)
            Border resultsHost = new Border
            {
                Background = UiTheme.BgWindow,
                Padding = new Thickness(8, 6, 8, 8)
            };

            _ssmsResultsTabs = new TabControl();
            _ssmsResultsTabs.Background = UiTheme.BgCard;
            _ssmsResultsTabs.BorderBrush = UiTheme.BorderSubtle;
            _ssmsResultsTabs.BorderThickness = new Thickness(1);

            _ssmsMessagesBox = new TextBox
            {
                IsReadOnly = true,
                Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#060A10" : "#F8FAFC"),
                Foreground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#CBD5E1" : "#1E293B"),
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10),
                Text = "Conecte a um SQL Server acima, escreva até 2 queries terminadas em ';' e pressione F5 (ou Ctrl+Enter)."
            };

            TabItem msgTab = CriarAbaResultadoSsms("Mensagens", _ssmsMessagesBox);
            _ssmsResultsTabs.Items.Add(msgTab);
            _ssmsResultsTabs.SelectedItem = msgTab;

            resultsHost.Child = _ssmsResultsTabs;
            Grid.SetRow(resultsHost, 3);
            rightPane.Children.Add(resultsHost);

            Grid.SetColumn(rightPane, 2);
            workspace.Children.Add(rightPane);

            Grid.SetRow(workspace, 2);
            rootGrid.Children.Add(workspace);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);

            RenderizarHistoricoSsms();
            AtualizarContadorQueriesSsms();
            RegistrarUsoFuncionalidade("abriu SSMS integrado");
        }

        private TabItem CriarAbaResultadoSsms(string headerText, UIElement content)
        {
            TabItem tab = new TabItem();
            TextBlock hdr = new TextBlock
            {
                Text = headerText,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(4, 1, 4, 1)
            };
            tab.Header = hdr;
            tab.Content = content;
            return tab;
        }

        private string ObterSqlAlvoEditorSsms()
        {
            if (_ssmsEditorBox == null) return "";
            if (!string.IsNullOrWhiteSpace(_ssmsEditorBox.SelectedText))
                return _ssmsEditorBox.SelectedText;
            return _ssmsEditorBox.Text ?? "";
        }

        private static SsmsParsedBatch ParseSqlStatementsTerminatedBySemicolon(string sql)
        {
            SsmsParsedBatch result = new SsmsParsedBatch();
            if (string.IsNullOrWhiteSpace(sql))
                return result;

            StringBuilder current = new StringBuilder();
            bool inSingleQuote = false;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool currentHasCode = false;

            int len = sql.Length;
            for (int i = 0; i < len; i++)
            {
                char c = sql[i];
                char next = (i + 1 < len) ? sql[i + 1] : '\0';

                if (inLineComment)
                {
                    current.Append(c);
                    if (c == '\n')
                        inLineComment = false;
                    continue;
                }

                if (inBlockComment)
                {
                    current.Append(c);
                    if (c == '*' && next == '/')
                    {
                        current.Append(next);
                        i++;
                        inBlockComment = false;
                    }
                    continue;
                }

                if (inSingleQuote)
                {
                    current.Append(c);
                    if (c == '\'')
                    {
                        if (next == '\'')
                        {
                            current.Append(next);
                            i++;
                        }
                        else
                        {
                            inSingleQuote = false;
                        }
                    }
                    continue;
                }

                if (c == '-' && next == '-')
                {
                    current.Append(c);
                    current.Append(next);
                    i++;
                    inLineComment = true;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    current.Append(c);
                    current.Append(next);
                    i++;
                    inBlockComment = true;
                    continue;
                }

                if (c == '\'')
                {
                    inSingleQuote = true;
                    currentHasCode = true;
                    current.Append(c);
                    continue;
                }

                if (c == ';')
                {
                    string stmt = current.ToString().Trim();
                    if (currentHasCode && !string.IsNullOrWhiteSpace(stmt))
                    {
                        result.Statements.Add(stmt + ";");
                    }
                    current.Length = 0;
                    currentHasCode = false;
                    continue;
                }

                if (!char.IsWhiteSpace(c))
                    currentHasCode = true;

                current.Append(c);
            }

            if (currentHasCode && !string.IsNullOrWhiteSpace(current.ToString()))
            {
                result.HasUnterminatedTrailingSql = true;
            }

            return result;
        }

        private void AtualizarContadorQueriesSsms()
        {
            if (_ssmsQueryCountBadge == null || _ssmsQueryCountBadgeText == null) return;

            string raw = ObterSqlAlvoEditorSsms();
            bool isSelection = (_ssmsEditorBox != null && !string.IsNullOrWhiteSpace(_ssmsEditorBox.SelectedText));
            SsmsParsedBatch parsed = ParseSqlStatementsTerminatedBySemicolon(raw);
            int count = parsed.Statements.Count;
            string prefix = isSelection ? "[Seleção] " : "";

            if (count == 0 && !parsed.HasUnterminatedTrailingSql)
            {
                _ssmsQueryCountBadge.Background = UiTheme.TagBg;
                _ssmsQueryCountBadge.BorderBrush = UiTheme.BorderSubtle;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.TextMuted;
                _ssmsQueryCountBadgeText.Text = "0/2 queries • Termine cada query com ';'";
            }
            else if (parsed.HasUnterminatedTrailingSql)
            {
                _ssmsQueryCountBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#451A03" : "#FEF3C7");
                _ssmsQueryCountBadge.BorderBrush = UiTheme.AccentAmber;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.AccentAmber;
                _ssmsQueryCountBadgeText.Text = prefix + "Falta ';' no final da query";
            }
            else if (count > 2)
            {
                _ssmsQueryCountBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#450A0A" : "#FEE2E2");
                _ssmsQueryCountBadge.BorderBrush = UiTheme.AccentRed;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.AccentRed;
                _ssmsQueryCountBadgeText.Text = string.Format("{0}Limite excedido: {1}/2 queries (máx. 2)", prefix, count);
            }
            else
            {
                _ssmsQueryCountBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5");
                _ssmsQueryCountBadge.BorderBrush = UiTheme.AccentGreen;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.IsDark ? UiTheme.BrushFromHex("#6EE7B7") : UiTheme.BrushFromHex("#047857");
                _ssmsQueryCountBadgeText.Text = string.Format("{0}{1}/2 {2} pronta(s)", prefix, count, count == 1 ? "query" : "queries");
            }
        }

        private void ConectarBancoSsmsAsync()
        {
            if (_ssmsServerCombo == null) return;

            _ssmsServer = (_ssmsServerCombo.Text ?? "").Trim();
            if (string.IsNullOrEmpty(_ssmsServer)) _ssmsServer = "localhost";
            _ssmsUseSqlAuth = (_ssmsAuthCombo != null && _ssmsAuthCombo.SelectedIndex == 1);
            _ssmsUser = _ssmsUserBox != null ? _ssmsUserBox.Text.Trim() : "";
            _ssmsPassword = _ssmsPassBox != null ? _ssmsPassBox.Password : "";
            string targetDb = (_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(_ssmsDbCombo.Text)) ? _ssmsDbCombo.Text.Trim() : "master";

            if (_ssmsConnectBtn != null)
            {
                _ssmsConnectBtn.IsEnabled = false;
                _ssmsConnectBtn.Content = "Conectando...";
            }
            if (_ssmsStatusDot != null) _ssmsStatusDot.Fill = UiTheme.AccentAmber;
            if (_ssmsStatusText != null)
            {
                _ssmsStatusText.Text = "Conectando...";
                _ssmsStatusText.Foreground = UiTheme.AccentAmber;
            }

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master");
            string capturedServer = _ssmsServer;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> databases = new List<string>();
                string serverVersion = "";
                string err = null;

                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        serverVersion = conn.ServerVersion;
                        using (SqlCommand cmd = new SqlCommand("SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY name", conn))
                        {
                            cmd.CommandTimeout = 10;
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                while (rdr.Read())
                                {
                                    if (!rdr.IsDBNull(0))
                                        databases.Add(rdr.GetString(0));
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_ssmsConnectBtn != null)
                    {
                        _ssmsConnectBtn.IsEnabled = true;
                        _ssmsConnectBtn.Content = "Conectar";
                    }

                    if (!string.IsNullOrEmpty(err))
                    {
                        _ssmsConnected = false;
                        if (_ssmsStatusDot != null) _ssmsStatusDot.Fill = UiTheme.AccentRed;
                        if (_ssmsStatusText != null)
                        {
                            _ssmsStatusText.Text = "Falha na conexão";
                            _ssmsStatusText.Foreground = UiTheme.AccentRed;
                        }
                        if (_ssmsMessagesBox != null)
                        {
                            _ssmsMessagesBox.Text = string.Format("[{0:HH:mm:ss}] Erro ao conectar em '{1}':\r\n{2}", DateTime.Now, capturedServer, err);
                        }
                        StyledDialog.Info(this, "Erro de Conexão SQL Server", "Não foi possível conectar ao servidor " + capturedServer, err);
                        return;
                    }

                    _ssmsConnected = true;
                    if (_ssmsStatusDot != null) _ssmsStatusDot.Fill = UiTheme.AccentGreen;
                    if (_ssmsStatusText != null)
                    {
                        _ssmsStatusText.Text = string.Format("Conectado ({0})", capturedServer);
                        _ssmsStatusText.Foreground = UiTheme.AccentGreen;
                    }

                    if (_ssmsDbCombo != null)
                    {
                        _ssmsDbCombo.Items.Clear();
                        foreach (string dbName in databases)
                            _ssmsDbCombo.Items.Add(dbName);

                        string matchDb = databases.FirstOrDefault(x => string.Equals(x, targetDb, StringComparison.OrdinalIgnoreCase))
                                      ?? databases.FirstOrDefault(x => !string.Equals(x, "master", StringComparison.OrdinalIgnoreCase) &&
                                                                       !string.Equals(x, "tempdb", StringComparison.OrdinalIgnoreCase) &&
                                                                       !string.Equals(x, "model", StringComparison.OrdinalIgnoreCase) &&
                                                                       !string.Equals(x, "msdb", StringComparison.OrdinalIgnoreCase))
                                      ?? databases.FirstOrDefault()
                                      ?? "master";
                        _ssmsDatabase = matchDb;
                        _ssmsDbCombo.Text = matchDb;
                    }

                    SalvarSsmsConexaoPref();
                    if (_ssmsMessagesBox != null)
                    {
                        _ssmsMessagesBox.Text = string.Format(
                            "[{0:HH:mm:ss}] Conectado com sucesso em '{1}' (SQL Server {2}).\r\n{3} banco(s) online carregado(s). Banco ativo: [{4}].",
                            DateTime.Now, capturedServer, serverVersion, databases.Count, _ssmsDatabase);
                    }
                    RegistrarUsoFuncionalidade("conectou no SSMS integrado");
                }));
            });
        }

        private void CancelarQuerySsms()
        {
            lock (_ssmsCmdLock)
            {
                if (_ssmsActiveCommand != null)
                {
                    try { _ssmsActiveCommand.Cancel(); } catch { }
                }
            }
        }

        private void ExecutarQueriesSsmsAsync()
        {
            if (_ssmsExecuting) return;

            string rawSql = ObterSqlAlvoEditorSsms();
            SsmsParsedBatch parsed = ParseSqlStatementsTerminatedBySemicolon(rawSql);

            if (parsed.HasUnterminatedTrailingSql)
            {
                StyledDialog.Info(this, "SSMS — Ponto e vírgula obrigatório",
                    "Cada query deve terminar com ';' (ponto e vírgula).",
                    "Adicione ';' ao final da instrução SQL e tente novamente.");
                return;
            }

            if (parsed.Statements.Count == 0)
            {
                StyledDialog.Info(this, "SSMS", "Digite ao menos 1 query terminada em ';' para executar.");
                return;
            }

            if (parsed.Statements.Count > 2)
            {
                StyledDialog.Info(this, "SSMS — Limite de Queries",
                    string.Format("Apenas até 2 queries por vez são permitidas (foram detectadas {0}).", parsed.Statements.Count),
                    "Selecione até 2 queries terminadas em ';' no editor ou remova as excedentes.");
                return;
            }

            _ssmsServer = (_ssmsServerCombo != null && !string.IsNullOrWhiteSpace(_ssmsServerCombo.Text))
                ? _ssmsServerCombo.Text.Trim()
                : _ssmsServer;
            _ssmsUseSqlAuth = (_ssmsAuthCombo != null && _ssmsAuthCombo.SelectedIndex == 1);
            _ssmsUser = _ssmsUserBox != null ? _ssmsUserBox.Text.Trim() : _ssmsUser;
            _ssmsPassword = _ssmsPassBox != null ? _ssmsPassBox.Password : _ssmsPassword;
            _ssmsDatabase = (_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(_ssmsDbCombo.Text))
                ? _ssmsDbCombo.Text.Trim()
                : _ssmsDatabase;

            SalvarSsmsConexaoPref();

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, _ssmsDatabase);
            List<string> statementsToRun = new List<string>(parsed.Statements);
            string executedSqlSnapshot = string.Join("\r\n\r\n", statementsToRun.ToArray());
            string capturedServer = _ssmsServer;
            string capturedDb = _ssmsDatabase;

            _ssmsExecuting = true;
            if (_ssmsRunBtn != null)
            {
                _ssmsRunBtn.IsEnabled = false;
                _ssmsRunBtn.Content = "Executando...";
            }
            if (_ssmsCancelBtn != null)
            {
                _ssmsCancelBtn.IsEnabled = true;
                _ssmsCancelBtn.Opacity = 1.0;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<SsmsResultSetInfo> resultSets = new List<SsmsResultSetInfo>();
                StringBuilder msgLog = new StringBuilder();
                bool overallSuccess = true;
                int totalRowsReturned = 0;
                int totalRowsAffected = 0;
                Stopwatch totalSw = Stopwatch.StartNew();

                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.InfoMessage += delegate(object sender, SqlInfoMessageEventArgs args)
                        {
                            if (!string.IsNullOrEmpty(args.Message))
                                msgLog.AppendLine(args.Message);
                        };

                        conn.Open();

                        for (int qIdx = 0; qIdx < statementsToRun.Count; qIdx++)
                        {
                            string stmt = statementsToRun[qIdx];
                            Stopwatch qSw = Stopwatch.StartNew();
                            msgLog.AppendLine(string.Format("-- Query {0} iniciada às {1:HH:mm:ss} em [{2}]", qIdx + 1, DateTime.Now, conn.Database));

                            using (SqlCommand cmd = new SqlCommand(stmt, conn))
                            {
                                cmd.CommandTimeout = 120;
                                lock (_ssmsCmdLock) { _ssmsActiveCommand = cmd; }

                                try
                                {
                                    using (SqlDataReader rdr = cmd.ExecuteReader())
                                    {
                                        int rsSubIdx = 0;
                                        do
                                        {
                                            if (rdr.FieldCount > 0)
                                            {
                                                rsSubIdx++;
                                                DataTable dt = LerResultSetParaDataTableSeguro(rdr, 5000);
                                                totalRowsReturned += dt.Rows.Count;

                                                string tabName = statementsToRun.Count > 1
                                                    ? (rsSubIdx > 1
                                                        ? string.Format("Resultado Q{0}.{1} ({2})", qIdx + 1, rsSubIdx, dt.Rows.Count)
                                                        : string.Format("Resultado {0} ({1})", qIdx + 1, dt.Rows.Count))
                                                    : (rsSubIdx > 1
                                                        ? string.Format("Resultado {0} ({1})", rsSubIdx, dt.Rows.Count)
                                                        : string.Format("Resultado ({0})", dt.Rows.Count));

                                                SsmsResultSetInfo rsi = new SsmsResultSetInfo();
                                                rsi.TabTitle = tabName;
                                                rsi.Table = dt;
                                                rsi.QueryIndex = qIdx + 1;
                                                resultSets.Add(rsi);

                                                msgLog.AppendLine(string.Format("({0} linha(s) retornada(s))", dt.Rows.Count));
                                            }
                                            else if (rdr.RecordsAffected >= 0)
                                            {
                                                totalRowsAffected += rdr.RecordsAffected;
                                                msgLog.AppendLine(string.Format("({0} linha(s) afetada(s))", rdr.RecordsAffected));
                                            }
                                        }
                                        while (rdr.NextResult());
                                    }

                                    qSw.Stop();
                                    msgLog.AppendLine(string.Format("Query {0} concluída com sucesso em {1} ms.", qIdx + 1, qSw.ElapsedMilliseconds));
                                    msgLog.AppendLine();
                                }
                                catch (SqlException sqlEx)
                                {
                                    overallSuccess = false;
                                    qSw.Stop();
                                    foreach (SqlError err in sqlEx.Errors)
                                    {
                                        msgLog.AppendLine(string.Format("Msg {0}, Nível {1}, Estado {2}, Linha {3}",
                                            err.Number, err.Class, err.State, err.LineNumber));
                                        msgLog.AppendLine(err.Message);
                                    }
                                    msgLog.AppendLine(string.Format("Query {0} interrompida com erro ({1} ms).", qIdx + 1, qSw.ElapsedMilliseconds));
                                    msgLog.AppendLine();
                                    break;
                                }
                                finally
                                {
                                    lock (_ssmsCmdLock) { _ssmsActiveCommand = null; }
                                }
                            }
                        }

                        // Caso tenha havido um comando USE <banco>, captura o banco atual
                        if (!string.IsNullOrWhiteSpace(conn.Database))
                            capturedDb = conn.Database;
                    }
                }
                catch (Exception ex)
                {
                    overallSuccess = false;
                    msgLog.AppendLine("Erro de execução/conexão: " + ex.Message);
                }

                totalSw.Stop();
                msgLog.AppendLine(string.Format("Tempo total: {0} ms  •  Servidor: {1}  •  Banco: {2}", totalSw.ElapsedMilliseconds, capturedServer, capturedDb));

                string summary;
                if (!overallSuccess)
                {
                    summary = string.Format("Erro • {0}ms", totalSw.ElapsedMilliseconds);
                }
                else if (resultSets.Count > 0)
                {
                    summary = string.Format("{0} linha(s) • {1}ms", totalRowsReturned, totalSw.ElapsedMilliseconds);
                }
                else
                {
                    summary = string.Format("{0} afetada(s) • {1}ms", totalRowsAffected, totalSw.ElapsedMilliseconds);
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsExecuting = false;
                    if (_ssmsRunBtn != null)
                    {
                        _ssmsRunBtn.IsEnabled = true;
                        _ssmsRunBtn.Content = "▶ Executar (F5)";
                    }
                    if (_ssmsCancelBtn != null)
                    {
                        _ssmsCancelBtn.IsEnabled = false;
                        _ssmsCancelBtn.Opacity = 0.45;
                    }

                    if (overallSuccess)
                    {
                        _ssmsConnected = true;
                        _ssmsDatabase = capturedDb;
                        if (_ssmsStatusDot != null) _ssmsStatusDot.Fill = UiTheme.AccentGreen;
                        if (_ssmsStatusText != null)
                        {
                            _ssmsStatusText.Text = string.Format("Conectado ({0})", capturedServer);
                            _ssmsStatusText.Foreground = UiTheme.AccentGreen;
                        }
                        if (_ssmsDbCombo != null && !string.Equals(_ssmsDbCombo.Text, capturedDb, StringComparison.OrdinalIgnoreCase))
                        {
                            _ssmsDbCombo.Text = capturedDb;
                        }
                    }

                    _ssmsLastResults = resultSets;
                    if (_ssmsExportCsvBtn != null)
                    {
                        bool canExport = resultSets.Count > 0;
                        _ssmsExportCsvBtn.IsEnabled = canExport;
                        _ssmsExportCsvBtn.Opacity = canExport ? 1.0 : 0.45;
                    }

                    // Reconstroi abas de resultado (Resultado 1, Resultado 2..., Mensagens)
                    if (_ssmsResultsTabs != null)
                    {
                        _ssmsResultsTabs.Items.Clear();

                        foreach (SsmsResultSetInfo rsi in resultSets)
                        {
                            DataGrid grid = CriarDataGridResultadoSsms(rsi.Table);
                            TabItem resTab = CriarAbaResultadoSsms(rsi.TabTitle, grid);
                            resTab.Tag = rsi;
                            _ssmsResultsTabs.Items.Add(resTab);
                        }

                        if (_ssmsMessagesBox != null)
                            _ssmsMessagesBox.Text = msgLog.ToString();

                        TabItem msgTab = CriarAbaResultadoSsms(overallSuccess ? "Mensagens" : "Mensagens (Erro)", _ssmsMessagesBox);
                        _ssmsResultsTabs.Items.Add(msgTab);

                        _ssmsResultsTabs.SelectedIndex = (resultSets.Count > 0 && overallSuccess) ? 0 : (_ssmsResultsTabs.Items.Count - 1);
                    }

                    // Salva no historico a esquerda
                    SsmsHistoryEntry entry = new SsmsHistoryEntry();
                    entry.Timestamp = DateTime.Now.ToString("dd/MM HH:mm:ss");
                    entry.Server = capturedServer;
                    entry.Database = capturedDb;
                    entry.Sql = executedSqlSnapshot;
                    entry.Success = overallSuccess;
                    entry.Summary = summary;
                    _ssmsHistory.Insert(0, entry);
                    SalvarSsmsHistorico();
                    RenderizarHistoricoSsms();

                    if (overallSuccess)
                        RegistrarUsoFuncionalidade("executou query no SSMS integrado");
                }));
            });
        }

        private static DataTable LerResultSetParaDataTableSeguro(SqlDataReader rdr, int maxRows)
        {
            DataTable dt = new DataTable();
            Dictionary<string, int> nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rdr.FieldCount; i++)
            {
                string rawName = rdr.GetName(i);
                if (string.IsNullOrWhiteSpace(rawName))
                    rawName = "(Sem nome " + (i + 1) + ")";

                string finalName = rawName;
                int count;
                if (nameCounts.TryGetValue(rawName, out count))
                {
                    count++;
                    nameCounts[rawName] = count;
                    finalName = string.Format("{0} ({1})", rawName, count);
                }
                else
                {
                    nameCounts[rawName] = 1;
                }

                dt.Columns.Add(finalName, typeof(string));
            }

            int rowCount = 0;
            while (rdr.Read())
            {
                if (rowCount >= maxRows)
                    break;

                object[] vals = new object[rdr.FieldCount];
                for (int i = 0; i < rdr.FieldCount; i++)
                {
                    if (rdr.IsDBNull(i))
                    {
                        vals[i] = "NULL";
                    }
                    else
                    {
                        object v = rdr.GetValue(i);
                        byte[] bytes = v as byte[];
                        if (bytes != null)
                        {
                            int show = Math.Min(bytes.Length, 32);
                            StringBuilder hex = new StringBuilder("0x", show * 2 + 6);
                            for (int b = 0; b < show; b++)
                                hex.Append(bytes[b].ToString("X2"));
                            if (bytes.Length > show) hex.Append("...");
                            vals[i] = hex.ToString();
                        }
                        else if (v is DateTime)
                        {
                            vals[i] = ((DateTime)v).ToString("yyyy-MM-dd HH:mm:ss");
                        }
                        else
                        {
                            vals[i] = Convert.ToString(v);
                        }
                    }
                }
                dt.Rows.Add(vals);
                rowCount++;
            }

            return dt;
        }

        private DataGrid CriarDataGridResultadoSsms(DataTable dt)
        {
            DataGrid dg = new DataGrid();
            dg.AutoGenerateColumns = false;
            dg.IsReadOnly = true;
            dg.CanUserAddRows = false;
            dg.CanUserDeleteRows = false;
            dg.CanUserResizeColumns = true;
            dg.CanUserSortColumns = true;
            dg.SelectionUnit = DataGridSelectionUnit.CellOrRowHeader;
            dg.HeadersVisibility = DataGridHeadersVisibility.All;
            dg.GridLinesVisibility = DataGridGridLinesVisibility.All;
            dg.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#080D16" : "#FFFFFF");
            dg.RowBackground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0B1220" : "#FFFFFF");
            dg.AlternatingRowBackground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0F172A" : "#F8FAFC");
            dg.Foreground = UiTheme.TextPrimary;
            dg.BorderThickness = new Thickness(0);
            dg.HorizontalGridLinesBrush = UiTheme.BorderSubtle;
            dg.VerticalGridLinesBrush = UiTheme.BorderSubtle;
            dg.FontFamily = new FontFamily("Consolas, Courier New, monospace");
            dg.FontSize = 11.5;

            Style colHeaderStyle = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
            colHeaderStyle.Setters.Add(new Setter(Control.BackgroundProperty, UiTheme.BgHeader));
            colHeaderStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.TextPrimary));
            colHeaderStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            colHeaderStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
            colHeaderStyle.Setters.Add(new Setter(Control.BorderBrushProperty, UiTheme.BorderSubtle));
            colHeaderStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
            dg.ColumnHeaderStyle = colHeaderStyle;

            Style cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 3, 6, 3)));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            dg.CellStyle = cellStyle;

            // Binding por indice numerico [i] funciona com qualquer nome de coluna (inclusive pontos, barras e acentos)
            for (int i = 0; i < dt.Columns.Count; i++)
            {
                DataGridTextColumn col = new DataGridTextColumn();
                col.Header = dt.Columns[i].ColumnName;
                col.Binding = new Binding(string.Format("[{0}]", i));
                col.MinWidth = 65;
                col.MaxWidth = 420;
                dg.Columns.Add(col);
            }

            dg.ItemsSource = dt.DefaultView;
            return dg;
        }

        private void ExportarResultadoSsmsCsv()
        {
            if (_ssmsResultsTabs == null) return;
            TabItem selectedTab = _ssmsResultsTabs.SelectedItem as TabItem;
            SsmsResultSetInfo rsi = selectedTab != null ? (selectedTab.Tag as SsmsResultSetInfo) : null;
            if (rsi == null && _ssmsLastResults != null && _ssmsLastResults.Count > 0)
                rsi = _ssmsLastResults[0];

            if (rsi == null || rsi.Table == null)
            {
                StyledDialog.Info(this, "Exportar CSV", "Nenhum resultado em grade disponível para exportar.");
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.FileName = string.Format("ssms_resultado_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
            sfd.Filter = "CSV (*.csv)|*.csv";
            if (sfd.ShowDialog(this) != true) return;

            try
            {
                StringBuilder sb = new StringBuilder();
                DataTable dt = rsi.Table;
                for (int c = 0; c < dt.Columns.Count; c++)
                {
                    if (c > 0) sb.Append(';');
                    sb.Append(EscaparCelulaCsvSsms(dt.Columns[c].ColumnName));
                }
                sb.AppendLine();

                foreach (DataRow row in dt.Rows)
                {
                    for (int c = 0; c < dt.Columns.Count; c++)
                    {
                        if (c > 0) sb.Append(';');
                        sb.Append(EscaparCelulaCsvSsms(Convert.ToString(row[c])));
                    }
                    sb.AppendLine();
                }

                File.WriteAllText(sfd.FileName, "\uFEFF" + sb.ToString(), Encoding.UTF8);
                StyledDialog.Info(this, "CSV Exportado", "Resultado exportado com sucesso!", sfd.FileName);
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Exportar CSV", ex.Message);
            }
        }

        private static string EscaparCelulaCsvSsms(string val)
        {
            string s = (val ?? "").Replace("\r", " ").Replace("\n", " ");
            if (s.Contains(";") || s.Contains("\""))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private void RenderizarHistoricoSsms()
        {
            if (_ssmsHistoryListPanel == null) return;
            _ssmsHistoryListPanel.Children.Clear();

            string filter = (_ssmsHistorySearchBox != null && _ssmsHistorySearchBox.Text != null)
                ? _ssmsHistorySearchBox.Text.Trim().ToLowerInvariant()
                : "";

            List<SsmsHistoryEntry> visible = new List<SsmsHistoryEntry>();
            foreach (SsmsHistoryEntry h in _ssmsHistory)
            {
                if (h == null) continue;
                if (!string.IsNullOrEmpty(filter))
                {
                    bool ok =
                        (h.Sql != null && h.Sql.ToLowerInvariant().Contains(filter)) ||
                        (h.Database != null && h.Database.ToLowerInvariant().Contains(filter)) ||
                        (h.Timestamp != null && h.Timestamp.ToLowerInvariant().Contains(filter));
                    if (!ok) continue;
                }
                visible.Add(h);
            }

            if (_ssmsHistoryCountText != null)
                _ssmsHistoryCountText.Text = string.Format("{0} execução(ões)", visible.Count);

            if (visible.Count == 0)
            {
                _ssmsHistoryListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhuma query no histórico ainda.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(6, 12, 6, 0),
                    TextWrapping = TextWrapping.Wrap
                });
                return;
            }

            foreach (SsmsHistoryEntry entry in visible)
            {
                SsmsHistoryEntry captured = entry;

                Border item = new Border();
                item.Background = UiTheme.BgWindow;
                item.BorderBrush = UiTheme.BorderSubtle;
                item.BorderThickness = new Thickness(1);
                item.CornerRadius = new CornerRadius(7);
                item.Padding = new Thickness(9, 7, 9, 7);
                item.Margin = new Thickness(0, 0, 0, 6);
                item.Cursor = Cursors.Hand;
                item.ToolTip = captured.Sql;

                item.MouseEnter += delegate
                {
                    item.BorderBrush = UiTheme.AccentLightBlue;
                    item.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#131D30" : "#F1F5F9");
                };
                item.MouseLeave += delegate
                {
                    item.BorderBrush = UiTheme.BorderSubtle;
                    item.Background = UiTheme.BgWindow;
                };

                StackPanel sp = new StackPanel();

                DockPanel top = new DockPanel();
                TextBlock lblTime = new TextBlock
                {
                    Text = captured.Timestamp ?? "",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 10
                };
                DockPanel.SetDock(lblTime, Dock.Left);
                top.Children.Add(lblTime);

                TextBlock lblStatus = new TextBlock
                {
                    Text = (captured.Success ? "✓ " : "✕ ") + (captured.Summary ?? ""),
                    Foreground = captured.Success ? UiTheme.AccentGreen : UiTheme.AccentRed,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                DockPanel.SetDock(lblStatus, Dock.Right);
                top.Children.Add(lblStatus);
                sp.Children.Add(top);

                if (!string.IsNullOrEmpty(captured.Database))
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "[" + captured.Database + "]",
                        Foreground = UiTheme.AccentAmber,
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, 2, 0, 3)
                    });
                }

                string preview = (captured.Sql ?? "").Replace("\r\n", " ").Replace("\n", " ").Trim();
                while (preview.Contains("  ")) preview = preview.Replace("  ", " ");
                if (preview.Length > 92) preview = preview.Substring(0, 92) + "...";

                sp.Children.Add(new TextBlock
                {
                    Text = preview,
                    Foreground = UiTheme.TextSecondary,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 10.5,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 32
                });

                item.Child = sp;
                item.MouseLeftButtonUp += delegate
                {
                    if (_ssmsEditorBox != null)
                    {
                        _ssmsEditorBox.Text = captured.Sql ?? "";
                        _ssmsEditorBox.Focus();
                        _ssmsEditorBox.CaretIndex = _ssmsEditorBox.Text.Length;
                    }
                    if (_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(captured.Database))
                    {
                        _ssmsDbCombo.Text = captured.Database;
                        _ssmsDatabase = captured.Database;
                    }
                };

                _ssmsHistoryListPanel.Children.Add(item);
            }
        }

        // Icone oficial estilizado do Microsoft SQL Server Management Studio (SSMS):
        // Cilindro de banco de dados dourado/ambar + chave/martelo de gestao azul-aco
        private static UIElement CriarIconeOficialSsms(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 32, Height = 32 };

            // Corpo do cilindro de banco de dados (dourado SSMS)
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,8 L4,22 C4,24.8 8.5,27 14,27 C19.5,27 24,24.8 24,22 L24,8 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(251, 191, 36), Color.FromRgb(217, 119, 6), 90),
                Stroke = UiTheme.BrushFromHex("#92400E"),
                StrokeThickness = 1.2
            });

            // Topo eliptico do cilindro
            Ellipse topCyl = new Ellipse
            {
                Width = 20,
                Height = 7.5,
                Fill = UiTheme.BrushFromHex("#FDE68A"),
                Stroke = UiTheme.BrushFromHex("#B45309"),
                StrokeThickness = 1.2
            };
            Canvas.SetLeft(topCyl, 4);
            Canvas.SetTop(topCyl, 4.2);
            cv.Children.Add(topCyl);

            // Faixa intermediaria do cilindro
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,15 C4,17.5 8.5,19.4 14,19.4 C19.5,19.4 24,17.5 24,15"),
                Stroke = UiTheme.BrushFromHex("#92400E"),
                StrokeThickness = 1.2
            });

            // Martelo/Chave oficial do SSMS sobreposto no canto inferior direito
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M17.5,14.5 L21.5,10.5 L25.5,14.5 L23.2,16.8 L29.2,22.8 L26.4,25.6 L20.4,19.6 L18.5,21.5 L15.5,18.5 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(56, 189, 248), Color.FromRgb(2, 132, 199), 45),
                Stroke = UiTheme.BrushFromHex("#0F172A"),
                StrokeThickness = 1.1,
                StrokeLineJoin = PenLineJoin.Round
            });

            vb.Child = cv;
            return vb;
        }
    }
}
