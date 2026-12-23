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

        private Border _sidebarBaseEnvBadgeBorder;
        private TextBlock _sidebarBaseEnvBadgeText;
        private Border _sidebarAppServerBadgeBorder;
        private TextBlock _sidebarAppServerBadgeText;
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Border> _sidebarItemBorders =
            new System.Collections.Generic.Dictionary<HubActiveTab, Border>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, Border> _sidebarItemIndicators =
            new System.Collections.Generic.Dictionary<HubActiveTab, Border>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, TextBlock> _sidebarItemLabels =
            new System.Collections.Generic.Dictionary<HubActiveTab, TextBlock>();
        private readonly System.Collections.Generic.Dictionary<HubActiveTab, ContentControl> _sidebarItemIconHosts =
            new System.Collections.Generic.Dictionary<HubActiveTab, ContentControl>();
        private Border _sidebarSettingsItemBorder;
        private Border _sidebarSettingsIndicator;
        private TextBlock _sidebarSettingsLabel;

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
            _isInSettingsView = false;
            if (_useSidebarNav && !_needsOnboarding)
            {
                if (_leftSidebarHost != null && _leftSidebarHost.Visibility != Visibility.Visible)
                    ReconstruirSidebarNav();
                else
                    AtualizarSelecaoSidebar();
            }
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

            if (_sidebarBaseEnvBadgeBorder != null)
                _sidebarBaseEnvBadgeBorder.Visibility = (!_sidebarCollapsed && baseCount > 0) ? Visibility.Visible : Visibility.Collapsed;
            if (_sidebarBaseEnvBadgeText != null)
                _sidebarBaseEnvBadgeText.Text = baseCount.ToString();

            if (_sidebarAppServerBadgeBorder != null)
                _sidebarAppServerBadgeBorder.Visibility = (!_sidebarCollapsed && appCount > 0) ? Visibility.Visible : Visibility.Collapsed;
            if (_sidebarAppServerBadgeText != null)
                _sidebarAppServerBadgeText.Text = appCount.ToString();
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

            _isInSettingsView = false;
            _currentTab = tab;
            _lastTabSwitchTime = DateTime.UtcNow;
            ++_tabSwitchToken;
            if (_useSidebarNav && !_needsOnboarding)
            {
                if (_leftSidebarHost != null && _leftSidebarHost.Visibility != Visibility.Visible)
                    ReconstruirSidebarNav();
                else
                    AtualizarSelecaoSidebar();
            }

            UIElement cachedView;
            if (_cachedTabViews.TryGetValue(tab, out cachedView) && cachedView != null)
            {
                _isInDashboardView = (tab == HubActiveTab.Ambientes);
                _pageHost.Content = cachedView;

                Border bdg;
                if (_cachedAlertBadges.TryGetValue(tab, out bdg) && bdg != null) _alertBadge = bdg;
                TextBlock cntTxt;
                if (_cachedAlertCounts.TryGetValue(tab, out cntTxt) && cntTxt != null) _alertCountText = cntTxt;
                Button updBtn;
                if (_cachedUpdateButtons.TryGetValue(tab, out updBtn) && updBtn != null) _topBarUpdateBtn = updBtn;

                int capturedToken = _tabSwitchToken;
                HubActiveTab capturedTab = tab;

                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                {
                    if (capturedToken != _tabSwitchToken || _currentTab != capturedTab) return;

                    AtualizarLayoutResponsivoAtual();
                    SincronizarAlertBadgesEmCache();
                    SincronizarContadoresAbasEmCache();
                    SincronizarBotaoAtualizacaoEmCache();

                    switch (capturedTab)
                    {
                        case HubActiveTab.HomeOverview:
                            IniciarOverviewTimer();
                            AtualizarConsumosOverviewLiveAsync();
                            CarregarLogOverviewAsync(false);
                            AtualizarSetorErrosAvisosOverviewAsync();
                            break;
                        case HubActiveTab.Historico:
                            RenderizarHistoricoMonitoramento();
                            break;
                        case HubActiveTab.BasesAmbientes:
                            if (_baseAmbientes == null || _baseAmbientes.Count == 0)
                            {
                                RecarregarListaAmbientesCompletos();
                                RenderizarCardsAmbientesCompletos();
                            }
                            break;
                        case HubActiveTab.Ambientes:
                            AtualizarResumoEVisualCards();
                            AtualizarRpoCustomTodosAsync();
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
                            // Mantem visao em cache sem reconstruir tudo a cada clique
                            break;
                        case HubActiveTab.Central:
                            // Mantem cards em cache sem reconstruir tudo a cada clique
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
                }));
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
                case HubActiveTab.Historico:
                    ShowHistoricoMonitoramentoView();
                    break;
            }
        }

        private string ObterTituloAba(HubActiveTab tab)
        {
            switch (tab)
            {
                case HubActiveTab.HomeOverview: return "Monitoramento";
                case HubActiveTab.Historico: return "Histórico";
                case HubActiveTab.Central: return "Central de Downloads";
                case HubActiveTab.Ferramentas: return "Ferramentas";
                case HubActiveTab.BasesAmbientes: return "Ambientes";
                case HubActiveTab.Ambientes: return "AppServer";
                case HubActiveTab.DbAccess: return "DBAccess";
                case HubActiveTab.SmartView: return "SmartView";
                case HubActiveTab.License: return "License";
                case HubActiveTab.TdsVsCode: return "TDS VSCode";
                default: return "TOTVSHub";
            }
        }

        private UIElement CriarIconeAba(HubActiveTab tab, Brush brush, double size)
        {
            switch (tab)
            {
                case HubActiveTab.HomeOverview: return CreateTabHomePulseIcon(brush, size);
                case HubActiveTab.Historico: return UiTheme.CreateHistoryIcon(brush, size);
                case HubActiveTab.Central: return CreateTabCentralIcon(brush, size);
                case HubActiveTab.Ferramentas: return CreateTabToolsIcon(brush, size);
                case HubActiveTab.BasesAmbientes: return CreateTabLayersIcon(brush, size);
                case HubActiveTab.Ambientes: return CreateTabGridIcon(brush, size);
                case HubActiveTab.DbAccess: return CreateTabDatabaseIcon(brush, size);
                case HubActiveTab.SmartView: return CreateTabChartIcon(brush, size);
                case HubActiveTab.License: return UiTheme.CreateKeyIcon(brush, size);
                case HubActiveTab.TdsVsCode: return UiTheme.CreateVsCodeServerIcon(brush, size);
                default: return CreateTabGridIcon(brush, size);
            }
        }

        private static UIElement CreateTabHomePulseIcon(Brush strokeBrush, double size = 14)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new Path
            {
                Data = Geometry.Parse("M3,12 L7,12 L10,5 L14,19 L17,12 L21,12"),
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CreateSidebarCollapseIcon(Brush strokeBrush, bool collapsed, double size = 14)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new Path
            {
                Data = Geometry.Parse(collapsed
                    ? "M9,6 L15,12 L9,18 M4,5 L4,19"
                    : "M15,6 L9,12 L15,18 M20,5 L20,19"),
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private void ReconstruirSidebarNav()
        {
            if (_leftSidebarHost == null) return;

            if (!_useSidebarNav || _needsOnboarding)
            {
                _leftSidebarHost.Content = null;
                _leftSidebarHost.Visibility = Visibility.Collapsed;
                _sidebarItemBorders.Clear();
                _sidebarItemIndicators.Clear();
                _sidebarItemLabels.Clear();
                _sidebarItemIconHosts.Clear();
                _sidebarBaseEnvBadgeBorder = null;
                _sidebarBaseEnvBadgeText = null;
                _sidebarAppServerBadgeBorder = null;
                _sidebarAppServerBadgeText = null;
                _sidebarSettingsItemBorder = null;
                _sidebarSettingsIndicator = null;
                _sidebarSettingsLabel = null;
                AgendarAtualizacaoLayoutResponsivo();
                return;
            }

            _leftSidebarHost.Content = BuildAngularLeftSidebar();
            _leftSidebarHost.Visibility = Visibility.Visible;
            AtualizarSelecaoSidebar();
            SincronizarContadoresAbasEmCache();
            AgendarAtualizacaoLayoutResponsivo();
        }

        private void AtualizarSelecaoSidebar()
        {
            if (!_useSidebarNav || _sidebarItemBorders.Count == 0) return;

            Brush activeBg = UiTheme.BrushFromHex(UiTheme.IsDark ? "#132035" : "#E0F2FE");
            Brush activeBorder = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E3A5F" : "#BAE6FD");

            foreach (var kv in _sidebarItemBorders)
            {
                HubActiveTab tab = kv.Key;
                bool isActive = (!_isInSettingsView && _currentTab == tab);
                Border b = kv.Value;
                if (b != null)
                {
                    b.Background = isActive ? activeBg : Brushes.Transparent;
                    b.BorderBrush = isActive ? activeBorder : Brushes.Transparent;
                }

                Border ind;
                if (_sidebarItemIndicators.TryGetValue(tab, out ind) && ind != null)
                    ind.Background = isActive ? UiTheme.AccentLightBlue : Brushes.Transparent;

                TextBlock lbl;
                if (_sidebarItemLabels.TryGetValue(tab, out lbl) && lbl != null)
                {
                    lbl.Foreground = isActive ? UiTheme.TextPrimary : UiTheme.TextSecondary;
                    lbl.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
                }

                ContentControl iconHost;
                if (_sidebarItemIconHosts.TryGetValue(tab, out iconHost) && iconHost != null)
                    iconHost.Content = CriarIconeAba(tab, isActive ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 15);
            }

            if (_sidebarSettingsItemBorder != null)
            {
                _sidebarSettingsItemBorder.Background = _isInSettingsView ? activeBg : Brushes.Transparent;
                _sidebarSettingsItemBorder.BorderBrush = _isInSettingsView ? activeBorder : Brushes.Transparent;
            }
            if (_sidebarSettingsIndicator != null)
                _sidebarSettingsIndicator.Background = _isInSettingsView ? UiTheme.AccentLightBlue : Brushes.Transparent;
            if (_sidebarSettingsLabel != null)
            {
                _sidebarSettingsLabel.Foreground = _isInSettingsView ? UiTheme.TextPrimary : UiTheme.TextSecondary;
                _sidebarSettingsLabel.FontWeight = _isInSettingsView ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private Border BuildAngularLeftSidebar()
        {
            _sidebarItemBorders.Clear();
            _sidebarItemIndicators.Clear();
            _sidebarItemLabels.Clear();
            _sidebarItemIconHosts.Clear();
            _sidebarBaseEnvBadgeBorder = null;
            _sidebarBaseEnvBadgeText = null;
            _sidebarAppServerBadgeBorder = null;
            _sidebarAppServerBadgeText = null;

            double sidebarWidth = _sidebarCollapsed ? 62 : 216;

            Border sidebar = new Border();
            sidebar.Width = sidebarWidth;
            sidebar.Background = UiTheme.BgHeader;
            sidebar.BorderBrush = UiTheme.BorderSubtle;
            sidebar.BorderThickness = new Thickness(0, 0, 1, 0);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header (Height 52 alinhado com topBar)
            Border header = new Border();
            header.BorderBrush = UiTheme.BorderSubtle;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = _sidebarCollapsed ? new Thickness(6, 0, 6, 0) : new Thickness(14, 0, 10, 0);
            header.Background = Brushes.Transparent;
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs ev)
            {
                DependencyObject dep = ev.OriginalSource as DependencyObject;
                while (dep != null && dep != header)
                {
                    if (dep is Button) return;
                    FrameworkElement fe = dep as FrameworkElement;
                    if (fe != null && fe.Tag != null && string.Equals(fe.Tag.ToString(), "BrandClick", StringComparison.OrdinalIgnoreCase))
                        return;
                    dep = VisualTreeHelper.GetParent(dep);
                }
                if (ev.ClickCount == 2)
                {
                    WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                    ev.Handled = true;
                    return;
                }
                if (ev.ClickCount == 1)
                {
                    try { DragMove(); } catch { }
                }
            };

            DockPanel headerDock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

            Button btnCollapse = UiTheme.CreateFramelessIconButton(
                CreateSidebarCollapseIcon(UiTheme.TextSecondary, _sidebarCollapsed, 14),
                _sidebarCollapsed ? "Expandir menu lateral" : "Recolher menu lateral");
            btnCollapse.Padding = new Thickness(5);
            btnCollapse.VerticalAlignment = VerticalAlignment.Center;
            btnCollapse.Click += delegate
            {
                _sidebarCollapsed = !_sidebarCollapsed;
                ReconstruirSidebarNav();
            };

            if (_sidebarCollapsed)
            {
                StackPanel miniTop = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                UIElement miniLogo = TotvsLogo.CreateTotvsWhiteSvgLogo(_cachedSvgPath, 20);
                FrameworkElement feMini = miniLogo as FrameworkElement;
                if (feMini != null)
                {
                    feMini.Cursor = Cursors.Hand;
                    feMini.ToolTip = "TOTVSHub — Monitoramento";
                    feMini.Tag = "BrandClick";
                    feMini.MouseLeftButtonUp += delegate { SwitchToTab(HubActiveTab.HomeOverview); };
                }
                miniTop.Children.Add(miniLogo);
                btnCollapse.Margin = new Thickness(2, 0, 0, 0);
                miniTop.Children.Add(btnCollapse);
                headerDock.Children.Add(miniTop);
            }
            else
            {
                DockPanel.SetDock(btnCollapse, Dock.Right);
                headerDock.Children.Add(btnCollapse);

                StackPanel brand = CreateBrandTitleHeader();
                brand.Tag = "BrandClick";
                headerDock.Children.Add(brand);
            }

            header.Child = headerDock;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Corpo scrollavel do menu lateral (estilo Angular / PO-UI)
            ScrollViewer menuScroll = new ScrollViewer();
            menuScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            menuScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            menuScroll.Padding = _sidebarCollapsed ? new Thickness(6, 10, 6, 10) : new Thickness(8, 10, 8, 10);

            StackPanel menuStack = new StackPanel();

            // Monitoramento (Home) e Historico logo abaixo
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.HomeOverview, "Monitoramento", false));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.Historico, "Histórico", false));

            menuStack.Children.Add(CreateAngularSidebarSectionTitle("GERAL"));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.Central, "Central", false));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.Ferramentas, "Ferramentas", false));

            menuStack.Children.Add(CreateAngularSidebarSectionTitle("PROTHEUS & INFRA"));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.BasesAmbientes, "Ambientes", true));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.Ambientes, "AppServer", true));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.DbAccess, "DBAccess", false));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.SmartView, "SmartView", false));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.License, "License", false));
            menuStack.Children.Add(CreateAngularSidebarItem(HubActiveTab.TdsVsCode, "TDS VSCode", false));

            menuScroll.Content = menuStack;
            Grid.SetRow(menuScroll, 1);
            root.Children.Add(menuScroll);

            // Rodape fixo (Configuracoes + Versao)
            Border footer = new Border();
            footer.BorderBrush = UiTheme.BorderSubtle;
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            footer.Padding = _sidebarCollapsed ? new Thickness(6, 8, 6, 8) : new Thickness(8, 8, 8, 8);

            StackPanel footerStack = new StackPanel();
            footerStack.Children.Add(CreateAngularSidebarSettingsButton());

            if (!_sidebarCollapsed)
            {
                TextBlock verLbl = new TextBlock
                {
                    Text = "TOTVSHub  •  v" + UiTheme.AppVersion,
                    Foreground = UiTheme.TextMuted,
                    FontSize = 10,
                    Margin = new Thickness(12, 6, 8, 2)
                };
                footerStack.Children.Add(verLbl);
            }

            footer.Child = footerStack;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            sidebar.Child = root;
            return sidebar;
        }

        private UIElement CreateAngularSidebarSectionTitle(string text)
        {
            if (_sidebarCollapsed)
            {
                return new Border
                {
                    Height = 1,
                    Background = UiTheme.BorderSubtle,
                    Margin = new Thickness(8, 8, 8, 8)
                };
            }

            return new TextBlock
            {
                Text = text,
                Foreground = UiTheme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(12, 12, 8, 5)
            };
        }

        private UIElement CreateAngularSidebarItem(HubActiveTab tab, string label, bool hasDynamicBadge)
        {
            HubActiveTab capturedTab = tab;
            bool isActive = (!_isInSettingsView && _currentTab == capturedTab);

            Border itemBorder = new Border();
            itemBorder.Height = 36;
            itemBorder.CornerRadius = new CornerRadius(8);
            itemBorder.BorderThickness = new Thickness(1);
            itemBorder.Margin = new Thickness(0, 1, 0, 2);
            itemBorder.Padding = _sidebarCollapsed ? new Thickness(0) : new Thickness(4, 0, 10, 0);
            itemBorder.Cursor = Cursors.Hand;
            itemBorder.ToolTip = _sidebarCollapsed ? label : null;

            DockPanel dock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

            // Barra vertical de destaque Angular a esquerda
            Border indicator = new Border();
            indicator.Width = 3;
            indicator.Height = 18;
            indicator.CornerRadius = new CornerRadius(1.5);
            indicator.Margin = _sidebarCollapsed ? new Thickness(2, 0, 0, 0) : new Thickness(2, 0, 8, 0);
            indicator.VerticalAlignment = VerticalAlignment.Center;
            indicator.Background = isActive ? UiTheme.AccentLightBlue : Brushes.Transparent;
            DockPanel.SetDock(indicator, Dock.Left);
            dock.Children.Add(indicator);

            if (hasDynamicBadge && !_sidebarCollapsed)
            {
                Border badge = new Border();
                badge.Background = UiTheme.TagBg;
                badge.CornerRadius = new CornerRadius(8);
                badge.Padding = new Thickness(6, 1, 6, 1);
                badge.VerticalAlignment = VerticalAlignment.Center;
                badge.Margin = new Thickness(6, 0, 0, 0);

                TextBlock badgeTxt = new TextBlock();
                badgeTxt.FontSize = 10;
                badgeTxt.FontWeight = FontWeights.Bold;
                badgeTxt.Foreground = UiTheme.AccentLightBlue;
                badge.Child = badgeTxt;
                DockPanel.SetDock(badge, Dock.Right);
                dock.Children.Add(badge);

                if (capturedTab == HubActiveTab.BasesAmbientes)
                {
                    _sidebarBaseEnvBadgeBorder = badge;
                    _sidebarBaseEnvBadgeText = badgeTxt;
                }
                else if (capturedTab == HubActiveTab.Ambientes)
                {
                    _sidebarAppServerBadgeBorder = badge;
                    _sidebarAppServerBadgeText = badgeTxt;
                }
            }

            StackPanel leftContent = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = _sidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left
            };

            ContentControl iconHost = new ContentControl
            {
                Width = 18,
                Height = 18,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = CriarIconeAba(capturedTab, isActive ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 15)
            };
            if (!_sidebarCollapsed)
                iconHost.Margin = new Thickness(0, 0, 10, 0);
            leftContent.Children.Add(iconHost);

            TextBlock lbl = null;
            if (!_sidebarCollapsed)
            {
                lbl = new TextBlock
                {
                    Text = label,
                    FontSize = 12.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                leftContent.Children.Add(lbl);
            }

            dock.Children.Add(leftContent);
            itemBorder.Child = dock;

            _sidebarItemBorders[capturedTab] = itemBorder;
            _sidebarItemIndicators[capturedTab] = indicator;
            if (lbl != null) _sidebarItemLabels[capturedTab] = lbl;
            _sidebarItemIconHosts[capturedTab] = iconHost;

            itemBorder.MouseEnter += delegate
            {
                if (_isInSettingsView || _currentTab != capturedTab)
                {
                    itemBorder.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E293B" : "#E2E8F0");
                    if (lbl != null) lbl.Foreground = UiTheme.TextPrimary;
                }
            };
            itemBorder.MouseLeave += delegate
            {
                if (_isInSettingsView || _currentTab != capturedTab)
                {
                    itemBorder.Background = Brushes.Transparent;
                    if (lbl != null) lbl.Foreground = UiTheme.TextSecondary;
                }
            };

            Button btn = new Button();
            btn.Background = Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.Padding = new Thickness(0);
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = tpl;
            btn.Content = itemBorder;
            btn.Click += delegate { SwitchToTab(capturedTab); };
            return btn;
        }

        private UIElement CreateAngularSidebarSettingsButton()
        {
            Border itemBorder = new Border();
            itemBorder.Height = 36;
            itemBorder.CornerRadius = new CornerRadius(8);
            itemBorder.BorderThickness = new Thickness(1);
            itemBorder.Padding = _sidebarCollapsed ? new Thickness(0) : new Thickness(4, 0, 10, 0);
            itemBorder.Cursor = Cursors.Hand;
            itemBorder.ToolTip = _sidebarCollapsed ? "Configurações" : null;

            DockPanel dock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };

            Border indicator = new Border();
            indicator.Width = 3;
            indicator.Height = 18;
            indicator.CornerRadius = new CornerRadius(1.5);
            indicator.Margin = _sidebarCollapsed ? new Thickness(2, 0, 0, 0) : new Thickness(2, 0, 8, 0);
            indicator.VerticalAlignment = VerticalAlignment.Center;
            indicator.Background = _isInSettingsView ? UiTheme.AccentLightBlue : Brushes.Transparent;
            DockPanel.SetDock(indicator, Dock.Left);
            dock.Children.Add(indicator);

            StackPanel inner = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = _sidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left
            };

            UIElement gear = UiTheme.CreateServiceGearIcon(_isInSettingsView ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 15);
            FrameworkElement feGear = gear as FrameworkElement;
            if (feGear != null && !_sidebarCollapsed) feGear.Margin = new Thickness(0, 0, 10, 0);
            inner.Children.Add(gear);

            TextBlock lbl = null;
            if (!_sidebarCollapsed)
            {
                lbl = new TextBlock
                {
                    Text = "Configurações",
                    FontSize = 12.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = _isInSettingsView ? UiTheme.TextPrimary : UiTheme.TextSecondary
                };
                inner.Children.Add(lbl);
            }

            dock.Children.Add(inner);
            itemBorder.Child = dock;

            _sidebarSettingsItemBorder = itemBorder;
            _sidebarSettingsIndicator = indicator;
            _sidebarSettingsLabel = lbl;

            itemBorder.MouseEnter += delegate
            {
                if (!_isInSettingsView)
                {
                    itemBorder.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E293B" : "#E2E8F0");
                    if (lbl != null) lbl.Foreground = UiTheme.TextPrimary;
                }
            };
            itemBorder.MouseLeave += delegate
            {
                if (!_isInSettingsView)
                {
                    itemBorder.Background = Brushes.Transparent;
                    if (lbl != null) lbl.Foreground = UiTheme.TextSecondary;
                }
            };

            Button btn = new Button();
            btn.Background = Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.Padding = new Thickness(0);
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = tpl;
            btn.Content = itemBorder;
            btn.Click += delegate { ShowSettingsView(); };
            return btn;
        }

        public StackPanel CreateBrandHeaderWithTabs(HubActiveTab activeTab)
        {
            if (_useSidebarNav)
            {
                StackPanel cleanHeader = new StackPanel();
                cleanHeader.Tag = "NoTabs";
                cleanHeader.Orientation = Orientation.Horizontal;
                cleanHeader.VerticalAlignment = VerticalAlignment.Center;

                UIElement tabIcon = CriarIconeAba(activeTab, UiTheme.AccentLightBlue, 16);
                FrameworkElement feIcon = tabIcon as FrameworkElement;
                if (feIcon != null)
                {
                    feIcon.Margin = new Thickness(0, 0, 9, 0);
                    feIcon.VerticalAlignment = VerticalAlignment.Center;
                }
                cleanHeader.Children.Add(tabIcon);

                TextBlock sectionTitle = new TextBlock();
                sectionTitle.Text = ObterTituloAba(activeTab);
                sectionTitle.Foreground = UiTheme.TextPrimary;
                sectionTitle.FontSize = 15;
                sectionTitle.FontWeight = FontWeights.Bold;
                sectionTitle.VerticalAlignment = VerticalAlignment.Center;
                cleanHeader.Children.Add(sectionTitle);

                return cleanHeader;
            }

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

            // Tab Historico (ao lado de TOTVSHub / Monitoramento)
            UIElement tabHistorico = CreateBrowserTabItem(
                "Histórico",
                UiTheme.CreateHistoryIcon(activeTab == HubActiveTab.Historico ? UiTheme.AccentLightBlue : UiTheme.TextSecondary, 14),
                activeTab == HubActiveTab.Historico,
                null,
                null,
                delegate { SwitchToTab(HubActiveTab.Historico); });
            tabContainer.Children.Add(tabHistorico);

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
