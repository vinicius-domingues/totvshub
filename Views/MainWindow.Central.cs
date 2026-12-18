using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private class CentralDownloadOption
        {
            public string Title;
            public string Subtitle;
            public string Badge;
            public string Url;

            public CentralDownloadOption(string title, string subtitle, string badge, string url)
            {
                Title = title;
                Subtitle = subtitle;
                Badge = badge;
                Url = url;
            }
        }

        private class CentralCardItem
        {
            public string Id;
            public string Title;
            public string Description;
            public string Category;
            public string AccentHex;
            public string DirectUrl;
            public List<CentralDownloadOption> Options;
            public Action CustomAction;
            public Func<Brush, double, UIElement> IconFactory;
        }

        private TextBox _centralSearchBox;
        private TextBlock _centralSearchPlaceholder;
        private WrapPanel _centralCardsWrap;
        private TextBlock _centralCountLabel;

        private const string TotvsDownloadsPortalUrl = "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads";

        private List<CentralCardItem> ObterCardsCentral()
        {
            List<CentralCardItem> items = new List<CentralCardItem>();

            // 1. Baixar AppServer
            CentralCardItem appServer = new CentralCardItem();
            appServer.Id = "central_appserver";
            appServer.Title = "Baixar AppServer";
            appServer.Description = "Binário oficial do TOTVS Application Server para releases 12.1.2410, 12.1.2510 e 12.1.2610+.";
            appServer.Category = "Binários";
            appServer.AccentHex = "#0284C7";
            appServer.IconFactory = delegate(Brush b, double s) { return CreateCentralServerIcon(b, s); };
            appServer.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "12.1.2410 e 12.1.2510",
                    "Application Server compatível com releases 12.1.2410 e 12.1.2510",
                    "12.1.2410 / 12.1.2510",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1168420"),
                new CentralDownloadOption(
                    "12.1.2610+",
                    "Application Server para release 12.1.2610 e superiores",
                    "12.1.2610+",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276002")
            };
            items.Add(appServer);

            // 2. Baixar WebAgent
            CentralCardItem webAgent = new CentralCardItem();
            webAgent.Id = "central_webagent";
            webAgent.Title = "Baixar WebAgent";
            webAgent.Description = "Agente local do Protheus WebApp para Windows, Linux e macOS.";
            webAgent.Category = "Web / Cliente";
            webAgent.AccentHex = "#0EA5E9";
            webAgent.IconFactory = delegate(Brush b, double s) { return CreateCentralAgentIcon(b, s); };
            webAgent.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "Windows x64",
                    "Instalador WebAgent para Windows 64 bits",
                    "WIN x64",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276008"),
                new CentralDownloadOption(
                    "Windows x32",
                    "Instalador WebAgent para Windows 32 bits",
                    "WIN x32",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276009"),
                new CentralDownloadOption(
                    "Linux x64",
                    "Pacote WebAgent para distribuições Linux 64 bits",
                    "LINUX x64",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276010"),
                new CentralDownloadOption(
                    "macOS x64",
                    "Instalador WebAgent para Mac Intel (x64)",
                    "MAC x64",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276011"),
                new CentralDownloadOption(
                    "macOS Universal",
                    "Instalador WebAgent universal para Mac Intel e Apple Silicon",
                    "MAC UNIV",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276012")
            };
            items.Add(webAgent);

            // 3. Baixar WebApp
            CentralCardItem webApp = new CentralCardItem();
            webApp.Id = "central_webapp";
            webApp.Title = "Baixar WebApp";
            webApp.Description = "Pacote WebApp oficial nas gerações Harpia, Onça e Arara.";
            webApp.Category = "Web / Cliente";
            webApp.AccentHex = "#38BDF8";
            webApp.IconFactory = delegate(Brush b, double s) { return CreateTabGlobeCentralIcon(b, s); };
            webApp.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "Harpia",
                    "WebApp geração Harpia",
                    "HARPIA",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1112225"),
                new CentralDownloadOption(
                    "Onça",
                    "WebApp geração Onça",
                    "ONÇA",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1168455"),
                new CentralDownloadOption(
                    "Arara",
                    "WebApp geração Arara",
                    "ARARA",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276006")
            };
            items.Add(webApp);

            // 4. Baixar DBAccess (link direto)
            CentralCardItem dbAccess = new CentralCardItem();
            dbAccess.Id = "central_dbaccess";
            dbAccess.Title = "Baixar DBAccess";
            dbAccess.Description = "Download direto do pacote oficial TOTVS DBAccess no Portal do Cliente.";
            dbAccess.Category = "Banco / Infra";
            dbAccess.AccentHex = "#F59E0B";
            dbAccess.DirectUrl = "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276004";
            dbAccess.IconFactory = delegate(Brush b, double s) { return CreateTabDatabaseIcon(b, s); };
            items.Add(dbAccess);

            // 5. Baixar SmartView
            CentralCardItem smartView = new CentralCardItem();
            smartView.Id = "central_smartview";
            smartView.Title = "Baixar SmartView";
            smartView.Description = "Acesse a central de downloads TOTVS para baixar o instalador do SmartView.";
            smartView.Category = "Relatórios / BI";
            smartView.AccentHex = "#A855F7";
            smartView.DirectUrl = TotvsDownloadsPortalUrl;
            smartView.IconFactory = delegate(Brush b, double s) { return CreateTabChartIcon(b, s); };
            items.Add(smartView);

            // 6. Baixar D-1 (abre os 4 cards perguntando a versao)
            CentralCardItem d1 = new CentralCardItem();
            d1.Id = "central_d1";
            d1.Title = "Baixar D-1";
            d1.Description = "Baixe o RPO D-1 oficial (tttm120.rpo) selecionando entre 12.1.2310, 12.1.2410, 12.1.2510 ou 12.1.2610.";
            d1.Category = "Repositório";
            d1.AccentHex = "#10B981";
            d1.IconFactory = delegate(Brush b, double s) { return UiTheme.CreateDownloadIcon(b, s); };
            d1.CustomAction = delegate
            {
                RegistrarUsoFuncionalidade("abriu download D-1 pela Central");
                AbrirModalDownloadD1(null);
            };
            items.Add(d1);

            // 7. Baixar Expedicao Continua
            CentralCardItem expContinua = new CentralCardItem();
            expContinua.Id = "central_expedicao";
            expContinua.Title = "Baixar Expedição Contínua";
            expContinua.Description = "Pacotes acumulados da Expedição Contínua para 12.1.2410, 12.1.2510 e 12.1.2610.";
            expContinua.Category = "Atualizações";
            expContinua.AccentHex = "#14B8A6";
            expContinua.IconFactory = delegate(Brush b, double s) { return CreateCentralPackageIcon(b, s); };
            expContinua.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "12.1.2410 (Garantia estendida)",
                    "Expedição Contínua release 12.1.2410 — Garantia estendida",
                    "12.1.2410",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1182881"),
                new CentralDownloadOption(
                    "12.1.2510",
                    "Expedição Contínua release 12.1.2510",
                    "12.1.2510",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1223280"),
                new CentralDownloadOption(
                    "12.1.2610",
                    "Expedição Contínua release 12.1.2610",
                    "12.1.2610",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1279968")
            };
            items.Add(expContinua);

            // 8. Baixar LIB
            CentralCardItem libItem = new CentralCardItem();
            libItem.Id = "central_lib";
            libItem.Title = "Baixar LIB";
            libItem.Description = "Framework / LIB Label Protheus (Lobo, Harpia, Onça e Arara-azul).";
            libItem.Category = "Atualizações";
            libItem.AccentHex = "#6366F1";
            libItem.IconFactory = delegate(Brush b, double s) { return CreateCentralBookIcon(b, s); };
            libItem.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "Lobo (12.1.33)",
                    "LIB Label Lobo para release 12.1.33",
                    "12.1.33",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=989259"),
                new CentralDownloadOption(
                    "Harpia (12.1.2210)",
                    "LIB Label Harpia para release 12.1.2210",
                    "12.1.2210",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1050526"),
                new CentralDownloadOption(
                    "Onça (12.1.2410 e 12.1.2510)",
                    "LIB Label Onça para releases 12.1.2410 e 12.1.2510",
                    "12.1.2410 / 12.1.2510",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1168735"),
                new CentralDownloadOption(
                    "Arara-azul (12.1.2510+)",
                    "LIB Label Arara-azul para 12.1.2510 e superiores",
                    "12.1.2510+",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1284991")
            };
            items.Add(libItem);

            // 9. Baixar Helps
            CentralCardItem helps = new CentralCardItem();
            helps.Id = "central_helps";
            helps.Title = "Baixar Helps";
            helps.Description = "Pacotes de Help Diferencial e Completo para 12.1.2510 e 12.1.2610.";
            helps.Category = "Documentação";
            helps.AccentHex = "#EC4899";
            helps.IconFactory = delegate(Brush b, double s) { return CreateCentralHelpIcon(b, s); };
            helps.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "Diferencial 12.1.2610",
                    "Pacote de Help diferencial para release 12.1.2610",
                    "12.1.2610 DIF",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1275874"),
                new CentralDownloadOption(
                    "Completo 12.1.2610",
                    "Pacote de Help completo para release 12.1.2610",
                    "12.1.2610 FULL",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1275873"),
                new CentralDownloadOption(
                    "Diferencial 12.1.2510",
                    "Pacote de Help diferencial para release 12.1.2510",
                    "12.1.2510 DIF",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1217200"),
                new CentralDownloadOption(
                    "Completo 12.1.2510",
                    "Pacote de Help completo para release 12.1.2510",
                    "12.1.2510 FULL",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1217202")
            };
            items.Add(helps);

            // 10. Baixar Repositorio
            CentralCardItem repo = new CentralCardItem();
            repo.Id = "central_repositorio";
            repo.Title = "Baixar Repositório";
            repo.Description = "Repositório oficial (RPO) Brasil Multi Idioma para 12.1.2510 e 12.1.2610.";
            repo.Category = "Repositório";
            repo.AccentHex = "#F97316";
            repo.IconFactory = delegate(Brush b, double s) { return CreateCentralRepoIcon(b, s); };
            repo.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "12.1.2610 Brasil Multi Idioma",
                    "Repositório oficial 12.1.2610 Brasil Multi Idioma",
                    "12.1.2610",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1275892"),
                new CentralDownloadOption(
                    "12.1.2510 Brasil Multi Idioma",
                    "Repositório oficial 12.1.2510 Brasil Multi Idioma",
                    "12.1.2510",
                    "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1217252")
            };
            items.Add(repo);

            return items;
        }

        private void ShowCentralView()
        {
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Central;

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Central);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            // Sub-toolbar de busca
            Border subBar = new Border();
            subBar.Background = UiTheme.BgWindow;
            subBar.Padding = new Thickness(20, 14, 20, 10);

            DockPanel barDock = new DockPanel();

            StackPanel leftInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            leftInfo.Children.Add(new TextBlock
            {
                Text = "Central de Downloads TOTVS",
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            _centralCountLabel = new TextBlock
            {
                Text = "Atalhos oficiais de binários, pacotes, LIBs, Helps e repositórios Protheus",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0)
            };
            leftInfo.Children.Add(_centralCountLabel);
            DockPanel.SetDock(leftInfo, Dock.Left);
            barDock.Children.Add(leftInfo);

            Border searchBoxBorder = new Border();
            searchBoxBorder.Background = UiTheme.BgInput;
            searchBoxBorder.BorderBrush = UiTheme.BorderSubtle;
            searchBoxBorder.BorderThickness = new Thickness(1);
            searchBoxBorder.CornerRadius = new CornerRadius(8);
            searchBoxBorder.Height = 34;
            searchBoxBorder.Width = 300;
            searchBoxBorder.Padding = new Thickness(10, 0, 10, 0);
            searchBoxBorder.HorizontalAlignment = HorizontalAlignment.Right;
            searchBoxBorder.VerticalAlignment = VerticalAlignment.Center;

            DockPanel searchDock = new DockPanel();
            UIElement sIcon = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(sIcon, Dock.Left);
            searchDock.Children.Add(sIcon);

            Grid sInner = new Grid();
            _centralSearchPlaceholder = new TextBlock
            {
                Text = "Filtrar downloads (ex: AppServer, LIB, 12.1.2610)...",
                Foreground = UiTheme.TextMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _centralSearchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            _centralSearchBox.TextChanged += delegate
            {
                _centralSearchPlaceholder.Visibility = string.IsNullOrEmpty(_centralSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                RenderizarCardsCentral();
            };
            sInner.Children.Add(_centralSearchPlaceholder);
            sInner.Children.Add(_centralSearchBox);
            searchDock.Children.Add(sInner);
            searchBoxBorder.Child = searchDock;

            DockPanel.SetDock(searchBoxBorder, Dock.Right);
            barDock.Children.Add(searchBoxBorder);

            subBar.Child = barDock;
            Grid.SetRow(subBar, 1);
            rootGrid.Children.Add(subBar);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Padding = new Thickness(20, 4, 20, 24);

            _centralCardsWrap = new WrapPanel();
            _centralCardsWrap.Orientation = Orientation.Horizontal;
            scroll.Content = _centralCardsWrap;

            Grid.SetRow(scroll, 2);
            rootGrid.Children.Add(scroll);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Central, rootGrid);
            RenderizarCardsCentral();
        }

        private void RenderizarCardsCentral()
        {
            if (_centralCardsWrap == null) return;
            _centralCardsWrap.Children.Clear();

            string q = (_centralSearchBox != null && _centralSearchBox.Text != null)
                ? _centralSearchBox.Text.Trim().ToLowerInvariant()
                : "";

            List<CentralCardItem> all = ObterCardsCentral();
            List<CentralCardItem> filtered = new List<CentralCardItem>();

            foreach (CentralCardItem item in all)
            {
                if (!string.IsNullOrEmpty(q))
                {
                    bool match =
                        item.Title.ToLowerInvariant().Contains(q) ||
                        item.Description.ToLowerInvariant().Contains(q) ||
                        item.Category.ToLowerInvariant().Contains(q) ||
                        (item.Options != null && item.Options.Any(o =>
                            o.Title.ToLowerInvariant().Contains(q) ||
                            o.Subtitle.ToLowerInvariant().Contains(q) ||
                            o.Badge.ToLowerInvariant().Contains(q)));
                    if (!match) continue;
                }
                filtered.Add(item);
            }

            if (_centralCountLabel != null)
            {
                _centralCountLabel.Text = string.Format(
                    "{0} pacote(s) disponíveis  •  Atalhos oficiais do Portal TOTVS",
                    filtered.Count);
            }

            if (filtered.Count == 0)
            {
                Border empty = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(24),
                    Width = 520,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                empty.Child = new TextBlock
                {
                    Text = "Nenhum item de download encontrado para o filtro informado.",
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 13
                };
                _centralCardsWrap.Children.Add(empty);
                return;
            }

            foreach (CentralCardItem item in filtered)
            {
                _centralCardsWrap.Children.Add(CriarCardCentral(item));
            }
        }

        private Border CriarCardCentral(CentralCardItem item)
        {
            CentralCardItem captured = item;
            Brush accent = UiTheme.BrushFromHex(captured.AccentHex);

            Border card = new Border();
            card.Width = 328;
            card.MinHeight = 148;
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(16, 14, 16, 14);
            card.Margin = new Thickness(0, 0, 12, 12);
            card.Cursor = Cursors.Hand;

            card.MouseEnter += delegate
            {
                card.BorderBrush = accent;
                card.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#131C2E" : "#F8FAFC");
            };
            card.MouseLeave += delegate
            {
                card.BorderBrush = UiTheme.BorderSubtle;
                card.Background = UiTheme.BgCard;
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel();

            Border iconBox = new Border();
            iconBox.Width = 38;
            iconBox.Height = 38;
            iconBox.CornerRadius = new CornerRadius(9);
            iconBox.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0F172A" : "#EEF2FF");
            iconBox.BorderBrush = accent;
            iconBox.BorderThickness = new Thickness(1);
            iconBox.Margin = new Thickness(0, 0, 12, 0);
            iconBox.Child = captured.IconFactory != null ? captured.IconFactory(accent, 19) : UiTheme.CreateDownloadIcon(accent, 19);
            DockPanel.SetDock(iconBox, Dock.Left);
            topRow.Children.Add(iconBox);

            Border catPill = new Border();
            catPill.Background = UiTheme.TagBg;
            catPill.CornerRadius = new CornerRadius(8);
            catPill.Padding = new Thickness(7, 2, 7, 2);
            catPill.VerticalAlignment = VerticalAlignment.Top;
            catPill.Child = new TextBlock
            {
                Text = captured.Category,
                Foreground = UiTheme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            };
            DockPanel.SetDock(catPill, Dock.Right);
            topRow.Children.Add(catPill);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = captured.Title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            int optCount = captured.Options != null ? captured.Options.Count : 0;
            titleStack.Children.Add(new TextBlock
            {
                Text = optCount > 0
                    ? string.Format("{0} opções de versão", optCount)
                    : (captured.CustomAction != null ? "4 versões oficiais (12.1.2310 a 12.1.2610)" : "Link direto"),
                Foreground = accent,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            });
            topRow.Children.Add(titleStack);

            Grid.SetRow(topRow, 0);
            g.Children.Add(topRow);

            TextBlock desc = new TextBlock();
            desc.Text = captured.Description;
            desc.Foreground = UiTheme.TextSecondary;
            desc.FontSize = 11.5;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new Thickness(0, 10, 0, 12);
            Grid.SetRow(desc, 1);
            g.Children.Add(desc);

            DockPanel footer = new DockPanel();
            TextBlock actionHint = new TextBlock
            {
                Text = optCount > 0 || captured.CustomAction != null ? "Escolher versão →" : "Abrir download →",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(actionHint, Dock.Right);
            footer.Children.Add(actionHint);
            Grid.SetRow(footer, 2);
            g.Children.Add(footer);

            card.Child = g;

            card.MouseLeftButtonUp += delegate
            {
                if (captured.CustomAction != null)
                {
                    captured.CustomAction();
                }
                else if (captured.Options != null && captured.Options.Count > 0)
                {
                    AbrirModalSelecaoDownloadCentral(captured);
                }
                else if (!string.IsNullOrEmpty(captured.DirectUrl))
                {
                    RegistrarUsoFuncionalidade("abriu download na Central: " + captured.Title);
                    AbrirNavegadorPadraoDoSistema(captured.DirectUrl);
                }
            };

            return card;
        }

        private void AbrirModalSelecaoDownloadCentral(CentralCardItem item)
        {
            if (item == null || item.Options == null || item.Options.Count == 0) return;

            Window dlg = new Window();
            dlg.Title = item.Title;
            dlg.Owner = this;
            dlg.Width = 580;
            dlg.Height = item.Options.Count <= 2 ? 320 : (item.Options.Count <= 4 ? 420 : 500);
            dlg.MinWidth = 480;
            dlg.MinHeight = 300;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Brush accent = UiTheme.BrushFromHex(item.AccentHex);

            Border shell = new Border();
            shell.Background = UiTheme.BgWindow;
            shell.Padding = new Thickness(20);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            header.Children.Add(new TextBlock
            {
                Text = item.Title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            header.Children.Add(new TextBlock
            {
                Text = "Selecione a versão desejada abaixo para abrir o download oficial no navegador:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            ScrollViewer sc = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            UniformGrid optGrid = new UniformGrid();
            optGrid.Columns = item.Options.Count == 1 ? 1 : 2;
            optGrid.VerticalAlignment = VerticalAlignment.Top;

            foreach (CentralDownloadOption opt in item.Options)
            {
                CentralDownloadOption capturedOpt = opt;

                Border optCard = new Border();
                optCard.Background = UiTheme.BgCard;
                optCard.BorderBrush = UiTheme.BorderSubtle;
                optCard.BorderThickness = new Thickness(1);
                optCard.CornerRadius = new CornerRadius(10);
                optCard.Padding = new Thickness(14, 12, 14, 12);
                optCard.Margin = new Thickness(0, 0, 10, 10);
                optCard.Cursor = Cursors.Hand;

                optCard.MouseEnter += delegate
                {
                    optCard.BorderBrush = accent;
                    optCard.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#162033" : "#F1F5F9");
                };
                optCard.MouseLeave += delegate
                {
                    optCard.BorderBrush = UiTheme.BorderSubtle;
                    optCard.Background = UiTheme.BgCard;
                };

                StackPanel sp = new StackPanel();

                DockPanel top = new DockPanel();
                Border badge = new Border
                {
                    Background = UiTheme.TagBg,
                    BorderBrush = accent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                badge.Child = new TextBlock
                {
                    Text = capturedOpt.Badge,
                    Foreground = accent,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                DockPanel.SetDock(badge, Dock.Left);
                top.Children.Add(badge);

                UIElement dlIcon = UiTheme.CreateDownloadIcon(UiTheme.TextMuted, 14);
                FrameworkElement feDl = dlIcon as FrameworkElement;
                if (feDl != null)
                {
                    feDl.HorizontalAlignment = HorizontalAlignment.Right;
                    feDl.VerticalAlignment = VerticalAlignment.Center;
                }
                DockPanel.SetDock(dlIcon, Dock.Right);
                top.Children.Add(dlIcon);
                sp.Children.Add(top);

                sp.Children.Add(new TextBlock
                {
                    Text = capturedOpt.Title,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 3)
                });

                sp.Children.Add(new TextBlock
                {
                    Text = capturedOpt.Subtitle,
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap
                });

                optCard.Child = sp;
                optCard.MouseLeftButtonUp += delegate
                {
                    RegistrarUsoFuncionalidade("abriu download na Central: " + item.Title + " (" + capturedOpt.Title + ")");
                    AbrirNavegadorPadraoDoSistema(capturedOpt.Url);
                    dlg.Close();
                };

                optGrid.Children.Add(optCard);
            }

            sc.Content = optGrid;
            Grid.SetRow(sc, 1);
            root.Children.Add(sc);

            StackPanel footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.Height = 32;
            btnClose.Padding = new Thickness(16, 0, 16, 0);
            btnClose.Click += delegate { dlg.Close(); };
            footer.Children.Add(btnClose);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            shell.Child = root;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();
        }

        private static UIElement CreateCentralServerIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,4 L20,4 L20,10 L4,10 Z M4,14 L20,14 L20,20 L4,20 Z M7,7 L7.5,7 M7,17 L7.5,17"),
                Stroke = strokeBrush,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateCentralAgentIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M3,5 L21,5 L21,16 L3,16 Z M8,20 L16,20 M12,16 L12,20 M9,10.5 L11.5,13 L15.5,8.5"),
                Stroke = strokeBrush,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateTabGlobeCentralIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            Ellipse c = new Ellipse { Width = 18, Height = 18, Stroke = strokeBrush, StrokeThickness = 1.8 };
            Canvas.SetLeft(c, 3);
            Canvas.SetTop(c, 3);
            cv.Children.Add(c);
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M3,12 L21,12 M12,3 C9,7 9,17 12,21 M12,3 C15,7 15,17 12,21"),
                Stroke = strokeBrush,
                StrokeThickness = 1.6
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateCentralPackageIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M12,2 L21,7 L21,17 L12,22 L3,17 L3,7 Z M3,7 L12,12 L21,7 M12,12 L12,22"),
                Stroke = strokeBrush,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateCentralBookIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,4 L11,4 A3,3 0 0 1 14,7 L14,20 A2,2 0 0 0 12,18 L4,18 Z M20,4 L13,4 A3,3 0 0 0 10,7 L10,20 A2,2 0 0 1 12,18 L20,18 Z"),
                Stroke = strokeBrush,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateCentralHelpIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            Ellipse c = new Ellipse { Width = 18, Height = 18, Stroke = strokeBrush, StrokeThickness = 1.8 };
            Canvas.SetLeft(c, 3);
            Canvas.SetTop(c, 3);
            cv.Children.Add(c);
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M9.5,9.5 A2.5,2.5 0 1 1 13.5,11.5 C12.5,12.2 12,12.8 12,14 M12,17 L12,17.5"),
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateCentralRepoIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,6 L20,6 L20,19 L4,19 Z M4,6 L7,3 L17,3 L20,6 M9,11 L15,11"),
                Stroke = strokeBrush,
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }
    }
}
