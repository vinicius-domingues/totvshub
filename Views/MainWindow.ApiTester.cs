using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private class ApiKeyValueRow
        {
            public bool Enabled { get; set; }
            public string Key { get; set; }
            public string Value { get; set; }

            public ApiKeyValueRow(bool enabled, string key, string value)
            {
                Enabled = enabled;
                Key = key ?? "";
                Value = value ?? "";
            }
        }

        private class ApiHistoryItem
        {
            public string Timestamp { get; set; }
            public string Method { get; set; }
            public string Url { get; set; }
            public int StatusCode { get; set; }
            public long ElapsedMs { get; set; }
            public string AuthType { get; set; }
            public string BodyType { get; set; }
            public string Body { get; set; }
            public List<ApiKeyValueRow> Headers { get; set; }
            public List<ApiKeyValueRow> Params { get; set; }
        }

        private bool _apiHistoryLoaded = false;
        private List<ApiHistoryItem> _apiHistory = new List<ApiHistoryItem>();
        private string _apiMethod = "GET";
        private string _apiUrl = "http://localhost:8080/rest";
        private string _apiAuthType = "Sem autenticação";
        private string _apiBearerToken = "";
        private string _apiBasicUser = "";
        private string _apiBasicPass = "";
        private string _apiKeyName = "X-API-Key";
        private string _apiKeyValue = "";
        private string _apiKeyIn = "Header";
        private string _apiBodyType = "JSON";
        private string _apiBodyText = "{\r\n  \r\n}";

        private List<ApiKeyValueRow> _apiParams = new List<ApiKeyValueRow>
        {
            new ApiKeyValueRow(true, "", "")
        };
        private List<ApiKeyValueRow> _apiHeaders = new List<ApiKeyValueRow>
        {
            new ApiKeyValueRow(true, "Accept", "application/json"),
            new ApiKeyValueRow(true, "Content-Type", "application/json")
        };

        private bool _apiSending = false;
        private HttpWebRequest _apiActiveRequest = null;

        private string ObterCaminhoApiTesterHistory()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "api_tester_history.json") : null;
        }

        private void CarregarHistoricoApiTester()
        {
            if (_apiHistoryLoaded) return;
            _apiHistoryLoaded = true;
            try
            {
                string p = ObterCaminhoApiTesterHistory();
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    List<ApiHistoryItem> loaded = js.Deserialize<List<ApiHistoryItem>>(File.ReadAllText(p, Encoding.UTF8));
                    if (loaded != null) _apiHistory = loaded.Take(50).ToList();
                }
            }
            catch { }
        }

        private void SalvarHistoricoApiTesterAsync()
        {
            List<ApiHistoryItem> snap = _apiHistory.Take(50).ToList();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string p = ObterCaminhoApiTesterHistory();
                    if (string.IsNullOrEmpty(p)) return;
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    File.WriteAllText(p, js.Serialize(snap), Encoding.UTF8);
                }
                catch { }
            });
        }

        private static string ObterCorMetodoHttp(string method)
        {
            string m = (method ?? "GET").ToUpperInvariant();
            if (m == "GET") return "#10B981";
            if (m == "POST") return "#F59E0B";
            if (m == "PUT") return "#0284C7";
            if (m == "PATCH") return "#8B5CF6";
            if (m == "DELETE") return "#EF4444";
            return "#64748B";
        }

        private static string FormatarJsonBonito(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw ?? "";
            string trimmed = raw.Trim();
            if (!(trimmed.StartsWith("{") || trimmed.StartsWith("["))) return raw;

            StringBuilder sb = new StringBuilder(trimmed.Length + 128);
            int indent = 0;
            bool inString = false;
            bool escaped = false;

            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inString)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    inString = !inString;
                    sb.Append(ch);
                    continue;
                }
                if (!inString)
                {
                    if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n') continue;
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        indent++;
                        sb.Append("\r\n");
                        sb.Append(new string(' ', indent * 2));
                        continue;
                    }
                    if (ch == '}' || ch == ']')
                    {
                        indent = Math.Max(0, indent - 1);
                        sb.Append("\r\n");
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                        continue;
                    }
                    if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.Append("\r\n");
                        sb.Append(new string(' ', indent * 2));
                        continue;
                    }
                    if (ch == ':')
                    {
                        sb.Append(": ");
                        continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        private string MontarUrlComParams(string baseUrl, List<ApiKeyValueRow> queryParams, string extraKey, string extraVal)
        {
            string url = (baseUrl ?? "").Trim();
            if (string.IsNullOrEmpty(url)) return "";
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "http://" + url;
            }

            List<string> pairs = new List<string>();
            if (queryParams != null)
            {
                foreach (ApiKeyValueRow kv in queryParams)
                {
                    if (kv != null && kv.Enabled && !string.IsNullOrWhiteSpace(kv.Key))
                    {
                        pairs.Add(Uri.EscapeDataString(kv.Key.Trim()) + "=" + Uri.EscapeDataString(kv.Value ?? ""));
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(extraKey))
            {
                pairs.Add(Uri.EscapeDataString(extraKey.Trim()) + "=" + Uri.EscapeDataString(extraVal ?? ""));
            }

            if (pairs.Count == 0) return url;
            string sep = url.Contains("?") ? "&" : "?";
            return url + sep + string.Join("&", pairs.ToArray());
        }

        private void ShowApiTesterView()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.ApiTester;
            CarregarHistoricoApiTester();

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            // Header
            Border headerBorder = new Border();
            headerBorder.Background = UiTheme.BgHeader;
            headerBorder.BorderBrush = UiTheme.BorderSubtle;
            headerBorder.BorderThickness = new Thickness(0, 0, 0, 1);
            headerBorder.Padding = new Thickness(20, 10, 20, 10);

            DockPanel headDock = new DockPanel();

            // Atalho rapido para preencher URL REST de AppServers detectados
            StackPanel headRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            List<AmbienteInfo> restEnvs = _ambientes != null
                ? _ambientes.Where(a => a != null && !string.IsNullOrWhiteSpace(a.RestPort)).ToList()
                : new List<AmbienteInfo>();

            ComboBox cmbRestPreset = new ComboBox
            {
                Width = 240,
                Height = 30,
                FontSize = 11.5,
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Preencher rapidamente URL REST de um AppServer detectado"
            };
            cmbRestPreset.Items.Add("Ambientes REST detectados...");
            foreach (AmbienteInfo re in restEnvs)
                cmbRestPreset.Items.Add(string.Format("{0}  (http://localhost:{1}/rest)", re.NomeIni, re.RestPort));
            cmbRestPreset.SelectedIndex = 0;
            headRight.Children.Add(cmbRestPreset);
            DockPanel.SetDock(headRight, Dock.Right);
            headDock.Children.Add(headRight);

            StackPanel headLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnBack = UiTheme.CreateActionButton("← Ferramentas", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBack.Height = 30;
            btnBack.Padding = new Thickness(12, 0, 12, 0);
            btnBack.Margin = new Thickness(0, 0, 14, 0);
            btnBack.Click += delegate
            {
                _ssmsViewMode = SsmsViewMode.ToolsHome;
                ShowFerramentasView();
            };
            headLeft.Children.Add(btnBack);

            StackPanel headTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            headTitles.Children.Add(new TextBlock
            {
                Text = "Testador de API Integrado",
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            headTitles.Children.Add(new TextBlock
            {
                Text = "Cliente HTTP completo (estilo Postman / Swagger) — Método, URL, Parâmetros, Headers, Auth, Conteúdo e Retorno",
                Foreground = UiTheme.TextMuted,
                FontSize = 11
            });
            headLeft.Children.Add(headTitles);
            headDock.Children.Add(headLeft);
            headerBorder.Child = headDock;

            Grid.SetRow(headerBorder, 1);
            rootGrid.Children.Add(headerBorder);

            // Main Body: Left History (240px) + Right Workspace (*)
            Grid bodyGrid = new Grid();
            bodyGrid.Margin = new Thickness(16, 12, 16, 14);
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left History Card
            Border histCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10)
            };
            Grid histGrid = new Grid();
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel histHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button btnClearHist = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, "#DC2626");
            btnClearHist.Height = 22;
            btnClearHist.FontSize = 10;
            btnClearHist.Padding = new Thickness(8, 0, 8, 0);
            DockPanel.SetDock(btnClearHist, Dock.Right);
            histHead.Children.Add(btnClearHist);
            histHead.Children.Add(new TextBlock
            {
                Text = "HISTÓRICO",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetRow(histHead, 0);
            histGrid.Children.Add(histHead);

            ScrollViewer histScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel histListPanel = new StackPanel();
            histScroll.Content = histListPanel;
            Grid.SetRow(histScroll, 1);
            histGrid.Children.Add(histScroll);
            histCard.Child = histGrid;

            Grid.SetColumn(histCard, 0);
            bodyGrid.Children.Add(histCard);

            // Right Workspace: Request Bar + Request Tabs + Response Panel
            Grid workGrid = new Grid();
            workGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // URL Bar
            workGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46, GridUnitType.Star), MinHeight = 170 }); // Request Tabs
            workGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) }); // Splitter
            workGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54, GridUnitType.Star), MinHeight = 180 }); // Response Panel

            // 1. URL Bar
            Border urlCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid urlGrid = new Grid();
            urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ComboBox cmbMethod = new ComboBox
            {
                Height = 36,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            string[] methods = new string[] { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };
            foreach (string m in methods) cmbMethod.Items.Add(m);
            cmbMethod.SelectedItem = _apiMethod;
            Grid.SetColumn(cmbMethod, 0);
            urlGrid.Children.Add(cmbMethod);

            TextBox txtUrl = new TextBox
            {
                Text = _apiUrl,
                Height = 36,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txtUrl, 2);
            urlGrid.Children.Add(txtUrl);

            StackPanel sendStack = new StackPanel { Orientation = Orientation.Horizontal };
            Button btnSend = UiTheme.CreateActionButton("▶ Enviar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSend.Height = 36;
            btnSend.Padding = new Thickness(18, 0, 18, 0);
            btnSend.FontSize = 13;
            btnSend.FontWeight = FontWeights.Bold;
            sendStack.Children.Add(btnSend);

            Button btnCancel = UiTheme.CreateActionButton("✕", "#DC2626", "#EF4444");
            btnCancel.Height = 36;
            btnCancel.Width = 36;
            btnCancel.Padding = new Thickness(0);
            btnCancel.Margin = new Thickness(6, 0, 0, 0);
            btnCancel.ToolTip = "Cancelar requisição em andamento";
            btnCancel.Visibility = Visibility.Collapsed;
            sendStack.Children.Add(btnCancel);

            Grid.SetColumn(sendStack, 4);
            urlGrid.Children.Add(sendStack);
            urlCard.Child = urlGrid;

            Grid.SetRow(urlCard, 0);
            workGrid.Children.Add(urlCard);

            cmbRestPreset.SelectionChanged += delegate
            {
                if (cmbRestPreset.SelectedIndex > 0 && cmbRestPreset.SelectedIndex - 1 < restEnvs.Count)
                {
                    AmbienteInfo re = restEnvs[cmbRestPreset.SelectedIndex - 1];
                    txtUrl.Text = string.Format("http://localhost:{0}/rest", re.RestPort);
                    _apiUrl = txtUrl.Text;
                }
            };

            // 2. Request Tabs (Params, Headers, Auth, Conteudo)
            Border reqCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10)
            };

            Grid reqContainer = new Grid();
            reqContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            reqContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel reqTabBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            ContentControl reqTabContent = new ContentControl();

            int activeReqTab = 0; // 0=Params, 1=Headers, 2=Auth, 3=Body
            List<Button> reqTabBtns = new List<Button>();

            // Views das 4 sub-abas de requisicao
            // A) Params editor
            StackPanel paramsEditorRoot = new StackPanel();
            StackPanel paramsRowsPanel = new StackPanel();
            Action renderParamsRows = null;
            renderParamsRows = delegate
            {
                paramsRowsPanel.Children.Clear();
                foreach (ApiKeyValueRow row in _apiParams)
                {
                    ApiKeyValueRow cap = row;
                    paramsRowsPanel.Children.Add(CriarLinhaChaveValorApi(cap, "Parâmetro", "Valor", delegate
                    {
                        _apiParams.Remove(cap);
                        if (_apiParams.Count == 0) _apiParams.Add(new ApiKeyValueRow(true, "", ""));
                        renderParamsRows();
                    }));
                }
            };
            renderParamsRows();

            Button btnAddParam = UiTheme.CreateActionButton("+ Adicionar parâmetro", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnAddParam.Height = 26;
            btnAddParam.FontSize = 11;
            btnAddParam.Padding = new Thickness(10, 0, 10, 0);
            btnAddParam.HorizontalAlignment = HorizontalAlignment.Left;
            btnAddParam.Margin = new Thickness(0, 6, 0, 0);
            btnAddParam.Click += delegate { _apiParams.Add(new ApiKeyValueRow(true, "", "")); renderParamsRows(); };

            paramsEditorRoot.Children.Add(paramsRowsPanel);
            paramsEditorRoot.Children.Add(btnAddParam);
            ScrollViewer paramsScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = paramsEditorRoot };

            // B) Headers editor
            StackPanel headersEditorRoot = new StackPanel();
            StackPanel headersRowsPanel = new StackPanel();
            Action renderHeadersRows = null;
            renderHeadersRows = delegate
            {
                headersRowsPanel.Children.Clear();
                foreach (ApiKeyValueRow row in _apiHeaders)
                {
                    ApiKeyValueRow cap = row;
                    headersRowsPanel.Children.Add(CriarLinhaChaveValorApi(cap, "Header (ex: Authorization)", "Valor", delegate
                    {
                        _apiHeaders.Remove(cap);
                        if (_apiHeaders.Count == 0) _apiHeaders.Add(new ApiKeyValueRow(true, "", ""));
                        renderHeadersRows();
                    }));
                }
            };
            renderHeadersRows();

            Button btnAddHeader = UiTheme.CreateActionButton("+ Adicionar header", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnAddHeader.Height = 26;
            btnAddHeader.FontSize = 11;
            btnAddHeader.Padding = new Thickness(10, 0, 10, 0);
            btnAddHeader.HorizontalAlignment = HorizontalAlignment.Left;
            btnAddHeader.Margin = new Thickness(0, 6, 0, 0);
            btnAddHeader.Click += delegate { _apiHeaders.Add(new ApiKeyValueRow(true, "", "")); renderHeadersRows(); };

            headersEditorRoot.Children.Add(headersRowsPanel);
            headersEditorRoot.Children.Add(btnAddHeader);
            ScrollViewer headersScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = headersEditorRoot };

            // C) Auth editor
            StackPanel authRoot = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
            StackPanel authTypeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            authTypeRow.Children.Add(new TextBlock
            {
                Text = "Tipo de Autenticação:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });
            ComboBox cmbAuthType = new ComboBox { Width = 220, Height = 30, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
            cmbAuthType.Items.Add("Sem autenticação");
            cmbAuthType.Items.Add("Bearer Token");
            cmbAuthType.Items.Add("Basic Auth");
            cmbAuthType.Items.Add("API Key");
            cmbAuthType.SelectedItem = _apiAuthType;
            authTypeRow.Children.Add(cmbAuthType);
            authRoot.Children.Add(authTypeRow);

            ContentControl authFieldsHost = new ContentControl();
            authRoot.Children.Add(authFieldsHost);

            Action renderAuthFields = delegate
            {
                string sel = Convert.ToString(cmbAuthType.SelectedItem) ?? "Sem autenticação";
                _apiAuthType = sel;
                if (sel == "Bearer Token")
                {
                    StackPanel sp = new StackPanel();
                    sp.Children.Add(new TextBlock { Text = "Token (enviado em Authorization: Bearer <token>):", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    TextBox tb = CriarCampoTextoApi(_apiBearerToken, "Cole o JWT ou Bearer token aqui...");
                    tb.TextChanged += delegate { _apiBearerToken = tb.Text; };
                    sp.Children.Add(tb);
                    authFieldsHost.Content = sp;
                }
                else if (sel == "Basic Auth")
                {
                    Grid gBasic = new Grid();
                    gBasic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    gBasic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                    gBasic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    StackPanel spU = new StackPanel();
                    spU.Children.Add(new TextBlock { Text = "Usuário:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    TextBox tbU = CriarCampoTextoApi(_apiBasicUser, "admin");
                    tbU.TextChanged += delegate { _apiBasicUser = tbU.Text; };
                    spU.Children.Add(tbU);
                    Grid.SetColumn(spU, 0);
                    gBasic.Children.Add(spU);

                    StackPanel spP = new StackPanel();
                    spP.Children.Add(new TextBlock { Text = "Senha:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    TextBox tbP = CriarCampoTextoApi(_apiBasicPass, "senha");
                    tbP.TextChanged += delegate { _apiBasicPass = tbP.Text; };
                    spP.Children.Add(tbP);
                    Grid.SetColumn(spP, 2);
                    gBasic.Children.Add(spP);

                    authFieldsHost.Content = gBasic;
                }
                else if (sel == "API Key")
                {
                    Grid gKey = new Grid();
                    gKey.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    gKey.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                    gKey.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    gKey.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                    gKey.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

                    StackPanel spK = new StackPanel();
                    spK.Children.Add(new TextBlock { Text = "Nome da chave:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    TextBox tbK = CriarCampoTextoApi(_apiKeyName, "X-API-Key");
                    tbK.TextChanged += delegate { _apiKeyName = tbK.Text; };
                    spK.Children.Add(tbK);
                    Grid.SetColumn(spK, 0);
                    gKey.Children.Add(spK);

                    StackPanel spV = new StackPanel();
                    spV.Children.Add(new TextBlock { Text = "Valor:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    TextBox tbV = CriarCampoTextoApi(_apiKeyValue, "Valor da API Key");
                    tbV.TextChanged += delegate { _apiKeyValue = tbV.Text; };
                    spV.Children.Add(tbV);
                    Grid.SetColumn(spV, 2);
                    gKey.Children.Add(spV);

                    StackPanel spIn = new StackPanel();
                    spIn.Children.Add(new TextBlock { Text = "Enviar em:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
                    ComboBox cmbIn = new ComboBox { Height = 30, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
                    cmbIn.Items.Add("Header");
                    cmbIn.Items.Add("Query Param");
                    cmbIn.SelectedItem = _apiKeyIn;
                    cmbIn.SelectionChanged += delegate { _apiKeyIn = Convert.ToString(cmbIn.SelectedItem) ?? "Header"; };
                    spIn.Children.Add(cmbIn);
                    Grid.SetColumn(spIn, 4);
                    gKey.Children.Add(spIn);

                    authFieldsHost.Content = gKey;
                }
                else
                {
                    authFieldsHost.Content = new TextBlock
                    {
                        Text = "Esta requisição será enviada sem cabeçalhos automáticos de autenticação.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11.5
                    };
                }
            };
            cmbAuthType.SelectionChanged += delegate { renderAuthFields(); };
            renderAuthFields();
            ScrollViewer authScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = authRoot };

            // D) Body (Conteudo) editor
            Grid bodyEditorGrid = new Grid();
            bodyEditorGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bodyEditorGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel bodyTools = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            Button btnFmtJson = UiTheme.CreateActionButton("Formatar JSON", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnFmtJson.Height = 26;
            btnFmtJson.FontSize = 11;
            btnFmtJson.Padding = new Thickness(10, 0, 10, 0);
            DockPanel.SetDock(btnFmtJson, Dock.Right);
            bodyTools.Children.Add(btnFmtJson);

            StackPanel bodyTypeRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bodyTypeRow.Children.Add(new TextBlock { Text = "Tipo:", Foreground = UiTheme.TextSecondary, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            ComboBox cmbBodyType = new ComboBox { Width = 180, Height = 26, FontSize = 11.5, VerticalContentAlignment = VerticalAlignment.Center };
            cmbBodyType.Items.Add("Nenhum");
            cmbBodyType.Items.Add("JSON");
            cmbBodyType.Items.Add("Texto / XML (Raw)");
            cmbBodyType.Items.Add("Form URL-Encoded");
            cmbBodyType.SelectedItem = _apiBodyType;
            cmbBodyType.SelectionChanged += delegate { _apiBodyType = Convert.ToString(cmbBodyType.SelectedItem) ?? "JSON"; };
            bodyTypeRow.Children.Add(cmbBodyType);
            bodyTools.Children.Add(bodyTypeRow);

            Grid.SetRow(bodyTools, 0);
            bodyEditorGrid.Children.Add(bodyTools);

            TextBox txtBody = new TextBox
            {
                Text = _apiBodyText,
                AcceptsReturn = true,
                AcceptsTab = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6)
            };
            txtBody.TextChanged += delegate { _apiBodyText = txtBody.Text; };
            btnFmtJson.Click += delegate { txtBody.Text = FormatarJsonBonito(txtBody.Text); };
            Grid.SetRow(txtBody, 1);
            bodyEditorGrid.Children.Add(txtBody);

            string[] reqTabNames = new string[] { "Parâmetros", "Headers", "Auth", "Conteúdo (Body)" };
            Action<int> selectReqTab = delegate(int idx)
            {
                activeReqTab = idx;
                for (int i = 0; i < reqTabBtns.Count; i++)
                {
                    reqTabBtns[i].Background = UiTheme.BrushFromHex(i == idx ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                }
                if (idx == 0) reqTabContent.Content = paramsScroll;
                else if (idx == 1) reqTabContent.Content = headersScroll;
                else if (idx == 2) reqTabContent.Content = authScroll;
                else reqTabContent.Content = bodyEditorGrid;
            };

            for (int i = 0; i < reqTabNames.Length; i++)
            {
                int capI = i;
                Button tb = UiTheme.CreateActionButton(reqTabNames[i], UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                tb.Height = 28;
                tb.FontSize = 11.5;
                tb.Padding = new Thickness(12, 0, 12, 0);
                tb.Margin = new Thickness(0, 0, 6, 0);
                tb.Click += delegate { selectReqTab(capI); };
                reqTabBtns.Add(tb);
                reqTabBar.Children.Add(tb);
            }
            selectReqTab(0);

            Grid.SetRow(reqTabBar, 0);
            reqContainer.Children.Add(reqTabBar);
            Grid.SetRow(reqTabContent, 1);
            reqContainer.Children.Add(reqTabContent);
            reqCard.Child = reqContainer;

            Grid.SetRow(reqCard, 1);
            workGrid.Children.Add(reqCard);

            // Splitter
            GridSplitter splitter = new GridSplitter
            {
                Height = 6,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                Cursor = Cursors.SizeNS
            };
            Grid.SetRow(splitter, 2);
            workGrid.Children.Add(splitter);

            // 3. Response Panel
            Border respCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10)
            };
            Grid respGrid = new Grid();
            respGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            respGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel respHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

            StackPanel respMetaRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border statusPill = new Border
            {
                Background = UiTheme.TagBg,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 8, 0)
            };
            TextBlock lblStatusVal = new TextBlock { Text = "Aguardando envio", Foreground = UiTheme.TextMuted, FontSize = 11, FontWeight = FontWeights.Bold };
            statusPill.Child = lblStatusVal;
            respMetaRight.Children.Add(statusPill);

            TextBlock lblTimeSize = new TextBlock { Text = "", Foreground = UiTheme.TextSecondary, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            respMetaRight.Children.Add(lblTimeSize);

            Button btnCopyResp = UiTheme.CreateActionButton("Copiar retorno", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnCopyResp.Height = 26;
            btnCopyResp.FontSize = 11;
            btnCopyResp.Padding = new Thickness(10, 0, 10, 0);
            respMetaRight.Children.Add(btnCopyResp);

            DockPanel.SetDock(respMetaRight, Dock.Right);
            respHead.Children.Add(respMetaRight);

            StackPanel respTabBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnRespBodyTab = UiTheme.CreateActionButton("Retorno", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnRespBodyTab.Height = 26; btnRespBodyTab.FontSize = 11; btnRespBodyTab.Padding = new Thickness(12, 0, 12, 0); btnRespBodyTab.Margin = new Thickness(0, 0, 6, 0);
            Button btnRespHeadersTab = UiTheme.CreateActionButton("Headers do Retorno", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnRespHeadersTab.Height = 26; btnRespHeadersTab.FontSize = 11; btnRespHeadersTab.Padding = new Thickness(12, 0, 12, 0);
            respTabBar.Children.Add(btnRespBodyTab);
            respTabBar.Children.Add(btnRespHeadersTab);
            respHead.Children.Add(respTabBar);

            Grid.SetRow(respHead, 0);
            respGrid.Children.Add(respHead);

            TextBox txtRespBody = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                Text = "Clique em '▶ Enviar' para disparar a requisição HTTP e visualizar o retorno aqui."
            };
            TextBox txtRespHeaders = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 11.5,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                Visibility = Visibility.Collapsed
            };

            Grid respContentGrid = new Grid();
            respContentGrid.Children.Add(txtRespBody);
            respContentGrid.Children.Add(txtRespHeaders);
            Grid.SetRow(respContentGrid, 1);
            respGrid.Children.Add(respContentGrid);

            btnRespBodyTab.Click += delegate
            {
                btnRespBodyTab.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                btnRespHeadersTab.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
                txtRespBody.Visibility = Visibility.Visible;
                txtRespHeaders.Visibility = Visibility.Collapsed;
            };
            btnRespHeadersTab.Click += delegate
            {
                btnRespHeadersTab.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                btnRespBodyTab.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
                txtRespBody.Visibility = Visibility.Collapsed;
                txtRespHeaders.Visibility = Visibility.Visible;
            };
            btnCopyResp.Click += delegate
            {
                try
                {
                    string txt = txtRespBody.Visibility == Visibility.Visible ? txtRespBody.Text : txtRespHeaders.Text;
                    if (!string.IsNullOrEmpty(txt)) Clipboard.SetText(txt);
                }
                catch { }
            };

            respCard.Child = respGrid;
            Grid.SetRow(respCard, 3);
            workGrid.Children.Add(respCard);

            Grid.SetColumn(workGrid, 2);
            bodyGrid.Children.Add(workGrid);

            Grid.SetRow(bodyGrid, 2);
            rootGrid.Children.Add(bodyGrid);

            // Renderizar historico lateral
            Action renderHistory = null;
            renderHistory = delegate
            {
                histListPanel.Children.Clear();
                if (_apiHistory.Count == 0)
                {
                    histListPanel.Children.Add(new TextBlock
                    {
                        Text = "Nenhuma requisição enviada ainda.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(2, 4, 2, 4)
                    });
                    return;
                }

                foreach (ApiHistoryItem h in _apiHistory)
                {
                    ApiHistoryItem cap = h;
                    Border hItem = new Border
                    {
                        Background = UiTheme.BgInput,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(8, 6, 8, 6),
                        Margin = new Thickness(0, 0, 0, 6),
                        Cursor = Cursors.Hand
                    };
                    StackPanel hSp = new StackPanel();
                    DockPanel hTop = new DockPanel();
                    TextBlock mTxt = new TextBlock
                    {
                        Text = cap.Method,
                        Foreground = UiTheme.BrushFromHex(ObterCorMetodoHttp(cap.Method)),
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Margin = new Thickness(0, 0, 6, 0)
                    };
                    DockPanel.SetDock(mTxt, Dock.Left);
                    hTop.Children.Add(mTxt);

                    TextBlock stTxt = new TextBlock
                    {
                        Text = cap.StatusCode > 0 ? string.Format("{0} • {1}ms", cap.StatusCode, cap.ElapsedMs) : "ERR",
                        Foreground = cap.StatusCode >= 200 && cap.StatusCode < 300 ? UiTheme.AccentGreen : (cap.StatusCode >= 400 ? UiTheme.AccentRed : UiTheme.TextMuted),
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    DockPanel.SetDock(stTxt, Dock.Right);
                    hTop.Children.Add(stTxt);
                    hSp.Children.Add(hTop);

                    hSp.Children.Add(new TextBlock
                    {
                        Text = cap.Url,
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 10.5,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 2, 0, 0),
                        ToolTip = cap.Url
                    });
                    hSp.Children.Add(new TextBlock
                    {
                        Text = cap.Timestamp,
                        Foreground = UiTheme.TextMuted,
                        FontSize = 9.5,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                    hItem.Child = hSp;
                    hItem.MouseLeftButtonUp += delegate
                    {
                        _apiMethod = cap.Method ?? "GET";
                        cmbMethod.SelectedItem = _apiMethod;
                        _apiUrl = cap.Url ?? "";
                        txtUrl.Text = _apiUrl;
                        if (cap.BodyType != null) { _apiBodyType = cap.BodyType; cmbBodyType.SelectedItem = _apiBodyType; }
                        if (cap.Body != null) { _apiBodyText = cap.Body; txtBody.Text = _apiBodyText; }
                        if (cap.Headers != null && cap.Headers.Count > 0) { _apiHeaders = cap.Headers.Select(x => new ApiKeyValueRow(x.Enabled, x.Key, x.Value)).ToList(); renderHeadersRows(); }
                        if (cap.Params != null && cap.Params.Count > 0) { _apiParams = cap.Params.Select(x => new ApiKeyValueRow(x.Enabled, x.Key, x.Value)).ToList(); renderParamsRows(); }
                    };
                    histListPanel.Children.Add(hItem);
                }
            };
            renderHistory();

            btnClearHist.Click += delegate
            {
                _apiHistory.Clear();
                SalvarHistoricoApiTesterAsync();
                renderHistory();
            };

            // Enviar requisicao HTTP
            Action enviarRequisicao = delegate
            {
                if (_apiSending) return;
                string method = Convert.ToString(cmbMethod.SelectedItem) ?? "GET";
                string rawUrl = (txtUrl.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(rawUrl))
                {
                    StyledDialog.Info(this, "Testador de API", "Informe a URL de destino para enviar a requisição.");
                    return;
                }

                _apiMethod = method;
                _apiUrl = rawUrl;
                _apiSending = true;
                btnSend.IsEnabled = false;
                btnSend.Content = "Enviando...";
                btnCancel.Visibility = Visibility.Visible;
                lblStatusVal.Text = "Enviando...";
                lblStatusVal.Foreground = UiTheme.AccentLightBlue;
                lblTimeSize.Text = "";

                List<ApiKeyValueRow> snapParams = _apiParams.Select(x => new ApiKeyValueRow(x.Enabled, x.Key, x.Value)).ToList();
                List<ApiKeyValueRow> snapHeaders = _apiHeaders.Select(x => new ApiKeyValueRow(x.Enabled, x.Key, x.Value)).ToList();
                string snapAuthType = _apiAuthType;
                string snapBearer = _apiBearerToken;
                string snapBasicU = _apiBasicUser;
                string snapBasicP = _apiBasicPass;
                string snapKeyName = _apiKeyName;
                string snapKeyVal = _apiKeyValue;
                string snapKeyIn = _apiKeyIn;
                string snapBodyType = _apiBodyType;
                string snapBody = _apiBodyText ?? "";

                string extraQueryKey = (snapAuthType == "API Key" && snapKeyIn == "Query Param") ? snapKeyName : null;
                string finalUrl = MontarUrlComParams(rawUrl, snapParams, extraQueryKey, snapKeyVal);

                ThreadPool.QueueUserWorkItem(delegate
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    int statusCode = 0;
                    string statusDesc = "";
                    string respBody = "";
                    StringBuilder respHeadersSb = new StringBuilder();
                    string errorMsg = null;

                    try
                    {
                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(finalUrl);
                        _apiActiveRequest = req;
                        req.Method = method;
                        req.Timeout = 30000;
                        req.ReadWriteTimeout = 30000;
                        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                        bool hasContentType = false;
                        foreach (ApiKeyValueRow h in snapHeaders)
                        {
                            if (!h.Enabled || string.IsNullOrWhiteSpace(h.Key)) continue;
                            string hk = h.Key.Trim();
                            string hv = h.Value ?? "";
                            if (string.Equals(hk, "Content-Type", StringComparison.OrdinalIgnoreCase))
                            {
                                req.ContentType = hv;
                                hasContentType = true;
                            }
                            else if (string.Equals(hk, "Accept", StringComparison.OrdinalIgnoreCase))
                            {
                                req.Accept = hv;
                            }
                            else if (string.Equals(hk, "User-Agent", StringComparison.OrdinalIgnoreCase))
                            {
                                req.UserAgent = hv;
                            }
                            else
                            {
                                try { req.Headers[hk] = hv; } catch { }
                            }
                        }

                        if (string.IsNullOrEmpty(req.UserAgent))
                            req.UserAgent = "TOTVSHub-ApiTester/" + UiTheme.AppVersion;

                        // Auth
                        if (snapAuthType == "Bearer Token" && !string.IsNullOrWhiteSpace(snapBearer))
                        {
                            req.Headers["Authorization"] = "Bearer " + snapBearer.Trim();
                        }
                        else if (snapAuthType == "Basic Auth" && (!string.IsNullOrEmpty(snapBasicU) || !string.IsNullOrEmpty(snapBasicP)))
                        {
                            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes((snapBasicU ?? "") + ":" + (snapBasicP ?? "")));
                            req.Headers["Authorization"] = "Basic " + b64;
                        }
                        else if (snapAuthType == "API Key" && snapKeyIn == "Header" && !string.IsNullOrWhiteSpace(snapKeyName))
                        {
                            req.Headers[snapKeyName.Trim()] = snapKeyVal ?? "";
                        }

                        // Body
                        bool canHaveBody = method != "GET" && method != "HEAD";
                        if (canHaveBody && snapBodyType != "Nenhum" && !string.IsNullOrEmpty(snapBody))
                        {
                            if (!hasContentType)
                            {
                                if (snapBodyType == "JSON") req.ContentType = "application/json; charset=utf-8";
                                else if (snapBodyType == "Form URL-Encoded") req.ContentType = "application/x-www-form-urlencoded";
                                else req.ContentType = "text/plain; charset=utf-8";
                            }
                            byte[] data = Encoding.UTF8.GetBytes(snapBody);
                            req.ContentLength = data.Length;
                            using (Stream reqStream = req.GetRequestStream())
                            {
                                reqStream.Write(data, 0, data.Length);
                            }
                        }

                        HttpWebResponse resp = null;
                        try
                        {
                            resp = (HttpWebResponse)req.GetResponse();
                        }
                        catch (WebException wex)
                        {
                            resp = wex.Response as HttpWebResponse;
                            if (resp == null)
                                errorMsg = wex.Message;
                        }

                        if (resp != null)
                        {
                            using (resp)
                            {
                                statusCode = (int)resp.StatusCode;
                                statusDesc = resp.StatusDescription ?? "";
                                foreach (string hk in resp.Headers.AllKeys)
                                    respHeadersSb.AppendLine(hk + ": " + resp.Headers[hk]);
                                using (Stream rs = resp.GetResponseStream())
                                {
                                    if (rs != null)
                                    {
                                        using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                                            respBody = sr.ReadToEnd();
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        errorMsg = ex.Message;
                    }
                    finally
                    {
                        sw.Stop();
                        _apiActiveRequest = null;
                    }

                    long elapsed = sw.ElapsedMilliseconds;
                    string formattedBody = !string.IsNullOrEmpty(errorMsg)
                        ? ("Erro ao conectar:\r\n" + errorMsg)
                        : FormatarJsonBonito(respBody);
                    int byteLen = Encoding.UTF8.GetByteCount(respBody ?? "");

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _apiSending = false;
                        btnSend.IsEnabled = true;
                        btnSend.Content = "▶ Enviar";
                        btnCancel.Visibility = Visibility.Collapsed;

                        if (!string.IsNullOrEmpty(errorMsg))
                        {
                            lblStatusVal.Text = "ERRO";
                            lblStatusVal.Foreground = UiTheme.AccentRed;
                            statusPill.BorderBrush = UiTheme.AccentRed;
                        }
                        else
                        {
                            lblStatusVal.Text = string.Format("{0} {1}", statusCode, statusDesc);
                            Brush stColor = statusCode >= 200 && statusCode < 300 ? UiTheme.AccentGreen
                                : (statusCode >= 300 && statusCode < 400 ? UiTheme.AccentLightBlue
                                : (statusCode >= 400 && statusCode < 500 ? UiTheme.AccentAmber : UiTheme.AccentRed));
                            lblStatusVal.Foreground = stColor;
                            statusPill.BorderBrush = stColor;
                        }

                        string sizeText = byteLen >= 1024 ? string.Format("{0:0.0} KB", byteLen / 1024.0) : (byteLen + " B");
                        lblTimeSize.Text = string.Format("Tempo: {0} ms  •  Tamanho: {1}", elapsed, sizeText);

                        txtRespBody.Text = string.IsNullOrEmpty(formattedBody) ? "(Retorno vazio)" : formattedBody;
                        txtRespHeaders.Text = respHeadersSb.Length > 0 ? respHeadersSb.ToString() : "(Sem headers de retorno)";

                        _apiHistory.Insert(0, new ApiHistoryItem
                        {
                            Timestamp = DateTime.Now.ToString("dd/MM HH:mm:ss"),
                            Method = method,
                            Url = rawUrl,
                            StatusCode = statusCode,
                            ElapsedMs = elapsed,
                            AuthType = snapAuthType,
                            BodyType = snapBodyType,
                            Body = snapBody,
                            Headers = snapHeaders,
                            Params = snapParams
                        });
                        if (_apiHistory.Count > 50) _apiHistory.RemoveRange(50, _apiHistory.Count - 50);
                        renderHistory();
                        SalvarHistoricoApiTesterAsync();
                        RegistrarUsoFuncionalidade("enviou requisição no Testador de API (" + method + ")");
                    }));
                });
            };

            btnSend.Click += delegate { enviarRequisicao(); };
            btnCancel.Click += delegate
            {
                try { if (_apiActiveRequest != null) _apiActiveRequest.Abort(); } catch { }
            };
            txtUrl.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.Key == Key.Enter)
                {
                    ev.Handled = true;
                    enviarRequisicao();
                }
            };

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);
        }

        private UIElement CriarLinhaChaveValorApi(ApiKeyValueRow row, string keyHint, string valHint, Action onRemove)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CheckBox chk = new CheckBox
            {
                IsChecked = row.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            chk.Checked += delegate { row.Enabled = true; };
            chk.Unchecked += delegate { row.Enabled = false; };
            Grid.SetColumn(chk, 0);
            g.Children.Add(chk);

            TextBox tbK = CriarCampoTextoApi(row.Key, keyHint);
            tbK.TextChanged += delegate { row.Key = tbK.Text; };
            Grid.SetColumn(tbK, 1);
            g.Children.Add(tbK);

            TextBox tbV = CriarCampoTextoApi(row.Value, valHint);
            tbV.TextChanged += delegate { row.Value = tbV.Text; };
            Grid.SetColumn(tbV, 3);
            g.Children.Add(tbV);

            Button btnRm = UiTheme.CreateActionButton("✕", UiTheme.NeutralBtnHex, "#DC2626");
            btnRm.Width = 28;
            btnRm.Height = 30;
            btnRm.Padding = new Thickness(0);
            btnRm.FontSize = 11;
            btnRm.Click += delegate { if (onRemove != null) onRemove(); };
            Grid.SetColumn(btnRm, 5);
            g.Children.Add(btnRm);

            return g;
        }

        private TextBox CriarCampoTextoApi(string initialText, string tooltip)
        {
            return new TextBox
            {
                Text = initialText ?? "",
                Height = 30,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = tooltip
            };
        }

        private static UIElement CriarIconeOficialPostman(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 32, Height = 32 };
            Ellipse bg = new Ellipse { Width = 30, Height = 30, Fill = UiTheme.BrushFromHex("#FF6C37") };
            Canvas.SetLeft(bg, 1); Canvas.SetTop(bg, 1);
            cv.Children.Add(bg);
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M10,20 L21,11 M16,10 L22,10 L22,16"),
                Stroke = Brushes.White,
                StrokeThickness = 2.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconeSupportens(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 32, Height = 32 };
            Border ring = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = UiTheme.BrushFromHex("#4F46E5") };
            Canvas.SetLeft(ring, 1); Canvas.SetTop(ring, 1);
            cv.Children.Add(ring);
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M11,13 C11,10 21,10 21,13 C21,16 11,16 11,19 C11,22 21,22 21,19"),
                Stroke = Brushes.White,
                StrokeThickness = 2.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconeApiTester(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 32, Height = 32 };
            Border bg = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = UiTheme.BrushFromHex("#059669") };
            Canvas.SetLeft(bg, 1); Canvas.SetTop(bg, 1);
            cv.Children.Add(bg);
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M11,10 L7,16 L11,22 M21,10 L25,16 L21,22 M18,9 L14,23"),
                Stroke = Brushes.White,
                StrokeThickness = 2.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private void AbrirPostmanLocal()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string foundExe = null;
                string errMsg = null;
                try
                {
                    string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    List<string> candidates = new List<string>
                    {
                        Path.Combine(localApp, @"Postman\Postman.exe"),
                        @"C:\Program Files\Postman\Postman.exe",
                        @"C:\Program Files (x86)\Postman\Postman.exe"
                    };

                    string postmanRoot = Path.Combine(localApp, "Postman");
                    if (Directory.Exists(postmanRoot))
                    {
                        try
                        {
                            foreach (string sub in Directory.GetDirectories(postmanRoot, "app-*").OrderByDescending(d => d))
                                candidates.Add(Path.Combine(sub, "Postman.exe"));
                        }
                        catch { }
                    }

                    foreach (string c in candidates)
                    {
                        if (!string.IsNullOrEmpty(c) && File.Exists(c))
                        {
                            foundExe = c;
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(foundExe))
                    {
                        ProcessStartInfo psi = new ProcessStartInfo
                        {
                            FileName = foundExe,
                            UseShellExecute = true,
                            WorkingDirectory = Path.GetDirectoryName(foundExe)
                        };
                        Process.Start(psi);
                    }
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Erro ao Abrir Postman", "Não foi possível iniciar o Postman.", errMsg);
                    }
                    else if (string.IsNullOrEmpty(foundExe))
                    {
                        StyledDialog.Info(this,
                            "Postman não encontrado",
                            "Não encontramos o executável Postman.exe instalado localmente.",
                            "Verifique se o Postman está instalado em %LocalAppData%\\Postman\\Postman.exe ou use o Testador de API Integrado no TOTVSHub.");
                    }
                    else
                    {
                        RegistrarUsoFuncionalidade("abriu Postman por Ferramentas");
                        NotificarWindows("Postman Aberto", "Postman iniciado localmente pelo TOTVSHub.");
                    }
                }));
            });
        }
    }
}
