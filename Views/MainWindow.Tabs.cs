using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private HubActiveTab _currentTab = HubActiveTab.HomeOverview;
        private int _tabSwitchToken = 0;
        private DateTime _lastTabSwitchTime = DateTime.MinValue;

        private readonly System.Collections.Generic.Dictionary<HubActiveTab, UIElement> _cachedTabViews =
            new System.Collections.Generic.Dictionary<HubActiveTab, UIElement>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Border> _cachedAlertBadges =
            new System.Collections.Generic.Dictionary<HubActiveTab, Border>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, TextBlock> _cachedAlertCounts =
            new System.Collections.Generic.Dictionary<HubActiveTab, TextBlock>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Border> _cachedBaseEnvBadgeBorders =
            new System.Collections.Generic.Dictionary<HubActiveTab, Border>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, TextBlock> _cachedBaseEnvBadgeTexts =
            new System.Collections.Generic.Dictionary<HubActiveTab, TextBlock>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Border> _cachedAppServerBadgeBorders =
            new System.Collections.Generic.Dictionary<HubActiveTab, Border>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, TextBlock> _cachedAppServerBadgeTexts =
            new System.Collections.Generic.Dictionary<HubActiveTab, TextBlock>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Button> _cachedUpdateButtons =
            new System.Collections.Generic.Dictionary<HubActiveTab, Button>();

        public HubActiveTab CurrentTab
        {
            get { return _currentTab; }
            set { _currentTab = value; }
        }

        private void RegistrarAbaEmCache(HubActiveTab tab, UIElement rootView)
        {
            if (rootView == null) return;
            _cachedTabViews[tab] = rootView;
            if (_alertBadge != null) _cachedAlertBadges[tab] = _alertBadge;
            if (_alertCountText != null) _cachedAlertCounts[tab] = _alertCountText;
            if (_topBarUpdateBtn != null) _cachedUpdateButtons[tab] = _topBarUpdateBtn;
            SincronizarAlertBadgesEmCache();
            SincronizarContadoresAbasEmCache();
            SincronizarBotaoAtualizacaoEmCache();
        }

        private void InvalidarCacheAbas()
        {
            _cachedTabViews.Clear();
            _cachedAlertBadges.Clear();
            _cachedAlertCounts.Clear();
            _cachedBaseEnvBadgeBorders.Clear();
            _cachedBaseEnvBadgeTexts.Clear();
            _cachedAppServerBadgeBorders.Clear();
            _cachedAppServerBadgeTexts.Clear();
            _cachedUpdateButtons.Clear();
        }

        private void SincronizarBotaoAtualizacaoEmCache()
        {
            if (Dispatcher != null && !Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SincronizarBotaoAtualizacaoEmCache));
                return;
            }

            bool hasUpdate = !string.IsNullOrEmpty(_availableUpdateVersion);
            string topLabel = hasUpdate ? ("⬇ Baixar v" + _availableUpdateVersion) : "⬇ Baixar nova versão";
            string settingsLabel = hasUpdate ? ("⬇ Baixar nova versão (v" + _availableUpdateVersion + ")") : "⬇ Baixar nova versão";
            string tip = hasUpdate
                ? string.Format("Nova versão v{0} disponível! Clique para baixar no Google Drive.", _availableUpdateVersion)
                : "Baixar nova versão no Google Drive";

            if (_topBarUpdateBtn != null)
            {
                _topBarUpdateBtn.Content = topLabel;
                _topBarUpdateBtn.ToolTip = tip;
                _topBarUpdateBtn.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
            }

            foreach (var kv in _cachedUpdateButtons)
            {
                if (kv.Value != null)
                {
                    kv.Value.Content = topLabel;
                    kv.Value.ToolTip = tip;
                    kv.Value.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
                }
            }

            if (_settingsDownloadUpdateBtn != null)
            {
                _settingsDownloadUpdateBtn.Content = settingsLabel;
                _settingsDownloadUpdateBtn.ToolTip = tip;
                _settingsDownloadUpdateBtn.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private int ContarAmbientesNaoOcultos()
        {
            if (_baseAmbientes == null) return 0;
            int count = 0;
            foreach (BaseAmbienteInfo b in _baseAmbientes)
            {
                if (b == null || string.IsNullOrEmpty(b.FullPath)) continue;
                if (_ignoreOldFolders && !string.IsNullOrEmpty(b.Name) &&
                    b.Name.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (_hiddenBaseEnvDirs != null &&
                    (_hiddenBaseEnvDirs.Contains(b.FullPath) || _hiddenBaseEnvDirs.Contains(NormalizePath(b.FullPath))))
                    continue;
                count++;
            }
            return count;
        }

        private int ContarAppServersNaoOcultos()
        {
            if (_ambientes == null) return 0;
            int count = 0;
            foreach (AmbienteInfo a in _ambientes)
            {
                if (a == null || string.IsNullOrEmpty(a.AppDir)) continue;
                if (_ignoreOldFolders &&
                    a.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (_hiddenDirs != null &&
                    (_hiddenDirs.Contains(a.AppDir) || _hiddenDirs.Contains(NormalizePath(a.AppDir))))
                    continue;
                count++;
            }
            return count;
        }

        private void SincronizarContadoresAbasEmCache()
        {
            if (Dispatcher != null && !Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SincronizarContadoresAbasEmCache));
                return;
            }

            int baseCount = ContarAmbientesNaoOcultos();
            int appCount = ContarAppServersNaoOcultos();

            foreach (var kv in _cachedBaseEnvBadgeBorders)
            {
                if (kv.Value != null)
                    kv.Value.Visibility = baseCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var kv in _cachedBaseEnvBadgeTexts)
            {
                if (kv.Value != null)
                    kv.Value.Text = baseCount.ToString();
            }

            foreach (var kv in _cachedAppServerBadgeBorders)
            {
                if (kv.Value != null)
                    kv.Value.Visibility = appCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var kv in _cachedAppServerBadgeTexts)
            {
                if (kv.Value != null)
                    kv.Value.Text = appCount.ToString();
            }
        }

        private void SincronizarAlertBadgesEmCache()
        {
            int cnt = _alertasAtivos != null ? _alertasAtivos.Count : 0;
            Brush bg = cnt > 0 ? UiTheme.AccentRed : UiTheme.BrushFromHex("#475569");
            foreach (var kv in _cachedAlertBadges)
            {
                if (kv.Value != null) kv.Value.Background = bg;
            }
            foreach (var kv in _cachedAlertCounts)
            {
                if (kv.Value != null) kv.Value.Text = cnt.ToString();
            }
        }

        public void SwitchToTab(HubActiveTab tab)
        {
            if (tab != HubActiveTab.HomeOverview)
            {
                PararOverviewTimer();
            }
            if (tab != HubActiveTab.Ferramentas)
            {
                PararTimerTransacoesSsms();
            }

            _currentTab = tab;
            _lastTabSwitchTime = DateTime.UtcNow;
            ++_tabSwitchToken;

            UIElement cachedView;
            if (_cachedTabViews.TryGetValue(tab, out cachedView) && cachedView != null)
            {
                _isInDashboardView = (tab == HubActiveTab.Ambientes);
                _pageHost.Content = cachedView;
                AtualizarLayoutResponsivoAtual();

                Border bdg;
                if (_cachedAlertBadges.TryGetValue(tab, out bdg) && bdg != null) _alertBadge = bdg;
                TextBlock cntTxt;
                if (_cachedAlertCounts.TryGetValue(tab, out cntTxt) && cntTxt != null) _alertCountText = cntTxt;
                Button updBtn;
                if (_cachedUpdateButtons.TryGetValue(tab, out updBtn) && updBtn != null) _topBarUpdateBtn = updBtn;
                SincronizarAlertBadgesEmCache();
                SincronizarContadoresAbasEmCache();
                SincronizarBotaoAtualizacaoEmCache();

                switch (tab)
                {
                    case HubActiveTab.HomeOverview:
                        IniciarOverviewTimer();
                        AtualizarConsumosOverviewLive();
                        CarregarLogOverviewAsync(false);
                        break;
                    case HubActiveTab.BasesAmbientes:
                        RecarregarListaAmbientesCompletos();
                        RenderizarCardsAmbientesCompletos();
                        break;
                    case HubActiveTab.Ambientes:
                        AtualizarResumoEVisualCards();
                        break;
                    case HubActiveTab.DbAccess:
                        AtualizarBannerDbAccess();
                        AtualizarEstadoDbAccessLeveAsync();
                        break;
                    case HubActiveTab.SmartView:
                        AtualizarVisualPortasPadrao();
                        AtualizarEstadoSmartViewLeveAsync();
                        break;
                    case HubActiveTab.License:
                        AtualizarEstadoLicenseAsync();
                        break;
                    case HubActiveTab.TdsVsCode:
                        RenderizarConteudoTdsVsCode();
                        break;
                    case HubActiveTab.Central:
                        RenderizarCardsCentral();
                        break;
                    case HubActiveTab.Ferramentas:
                        if (_ssmsViewMode == SsmsViewMode.SsmsQueries)
                            RenderizarHistoricoSsms();
                        else if (_ssmsViewMode == SsmsViewMode.SsmsBackup)
                            CarregarHistoricoBackupsSsmsAsync();
                        else if (_ssmsViewMode == SsmsViewMode.SsmsTransactions)
                        {
                            AtualizarTransacoesSsmsAsync();
                            if (_ssmsTransAutoRefresh) IniciarTimerTransacoesSsms();
                        }
                        break;
                }
                return;
            }

            switch (tab)
            {
                case HubActiveTab.HomeOverview:
                    if (_isInitialScanCompleted)
                        ShowHomeOverviewView();
                    else
                        ShowSkeletonLoadingView();
                    break;
                case HubActiveTab.BasesAmbientes:
                    ShowBaseAmbientesView();
                    break;
                case HubActiveTab.Ambientes:
                    ShowDashboardView(false);
                    break;
                case HubActiveTab.DbAccess:
                    ShowDbAccessView(false);
                    break;
                case HubActiveTab.SmartView:
                    ShowSmartView(false);
                    break;
                case HubActiveTab.License:
                    ShowLicenseView();
                    break;
                case HubActiveTab.TdsVsCode:
                    ShowTdsVsCodeView();
                    break;
                case HubActiveTab.Central:
                    ShowCentralView();
                    break;
                case HubActiveTab.Ferramentas:
                    ShowFerramentasView();
                    break;
            }
        }

        public StackPanel CreateBrandHeaderWithTabs(HubActiveTab activeTab)
        {
            StackPanel headerStack = new StackPanel();
            headerStack.Tag = "BrandWithTabs";
            headerStack.Orientation = Orientation.Horizontal;
            headerStack.VerticalAlignment = VerticalAlignment.Center;

            StackPanel brand = CreateBrandTitleHeader();
            headerStack.Children.Add(brand);

            Border separator = new Border();
            separator.Width = 1;
            separator.Height = 22;
            separator.Background = UiTheme.BorderSubtle;
            separator.Margin = new Thickness(12, 0, 10, 0);
            separator.VerticalAlignment = VerticalAlignment.Center;
            headerStack.Children.Add(separator);

            UIElement tabs = BuildBrowserTabBar(activeTab);
            headerStack.Children.Add(tabs);

            return headerStack;
        }

        public UIElement BuildBrowserTabBar()
        {
            return BuildBrowserTabBar(_currentTab);
        }

        public UIElement BuildBrowserTabBar(HubActiveTab activeTab)
        {
            _currentTab = activeTab;

            StackPanel tabContainer = new StackPanel();
            tabContainer.Tag = "BrowserTabs";
            tabContainer.Orientation = Orientation.Horizontal;
            tabContainer.VerticalAlignment = VerticalAlignment.Bottom;
            tabContainer.Margin = new Thickness(0, 0, 0, 0);

            // Tab Central (esquerda)
            UIElement tabCentral = CreateBrowserTabItem(
                "Central",
                CreateTabCentralIcon(activeTab == HubActiveTab.Central ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.Central,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.Central); });
            tabContainer.Children.Add(tabCentral);

            // Tab Ferramentas (esquerda, ao lado de Central)
            UIElement tabFerramentas = CreateBrowserTabItem(
                "Ferramentas",
                CreateTabToolsIcon(activeTab == HubActiveTab.Ferramentas ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.Ferramentas,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.Ferramentas); });
            tabContainer.Children.Add(tabFerramentas);

            // Tab 1 (esquerda de AppServer): Ambientes (pastas completas protheus + tec) - apenas nao ocultos
            int baseEnvCount = ContarAmbientesNaoOcultos();
            Border baseBadgeBorder;
            TextBlock baseBadgeText;
            UIElement tabBasesAmbientes = CreateBrowserTabItem(
                "Ambientes",
                CreateTabLayersIcon(activeTab == HubActiveTab.BasesAmbientes ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.BasesAmbientes,
                baseEnvCount > 0 ? baseEnvCount.ToString() : "",
                null,
                delegate { SwitchToTab(HubActiveTab.BasesAmbientes); },
                true,
                out baseBadgeBorder,
                out baseBadgeText);
            if (baseBadgeBorder != null) _cachedBaseEnvBadgeBorders[activeTab] = baseBadgeBorder;
            if (baseBadgeText != null) _cachedBaseEnvBadgeTexts[activeTab] = baseBadgeText;
            tabContainer.Children.Add(tabBasesAmbientes);

            // Tab 2: AppServer - apenas nao ocultos
            int appServerCount = ContarAppServersNaoOcultos();
            Border appBadgeBorder;
            TextBlock appBadgeText;
            UIElement tabAmbientes = CreateBrowserTabItem(
                "AppServer",
                CreateTabGridIcon(activeTab == HubActiveTab.Ambientes ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.Ambientes,
                appServerCount > 0 ? appServerCount.ToString() : "",
                null,
                delegate { SwitchToTab(HubActiveTab.Ambientes); },
                true,
                out appBadgeBorder,
                out appBadgeText);
            if (appBadgeBorder != null) _cachedAppServerBadgeBorders[activeTab] = appBadgeBorder;
            if (appBadgeText != null) _cachedAppServerBadgeTexts[activeTab] = appBadgeText;
            tabContainer.Children.Add(tabAmbientes);

            // Tab 2: DBAccess (sem sinal de ligado na aba)
            UIElement tabDbAccess = CreateBrowserTabItem(
                "DBAccess",
                CreateTabDatabaseIcon(activeTab == HubActiveTab.DbAccess ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.DbAccess,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.DbAccess); });
            tabContainer.Children.Add(tabDbAccess);

            // Tab 3: SmartView (sem sinal de ligado na aba)
            UIElement tabSmartView = CreateBrowserTabItem(
                "SmartView",
                CreateTabChartIcon(activeTab == HubActiveTab.SmartView ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.SmartView,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.SmartView); });
            tabContainer.Children.Add(tabSmartView);

            // Tab 4: License
            UIElement tabLicense = CreateBrowserTabItem(
                "License",
                UiTheme.CreateKeyIcon(activeTab == HubActiveTab.License ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.License,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.License); });
            tabContainer.Children.Add(tabLicense);

            // Tab 5: TDS VSCode (a direita de License)
            UIElement tabTdsVsCode = CreateBrowserTabItem(
                "TDS VSCode",
                UiTheme.CreateVsCodeServerIcon(activeTab == HubActiveTab.TdsVsCode ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.TdsVsCode,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.TdsVsCode); });
            tabContainer.Children.Add(tabTdsVsCode);

            return tabContainer;
        }

        private UIElement CreateBrowserTabItem(
            string label,
            UIElement icon,
            bool isActive,
            string badgeText,
            Brush statusDotBrush,
            Action onClick)
        {
            Border unusedBorder;
            TextBlock unusedText;
            return CreateBrowserTabItem(label, icon, isActive, badgeText, statusDotBrush, onClick, false, out unusedBorder, out unusedText);
        }

        private UIElement CreateBrowserTabItem(
            string label,
            UIElement icon,
            bool isActive,
            string badgeText,
            Brush statusDotBrush,
            Action onClick,
            bool alwaysCreateDynamicBadge,
            out Border outBadgeBorder,
            out TextBlock outBadgeText)
        {
            outBadgeBorder = null;
            outBadgeText = null;
            Border tabBorder = new Border();
            tabBorder.Height = 36;
            tabBorder.Padding = new Thickness(10, 0, 10, 0);
            tabBorder.CornerRadius = new CornerRadius(8, 8, 0, 0);
            tabBorder.VerticalAlignment = VerticalAlignment.Bottom;

            Brush normalBg = isActive ? UiTheme.BgCard : Brushes.Transparent;
            Brush normalBorder = isActive ? UiTheme.BorderSubtle : Brushes.Transparent;
            tabBorder.Background = normalBg;
            tabBorder.BorderBrush = normalBorder;
            tabBorder.BorderThickness = new Thickness(1, 1, 1, 0);

            Grid innerGrid = new Grid();
            innerGrid.VerticalAlignment = VerticalAlignment.Center;

            StackPanel contentStack = new StackPanel();
            contentStack.Orientation = Orientation.Horizontal;
            contentStack.VerticalAlignment = VerticalAlignment.Center;

            if (icon != null)
            {
                FrameworkElement feIcon = icon as FrameworkElement;
                if (feIcon != null)
                {
                    feIcon.Margin = new Thickness(0, 0, 8, 0);
                    feIcon.VerticalAlignment = VerticalAlignment.Center;
                }
                contentStack.Children.Add(icon);
            }

            TextBlock textBlock = new TextBlock();
            textBlock.Text = label;
            textBlock.FontSize = 13;
            textBlock.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
            textBlock.Foreground = isActive ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            textBlock.VerticalAlignment = VerticalAlignment.Center;
            contentStack.Children.Add(textBlock);

            if (statusDotBrush != null)
            {
                Border dot = new Border();
                dot.Width = 7;
                dot.Height = 7;
                dot.CornerRadius = new CornerRadius(3.5);
                dot.Background = statusDotBrush;
                dot.Margin = new Thickness(8, 0, 0, 0);
                dot.VerticalAlignment = VerticalAlignment.Center;
                contentStack.Children.Add(dot);
            }
            else if (alwaysCreateDynamicBadge || !string.IsNullOrEmpty(badgeText))
            {
                Border badge = new Border();
                badge.Background = isActive ? UiTheme.TagBg : UiTheme.BrushFromHex("#1E293B");
                badge.CornerRadius = new CornerRadius(8);
                badge.Padding = new Thickness(6, 1, 6, 1);
                badge.Margin = new Thickness(7, 0, 0, 0);
                badge.VerticalAlignment = VerticalAlignment.Center;
                badge.Visibility = !string.IsNullOrEmpty(badgeText) ? Visibility.Visible : Visibility.Collapsed;

                TextBlock badgeTxt = new TextBlock();
                badgeTxt.Text = badgeText ?? "";
                badgeTxt.FontSize = 10;
                badgeTxt.FontWeight = FontWeights.Bold;
                badgeTxt.Foreground = isActive ? UiTheme.AccentLightBlue : UiTheme.TextMuted;
                badge.Child = badgeTxt;
                contentStack.Children.Add(badge);

                outBadgeBorder = badge;
                outBadgeText = badgeTxt;
            }

            innerGrid.Children.Add(contentStack);

            tabBorder.Child = innerGrid;

            // Hover effects for non-active tabs
            if (!isActive)
            {
                tabBorder.MouseEnter += delegate
                {
                    tabBorder.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E293B" : "#E2E8F0");
                    textBlock.Foreground = UiTheme.TextPrimary;
                };
                tabBorder.MouseLeave += delegate
                {
                    tabBorder.Background = Brushes.Transparent;
                    textBlock.Foreground = UiTheme.TextSecondary;
                };
            }

            // Utiliza Button real com template transparente para evitar que o arrasto do TopBar intercepte o clique
            Button tabButton = new Button();
            tabButton.Tag = "TabItem";
            tabButton.Background = Brushes.Transparent;
            tabButton.BorderThickness = new Thickness(0);
            tabButton.Padding = new Thickness(0);
            tabButton.Margin = new Thickness(0, 0, 4, 0);
            tabButton.Cursor = Cursors.Hand;
            tabButton.VerticalAlignment = VerticalAlignment.Bottom;
            tabButton.Height = 36;

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory fef = new FrameworkElementFactory(typeof(ContentPresenter));
            template.VisualTree = fef;
            tabButton.Template = template;
            tabButton.Content = tabBorder;

            tabButton.Click += delegate
            {
                if (onClick != null)
                    onClick();
            };

            return tabButton;
        }

        private static UIElement CreateTabGridIcon(Brush strokeOrFill, double size = 14)
        {
            Canvas canvas = new Canvas();
            canvas.Width = size;
            canvas.Height = size;

            Path path = new Path();
            path.Data = Geometry.Parse("M 2,2 L 6.5,2 L 6.5,6.5 L 2,6.5 Z M 8.5,2 L 13,2 L 13,6.5 L 8.5,6.5 Z M 2,8.5 L 6.5,8.5 L 6.5,13 L 2,13 Z M 8.5,8.5 L 13,8.5 L 13,13 L 8.5,13 Z");
            path.Fill = strokeOrFill;
            canvas.Children.Add(path);
            return canvas;
        }

        private static UIElement CreateTabDatabaseIcon(Brush strokeOrFill, double size = 14)
        {
            Canvas canvas = new Canvas();
            canvas.Width = size;
            canvas.Height = size;

            Path path = new Path();
            path.Data = Geometry.Parse("M 2.5,4 C 2.5,2.5 12.5,2.5 12.5,4 C 12.5,5.5 2.5,5.5 2.5,4 Z M 2.5,4 L 2.5,7.5 C 2.5,9 12.5,9 12.5,7.5 L 12.5,4 M 2.5,7.5 L 2.5,11 C 2.5,12.5 12.5,12.5 12.5,11 L 12.5,7.5");
            path.Stroke = strokeOrFill;
            path.StrokeThickness = 1.4;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            canvas.Children.Add(path);
            return canvas;
        }

        private static UIElement CreateTabChartIcon(Brush strokeOrFill, double size = 14)
        {
            Canvas canvas = new Canvas();
            canvas.Width = size;
            canvas.Height = size;

            Path path = new Path();
            path.Data = Geometry.Parse("M 2,13 L 13,13 M 4,11 L 4,8.5 M 7.5,11 L 7.5,5 M 11,11 L 11,2.5");
            path.Stroke = strokeOrFill;
            path.StrokeThickness = 1.6;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            canvas.Children.Add(path);
            return canvas;
        }

        private static UIElement CreateTabCentralIcon(Brush strokeOrFill, double size = 14)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new Path
            {
                Data = Geometry.Parse("M12,3 L12,15 M7.5,10.5 L12,15.5 L16.5,10.5 M4,17 L4,19 A2,2 0 0 0 6,21 L18,21 A2,2 0 0 0 20,19 L20,17"),
                Stroke = strokeOrFill,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = canvas;
            return vb;
        }

        private static UIElement CreateTabToolsIcon(Brush strokeOrFill, double size = 14)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new Path
            {
                Data = Geometry.Parse("M14.7,6.3 A1,1 0 0 0 14.7,7.7 L16.3,9.3 A1,1 0 0 0 17.7,9.3 L21.5,5.5 A6,6 0 0 1 13.6,13.4 L6.7,20.3 A2.12,2.12 0 0 1 3.7,17.3 L10.6,10.4 A6,6 0 0 1 18.5,2.5 Z"),
                Stroke = strokeOrFill,
                StrokeThickness = 1.9,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = canvas;
            return vb;
        }
    }
}
