using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private void ShowDashboardView(bool showSkeleton = true)
        {
            _isInDashboardView = true;
            _currentTab = HubActiveTab.Ambientes;
        
                    Grid rootGrid = new Grid();
                    RowDefinition rowTop = new RowDefinition(); rowTop.Height = GridLength.Auto;
                    RowDefinition rowToolbar = new RowDefinition(); rowToolbar.Height = GridLength.Auto;
                    RowDefinition rowLoader = new RowDefinition(); rowLoader.Height = GridLength.Auto;
                    RowDefinition rowBody = new RowDefinition(); rowBody.Height = new GridLength(1, GridUnitType.Star);
        
                    rootGrid.RowDefinitions.Add(rowTop);
                    rootGrid.RowDefinitions.Add(rowToolbar);
                    rootGrid.RowDefinitions.Add(rowLoader);
                    rootGrid.RowDefinitions.Add(rowBody);
        
                    
                    StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ambientes);
        
                    Border topBar = BuildTopWindowBar(titleLeft, null);
                    Grid.SetRow(topBar, 0);
                    rootGrid.Children.Add(topBar);
        
                    
                    Border toolbar = new Border();
                    toolbar.Padding = new Thickness(20, 14, 20, 10);
                    toolbar.Background = UiTheme.BgWindow;
        
                    Grid toolGrid = new Grid();
                    toolGrid.Height = 34;
                    ColumnDefinition cLeft = new ColumnDefinition(); cLeft.Width = GridLength.Auto;
                    ColumnDefinition cSearch = new ColumnDefinition(); cSearch.Width = new GridLength(1, GridUnitType.Star);
                    ColumnDefinition cRight = new ColumnDefinition(); cRight.Width = GridLength.Auto;
                    toolGrid.ColumnDefinitions.Add(cLeft);
                    toolGrid.ColumnDefinitions.Add(cSearch);
                    toolGrid.ColumnDefinitions.Add(cRight);
        
                    Button btnFolder = UiTheme.CreateActionButton(
                        UiTheme.CreateFolderIcon(Brushes.White, 16),
                        UiTheme.NeutralBtnHex,
                        UiTheme.NeutralBtnHoverHex);
                    btnFolder.Width = 38;
                    btnFolder.Height = 34;
                    btnFolder.Padding = new Thickness(0);
                    btnFolder.Margin = new Thickness(0, 0, 10, 0);
                    btnFolder.ToolTip = "Selecionar Pasta Base";
                    btnFolder.Click += delegate { SelecionarPastaBase(); };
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
                    _placeholderText = new TextBlock();
                    _placeholderText.Text = "Filtrar ambientes por nome, pasta, porta, DBAlias ou comentário...";
                    _placeholderText.Foreground = UiTheme.TextMuted;
                    _placeholderText.FontSize = 13;
                    _placeholderText.VerticalAlignment = VerticalAlignment.Center;
                    _placeholderText.IsHitTestVisible = false;
        
                    _searchBox = new TextBox();
                    _searchBox.Background = Brushes.Transparent;
                    _searchBox.Foreground = UiTheme.TextPrimary;
                    _searchBox.CaretBrush = UiTheme.TextPrimary;
                    _searchBox.BorderThickness = new Thickness(0);
                    _searchBox.FontSize = 13;
                    _searchBox.VerticalAlignment = VerticalAlignment.Center;
                    _searchBox.TextChanged += delegate
                    {
                        _placeholderText.Visibility = string.IsNullOrEmpty(_searchBox.Text)
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        RenderizarCards();
                    };
        
                    searchInner.Children.Add(_placeholderText);
                    searchInner.Children.Add(_searchBox);
                    searchDock.Children.Add(searchInner);
                    searchContainer.Child = searchDock;
                    Grid.SetColumn(searchContainer, 1);
                    toolGrid.Children.Add(searchContainer);
        
                    StackPanel rightTools = new StackPanel();
                    rightTools.Orientation = Orientation.Horizontal;
                    rightTools.VerticalAlignment = VerticalAlignment.Center;
        
                    Button btnCriarProtheus = UiTheme.CreateActionButton("+ Criar Protheus", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnCriarProtheus.Height = 34;
                    btnCriarProtheus.Padding = new Thickness(12, 0, 12, 0);
                    btnCriarProtheus.Margin = new Thickness(0, 0, 10, 0);
                    btnCriarProtheus.FontSize = 11.5;
                    btnCriarProtheus.ToolTip = "Criador completo de ambientes Protheus (Bundle + appserver.ini + SQL + ODBC + DBAccess)";
                    btnCriarProtheus.Click += delegate { AbrirCriadorAmbienteProtheus(); };
                    rightTools.Children.Add(btnCriarProtheus);

                    Button btnCmdPalette = UiTheme.CreateActionButton("⌘ Ctrl+K", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnCmdPalette.Height = 34;
                    btnCmdPalette.Padding = new Thickness(10, 0, 10, 0);
                    btnCmdPalette.Margin = new Thickness(0, 0, 10, 0);
                    btnCmdPalette.FontSize = 11.5;
                    btnCmdPalette.ToolTip = "Command Palette (Ctrl+K) — buscar qualquer ambiente ou ação";
                    btnCmdPalette.Click += delegate { AbrirCommandPalette(); };
                    rightTools.Children.Add(btnCmdPalette);

                    Border toggleSegmented = UiTheme.CreateViewModeSegmentedToggle(_isCardsViewMode, delegate(bool isCards)
                    {
                        _isCardsViewMode = isCards;
                        RenderizarCards();
                    });
                    toggleSegmented.Margin = new Thickness(0, 0, 10, 0);
                    rightTools.Children.Add(toggleSegmented);
        
                    _btnToggleHiddenView = UiTheme.CreateActionButton("👁 Ocultos", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    _btnToggleHiddenView.Width = 104;
                    _btnToggleHiddenView.Height = 34;
                    _btnToggleHiddenView.Margin = new Thickness(0, 0, 10, 0);
                    _btnToggleHiddenView.ToolTip = "Alternar entre bases ativas e ocultas";
                    _btnToggleHiddenView.Click += delegate
                    {
                        _showingHidden = !_showingHidden;
                        RenderizarCards();
                    };
        
                    _refreshIconPath = UiTheme.CreateThinRefreshIcon(UiTheme.AccentLightBlue);
                    Button btnReload = UiTheme.CreateFramelessIconButton(
                        _refreshIconPath,
                        "Atualizar bases e status agora");
                    btnReload.Click += delegate
                    {
                        GirarIconeAtualizacao1x();
                        AtualizarRpoCustomTodosAsync();
                        CarregarAmbientesAsync(true);
                    };
        
                    rightTools.Children.Add(_btnToggleHiddenView);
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
        
                    _lastUpdateLabel = new TextBlock();
                    _lastUpdateLabel.Foreground = UiTheme.TextMuted;
                    _lastUpdateLabel.FontSize = 12;
                    _lastUpdateLabel.VerticalAlignment = VerticalAlignment.Center;
                    _lastUpdateLabel.Margin = new Thickness(0, 0, 10, 0);
                    _lastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _lastUpdatedTime);
        
                    _statsLabel = new TextBlock();
                    _statsLabel.Foreground = UiTheme.TextPrimary;
                    _statsLabel.FontSize = 12;
                    _statsLabel.FontWeight = FontWeights.SemiBold;
                    _statsLabel.VerticalAlignment = VerticalAlignment.Center;
        
                    rightStatsStack.Children.Add(_lastUpdateLabel);
                    rightStatsStack.Children.Add(_statsLabel);
        
                    _rootPathLabel = new TextBlock();
                    _rootPathLabel.Foreground = UiTheme.TextMuted;
                    _rootPathLabel.FontSize = 12;
                    _rootPathLabel.VerticalAlignment = VerticalAlignment.Center;
                    _rootPathLabel.TextTrimming = TextTrimming.CharacterEllipsis;
                    _rootPathLabel.Text = "Diretório: " + _rootPath;
        
                    infoBar.Children.Add(rightStatsStack);
                    infoBar.Children.Add(_rootPathLabel);
                    toolbarWrapper.Children.Add(infoBar);

                    List<string> allTags = ObterTodasTagsUnicas();
                    if (allTags.Count > 0)
                    {
                        WrapPanel tagBar = new WrapPanel();
                        tagBar.Orientation = Orientation.Horizontal;
                        tagBar.Margin = new Thickness(0, 8, 0, 0);

                        TextBlock tagLbl = new TextBlock();
                        tagLbl.Text = "Tags:";
                        tagLbl.Foreground = UiTheme.TextMuted;
                        tagLbl.FontSize = 11;
                        tagLbl.VerticalAlignment = VerticalAlignment.Center;
                        tagLbl.Margin = new Thickness(0, 0, 6, 4);
                        tagBar.Children.Add(tagLbl);

                        Button btnAllTags = UiTheme.CreateActionButton("Todas",
                            string.IsNullOrEmpty(_activeTagFilter) ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex,
                            string.IsNullOrEmpty(_activeTagFilter) ? UiTheme.PrimaryBlueHoverHex : UiTheme.NeutralBtnHoverHex);
                        btnAllTags.Height = 22;
                        btnAllTags.FontSize = 10.5;
                        btnAllTags.Padding = new Thickness(8, 0, 8, 0);
                        btnAllTags.Margin = new Thickness(0, 0, 5, 4);
                        btnAllTags.Click += delegate
                        {
                            _activeTagFilter = null;
                            ShowDashboardView();
                        };
                        tagBar.Children.Add(btnAllTags);

                        foreach (string tagName in allTags)
                        {
                            string capTag = tagName;
                            bool isSelected = string.Equals(_activeTagFilter, capTag, StringComparison.OrdinalIgnoreCase);
                            string hex = ObterCorHexTag(capTag);

                            Border chip = new Border();
                            chip.Background = isSelected ? UiTheme.BrushFromHex(hex) : UiTheme.TagBg;
                            chip.BorderBrush = UiTheme.BrushFromHex(hex);
                            chip.BorderThickness = new Thickness(1);
                            chip.CornerRadius = new CornerRadius(10);
                            chip.Padding = new Thickness(8, 2, 8, 2);
                            chip.Margin = new Thickness(0, 0, 5, 4);
                            chip.Cursor = Cursors.Hand;

                            TextBlock ct = new TextBlock();
                            ct.Text = capTag;
                            ct.Foreground = isSelected ? Brushes.White : UiTheme.TextPrimary;
                            ct.FontSize = 10.5;
                            ct.FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold;
                            chip.Child = ct;

                            chip.MouseLeftButtonUp += delegate
                            {
                                _activeTagFilter = isSelected ? null : capTag;
                                ShowDashboardView();
                            };
                            tagBar.Children.Add(chip);
                        }

                        toolbarWrapper.Children.Add(tagBar);
                    }
        
                    toolbar.Child = toolbarWrapper;
                    Grid.SetRow(toolbar, 1);
                    rootGrid.Children.Add(toolbar);
        
                    
                    _loadingTrackGrid = new Grid();
                    _loadingTrackGrid.Height = 3;
                    _loadingTrackGrid.Background = UiTheme.BorderSubtle;
                    _loadingTrackGrid.ClipToBounds = true;
                    _loadingTrackGrid.Margin = new Thickness(20, 0, 20, 6);
        
                    _loadingBeam = new Border();
                    _loadingBeam.Width = 240;
                    _loadingBeam.Height = 3;
                    _loadingBeam.CornerRadius = new CornerRadius(1.5);
                    _loadingBeam.HorizontalAlignment = HorizontalAlignment.Left;
                    _loadingBeam.Opacity = 0;
        
                    LinearGradientBrush beamBrush = new LinearGradientBrush();
                    beamBrush.StartPoint = new Point(0, 0);
                    beamBrush.EndPoint = new Point(1, 0);
                    beamBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.0));
                    beamBrush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#0284C7"), 0.5));
                    beamBrush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#38BDF8"), 0.85));
                    beamBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
                    _loadingBeam.Background = beamBrush;
        
                    _loadingBeamTransform = new TranslateTransform(-240, 0);
                    _loadingBeam.RenderTransform = _loadingBeamTransform;
                    _loadingTrackGrid.Children.Add(_loadingBeam);
        
                    Grid.SetRow(_loadingTrackGrid, 2);
                    rootGrid.Children.Add(_loadingTrackGrid);
        
                    
                    ScrollViewer scroll = new ScrollViewer();
                    scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                    scroll.Padding = new Thickness(20, 4, 20, 18);
                    _cardsScrollViewer = scroll;
        
                    StackPanel sp = new StackPanel();
                    sp.VerticalAlignment = VerticalAlignment.Top;
                    _cardsContainer = sp;
        
                    scroll.Content = _cardsContainer;
                    Grid.SetRow(scroll, 3);
                    rootGrid.Children.Add(scroll);
        
                    _pageHost.Content = rootGrid;
                    RegistrarAbaEmCache(HubActiveTab.Ambientes, rootGrid);

                    if (showSkeleton)
                    {
                        RenderizarSkeletonCardsAmbientes();
                        int token = _tabSwitchToken;
                        System.Windows.Threading.DispatcherTimer timerAmb = new System.Windows.Threading.DispatcherTimer();
                        timerAmb.Interval = TimeSpan.FromMilliseconds(240);
                        timerAmb.Tick += delegate
                        {
                            timerAmb.Stop();
                            if (token != _tabSwitchToken || _currentTab != HubActiveTab.Ambientes) return;
                            PararAnimacaoPulse(_cardsContainer);
                            RenderizarCards();
                        };
                        timerAmb.Start();
                    }
                    else
                    {
                        RenderizarCards();
                    }
                }

        private void RenderizarSkeletonCardsAmbientes()
        {
            if (_cardsContainer == null) return;

            if (_isCardsViewMode)
            {
                System.Windows.Controls.Primitives.UniformGrid ug = new System.Windows.Controls.Primitives.UniformGrid();
                ug.Columns = (ActualWidth >= 1080) ? 2 : 1;
                ug.VerticalAlignment = VerticalAlignment.Top;
                _cardsContainer = ug;
                if (_cardsScrollViewer != null) _cardsScrollViewer.Content = _cardsContainer;

                for (int i = 0; i < 4; i++)
                {
                    _cardsContainer.Children.Add(CriarSkeletonCardAmbiente());
                }
            }
            else
            {
                StackPanel sp = new StackPanel();
                sp.VerticalAlignment = VerticalAlignment.Top;
                _cardsContainer = sp;
                if (_cardsScrollViewer != null) _cardsScrollViewer.Content = _cardsContainer;

                for (int i = 0; i < 6; i++)
                {
                    _cardsContainer.Children.Add(CriarSkeletonLinhaListaAmbiente());
                }
            }

            IniciarAnimacaoPulse(_cardsContainer);
        }

        private Border CriarSkeletonCardAmbiente()
        {
            Border card = new Border();
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(16, 14, 16, 14);
            card.HorizontalAlignment = HorizontalAlignment.Stretch;
            card.VerticalAlignment = VerticalAlignment.Top;
            card.Margin = _isCardsViewMode ? new Thickness(0, 0, 10, 10) : new Thickness(0, 0, 0, 10);
            if (_isCardsViewMode) card.MinHeight = 168;

            Grid cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left tools column
            StackPanel leftCol = new StackPanel { Width = 104, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            leftCol.Children.Add(CriarSkeletonBar(104, 26, 10, UiTheme.BrushFromHex("#1E293B")));
            Border bPid = CriarSkeletonBar(72, 18, 5, UiTheme.BrushFromHex("#1E293B"));
            bPid.Margin = new Thickness(0, 6, 0, 0);
            bPid.HorizontalAlignment = HorizontalAlignment.Center;
            leftCol.Children.Add(bPid);
            Grid.SetColumn(leftCol, 0);
            cardGrid.Children.Add(leftCol);

            // Middle info column
            StackPanel midCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            midCol.Children.Add(CriarSkeletonBar(170, 16, 4, UiTheme.BrushFromHex("#334155")));
            Border bPath = CriarSkeletonBar(240, 11, 3, UiTheme.BrushFromHex("#1E293B"));
            bPath.Margin = new Thickness(0, 6, 0, 10);
            midCol.Children.Add(bPath);

            StackPanel metricsRow = new StackPanel { Orientation = Orientation.Horizontal };
            metricsRow.Children.Add(CriarSkeletonBar(75, 22, 6, UiTheme.BrushFromHex("#1E293B")));
            Border m2 = CriarSkeletonBar(80, 22, 6, UiTheme.BrushFromHex("#1E293B"));
            m2.Margin = new Thickness(6, 0, 0, 0);
            metricsRow.Children.Add(m2);
            Border m3 = CriarSkeletonBar(85, 22, 6, UiTheme.BrushFromHex("#1E293B"));
            m3.Margin = new Thickness(6, 0, 0, 0);
            metricsRow.Children.Add(m3);
            midCol.Children.Add(metricsRow);
            Grid.SetColumn(midCol, 1);
            cardGrid.Children.Add(midCol);

            // Right actions column
            StackPanel rightCol = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            rightCol.Children.Add(CriarSkeletonBar(34, 34, 8, UiTheme.BrushFromHex("#1E293B")));
            Border bAct = CriarSkeletonBar(34, 34, 8, UiTheme.BrushFromHex("#1E293B"));
            bAct.Margin = new Thickness(6, 0, 0, 0);
            rightCol.Children.Add(bAct);
            Grid.SetColumn(rightCol, 2);
            cardGrid.Children.Add(rightCol);

            card.Child = cardGrid;
            return card;
        }

        private Border CriarSkeletonLinhaListaAmbiente()
        {
            Border row = new Border();
            row.Background = UiTheme.BgCard;
            row.BorderBrush = UiTheme.BorderSubtle;
            row.BorderThickness = new Thickness(1);
            row.CornerRadius = new CornerRadius(8);
            row.Padding = new Thickness(12, 8, 12, 8);
            row.Margin = new Thickness(0, 0, 0, 6);

            DockPanel dp = new DockPanel();
            Border bBadge = CriarSkeletonBar(85, 24, 8, UiTheme.BrushFromHex("#1E293B"));
            DockPanel.SetDock(bBadge, Dock.Left);
            dp.Children.Add(bBadge);

            StackPanel rightActions = new StackPanel { Orientation = Orientation.Horizontal };
            rightActions.Children.Add(CriarSkeletonBar(30, 28, 6, UiTheme.BrushFromHex("#1E293B")));
            Border bAct2 = CriarSkeletonBar(30, 28, 6, UiTheme.BrushFromHex("#1E293B"));
            bAct2.Margin = new Thickness(6, 0, 0, 0);
            rightActions.Children.Add(bAct2);
            DockPanel.SetDock(rightActions, Dock.Right);
            dp.Children.Add(rightActions);

            StackPanel midInfo = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            midInfo.Children.Add(CriarSkeletonBar(180, 14, 4, UiTheme.BrushFromHex("#334155")));
            Border bPath = CriarSkeletonBar(260, 10, 3, UiTheme.BrushFromHex("#1E293B"));
            bPath.Margin = new Thickness(0, 4, 0, 0);
            midInfo.Children.Add(bPath);
            dp.Children.Add(midInfo);

            row.Child = dp;
            return row;
        }

        private void AtualizarColunasGridMaximizado()
                {
                    
                }

        private void GirarIconeAtualizacao1x()
                {
                    if (_refreshIconPath == null) return;
                    RotateTransform rt = _refreshIconPath.RenderTransform as RotateTransform;
                    if (rt == null)
                    {
                        rt = new RotateTransform(0);
                        _refreshIconPath.RenderTransform = rt;
                    }
        
                    DoubleAnimation spin = new DoubleAnimation();
                    spin.From = 0;
                    spin.To = 360;
                    spin.Duration = TimeSpan.FromMilliseconds(650);
                    spin.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
                    rt.BeginAnimation(RotateTransform.AngleProperty, spin);
                }

        private void DispararAnimacaoLoadingHorizontal()
                {
                    if (_loadingTrackGrid == null || _loadingBeam == null || _loadingBeamTransform == null)
                        return;
        
                    double trackWidth = _loadingTrackGrid.ActualWidth > 0 ? _loadingTrackGrid.ActualWidth : 960;
                    _loadingBeam.Opacity = 1.0;
        
                    DoubleAnimation slide = new DoubleAnimation();
                    slide.From = -240;
                    slide.To = trackWidth + 40;
                    slide.Duration = TimeSpan.FromMilliseconds(850);
                    slide.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
                    slide.Completed += delegate
                    {
                        _loadingBeam.Opacity = 0;
                    };
        
                    _loadingBeamTransform.BeginAnimation(TranslateTransform.XProperty, slide);
                }

        private void AtualizarBotaoOcultos()
                {
                    if (_btnToggleHiddenView == null) return;
                    _btnToggleHiddenView.Content = _showingHidden ? "👁 Ativos" : "👁 Ocultos";
                    _btnToggleHiddenView.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
                }

        private void RenderizarCards()
        {
            SincronizarContadoresAbasEmCache();
            if (_cardsContainer == null) return;
            PararAnimacaoPulse(_cardsContainer);
        
                    if (_isCardsViewMode)
                    {
                        if (!(_cardsContainer is System.Windows.Controls.Primitives.UniformGrid))
                        {
                            System.Windows.Controls.Primitives.UniformGrid ug = new System.Windows.Controls.Primitives.UniformGrid();
                            ug.Columns = (ActualWidth >= 1080) ? 2 : 1;
                            ug.VerticalAlignment = VerticalAlignment.Top;
                            _cardsContainer = ug;
                            if (_cardsScrollViewer != null) _cardsScrollViewer.Content = _cardsContainer;
                        }
                        else
                        {
                            _cardsContainer.VerticalAlignment = VerticalAlignment.Top;
                        }
                    }
                    else
                    {
                        if (!(_cardsContainer is StackPanel))
                        {
                            StackPanel spNew = new StackPanel();
                            spNew.VerticalAlignment = VerticalAlignment.Top;
                            _cardsContainer = spNew;
                            if (_cardsScrollViewer != null) _cardsScrollViewer.Content = _cardsContainer;
                        }
                        else
                        {
                            _cardsContainer.VerticalAlignment = VerticalAlignment.Top;
                        }
                    }
        
                    AtualizarBotaoOcultos();
                    _cardsContainer.Children.Clear();
        
                    
                    if (!_isInitialScanCompleted)
                    {
                        _cardsContainer.Children.Add(UiTheme.CreateVectorLoadingScreen(_cachedSvgPath));
                        AtualizarResumoEVisualCards();
                        return;
                    }
        
                    string filtro = (_searchBox != null && _searchBox.Text != null)
                        ? _searchBox.Text.Trim().ToLowerInvariant()
                        : "";
        
                    int visiveis = 0;
        
                    List<AmbienteInfo> ambientesOrdenados = _ambientes
                        .OrderBy(a => EhAmbienteFavorito(a) ? 0 : 1)
                        .ThenBy(a => a.State == EnvRunState.Active ? 0 : 1)
                        .ToList();

                    _lastRenderedOrderKey = CalcularChaveOrdemCards();

                    foreach (AmbienteInfo amb in ambientesOrdenados)
                    {
                        if (_ignoreOldFolders && !string.IsNullOrEmpty(amb.AppDir) &&
                            amb.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;

                        bool isHidden = _hiddenDirs.Contains(amb.AppDir);
                        if (_showingHidden != isHidden)
                            continue;
        
                        List<string> ambTags = ObterTagsAmbiente(amb);
                        if (!string.IsNullOrEmpty(_activeTagFilter))
                        {
                            if (!ambTags.Any(t => string.Equals(t, _activeTagFilter, StringComparison.OrdinalIgnoreCase)))
                                continue;
                        }

                        string notaCard = null;
                        _cardNotes.TryGetValue(amb.AppDir, out notaCard);
        
                        if (!string.IsNullOrEmpty(filtro))
                        {
                            bool match = (amb.NomeIni != null && amb.NomeIni.ToLowerInvariant().Contains(filtro))
                                      || (amb.PastaBase != null && amb.PastaBase.ToLowerInvariant().Contains(filtro))
                                      || (amb.AppDir != null && amb.AppDir.ToLowerInvariant().Contains(filtro))
                                      || (amb.WebAppPort != null && amb.WebAppPort.Contains(filtro))
                                      || (amb.TcpPort != null && amb.TcpPort.Contains(filtro))
                                      || (amb.RestPort != null && amb.RestPort.Contains(filtro))
                                      || (amb.WebServicesPort != null && amb.WebServicesPort.Contains(filtro))
                                      || (amb.SpecialKey != null && amb.SpecialKey.ToLowerInvariant().Contains(filtro))
                                      || (amb.DBAlias != null && amb.DBAlias.ToLowerInvariant().Contains(filtro))
                                      || (amb.DBPort != null && amb.DBPort.Contains(filtro))
                                      || (amb.ProcessUser != null && amb.ProcessUser.ToLowerInvariant().Contains(filtro))
                                      || (amb.ServiceName != null && amb.ServiceName.ToLowerInvariant().Contains(filtro))
                                      || (!string.IsNullOrEmpty(notaCard) && notaCard.ToLowerInvariant().Contains(filtro))
                                      || (!string.IsNullOrEmpty(amb.BinaryVersion) && amb.BinaryVersion.ToLowerInvariant().Contains(filtro))
                                      || ambTags.Any(t => t.ToLowerInvariant().Contains(filtro));
                            if (!match) continue;
                        }
        
                        visiveis++;
                        Border cardUi = CriarCardAmbiente(amb, isHidden);
                        _cardsContainer.Children.Add(cardUi);
                    }
        
                    if (visiveis == 0)
                    {
                        Border emptyBox = new Border();
                        emptyBox.Background = UiTheme.BgCard;
                        emptyBox.BorderBrush = UiTheme.BorderSubtle;
                        emptyBox.BorderThickness = new Thickness(1);
                        emptyBox.CornerRadius = new CornerRadius(12);
                        emptyBox.Padding = new Thickness(30);
                        emptyBox.Margin = new Thickness(0, 10, 0, 0);
        
                        TextBlock emptyTxt = new TextBlock();
                        if (_showingHidden)
                            emptyTxt.Text = "Nenhum ambiente oculto no momento.";
                        else
                            emptyTxt.Text = Directory.Exists(_rootPath)
                                ? "Nenhum ambiente ativo encontrado."
                                : "A pasta configurada não existe: " + _rootPath;
        
                        emptyTxt.Foreground = UiTheme.TextPrimary;
                        emptyTxt.FontSize = 14;
                        emptyTxt.HorizontalAlignment = HorizontalAlignment.Center;
                        emptyBox.Child = emptyTxt;
        
                        _cardsContainer.Children.Add(emptyBox);
                    }
        
                    AtualizarResumoEVisualCards();
                }

        private Border CreateMetaPill(string label, string value, bool allowCopy = true)
                {
                    Border pill = new Border();
                    pill.Background = UiTheme.TagBg;
                    pill.BorderBrush = UiTheme.BorderSubtle;
                    pill.BorderThickness = new Thickness(1);
                    pill.CornerRadius = new CornerRadius(5);
                    pill.Padding = new Thickness(6, 2, 6, 2);
                    pill.Margin = new Thickness(0, 0, 5, 4);
                    pill.Cursor = allowCopy ? Cursors.Hand : Cursors.Arrow;
                    pill.HorizontalAlignment = HorizontalAlignment.Left;
                    if (allowCopy)
                        pill.ToolTip = string.Format("Clique para copiar {0}: {1}", label, value);

                    DockPanel dp = new DockPanel();
                    dp.LastChildFill = true;

                    if (allowCopy)
                    {
                        FrameworkElement copyIcon = UiTheme.CreateCopyIcon(UiTheme.TextMuted, 9) as FrameworkElement;
                        if (copyIcon != null)
                        {
                            copyIcon.VerticalAlignment = VerticalAlignment.Center;
                            copyIcon.Margin = new Thickness(5, 0, 0, 0);
                            DockPanel.SetDock(copyIcon, Dock.Right);
                            dp.Children.Add(copyIcon);
                        }
                    }

                    StackPanel textSp = new StackPanel();
                    textSp.Orientation = Orientation.Horizontal;
                    textSp.VerticalAlignment = VerticalAlignment.Center;

                    TextBlock lbl = new TextBlock();
                    lbl.Text = label + ": ";
                    lbl.Foreground = UiTheme.TextMuted;
                    lbl.FontSize = 9.5;
                    lbl.FontWeight = FontWeights.SemiBold;

                    TextBlock val = new TextBlock();
                    val.Text = string.IsNullOrWhiteSpace(value) ? "-" : value;
                    val.Foreground = UiTheme.TextPrimary;
                    val.FontSize = 9.5;
                    val.FontWeight = FontWeights.Bold;

                    textSp.Children.Add(lbl);
                    textSp.Children.Add(val);
                    dp.Children.Add(textSp);

                    pill.Child = dp;

                    if (!allowCopy)
                        return pill;

                    pill.MouseEnter += delegate
                    {
                        pill.BorderBrush = UiTheme.AccentLightBlue;
                        pill.Background = UiTheme.BgInput;
                    };
                    pill.MouseLeave += delegate
                    {
                        pill.BorderBrush = UiTheme.BorderSubtle;
                        pill.Background = UiTheme.TagBg;
                    };

                    pill.MouseLeftButtonUp += delegate
                    {
                        try
                        {
                            Clipboard.SetText(!string.IsNullOrWhiteSpace(value) ? value : "");
                        }
                        catch { }
                    };

                    return pill;
                }

        private Border CriarCardAmbiente(AmbienteInfo amb, bool isHidden)
                {
                    Border card = new Border();
                    card.Background = UiTheme.BgCard;
                    card.BorderBrush = UiTheme.BorderSubtle;
                    card.BorderThickness = new Thickness(1);
                    card.CornerRadius = new CornerRadius(12);
                    card.Padding = new Thickness(16, 14, 16, 14);
        
                    card.HorizontalAlignment = HorizontalAlignment.Stretch;
                    card.VerticalAlignment = VerticalAlignment.Top;
                    card.Margin = _isCardsViewMode ? new Thickness(0, 0, 10, 10) : new Thickness(0, 0, 0, 10);
                    if (_isCardsViewMode)
                    {
                        card.MinHeight = 168;
                    }
        
                    amb.CardBorder = card;
        
                    Grid cardGrid = new Grid();
                    RowDefinition rMain = new RowDefinition(); rMain.Height = GridLength.Auto;
                    RowDefinition rNote = new RowDefinition(); rNote.Height = GridLength.Auto;
                    cardGrid.RowDefinitions.Add(rMain);
                    cardGrid.RowDefinitions.Add(rNote);
        
                    ColumnDefinition colLeftTools = new ColumnDefinition(); colLeftTools.Width = GridLength.Auto;
                    ColumnDefinition colInfo = new ColumnDefinition(); colInfo.Width = new GridLength(1, GridUnitType.Star);
                    ColumnDefinition colRightActions = new ColumnDefinition(); colRightActions.Width = GridLength.Auto;
                    ColumnDefinition colPowerDots = new ColumnDefinition(); colPowerDots.Width = GridLength.Auto;
                    cardGrid.ColumnDefinitions.Add(colLeftTools);
                    cardGrid.ColumnDefinitions.Add(colInfo);
                    cardGrid.ColumnDefinitions.Add(colRightActions);
                    cardGrid.ColumnDefinitions.Add(colPowerDots);
        
                    
                    StackPanel leftToolsColumn = new StackPanel();
                    leftToolsColumn.Orientation = Orientation.Vertical;
                    leftToolsColumn.VerticalAlignment = VerticalAlignment.Center;
                    leftToolsColumn.HorizontalAlignment = HorizontalAlignment.Center;
                    leftToolsColumn.Width = 104;
                    leftToolsColumn.Margin = new Thickness(0, 0, 16, 0);
        
                    Border statusBadge = new Border();
                    statusBadge.Width = 104;
                    statusBadge.Height = 26;
                    statusBadge.CornerRadius = new CornerRadius(10);
                    statusBadge.Padding = new Thickness(6, 3, 6, 3);
                    statusBadge.HorizontalAlignment = HorizontalAlignment.Center;
                    statusBadge.BorderThickness = new Thickness(1);
        
                    StackPanel statusInner = new StackPanel();
                    statusInner.Orientation = Orientation.Horizontal;
                    statusInner.VerticalAlignment = VerticalAlignment.Center;
                    statusInner.HorizontalAlignment = HorizontalAlignment.Center;
        
                    Border statusDot = new Border();
                    statusDot.Width = 7;
                    statusDot.Height = 7;
                    statusDot.CornerRadius = new CornerRadius(3.5);
                    statusDot.Margin = new Thickness(0, 0, 5, 0);
                    statusDot.VerticalAlignment = VerticalAlignment.Center;
        
                    TextBlock statusTxt = new TextBlock();
                    statusTxt.FontSize = 11;
                    statusTxt.FontWeight = FontWeights.Bold;
                    statusTxt.VerticalAlignment = VerticalAlignment.Center;
        
                    statusInner.Children.Add(statusDot);
                    statusInner.Children.Add(statusTxt);
                    statusBadge.Child = statusInner;
        
                    amb.StatusBadge = statusBadge;
                    amb.StatusDot = statusDot;
                    amb.StatusText = statusTxt;
                    leftToolsColumn.Children.Add(statusBadge);
        
                    Border userBadge = new Border();
                    userBadge.Width = 104;
                    userBadge.Height = 24;
                    userBadge.Background = UiTheme.BrushFromHex("#0C4A6E");
                    userBadge.BorderBrush = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                    userBadge.BorderThickness = new Thickness(1);
                    userBadge.CornerRadius = new CornerRadius(5);
                    userBadge.Padding = new Thickness(4, 2, 4, 2);
                    userBadge.Margin = new Thickness(0, 4, 0, 0);
                    userBadge.HorizontalAlignment = HorizontalAlignment.Center;
                    userBadge.VerticalAlignment = VerticalAlignment.Center;
        
                    TextBlock userTxt = new TextBlock();
                    userTxt.Foreground = UiTheme.AccentLightBlue;
                    userTxt.FontSize = 10;
                    userTxt.FontWeight = FontWeights.Bold;
                    userTxt.MaxWidth = 96;
                    userTxt.TextTrimming = TextTrimming.CharacterEllipsis;
                    userTxt.TextAlignment = TextAlignment.Center;
                    userTxt.VerticalAlignment = VerticalAlignment.Center;
                    userBadge.Child = userTxt;
                    amb.UserTagBorder = userBadge;
                    amb.UserTagText = userTxt;
                    leftToolsColumn.Children.Add(userBadge);
        
                    Grid mainButtonsGrid = new Grid();
                    mainButtonsGrid.Width = 104;
                    mainButtonsGrid.Margin = new Thickness(0, 8, 0, 0);
                    mainButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    mainButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    mainButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    Button btnConfig = UiTheme.CreateActionButton(
                        UiTheme.CreatePencilIcon(UiTheme.TextSecondary, 13),
                        UiTheme.NeutralBtnHex,
                        UiTheme.NeutralBtnHoverHex);
                    btnConfig.Width = double.NaN;
                    btnConfig.Height = 26;
                    btnConfig.HorizontalAlignment = HorizontalAlignment.Stretch;
                    btnConfig.Padding = new Thickness(0);
                    btnConfig.Margin = new Thickness(0, 0, 2, 0);
                    btnConfig.ToolTip = "Configurar appserver.ini";
                    btnConfig.Click += delegate { ShowIniEditorView(amb); };
                    Grid.SetColumn(btnConfig, 0);
                    mainButtonsGrid.Children.Add(btnConfig);

                    bool isD1Active = ObterD1Ativos().Contains(amb.AppDir);
                    Button btnD1 = UiTheme.CreateRpoPureIconButton(
                        UiTheme.CreateCalendarIcon(isD1Active ? Brushes.White : UiTheme.BrushFromHex("#94A3B8"), 13),
                        isD1Active);
                    btnD1.Width = double.NaN;
                    btnD1.Height = 26;
                    btnD1.HorizontalAlignment = HorizontalAlignment.Stretch;
                    btnD1.Padding = new Thickness(0);
                    btnD1.Margin = new Thickness(2, 0, 2, 0);
                    btnD1.ToolTip = isD1Active ? "D-1 Ativo (Clique para desativar e restaurar RPO padrão)" : "D-1 Inativo (Clique para ativar D-1)";
                    btnD1.Click += delegate
                    {
                        AlternarEstadoD1(amb, btnD1);
                        bool nowActive = ObterD1Ativos().Contains(amb.AppDir);
                        btnD1.ToolTip = nowActive ? "D-1 Ativo (Clique para desativar e restaurar RPO padrão)" : "D-1 Inativo (Clique para ativar D-1)";
                    };
                    amb.BtnD1 = btnD1;
                    Grid.SetColumn(btnD1, 1);
                    mainButtonsGrid.Children.Add(btnD1);

                    bool isCustomActive = VerificarRpoCustomAtivo(amb);
                    string customSizeStr = ObterTamanhoCustomRpoFormatado(amb);
                    amb.IsRpoCustomActive = isCustomActive;
                    amb.RpoCustomSizeText = customSizeStr;
                    Button btnRpoCustom = UiTheme.CreateRpoPureIconButton(
                        UiTheme.CreateCubeIcon(isCustomActive ? Brushes.White : UiTheme.BrushFromHex("#94A3B8"), 13),
                        isCustomActive);
                    btnRpoCustom.Width = double.NaN;
                    btnRpoCustom.Height = 26;
                    btnRpoCustom.HorizontalAlignment = HorizontalAlignment.Stretch;
                    btnRpoCustom.Padding = new Thickness(0);
                    btnRpoCustom.Margin = new Thickness(2, 0, 0, 0);
                    btnRpoCustom.ToolTip = string.Format("RPOCustom ({0}) - {1}", customSizeStr, isCustomActive ? "Ativo (Clique para desativar)" : "Inativo (Clique para reativar)");
                    btnRpoCustom.Click += delegate
                    {
                        AlternarEstadoRpoCustom(amb, btnRpoCustom, null);
                        bool nowCustom = VerificarRpoCustomAtivo(amb);
                        string nowSize = ObterTamanhoCustomRpoFormatado(amb);
                        amb.IsRpoCustomActive = nowCustom;
                        amb.RpoCustomSizeText = nowSize;
                        btnRpoCustom.ToolTip = string.Format("RPOCustom ({0}) - {1}", nowSize, nowCustom ? "Ativo (Clique para desativar)" : "Inativo (Clique para reativar)");
                    };
                    amb.BtnRpoCustom = btnRpoCustom;
                    Grid.SetColumn(btnRpoCustom, 2);
                    mainButtonsGrid.Children.Add(btnRpoCustom);
        
                    leftToolsColumn.Children.Add(mainButtonsGrid);
        
                    Grid.SetRow(leftToolsColumn, 0);
                    Grid.SetColumn(leftToolsColumn, 0);
                    cardGrid.Children.Add(leftToolsColumn);
        
                    
                    StackPanel infoColumn = new StackPanel();
                    infoColumn.VerticalAlignment = VerticalAlignment.Center;
                    infoColumn.Margin = new Thickness(0, 0, 12, 0);
        
                    WrapPanel titleWrap = new WrapPanel();
                    titleWrap.VerticalAlignment = VerticalAlignment.Center;
        
                    
                    TextBlock lblEnvName = new TextBlock();
                    lblEnvName.Text = amb.NomeIni;
                    lblEnvName.Foreground = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                    lblEnvName.FontSize = 15;
                    lblEnvName.FontWeight = FontWeights.Bold;
                    lblEnvName.Margin = new Thickness(0, 0, 6, 0);
                    lblEnvName.VerticalAlignment = VerticalAlignment.Center;
                    lblEnvName.Cursor = Cursors.Hand;
                    lblEnvName.ToolTip = "Clique para abrir Monitoramento, Consumo e Logs";
                    lblEnvName.MouseLeftButtonDown += delegate { AbrirTelaCompletaLogs(amb.NomeIni, amb.AppDir, amb.Pid, "appserver"); };
                    titleWrap.Children.Add(lblEnvName);
        
                    Button btnCopyName = UiTheme.CreateFramelessIconButton(
                        UiTheme.CreateCopyIcon(UiTheme.TextMuted, 13),
                        "Copiar todos os dados deste ambiente");
                    btnCopyName.Padding = new Thickness(2);
                    btnCopyName.Margin = new Thickness(0, 0, 8, 0);
                    btnCopyName.VerticalAlignment = VerticalAlignment.Center;
                    btnCopyName.Click += delegate { CopiarDadosCardParaClipboard(amb); };
                    titleWrap.Children.Add(btnCopyName);

                    if (EhAmbienteFavorito(amb))
                    {
                        Border pinBadge = new Border();
                        pinBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#422006" : "#FEF3C7");
                        pinBadge.BorderBrush = UiTheme.AccentAmber;
                        pinBadge.BorderThickness = new Thickness(1);
                        pinBadge.CornerRadius = new CornerRadius(8);
                        pinBadge.Padding = new Thickness(6, 1, 6, 1);
                        pinBadge.Margin = new Thickness(0, 0, 6, 0);
                        pinBadge.VerticalAlignment = VerticalAlignment.Center;
                        pinBadge.Cursor = Cursors.Hand;
                        pinBadge.ToolTip = "Ambiente fixado no topo — clique para desafixar";

                        TextBlock pinTxt = new TextBlock();
                        pinTxt.Text = "★ Fixado";
                        pinTxt.Foreground = UiTheme.AccentAmber;
                        pinTxt.FontSize = 9.5;
                        pinTxt.FontWeight = FontWeights.Bold;
                        pinBadge.Child = pinTxt;
                        pinBadge.MouseLeftButtonUp += delegate { AlternarFavoritoAmbiente(amb); };
                        titleWrap.Children.Add(pinBadge);
                    }

                    foreach (string envTag in ObterTagsAmbiente(amb))
                    {
                        string capTag = envTag;
                        string hex = ObterCorHexTag(capTag);
                        Border tPill = new Border();
                        tPill.Background = UiTheme.TagBg;
                        tPill.BorderBrush = UiTheme.BrushFromHex(hex);
                        tPill.BorderThickness = new Thickness(1);
                        tPill.CornerRadius = new CornerRadius(8);
                        tPill.Padding = new Thickness(6, 1, 6, 1);
                        tPill.Margin = new Thickness(0, 0, 5, 0);
                        tPill.VerticalAlignment = VerticalAlignment.Center;
                        tPill.Cursor = Cursors.Hand;
                        tPill.ToolTip = "Filtrar pela tag: " + capTag;

                        TextBlock tt = new TextBlock();
                        tt.Text = capTag;
                        tt.Foreground = UiTheme.BrushFromHex(hex);
                        tt.FontSize = 9.5;
                        tt.FontWeight = FontWeights.Bold;
                        tPill.Child = tt;
                        tPill.MouseLeftButtonUp += delegate
                        {
                            _activeTagFilter = string.Equals(_activeTagFilter, capTag, StringComparison.OrdinalIgnoreCase) ? null : capTag;
                            ShowDashboardView();
                        };
                        titleWrap.Children.Add(tPill);
                    }
        
                    infoColumn.Children.Add(titleWrap);
        
                    
                    Grid pathStack = new Grid();
                    pathStack.HorizontalAlignment = HorizontalAlignment.Left;
                    pathStack.Margin = new Thickness(0, 3, 0, 6);
                    pathStack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    pathStack.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        
                    TextBlock lblPath = new TextBlock();
                    lblPath.Text = amb.AppDir;
                    lblPath.Foreground = UiTheme.TextMuted;
                    lblPath.FontSize = 11;
                    lblPath.TextTrimming = TextTrimming.CharacterEllipsis;
                    lblPath.Cursor = Cursors.Hand;
                    lblPath.ToolTip = "Clique para abrir no Windows Explorer: " + amb.AppDir;
                    lblPath.VerticalAlignment = VerticalAlignment.Center;
                    lblPath.MouseEnter += delegate
                    {
                        lblPath.Foreground = UiTheme.AccentLightBlue;
                        lblPath.TextDecorations = TextDecorations.Underline;
                    };
                    lblPath.MouseLeave += delegate
                    {
                        lblPath.Foreground = UiTheme.TextMuted;
                        lblPath.TextDecorations = null;
                    };
                    lblPath.MouseLeftButtonUp += delegate
                    {
                        AbrirNoExplorer(amb.AppDir);
                    };
                    Button btnCopyPath = UiTheme.CreateFramelessIconButton(
                        UiTheme.CreateCopyIcon(UiTheme.TextMuted, 11),
                        "Copiar caminho da pasta");
                    btnCopyPath.Padding = new Thickness(2);
                    btnCopyPath.Margin = new Thickness(6, 0, 0, 0);
                    btnCopyPath.VerticalAlignment = VerticalAlignment.Center;
                    btnCopyPath.Click += delegate
                    {
                        try
                        {
                            Clipboard.SetText(amb.AppDir);
                        }
                        catch { }
                    };
                    Grid.SetColumn(lblPath, 0);
                    Grid.SetColumn(btnCopyPath, 1);
                    pathStack.Children.Add(lblPath);
                    pathStack.Children.Add(btnCopyPath);
        
                    infoColumn.Children.Add(pathStack);
        
                    Grid metaContainer = new Grid();
                    metaContainer.Margin = new Thickness(0, 2, 0, 4);
                    metaContainer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    WrapPanel metaWrap = new WrapPanel();
                    metaWrap.Orientation = Orientation.Horizontal;
                    metaWrap.HorizontalAlignment = HorizontalAlignment.Left;
                    metaWrap.Children.Add(CreateMetaPill("WebApp", !string.IsNullOrEmpty(amb.WebAppPort) ? amb.WebAppPort : "-"));
                    metaWrap.Children.Add(CreateMetaPill("TCP", !string.IsNullOrEmpty(amb.TcpPort) ? amb.TcpPort : "-"));
                    if (!string.IsNullOrEmpty(amb.RestPort))
                    {
                        metaWrap.Children.Add(CreateMetaPill("REST", amb.RestPort));
                    }
                    if (!string.IsNullOrEmpty(amb.WebServicesPort))
                    {
                        metaWrap.Children.Add(CreateMetaPill("WebServices", amb.WebServicesPort));
                    }
                    metaWrap.Children.Add(CreateMetaPill("SpecialKey", !string.IsNullOrEmpty(amb.SpecialKey) ? amb.SpecialKey : "-"));
                    metaWrap.Children.Add(CreateMetaPill("DBAlias", !string.IsNullOrEmpty(amb.DBAlias) ? amb.DBAlias : "-"));
                    metaWrap.Children.Add(CreateMetaPill("DBPort", !string.IsNullOrEmpty(amb.DBPort) ? amb.DBPort : "-"));
                    if (!string.IsNullOrEmpty(amb.BinaryVersion))
                    {
                        metaWrap.Children.Add(CreateMetaPill("Binário", amb.BinaryVersion));
                    }
                    if (!string.IsNullOrEmpty(amb.RpoSummary))
                    {
                        metaWrap.Children.Add(CreateMetaPill("RPO", amb.RpoSummary));
                    }

                    Grid.SetColumn(metaWrap, 0);
                    metaContainer.Children.Add(metaWrap);
                    infoColumn.Children.Add(metaContainer);
        
                    StackPanel metricsStack = new StackPanel();
                    metricsStack.Orientation = Orientation.Horizontal;
                    metricsStack.Margin = new Thickness(0, 6, 0, 0);
        
                    Border cpuBadge = new Border();
                    cpuBadge.Background = UiTheme.BrushFromHex("#0F172A");
                    cpuBadge.BorderBrush = UiTheme.BorderSubtle;
                    cpuBadge.BorderThickness = new Thickness(1);
                    cpuBadge.CornerRadius = new CornerRadius(5);
                    cpuBadge.Padding = new Thickness(6, 2, 6, 2);
                    cpuBadge.Margin = new Thickness(0, 0, 6, 0);
        
                    TextBlock cpuTxt = new TextBlock();
                    cpuTxt.Text = amb.State == EnvRunState.Active ? string.Format("CPU: {0:0.0}%", amb.CpuPercent) : "CPU: -";
                    cpuTxt.FontSize = 10;
                    cpuTxt.FontWeight = FontWeights.SemiBold;
                    cpuTxt.Foreground = amb.State == EnvRunState.Active ? UiTheme.AccentLightBlue : UiTheme.TextMuted;
                    cpuBadge.Child = cpuTxt;
                    amb.CpuUsageText = cpuTxt;
                    metricsStack.Children.Add(cpuBadge);
        
                    Border ramBadge = new Border();
                    ramBadge.Background = UiTheme.BrushFromHex("#0F172A");
                    ramBadge.BorderBrush = UiTheme.BorderSubtle;
                    ramBadge.BorderThickness = new Thickness(1);
                    ramBadge.CornerRadius = new CornerRadius(5);
                    ramBadge.Padding = new Thickness(6, 2, 6, 2);
        
                    TextBlock ramTxt = new TextBlock();
                    ramTxt.Text = amb.State == EnvRunState.Active ? string.Format("RAM: {0} MB", amb.RamMb) : "RAM: -";
                    ramTxt.FontSize = 10;
                    ramTxt.FontWeight = FontWeights.SemiBold;
                    ramTxt.Foreground = amb.State == EnvRunState.Active ? UiTheme.AccentGreen : UiTheme.TextMuted;
                    ramBadge.Child = ramTxt;
                    amb.RamUsageText = ramTxt;
                    metricsStack.Children.Add(ramBadge);

                    Border teBadge = new Border();
                    teBadge.Background = UiTheme.BrushFromHex("#7F1D1D");
                    teBadge.BorderBrush = UiTheme.AccentRed;
                    teBadge.BorderThickness = new Thickness(1);
                    teBadge.CornerRadius = new CornerRadius(5);
                    teBadge.Padding = new Thickness(7, 2, 7, 2);
                    teBadge.Margin = new Thickness(6, 0, 0, 0);
                    teBadge.Cursor = Cursors.Hand;
                    teBadge.ToolTip = "THREAD ERROR detectado no console.log! Clique para abrir os logs filtrados.";
                    teBadge.Visibility = amb.ThreadErrorCount > 0 ? Visibility.Visible : Visibility.Collapsed;

                    TextBlock teTxt = new TextBlock();
                    teTxt.Text = string.Format("⚠ THREAD ERROR ({0})", amb.ThreadErrorCount);
                    teTxt.FontSize = 10;
                    teTxt.FontWeight = FontWeights.Bold;
                    teTxt.Foreground = Brushes.White;
                    teBadge.Child = teTxt;
                    teBadge.MouseLeftButtonUp += delegate
                    {
                        amb.ThreadErrorCount = 0;
                        teBadge.Visibility = Visibility.Collapsed;
                        AbrirTelaCompletaLogs(amb.NomeIni, amb.AppDir, amb.Pid, "appserver", "THREAD ERROR");
                    };
                    amb.ThreadErrorBadge = teBadge;
                    amb.ThreadErrorText = teTxt;
                    metricsStack.Children.Add(teBadge);
        
                    amb.MetricsPanel = metricsStack;
                    infoColumn.Children.Add(metricsStack);
        
                    Grid.SetRow(infoColumn, 0);
                    Grid.SetColumn(infoColumn, 1);
                    cardGrid.Children.Add(infoColumn);
        
                    
                    Button btnStart = UiTheme.CreateActionButton(
                        UiTheme.CreateTerminalPlayIcon(Brushes.White, 13),
                        "#059669",
                        "#10B981");
                    btnStart.Width = 34;
                    btnStart.Height = 26;
                    btnStart.HorizontalAlignment = HorizontalAlignment.Right;
                    btnStart.Padding = new Thickness(0);
                    btnStart.Margin = new Thickness(0, 2, 4, 2);
                    btnStart.ToolTip = "Iniciar como Console (appserver.exe -console)";
                    btnStart.Click += delegate { IniciarAmbienteComModoAsync(amb, false, null); };
                    amb.BtnStart = btnStart;

                    Button btnStartService = UiTheme.CreateActionButton(
                        UiTheme.CreateWindowsServiceStartIcon(Brushes.White, 13),
                        "#0284C7",
                        "#0EA5E9");
                    btnStartService.Width = 34;
                    btnStartService.Height = 26;
                    btnStartService.HorizontalAlignment = HorizontalAlignment.Right;
                    btnStartService.Padding = new Thickness(0);
                    btnStartService.Margin = new Thickness(0, 2, 0, 2);
                    btnStartService.ToolTip = "Iniciar como Serviço Windows (configura [SERVICE] e -install se necessário)";
                    btnStartService.Click += delegate { IniciarAmbienteComModoAsync(amb, true, null); };
                    amb.BtnStartService = btnStartService;
        
                    Button btnRestart = UiTheme.CreateActionButton(
                        UiTheme.CreateRestartIcon(Brushes.White, 13),
                        "#D97706",
                        "#F59E0B");
                    btnRestart.Width = 34;
                    btnRestart.Height = 26;
                    btnRestart.HorizontalAlignment = HorizontalAlignment.Right;
                    btnRestart.Padding = new Thickness(0);
                    btnRestart.Margin = new Thickness(0, 2, 4, 2);
                    btnRestart.ToolTip = "Reiniciar";
                    btnRestart.Click += delegate { ReiniciarAmbienteAsync(amb); };
                    amb.BtnRestart = btnRestart;
        
                    Button btnStop = UiTheme.CreateActionButton(
                        UiTheme.CreateStopXIcon(Brushes.White, 13),
                        "#DC2626",
                        "#EF4444");
                    btnStop.Width = 34;
                    btnStop.Height = 26;
                    btnStop.HorizontalAlignment = HorizontalAlignment.Right;
                    btnStop.Padding = new Thickness(0);
                    btnStop.Margin = new Thickness(0, 2, 0, 2);
                    btnStop.ToolTip = "Parar";
                    btnStop.Click += delegate { EncerrarAmbienteAsync(amb); };
                    amb.BtnStop = btnStop;
        
                    
                    StackPanel accessButtonsStack = new StackPanel();
                    accessButtonsStack.Orientation = Orientation.Vertical;
                    accessButtonsStack.VerticalAlignment = VerticalAlignment.Top;
                    accessButtonsStack.Margin = new Thickness(0, 0, 10, 0);
        
                    
                    if (!_hiddenCardButtons.Contains("webapp"))
                    {
                        Button btnWeb = UiTheme.CreateWebLinkButton("Protheus (webapp)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnWeb.ToolTip = !string.IsNullOrEmpty(amb.WebAppPort)
                            ? string.Format("Abrir http://localhost:{0}", amb.WebAppPort)
                            : "Porta WEBAPP não configurada no appserver.ini";
                        if (string.IsNullOrEmpty(amb.WebAppPort))
                            btnWeb.Opacity = 0.50;
                        btnWeb.Click += delegate { AbrirNavegador(amb); };
                        amb.BtnWeb = btnWeb;
                        accessButtonsStack.Children.Add(btnWeb);
                    }
                    else
                    {
                        amb.BtnWeb = null;
                    }

                    if (!_hiddenCardButtons.Contains("tcp"))
                    {
                        Button btnTcp = UiTheme.CreateWebLinkButton("Protheus (tcp)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnTcp.ToolTip = !string.IsNullOrEmpty(amb.TcpPort)
                            ? string.Format("Abrir http://localhost:{0}/webapp", amb.TcpPort)
                            : "Porta TCP não configurada no appserver.ini";
                        if (string.IsNullOrEmpty(amb.TcpPort))
                            btnTcp.Opacity = 0.50;
                        btnTcp.Click += delegate { AbrirTcpNavegador(amb); };
                        amb.BtnTcp = btnTcp;
                        accessButtonsStack.Children.Add(btnTcp);
                    }
                    else
                    {
                        amb.BtnTcp = null;
                    }
        
                    
                    if (!string.IsNullOrEmpty(amb.RestPort) && !_hiddenCardButtons.Contains("rest"))
                    {
                        Button btnRest = UiTheme.CreateWebLinkButton("REST", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnRest.ToolTip = string.Format("Abrir http://localhost:{0}/rest", amb.RestPort);
                        btnRest.Click += delegate { AbrirRestNavegador(amb); };
                        amb.BtnRest = btnRest;
                        accessButtonsStack.Children.Add(btnRest);
                    }
                    else
                    {
                        amb.BtnRest = null;
                    }
        
                    
                    bool hasCustomWs = _customLinks.Any(l => string.Equals(l.Label, "WebServices", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(amb.WebServicesPort) && !hasCustomWs && !_hiddenCardButtons.Contains("ws"))
                    {
                        Button btnWs = UiTheme.CreateWebLinkButton("WebServices", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnWs.ToolTip = string.Format("Abrir http://localhost:{0}/ws", amb.WebServicesPort);
                        btnWs.Click += delegate { AbrirWebServicesNavegador(amb); };
                        amb.BtnWebServices = btnWs;
                        accessButtonsStack.Children.Add(btnWs);
                    }
                    else
                    {
                        amb.BtnWebServices = null;
                    }
        
                    
                    amb.CustomButtons.Clear();
                    foreach (CustomLinkButton linkDef in _customLinks)
                    {
                        CustomLinkButton capturedDef = linkDef;
                        string resolvedUrl = ResolverFormulaLink(amb, capturedDef.Formula);
                        if (string.IsNullOrEmpty(resolvedUrl))
                            continue;
        
                        Button btnCustom = UiTheme.CreateWebLinkButton(capturedDef.Label, UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnCustom.ToolTip = string.Format("Abrir {0}", resolvedUrl);
                        btnCustom.Click += delegate { AbrirLinkCustomizado(amb, capturedDef); };
                        amb.CustomButtons.Add(btnCustom);
                        accessButtonsStack.Children.Add(btnCustom);
                    }
        
                    if (!_hiddenCardButtons.Contains("vscode"))
                    {
                        StackPanel vsBtnContent = new StackPanel();
                        vsBtnContent.Orientation = Orientation.Horizontal;
                        vsBtnContent.VerticalAlignment = VerticalAlignment.Center;
                        vsBtnContent.HorizontalAlignment = HorizontalAlignment.Left;
                        UIElement vsIcon = UiTheme.CreateVsCodeRibbonIcon(13);
                        FrameworkElement vsIconFe = vsIcon as FrameworkElement;
                        if (vsIconFe != null) vsIconFe.Margin = new Thickness(0, 0, 6, 0);
                        vsBtnContent.Children.Add(vsIcon);
                        TextBlock vsTxt = new TextBlock();
                        vsTxt.Text = "Atualizar fontes";
                        vsTxt.Foreground = Brushes.White;
                        vsTxt.FontSize = 11;
                        vsTxt.FontWeight = FontWeights.SemiBold;
                        vsTxt.VerticalAlignment = VerticalAlignment.Center;
                        vsBtnContent.Children.Add(vsTxt);

                        Button btnAtualizarFontes = UiTheme.CreateActionButton(vsBtnContent, "#1E3A5F", "#007ACC");
                        btnAtualizarFontes.Width = UiTheme.WebButtonWidth;
                        btnAtualizarFontes.Height = 26;
                        btnAtualizarFontes.Padding = new Thickness(8, 0, 8, 0);
                        btnAtualizarFontes.Margin = new Thickness(0, 2, 0, 2);
                        btnAtualizarFontes.HorizontalContentAlignment = HorizontalAlignment.Left;
                        btnAtualizarFontes.ToolTip = "Sincroniza este ambiente no servers.json do TDS-VSCode (lastConnectedServer) e abre o VS Code";
                        btnAtualizarFontes.Click += delegate { AtualizarFontesVsCode(amb); };
                        accessButtonsStack.Children.Add(btnAtualizarFontes);
                    }

                    Grid.SetRow(accessButtonsStack, 0);
                    Grid.SetColumn(accessButtonsStack, 2);
                    cardGrid.Children.Add(accessButtonsStack);
        
                    
                    StackPanel powerDotsStack = new StackPanel();
                    powerDotsStack.Orientation = Orientation.Vertical;
                    powerDotsStack.VerticalAlignment = VerticalAlignment.Top;
                    powerDotsStack.HorizontalAlignment = HorizontalAlignment.Right;
        
                    Button btnDots = UiTheme.CreateFramelessIconButton(
                        UiTheme.CreateThreeDotsIcon(UiTheme.TextSecondary, 16),
                        "Mais opções");
                    btnDots.HorizontalAlignment = HorizontalAlignment.Right;
                    btnDots.Margin = new Thickness(0, 0, 0, 6);
        
                    ContextMenu menuDots = UiTheme.CreateDarkContextMenu();

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_comentario", "Comentário", UiTheme.CreateCommentBubbleIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        EditarNotaCard(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_substituir_d1", "Substituir D-1", UiTheme.CreateD1ReplaceIcon(UiTheme.AccentLightBlue, 14), delegate
                    {
                        PerguntarBaixarOuInformarD1(amb, true);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_substituir_rpo", "Substituir RPO", UiTheme.CreateExchangeIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirModalSubstituirRpo(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_atualizar_dicionario", "Atualizar dicionário", UiTheme.CreateDictionaryBookIcon(UiTheme.AccentLightBlue, 14), delegate
                    {
                        AtualizarDicionarioExpedicaoContinua(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_atualizar_webapp", "Atualizar WebApp", UiTheme.CreateGlobeIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AtualizarWebAppDll(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_atualizar_dbapi", "Atualizar DBApi", UiTheme.CreateDbApiIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AtualizarDbApiAppServer(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_fontes_d1", "Ver Fontes do D-1 (CSV)", UiTheme.CreateSourcesListIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirTelaFontesD1(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_trocar_binario", "Trocar / Atualizar Binário", UiTheme.CreateBinaryChipIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        TrocarAtualizarBinario(amb);
                    }));

                    menuDots.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });

                    menuDots.Items.Add(CriarMenuItemCardComNew(
                        "card_pin",
                        EhAmbienteFavorito(amb) ? "Desafixar do topo" : "Fixar no topo",
                        UiTheme.CreatePinIcon(EhAmbienteFavorito(amb) ? UiTheme.AccentAmber : UiTheme.TextSecondary, 14),
                        delegate { AlternarFavoritoAmbiente(amb); }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_tags", "Tags do ambiente", UiTheme.CreateTagIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirModalEditarTags(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_vscode_server", "Adicionar servidor ao VSCode", UiTheme.CreateVsCodeServerIcon(UiTheme.AccentLightBlue, 14), delegate
                    {
                        AdicionarServidorAoVsCode(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_vscode_debug", "Configurar debug VSCode", UiTheme.CreateVsCodeDebugIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        ConfigurarDebugVsCode(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_comparar_ambiente", "Comparar ambiente", UiTheme.CreateDiffIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirModalDiffIni(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_clonar_appserver", "Clonar appserver", UiTheme.CreateCloneIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirWizardClonarAmbiente(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_ocultar", isHidden ? "Desocultar ambiente" : "Ocultar ambiente", isHidden ? UiTheme.CreateEyeIcon(UiTheme.AccentAmber, 14) : UiTheme.CreateEyeOffIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        if (_hiddenDirs.Contains(amb.AppDir))
                            _hiddenDirs.Remove(amb.AppDir);
                        else
                            _hiddenDirs.Add(amb.AppDir);

                        SalvarOcultosAppData();
                        RecalcularAlertas();
                        RenderizarCards();
                    }));

                    menuDots.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_kill_cascade", "Forçar parada de serviços", UiTheme.CreateStopXIcon(UiTheme.AccentRed, 14), delegate
                    {
                        MatarTodosServicosEmCascata(amb);
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_logs", "Logs e Monitoramento", UiTheme.CreateHistoryIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirTelaCompletaLogs(amb.NomeIni, amb.AppDir, amb.Pid, "appserver");
                    }));

                    menuDots.Items.Add(CriarMenuItemCardComNew("card_explorer", "Abrir no Explorer", UiTheme.CreateOpenExplorerIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        AbrirNoExplorer(amb.AppDir);
                    }));

                    btnDots.ContextMenu = menuDots;
                    btnDots.Click += delegate
                    {
                        menuDots.PlacementTarget = btnDots;
                        menuDots.Placement = PlacementMode.Bottom;
                        menuDots.IsOpen = true;
                    };
        
                    StackPanel startRow = new StackPanel();
                    startRow.Orientation = Orientation.Horizontal;
                    startRow.HorizontalAlignment = HorizontalAlignment.Right;
                    startRow.Children.Add(btnStart);
                    startRow.Children.Add(btnStartService);

                    StackPanel ctrlRow = new StackPanel();
                    ctrlRow.Orientation = Orientation.Horizontal;
                    ctrlRow.HorizontalAlignment = HorizontalAlignment.Right;
                    ctrlRow.Children.Add(btnRestart);
                    ctrlRow.Children.Add(btnStop);

                    powerDotsStack.Children.Add(btnDots);
                    powerDotsStack.Children.Add(startRow);
                    powerDotsStack.Children.Add(ctrlRow);
        
                    Grid.SetRow(powerDotsStack, 0);
                    Grid.SetColumn(powerDotsStack, 3);
                    cardGrid.Children.Add(powerDotsStack);
        
                    
                    string noteText;
                    if (_envsNeedingRestart.Contains(amb.AppDir))
                    {
                        Border restartBanner = new Border();
                        restartBanner.Background = UiTheme.IsDark ? UiTheme.BrushFromHex("#450A0A") : UiTheme.BrushFromHex("#FEE2E2");
                        restartBanner.BorderBrush = UiTheme.AccentRed;
                        restartBanner.BorderThickness = new Thickness(1);
                        restartBanner.CornerRadius = new CornerRadius(7);
                        restartBanner.Padding = new Thickness(10, 6, 10, 6);
                        restartBanner.Margin = new Thickness(0, 10, 0, 0);
                        restartBanner.Cursor = Cursors.Hand;
                        restartBanner.ToolTip = amb.State == EnvRunState.Active
                            ? "Clique para reiniciar o serviço agora"
                            : "Clique para dispensar o aviso";
                        restartBanner.MouseLeftButtonUp += delegate
                        {
                            if (amb.State == EnvRunState.Active)
                                ReiniciarAmbienteAsync(amb);
                            else
                            {
                                _envsNeedingRestart.Remove(amb.AppDir);
                                RenderizarCards();
                            }
                        };

                        TextBlock restartLbl = new TextBlock();
                        restartLbl.Text = "⚠ É necessário reiniciar o serviço.";
                        restartLbl.Foreground = UiTheme.IsDark ? UiTheme.BrushFromHex("#FCA5A5") : UiTheme.BrushFromHex("#B91C1C");
                        restartLbl.FontSize = 12;
                        restartLbl.FontWeight = FontWeights.SemiBold;
                        restartLbl.TextWrapping = TextWrapping.Wrap;
                        restartBanner.Child = restartLbl;

                        Grid.SetRow(restartBanner, 1);
                        Grid.SetColumnSpan(restartBanner, 5);
                        cardGrid.Children.Add(restartBanner);
                    }
                    else if (_cardNotes.TryGetValue(amb.AppDir, out noteText) && !string.IsNullOrWhiteSpace(noteText))
                    {
                        Border noteBanner = new Border();
                        noteBanner.Background = UiTheme.NoteBannerBg;
                        noteBanner.BorderBrush = UiTheme.BorderSubtle;
                        noteBanner.BorderThickness = new Thickness(1);
                        noteBanner.CornerRadius = new CornerRadius(7);
                        noteBanner.Padding = new Thickness(10, 6, 10, 6);
                        noteBanner.Margin = new Thickness(0, 10, 0, 0);
                        noteBanner.Cursor = Cursors.Hand;
                        noteBanner.ToolTip = "Clique para editar a anotação";
                        noteBanner.MouseLeftButtonUp += delegate { EditarNotaCard(amb); };
        
                        TextBlock noteLbl = new TextBlock();
                        noteLbl.Text = "📝 " + noteText;
                        noteLbl.Foreground = UiTheme.NoteTextFg;
                        noteLbl.FontSize = 12;
                        noteLbl.TextWrapping = TextWrapping.Wrap;
                        noteBanner.Child = noteLbl;
        
                        Grid.SetRow(noteBanner, 1);
                        Grid.SetColumnSpan(noteBanner, 5);
                        cardGrid.Children.Add(noteBanner);
                    }
        
                    card.Child = cardGrid;
                    AtualizarVisualCard(amb);
                    return card;
                }

        private void EditarNotaCard(AmbienteInfo amb)
                {
                    string atual = "";
                    _cardNotes.TryGetValue(amb.AppDir, out atual);
        
                    Window dlg = new Window();
                    dlg.Title = "Anotação — " + amb.NomeIni;
                    dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
                    dlg.Owner = this;
                    dlg.Width = 440;
                    dlg.SizeToContent = SizeToContent.Height;
                    dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dlg.WindowStyle = WindowStyle.None;
                    dlg.ResizeMode = ResizeMode.NoResize;
                    dlg.Background = UiTheme.BgHeader;
                    dlg.FontFamily = new FontFamily("Segoe UI");
                    UiTheme.ApplyWindowChromeState(dlg, false);
        
                    Border outer = new Border();
                    outer.Background = UiTheme.BgHeader;
                    outer.BorderBrush = UiTheme.BorderSubtle;
                    outer.BorderThickness = new Thickness(1);
                    outer.CornerRadius = new CornerRadius(12);
                    outer.Padding = new Thickness(20, 16, 20, 18);
                    outer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                    {
                        if (e.ClickCount == 1)
                        {
                            try { dlg.DragMove(); } catch { }
                        }
                    };
        
                    StackPanel stack = new StackPanel();
        
                    DockPanel topRow = new DockPanel();
                    topRow.Margin = new Thickness(0, 0, 0, 10);
                    StackPanel winBtns = UiTheme.CreateStandardWindowControlButtons(dlg);
                    DockPanel.SetDock(winBtns, Dock.Right);
                    topRow.Children.Add(winBtns);
        
                    TextBlock lblTitle = new TextBlock();
                    lblTitle.Text = "Anotação para " + amb.NomeIni;
                    lblTitle.Foreground = UiTheme.TextPrimary;
                    lblTitle.FontSize = 14;
                    lblTitle.FontWeight = FontWeights.Bold;
                    lblTitle.VerticalAlignment = VerticalAlignment.Center;
                    topRow.Children.Add(lblTitle);
                    stack.Children.Add(topRow);
        
                    TextBox txtNote = new TextBox();
                    txtNote.Text = atual ?? "";
                    txtNote.MaxLength = 100;
                    txtNote.AcceptsReturn = true;
                    txtNote.TextWrapping = TextWrapping.Wrap;
                    txtNote.Height = 84;
                    txtNote.Foreground = UiTheme.TextPrimary;
                    txtNote.Background = UiTheme.BgInput;
                    txtNote.CaretBrush = UiTheme.TextPrimary;
                    txtNote.BorderBrush = UiTheme.BorderSubtle;
                    txtNote.BorderThickness = new Thickness(1);
                    txtNote.Padding = new Thickness(8, 6, 8, 6);
                    txtNote.FontSize = 12;
                    txtNote.Margin = new Thickness(0, 0, 0, 8);
                    stack.Children.Add(txtNote);
        
                    DockPanel footerRow = new DockPanel();
                    footerRow.Margin = new Thickness(0, 0, 0, 6);
        
                    TextBlock lblCount = new TextBlock();
                    lblCount.Text = string.Format("{0}/100 caracteres", (txtNote.Text ?? "").Length);
                    lblCount.Foreground = UiTheme.TextMuted;
                    lblCount.FontSize = 11;
                    lblCount.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(lblCount, Dock.Left);
                    footerRow.Children.Add(lblCount);
        
                    txtNote.TextChanged += delegate
                    {
                        lblCount.Text = string.Format("{0}/100 caracteres", (txtNote.Text ?? "").Length);
                    };
        
                    StackPanel btnsRow = new StackPanel();
                    btnsRow.Orientation = Orientation.Horizontal;
                    btnsRow.HorizontalAlignment = HorizontalAlignment.Right;
                    DockPanel.SetDock(btnsRow, Dock.Right);
        
                    Button btnClear = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, "#DC2626");
                    btnClear.Margin = new Thickness(0, 0, 8, 0);
                    btnClear.Click += delegate
                    {
                        _cardNotes.Remove(amb.AppDir);
                        SalvarNotasAppData();
                        dlg.Close();
                        RenderizarCards();
                    };
        
                    Button btnSave = UiTheme.CreateActionButton("Salvar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnSave.Click += delegate
                    {
                        string val = (txtNote.Text ?? "").Trim();
                        if (string.IsNullOrEmpty(val))
                            _cardNotes.Remove(amb.AppDir);
                        else
                            _cardNotes[amb.AppDir] = val;
        
                        SalvarNotasAppData();
                        dlg.Close();
                        RenderizarCards();
                    };
        
                    btnsRow.Children.Add(btnClear);
                    btnsRow.Children.Add(btnSave);
                    footerRow.Children.Add(btnsRow);
                    stack.Children.Add(footerRow);
        
                    outer.Child = stack;
                    dlg.Content = outer;
                    dlg.ShowDialog();
                }

        private void AtualizarVisualCard(AmbienteInfo amb)
                {
                    if (amb.CardBorder == null) return;
        
                    if (amb.ModeTagText != null)
                    {
                        string modoBase = amb.IsServiceRegistered
                            ? string.Format("Serviço ({0})", amb.ServiceName)
                            : "Console";
        
                        if (amb.State == EnvRunState.Active && amb.Pid > 0)
                        {
                            string execMode = amb.RunningAsService ? "Serviço" : "Console";
                            amb.ModeTagText.Text = string.Format("{0}  •  PID {1}", execMode, amb.Pid);
                        }
                        else
                        {
                            amb.ModeTagText.Text = modoBase;
                        }
                    }
        
                    if (amb.UserTagBorder != null && amb.UserTagText != null)
                    {
                        if (amb.State == EnvRunState.Active && (amb.Pid > 0 || !string.IsNullOrEmpty(amb.ProcessUser)))
                        {
                            string displayUser = amb.ProcessUser;
                            if (string.IsNullOrWhiteSpace(displayUser) ||
                                string.Equals(displayUser, "N/A", StringComparison.OrdinalIgnoreCase) ||
                                (displayUser != null && displayUser.IndexOf("SYSTEM", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                displayUser = "system";
                            }

                            string userInfo = "";
                            if (_showProcessUser && !string.IsNullOrEmpty(displayUser))
                                userInfo = "👤 " + displayUser;
                            else if (amb.Pid > 0)
                                userInfo = "PID " + amb.Pid;
        
                            amb.UserTagText.Text = userInfo;
        
                            string fullInfo = "";
                            if (!string.IsNullOrEmpty(displayUser))
                                fullInfo += "Usuário: " + displayUser + "\n";
                            if (amb.Pid > 0)
                                fullInfo += "PID: " + amb.Pid + "\n";
                            fullInfo += "Modo: " + (amb.RunningAsService ? "Serviço Windows" : "Processo Console");
                            amb.UserTagBorder.ToolTip = fullInfo.Trim();
        
                            amb.UserTagBorder.Visibility = string.IsNullOrEmpty(userInfo) ? Visibility.Collapsed : Visibility.Visible;
                        }
                        else
                        {
                            amb.UserTagBorder.Visibility = Visibility.Collapsed;
                        }
                    }
        
                    if (amb.State == EnvRunState.Active)
                    {
                        amb.CardBorder.Background = amb.RunningAsService ? UiTheme.BgCardServiceActive : UiTheme.BgCardConsoleActive;
                        amb.CardBorder.BorderBrush = amb.RunningAsService ? UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex) : UiTheme.AccentGreen;
                        amb.StatusBadge.Background = UiTheme.BrushFromHex("#064E3B");
                        amb.StatusBadge.BorderBrush = UiTheme.AccentGreen;
                        amb.StatusDot.Background = UiTheme.AccentGreen;
                        amb.StatusText.Text = "RUNNING";
                        amb.StatusText.Foreground = UiTheme.AccentGreen;
        
                        amb.BtnStart.Visibility = Visibility.Visible;
                        if (amb.BtnStartService != null) amb.BtnStartService.Visibility = Visibility.Visible;
                        amb.BtnRestart.Visibility = Visibility.Visible;
                        amb.BtnStop.Visibility = Visibility.Visible;

                        // Apenas um modo por vez: desabilita o modo atual e permite alternar para o oposto
                        if (amb.RunningAsService)
                        {
                            amb.BtnStart.IsEnabled = true;
                            amb.BtnStart.Opacity = 1.0;
                            amb.BtnStart.ToolTip = "Alternar para Console (para o Serviço e inicia appserver.exe -console)";
                            if (amb.BtnStartService != null)
                            {
                                amb.BtnStartService.IsEnabled = false;
                                amb.BtnStartService.Opacity = 0.30;
                                amb.BtnStartService.ToolTip = "Já está em execução como Serviço Windows";
                            }
                        }
                        else
                        {
                            amb.BtnStart.IsEnabled = false;
                            amb.BtnStart.Opacity = 0.30;
                            amb.BtnStart.ToolTip = "Já está em execução como Console";
                            if (amb.BtnStartService != null)
                            {
                                amb.BtnStartService.IsEnabled = true;
                                amb.BtnStartService.Opacity = 1.0;
                                amb.BtnStartService.ToolTip = "Alternar para Serviço Windows (encerra o Console e inicia o Serviço)";
                            }
                        }

                        amb.BtnRestart.IsEnabled = true;
                        amb.BtnRestart.Opacity = 1.0;
                        amb.BtnStop.IsEnabled = true;
                        amb.BtnStop.Opacity = 1.0;
                    }
                    else if (amb.State == EnvRunState.Initializing)
                    {
                        amb.CardBorder.Background = UiTheme.BgCard;
                        amb.CardBorder.BorderBrush = UiTheme.AccentAmber;
                        amb.StatusBadge.Background = UiTheme.BrushFromHex("#451A03");
                        amb.StatusBadge.BorderBrush = UiTheme.AccentAmber;
                        amb.StatusDot.Background = UiTheme.AccentAmber;
                        amb.StatusText.Text = "STARTING";
                        amb.StatusText.Foreground = UiTheme.AccentAmber;
        
                        amb.BtnStart.Visibility = Visibility.Visible;
                        if (amb.BtnStartService != null) amb.BtnStartService.Visibility = Visibility.Visible;
                        amb.BtnRestart.Visibility = Visibility.Visible;
                        amb.BtnStop.Visibility = Visibility.Visible;
                        amb.BtnStart.IsEnabled = false;
                        amb.BtnStart.Opacity = 0.30;
                        if (amb.BtnStartService != null)
                        {
                            amb.BtnStartService.IsEnabled = false;
                            amb.BtnStartService.Opacity = 0.30;
                        }
                        amb.BtnRestart.IsEnabled = false;
                        amb.BtnRestart.Opacity = 0.30;
                        amb.BtnStop.IsEnabled = false;
                        amb.BtnStop.Opacity = 0.30;
                    }
                    else if (amb.State == EnvRunState.Stopping)
                    {
                        amb.CardBorder.Background = UiTheme.BgCard;
                        amb.CardBorder.BorderBrush = UiTheme.AccentAmber;
                        amb.StatusBadge.Background = UiTheme.BrushFromHex("#451A03");
                        amb.StatusBadge.BorderBrush = UiTheme.AccentAmber;
                        amb.StatusDot.Background = UiTheme.AccentAmber;
                        amb.StatusText.Text = "STOPPING";
                        amb.StatusText.Foreground = UiTheme.AccentAmber;
        
                        amb.BtnStart.Visibility = Visibility.Visible;
                        if (amb.BtnStartService != null) amb.BtnStartService.Visibility = Visibility.Visible;
                        amb.BtnRestart.Visibility = Visibility.Visible;
                        amb.BtnStop.Visibility = Visibility.Visible;
                        amb.BtnStart.IsEnabled = false;
                        amb.BtnStart.Opacity = 0.30;
                        if (amb.BtnStartService != null)
                        {
                            amb.BtnStartService.IsEnabled = false;
                            amb.BtnStartService.Opacity = 0.30;
                        }
                        amb.BtnRestart.IsEnabled = false;
                        amb.BtnRestart.Opacity = 0.30;
                        amb.BtnStop.IsEnabled = false;
                        amb.BtnStop.Opacity = 0.30;
                    }
                    else
                    {
                        amb.CardBorder.Background = UiTheme.BgCard;
                        amb.CardBorder.BorderBrush = UiTheme.BorderSubtle;
                        amb.StatusBadge.Background = UiTheme.TagBg;
                        amb.StatusBadge.BorderBrush = UiTheme.BorderSubtle;
                        amb.StatusDot.Background = UiTheme.TextMuted;
                        amb.StatusText.Text = "STOPPED";
                        amb.StatusText.Foreground = UiTheme.TextSecondary;
        
                        amb.BtnStart.Visibility = Visibility.Visible;
                        if (amb.BtnStartService != null) amb.BtnStartService.Visibility = Visibility.Visible;
                        amb.BtnRestart.Visibility = Visibility.Visible;
                        amb.BtnStop.Visibility = Visibility.Visible;
                        amb.BtnStart.IsEnabled = true;
                        amb.BtnStart.Opacity = 1.0;
                        amb.BtnStart.ToolTip = "Iniciar como Console (appserver.exe -console)";
                        if (amb.BtnStartService != null)
                        {
                            amb.BtnStartService.IsEnabled = true;
                            amb.BtnStartService.Opacity = 1.0;
                            amb.BtnStartService.ToolTip = "Iniciar como Serviço Windows (configura [SERVICE] e -install se necessário)";
                        }
                        amb.BtnRestart.IsEnabled = false;
                        amb.BtnRestart.Opacity = 0.30;
                        amb.BtnStop.IsEnabled = false;
                        amb.BtnStop.Opacity = 0.30;
                    }
        
                    if (amb.CpuUsageText != null)
                    {
                        amb.CpuUsageText.Text = amb.State == EnvRunState.Active ? string.Format("CPU: {0:0.0}%", amb.CpuPercent) : "CPU: -";
                        amb.CpuUsageText.Foreground = amb.State == EnvRunState.Active ? UiTheme.AccentLightBlue : UiTheme.TextMuted;
                    }
                    if (amb.RamUsageText != null)
                    {
                        amb.RamUsageText.Text = amb.State == EnvRunState.Active ? string.Format("RAM: {0} MB", amb.RamMb) : "RAM: -";
                        amb.RamUsageText.Foreground = amb.State == EnvRunState.Active ? UiTheme.AccentGreen : UiTheme.TextMuted;
                    }
                    if (amb.ThreadErrorBadge != null && amb.ThreadErrorText != null)
                    {
                        amb.ThreadErrorBadge.Visibility = amb.ThreadErrorCount > 0 ? Visibility.Visible : Visibility.Collapsed;
                        if (amb.ThreadErrorCount > 0)
                            amb.ThreadErrorText.Text = string.Format("⚠ LOG ALERT ({0})", amb.ThreadErrorCount);
                    }
                    if (amb.BtnRpoCustom != null)
                    {
                        UiTheme.ApplyRpoButtonStyle(amb.BtnRpoCustom, amb.IsRpoCustomActive);
                        amb.BtnRpoCustom.Content = UiTheme.CreateCubeIcon(
                            amb.IsRpoCustomActive ? Brushes.White : UiTheme.BrushFromHex("#94A3B8"), 13);
                        amb.BtnRpoCustom.ToolTip = string.Format("RPOCustom ({0}) - {1}",
                            string.IsNullOrEmpty(amb.RpoCustomSizeText) ? "-" : amb.RpoCustomSizeText,
                            amb.IsRpoCustomActive ? "Ativo (Clique para desativar)" : "Inativo (Clique para reativar)");
                    }
                }

        private string CalcularChaveOrdemCards()
                {
                    if (_ambientes == null || _ambientes.Count == 0) return "";
                    StringBuilder sb = new StringBuilder();
                    foreach (AmbienteInfo amb in _ambientes)
                    {
                        sb.Append(amb.AppDir ?? "");
                        sb.Append(':');
                        sb.Append(EhAmbienteFavorito(amb) ? 'P' : '_');
                        sb.Append(amb.State == EnvRunState.Active ? '1' : '0');
                        sb.Append('|');
                    }
                    return sb.ToString();
                }

        private void AtualizarResumoEVisualCards()
                {
                    if (_isInitialScanCompleted && _cardsContainer != null)
                    {
                        string currentOrderKey = CalcularChaveOrdemCards();
                        if (!string.Equals(currentOrderKey, _lastRenderedOrderKey, StringComparison.Ordinal))
                        {
                            RenderizarCards();
                            return;
                        }
                    }

                    int totalVisiveis = 0;
                    int ativosCount = 0;

                    foreach (AmbienteInfo amb in _ambientes)
                    {
                        if (_ignoreOldFolders && !string.IsNullOrEmpty(amb.AppDir) &&
                            amb.AppDir.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;
                        AtualizarVisualCard(amb);
                        if (!_hiddenDirs.Contains(amb.AppDir))
                        {
                            totalVisiveis++;
                            if (amb.State == EnvRunState.Active)
                                ativosCount++;
                        }
                    }

                    if (_statsLabel != null)
                    {
                        string ativoTxt = (ativosCount == 1) ? "ativo" : "ativos";
                        string ocultoTxt = (_hiddenDirs.Count == 1) ? "oculto" : "ocultos";
                        _statsLabel.Text = _hiddenDirs.Count > 0
                            ? string.Format("{0} de {1} {2} ({3} {4})", ativosCount, totalVisiveis, ativoTxt, _hiddenDirs.Count, ocultoTxt)
                            : string.Format("{0} de {1} {2}", ativosCount, totalVisiveis, ativoTxt);
                    }
                    SincronizarContadoresAbasEmCache();
                }

        private void PerguntarBaixarOuInformarD1(AmbienteInfo amb, bool atualizarBase = true)
                {
                    if (amb == null) return;

                    string lastDownloadedPath = null;

                    while (true)
                    {
                        bool isD1Active = ObterD1Ativos().Contains(amb.AppDir);
                        string d1Dir = ObterPastaD1AppData(amb);
                        string[] d1Files = Directory.Exists(d1Dir) ? Directory.GetFiles(d1Dir, "*.rpo") : new string[0];
                        bool hasD1Saved = d1Files.Length > 0;
                        string d1FileDetails = null;
                        if (hasD1Saved)
                        {
                            try
                            {
                                FileInfo fi = new FileInfo(d1Files[0]);
                                d1FileDetails = string.Format("{0}  •  {1}  •  {2}",
                                    fi.Name,
                                    FormatarTamanhoRpo(fi.Length),
                                    fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
                            }
                            catch
                            {
                                d1FileDetails = Path.GetFileName(d1Files[0]);
                            }
                        }

                        Window dlg = new Window();
                        dlg.Title = "Substituir D-1 - " + amb.NomeIni;
                        dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
                        dlg.Owner = this;
                        dlg.Width = 510;
                        dlg.SizeToContent = SizeToContent.Height;
                        dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                        dlg.WindowStyle = WindowStyle.None;
                        dlg.ResizeMode = ResizeMode.NoResize;
                        dlg.Background = UiTheme.BgHeader;
                        dlg.FontFamily = new FontFamily("Segoe UI");
                        UiTheme.ApplyWindowChromeState(dlg, false);

                        Border outer = new Border();
                        outer.Background = UiTheme.BgHeader;
                        outer.BorderBrush = UiTheme.BorderSubtle;
                        outer.BorderThickness = new Thickness(1);
                        outer.CornerRadius = new CornerRadius(12);
                        outer.Padding = new Thickness(22, 18, 22, 20);
                        outer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                        {
                            if (e.ClickCount == 1) { try { dlg.DragMove(); } catch { } }
                        };

                        StackPanel stack = new StackPanel();

                        DockPanel topRow = new DockPanel();
                        topRow.Margin = new Thickness(0, 0, 0, 12);
                        StackPanel winBtns = UiTheme.CreateStandardWindowControlButtons(dlg);
                        DockPanel.SetDock(winBtns, Dock.Right);
                        topRow.Children.Add(winBtns);

                        TextBlock lblTitle = new TextBlock();
                        lblTitle.Text = "Substituir D-1";
                        lblTitle.Foreground = UiTheme.TextPrimary;
                        lblTitle.FontSize = 15;
                        lblTitle.FontWeight = FontWeights.Bold;
                        lblTitle.VerticalAlignment = VerticalAlignment.Center;
                        topRow.Children.Add(lblTitle);
                        stack.Children.Add(topRow);

                        // Status atual do D-1 na base
                        Border statusBox = new Border();
                        statusBox.CornerRadius = new CornerRadius(8);
                        statusBox.BorderThickness = new Thickness(1);
                        statusBox.Padding = new Thickness(12, 10, 12, 10);
                        statusBox.Margin = new Thickness(0, 0, 0, 14);

                        StackPanel statusStack = new StackPanel();
                        TextBlock lblStatusTitle = new TextBlock();
                        lblStatusTitle.FontSize = 12.5;
                        lblStatusTitle.FontWeight = FontWeights.SemiBold;
                        lblStatusTitle.TextWrapping = TextWrapping.Wrap;

                        TextBlock lblStatusSub = new TextBlock();
                        lblStatusSub.FontSize = 11.5;
                        lblStatusSub.TextWrapping = TextWrapping.Wrap;
                        lblStatusSub.Margin = new Thickness(0, 3, 0, 0);

                        if (isD1Active && hasD1Saved)
                        {
                            statusBox.Background = UiTheme.BrushFromHex("#052E16");
                            statusBox.BorderBrush = UiTheme.AccentGreen;
                            lblStatusTitle.Text = "✓ Esta base já possui D-1 colocado (Ativo)";
                            lblStatusTitle.Foreground = UiTheme.AccentGreen;
                            lblStatusSub.Text = "Arquivo atual: " + d1FileDetails;
                            lblStatusSub.Foreground = UiTheme.TextSecondary;
                        }
                        else if (hasD1Saved)
                        {
                            statusBox.Background = UiTheme.BrushFromHex("#0C2D48");
                            statusBox.BorderBrush = UiTheme.AccentLightBlue;
                            lblStatusTitle.Text = "● Esta base já possui D-1 salvo (Inativo no momento)";
                            lblStatusTitle.Foreground = UiTheme.AccentLightBlue;
                            lblStatusSub.Text = "Arquivo salvo: " + d1FileDetails;
                            lblStatusSub.Foreground = UiTheme.TextSecondary;
                        }
                        else if (isD1Active)
                        {
                            statusBox.Background = UiTheme.BrushFromHex("#451A03");
                            statusBox.BorderBrush = UiTheme.AccentAmber;
                            lblStatusTitle.Text = "✓ D-1 marcado como ativo na base";
                            lblStatusTitle.Foreground = UiTheme.AccentAmber;
                            lblStatusSub.Text = "Nenhum arquivo .rpo foi encontrado no armazenamento local do D-1.";
                            lblStatusSub.Foreground = UiTheme.TextSecondary;
                        }
                        else
                        {
                            statusBox.Background = UiTheme.BgCard;
                            statusBox.BorderBrush = UiTheme.BorderSubtle;
                            lblStatusTitle.Text = "○ Esta base ainda não possui D-1 colocado";
                            lblStatusTitle.Foreground = UiTheme.TextSecondary;
                            lblStatusSub.Text = "Nenhum arquivo D-1 (.rpo) cadastrado para este ambiente.";
                            lblStatusSub.Foreground = UiTheme.TextMuted;
                        }

                        statusStack.Children.Add(lblStatusTitle);
                        statusStack.Children.Add(lblStatusSub);
                        statusBox.Child = statusStack;
                        stack.Children.Add(statusBox);

                        TextBlock lblMsg = new TextBlock();
                        lblMsg.Text = string.Format("O que deseja fazer para o ambiente {0}?", amb.NomeIni);
                        lblMsg.Foreground = UiTheme.TextPrimary;
                        lblMsg.FontSize = 13;
                        lblMsg.TextWrapping = TextWrapping.Wrap;
                        lblMsg.Margin = new Thickness(0, 0, 0, 6);
                        stack.Children.Add(lblMsg);

                        TextBlock lblSub = new TextBlock();
                        lblSub.Text = "Você pode atualizar/informar um arquivo .rpo do seu computador ou baixar o D-1 oficial para a pasta Downloads.";
                        lblSub.Foreground = UiTheme.TextSecondary;
                        lblSub.FontSize = 11.5;
                        lblSub.TextWrapping = TextWrapping.Wrap;
                        lblSub.Margin = new Thickness(0, 0, 0, 12);
                        stack.Children.Add(lblSub);

                        CheckBox chkAplicarBase = new CheckBox();
                        chkAplicarBase.Content = "Já aplicar / atualizar na pasta /apo da base ao informar (backup automático em totvshub_rpo_old)";
                        chkAplicarBase.IsChecked = atualizarBase || isD1Active;
                        chkAplicarBase.Foreground = UiTheme.TextPrimary;
                        chkAplicarBase.FontSize = 11.5;
                        chkAplicarBase.Margin = new Thickness(0, 0, 0, 16);
                        stack.Children.Add(chkAplicarBase);

                        int choice = 0; // 1 = download, 2 = manual

                        StackPanel btnRow = new StackPanel();
                        btnRow.Orientation = Orientation.Horizontal;
                        btnRow.HorizontalAlignment = HorizontalAlignment.Right;

                        Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                        btnCancel.Padding = new Thickness(14, 8, 14, 8);
                        btnCancel.Margin = new Thickness(0, 0, 8, 0);
                        btnCancel.Click += delegate { choice = 0; dlg.Close(); };
                        btnRow.Children.Add(btnCancel);

                        Button btnManual = UiTheme.CreateActionButton("Atualizar/informar", "#0F766E", "#14B8A6");
                        btnManual.Padding = new Thickness(14, 8, 14, 8);
                        btnManual.Margin = new Thickness(0, 0, 8, 0);
                        btnManual.Click += delegate { choice = 2; dlg.Close(); };
                        btnRow.Children.Add(btnManual);

                        Button btnDownload = UiTheme.CreateActionButton("Baixar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnDownload.Padding = new Thickness(16, 8, 16, 8);
                        btnDownload.Click += delegate { choice = 1; dlg.Close(); };
                        btnRow.Children.Add(btnDownload);

                        stack.Children.Add(btnRow);
                        outer.Child = stack;
                        dlg.Content = outer;
                        dlg.ShowDialog();

                        bool aplicarNaBase = chkAplicarBase.IsChecked == true;

                        if (choice == 1)
                        {
                            string downloadedFile = AbrirModalDownloadD1(amb);
                            if (!string.IsNullOrEmpty(downloadedFile))
                                lastDownloadedPath = downloadedFile;
                            // Retorna para a tela anterior (Baixar ou Atualizar/informar)
                            continue;
                        }
                        else if (choice == 2)
                        {
                            AnexarD1Manualmente(amb, aplicarNaBase, this, null, lastDownloadedPath);
                            break;
                        }
                        else
                        {
                            break;
                        }
                    }
                }

        private string AbrirModalDownloadD1(AmbienteInfo amb)
                {
                    Window dlg = new Window();
                    dlg.Title = amb != null ? ("Baixar D-1 - " + amb.NomeIni) : "Baixar D-1 Oficial";
                    dlg.Width = 580;
                    dlg.Height = 490;
                    dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dlg.Owner = this;
                    dlg.Background = UiTheme.BgWindow;
                    dlg.WindowStyle = WindowStyle.ToolWindow;

                    Border shell = new Border();
                    shell.Padding = new Thickness(20);
                    shell.Background = UiTheme.BgWindow;

                    Grid g = new Grid();
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
                    g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 4 Version cards
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Flag acoplar D-1
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Progress + status
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

                    StackPanel tStack = new StackPanel();
                    tStack.Margin = new Thickness(0, 0, 0, 14);

                    TextBlock title = new TextBlock();
                    title.Text = "Baixar D-1 Oficial (tttm120.rpo)";
                    title.FontSize = 16;
                    title.FontWeight = FontWeights.Bold;
                    title.Foreground = UiTheme.TextPrimary;
                    tStack.Children.Add(title);

                    string detectedVersion = amb != null ? DetectarVersaoDiagnosticsJson(amb) : null;

                    TextBlock sub = new TextBlock();
                    if (!string.IsNullOrEmpty(detectedVersion))
                    {
                        sub.Text = string.Format("✓ Versão {0} detectada automaticamente via diagnostics.json — clique em um card para baixar na pasta Downloads.", detectedVersion);
                        sub.Foreground = UiTheme.AccentGreen;
                    }
                    else
                    {
                        sub.Text = "Selecione a versão Protheus abaixo para baixar o arquivo D-1 (.rpo) na pasta Downloads:";
                        sub.Foreground = UiTheme.TextSecondary;
                    }
                    sub.FontSize = 12;
                    sub.TextWrapping = TextWrapping.Wrap;
                    sub.Margin = new Thickness(0, 4, 0, 0);
                    tStack.Children.Add(sub);

                    Grid.SetRow(tStack, 0);
                    g.Children.Add(tStack);

                    Grid gridVersions = new Grid();
                    gridVersions.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    gridVersions.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    gridVersions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    gridVersions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    string[,] versoes = new string[,] {
                        { "12.1.2310", "https://arte.engpro.totvs.com.br/protheus/padrao/builds/12.1.2310/latest/repositorio/panthera_onca/" },
                        { "12.1.2410", "https://arte.engpro.totvs.com.br/protheus/padrao/builds/12.1.2410/latest/repositorio/panthera_onca/" },
                        { "12.1.2510", "https://arte.engpro.totvs.com.br/protheus/padrao/builds/12.1.2510/latest/repositorio/panthera_onca/" },
                        { "12.1.2610", "https://arte.engpro.totvs.com.br/protheus/padrao/next/repositorio/release26/" }
                    };

                    ProgressBar pb = new ProgressBar();
                    pb.Height = 10;
                    pb.Minimum = 0;
                    pb.Maximum = 100;
                    pb.Value = 0;
                    pb.Margin = new Thickness(0, 10, 0, 6);
                    pb.Visibility = Visibility.Collapsed;
                    pb.Foreground = UiTheme.AccentLightBlue;

                    TextBlock txtStatus = new TextBlock();
                    txtStatus.Text = !string.IsNullOrEmpty(detectedVersion)
                        ? string.Format("Clique na versão {0} (ou em outra versão acima) para iniciar o download.", detectedVersion)
                        : "Clique em uma das 4 versões acima para iniciar o download.";
                    txtStatus.FontSize = 11.5;
                    txtStatus.Foreground = UiTheme.TextSecondary;
                    txtStatus.HorizontalAlignment = HorizontalAlignment.Center;
                    txtStatus.TextWrapping = TextWrapping.Wrap;
                    txtStatus.Margin = new Thickness(0, 4, 0, 8);

                    List<Border> versionCards = new List<Border>();
                    bool isDownloading = false;
                    bool cancelRequested = false;
                    System.Net.HttpWebRequest activeD1Req = null;
                    string downloadedFilePath = null;
                    Button btnVoltar = null;

                    // Flag: Acoplar direto na pasta D-1
                    Border d1FlagCard = new Border();
                    d1FlagCard.Background = UiTheme.BgCard;
                    d1FlagCard.BorderBrush = UiTheme.BorderSubtle;
                    d1FlagCard.BorderThickness = new Thickness(1);
                    d1FlagCard.CornerRadius = new CornerRadius(8);
                    d1FlagCard.Padding = new Thickness(12, 8, 12, 8);
                    d1FlagCard.Margin = new Thickness(0, 10, 0, 2);

                    StackPanel d1FlagStack = new StackPanel();
                    CheckBox chkAcoplarD1 = new CheckBox();
                    chkAcoplarD1.IsChecked = true;
                    chkAcoplarD1.Foreground = UiTheme.TextPrimary;
                    chkAcoplarD1.FontSize = 12;
                    chkAcoplarD1.FontWeight = FontWeights.SemiBold;
                    chkAcoplarD1.Cursor = Cursors.Hand;
                    chkAcoplarD1.Content = "Acoplar direto na pasta D-1 ao concluir o download";
                    d1FlagStack.Children.Add(chkAcoplarD1);

                    ComboBox cmbD1TargetEnv = null;
                    List<AmbienteInfo> d1EnvOptions = null;
                    if (amb == null && _ambientes != null && _ambientes.Count > 0)
                    {
                        d1EnvOptions = _ambientes.Where(a => a != null && !string.IsNullOrEmpty(a.AppDir)).ToList();
                        if (d1EnvOptions.Count > 0)
                        {
                            DockPanel envPickRow = new DockPanel { Margin = new Thickness(22, 6, 0, 0) };
                            TextBlock lblEnvPick = new TextBlock
                            {
                                Text = "Pasta D-1 destino:",
                                Foreground = UiTheme.TextSecondary,
                                FontSize = 11,
                                VerticalAlignment = VerticalAlignment.Center,
                                Margin = new Thickness(0, 0, 8, 0)
                            };
                            DockPanel.SetDock(lblEnvPick, Dock.Left);
                            envPickRow.Children.Add(lblEnvPick);

                            cmbD1TargetEnv = new ComboBox { Height = 26, FontSize = 11.5, VerticalContentAlignment = VerticalAlignment.Center };
                            cmbD1TargetEnv.Items.Add("Pasta D-1 padrão do TOTVSHub");
                            foreach (AmbienteInfo optAmb in d1EnvOptions)
                                cmbD1TargetEnv.Items.Add(optAmb.NomeIni + " (" + optAmb.PastaBase + ")");
                            cmbD1TargetEnv.SelectedIndex = 0;
                            envPickRow.Children.Add(cmbD1TargetEnv);
                            d1FlagStack.Children.Add(envPickRow);

                            chkAcoplarD1.Checked += delegate { envPickRow.IsEnabled = true; envPickRow.Opacity = 1.0; };
                            chkAcoplarD1.Unchecked += delegate { envPickRow.IsEnabled = false; envPickRow.Opacity = 0.5; };
                        }
                    }
                    else
                    {
                        d1FlagStack.Children.Add(new TextBlock
                        {
                            Text = "Destino: " + ObterPastaD1AppData(amb),
                            Foreground = UiTheme.TextMuted,
                            FontSize = 10.5,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Margin = new Thickness(22, 2, 0, 0)
                        });
                    }
                    d1FlagCard.Child = d1FlagStack;

                    dlg.Closing += delegate
                    {
                        cancelRequested = true;
                    };

                    Action<string, string> iniciarDownload = delegate(string versaoNome, string urlBase)
                    {
                        if (isDownloading) return;
                        isDownloading = true;
                        cancelRequested = false;

                        bool acoplarDiretoNaPastaD1 = (chkAcoplarD1.IsChecked == true);
                        AmbienteInfo targetAmbForD1 = amb;
                        if (targetAmbForD1 == null && cmbD1TargetEnv != null && d1EnvOptions != null && cmbD1TargetEnv.SelectedIndex > 0)
                        {
                            int idxEnv = cmbD1TargetEnv.SelectedIndex - 1;
                            if (idxEnv >= 0 && idxEnv < d1EnvOptions.Count)
                                targetAmbForD1 = d1EnvOptions[idxEnv];
                        }

                        foreach (Border b in versionCards) b.IsEnabled = false;
                        chkAcoplarD1.IsEnabled = false;
                        if (cmbD1TargetEnv != null) cmbD1TargetEnv.IsEnabled = false;
                        if (btnVoltar != null) btnVoltar.Content = "Cancelar download";
                        pb.Visibility = Visibility.Visible;
                        pb.IsIndeterminate = true;
                        pb.Value = 0;
                        txtStatus.Text = string.Format("Conectando ao servidor TOTVS para baixar D-1 {0}...", versaoNome);
                        txtStatus.Foreground = UiTheme.AccentLightBlue;

                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            string rpoTmp = null;
                            try
                            {
                                ConfigurarProtocoloTls();

                                string downloadsDir = Path.Combine(
                                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                    "Downloads");
                                if (!Directory.Exists(downloadsDir))
                                    Directory.CreateDirectory(downloadsDir);

                                string finalFileName = "tttm120.rpo";
                                if (File.Exists(Path.Combine(downloadsDir, finalFileName)))
                                {
                                    int idx = 1;
                                    while (File.Exists(Path.Combine(downloadsDir, string.Format("tttm120_{0}.rpo", idx))))
                                        idx++;
                                    finalFileName = string.Format("tttm120_{0}.rpo", idx);
                                }
                                string rpoDest = Path.Combine(downloadsDir, finalFileName);
                                rpoTmp = rpoDest + ".downloading";
                                if (File.Exists(rpoTmp))
                                {
                                    try { File.Delete(rpoTmp); } catch { }
                                }

                                string rpoUrl = urlBase.TrimEnd('/') + "/tttm120.rpo";
                                System.Net.HttpWebRequest req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(rpoUrl);
                                activeD1Req = req;
                                req.UserAgent = "Mozilla/5.0";
                                req.Timeout = 30000;
                                req.ReadWriteTimeout = 30000;

                                long totalBytes = -1;
                                long bytesReadTotal = 0;
                                Stopwatch sw = Stopwatch.StartNew();
                                long lastUiTick = 0;

                                using (System.Net.HttpWebResponse resp = (System.Net.HttpWebResponse)req.GetResponse())
                                {
                                    totalBytes = resp.ContentLength;
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        pb.IsIndeterminate = (totalBytes <= 0);
                                        pb.Value = 0;
                                        txtStatus.Text = totalBytes > 0
                                            ? string.Format("Baixando {0} ({1}): 0%  •  0 KB / {2}", finalFileName, versaoNome, FormatarTamanhoRpo(totalBytes))
                                            : string.Format("Baixando {0} ({1})...", finalFileName, versaoNome);
                                    }));

                                    using (Stream respStream = resp.GetResponseStream())
                                    using (FileStream fs = new FileStream(rpoTmp, FileMode.Create, FileAccess.Write, FileShare.None, 262144))
                                    {
                                        byte[] buffer = new byte[262144];
                                        int read;
                                        while ((read = respStream.Read(buffer, 0, buffer.Length)) > 0)
                                        {
                                            if (cancelRequested)
                                                throw new OperationCanceledException("Download cancelado pelo usuário.");

                                            fs.Write(buffer, 0, read);
                                            bytesReadTotal += read;

                                            long nowMs = sw.ElapsedMilliseconds;
                                            if (nowMs - lastUiTick >= 150)
                                            {
                                                lastUiTick = nowMs;
                                                long capturedRead = bytesReadTotal;
                                                long capturedTotal = totalBytes;
                                                double elapsedSec = Math.Max(0.1, nowMs / 1000.0);
                                                double mbPerSec = (capturedRead / (1024.0 * 1024.0)) / elapsedSec;
                                                double pct = capturedTotal > 0 ? Math.Min(100.0, (capturedRead * 100.0) / capturedTotal) : 0;

                                                Dispatcher.BeginInvoke(new Action(delegate
                                                {
                                                    if (capturedTotal > 0)
                                                    {
                                                        pb.IsIndeterminate = false;
                                                        pb.Value = pct;
                                                        txtStatus.Text = string.Format(
                                                            "Baixando {0}: {1:0.0}%  •  {2} / {3}  ({4:0.0} MB/s)",
                                                            finalFileName,
                                                            pct,
                                                            FormatarTamanhoRpo(capturedRead),
                                                            FormatarTamanhoRpo(capturedTotal),
                                                            mbPerSec);
                                                    }
                                                    else
                                                    {
                                                        txtStatus.Text = string.Format(
                                                            "Baixando {0}: {1}  ({2:0.0} MB/s)",
                                                            finalFileName,
                                                            FormatarTamanhoRpo(capturedRead),
                                                            mbPerSec);
                                                    }
                                                }));
                                            }
                                        }
                                    }
                                }

                                if (cancelRequested)
                                    throw new OperationCanceledException("Download cancelado pelo usuário.");

                                if (File.Exists(rpoDest))
                                {
                                    try { File.Delete(rpoDest); } catch { }
                                }
                                File.Move(rpoTmp, rpoDest);
                                rpoTmp = null;

                                // Baixa tambem o CSV de fontes (leve) para o repositorio do ambiente, sem falhar o download caso indisponivel
                                try
                                {
                                    string targetDir = ObterPastaD1AppData(amb);
                                    if (!Directory.Exists(targetDir))
                                        Directory.CreateDirectory(targetDir);

                                    string csvFileName = null;
                                    using (System.Net.WebClient wcHtml = new System.Net.WebClient())
                                    {
                                        wcHtml.Headers.Add("User-Agent", "Mozilla/5.0");
                                        string html = wcHtml.DownloadString(urlBase);
                                        var matches = System.Text.RegularExpressions.Regex.Matches(html, @"href=""([^""]+)""");
                                        foreach (System.Text.RegularExpressions.Match m in matches)
                                        {
                                            string href = m.Groups[1].Value;
                                            if (href.IndexOf("all", StringComparison.OrdinalIgnoreCase) >= 0 && href.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                                            {
                                                csvFileName = href.TrimStart('.', '/');
                                                break;
                                            }
                                        }
                                    }

                                    if (!string.IsNullOrEmpty(csvFileName) && !cancelRequested)
                                    {
                                        Dispatcher.BeginInvoke(new Action(delegate
                                        {
                                            txtStatus.Text = "Baixando CSV de fontes (" + csvFileName + ")...";
                                        }));
                                        foreach (string oldCsv in Directory.GetFiles(targetDir, "*.csv"))
                                        {
                                            try { File.Delete(oldCsv); } catch { }
                                        }
                                        string csvUrl = urlBase.TrimEnd('/') + "/" + csvFileName;
                                        string csvDest = Path.Combine(targetDir, csvFileName);
                                        using (System.Net.WebClient wcCsv = new System.Net.WebClient())
                                        {
                                            wcCsv.Headers.Add("User-Agent", "Mozilla/5.0");
                                            wcCsv.DownloadFile(csvUrl, csvDest);
                                        }
                                    }
                                }
                                catch { }

                                downloadedFilePath = rpoDest;
                                long finalSize = bytesReadTotal;
                                string attachedD1Dest = null;

                                if (acoplarDiretoNaPastaD1)
                                {
                                    try
                                    {
                                        string d1TargetDir = ObterPastaD1AppData(targetAmbForD1);
                                        if (!Directory.Exists(d1TargetDir))
                                            Directory.CreateDirectory(d1TargetDir);

                                        Dispatcher.BeginInvoke(new Action(delegate
                                        {
                                            txtStatus.Text = "Acoplando D-1 direto na pasta D-1...";
                                        }));

                                        string d1FileDest = Path.Combine(d1TargetDir, "tttm120.rpo");
                                        File.Copy(rpoDest, d1FileDest, true);
                                        attachedD1Dest = d1FileDest;
                                    }
                                    catch { }
                                }

                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    isDownloading = false;
                                    pb.IsIndeterminate = false;
                                    pb.Value = 100;
                                    chkAcoplarD1.IsEnabled = true;
                                    if (cmbD1TargetEnv != null) cmbD1TargetEnv.IsEnabled = true;
                                    if (btnVoltar != null) btnVoltar.Content = "Voltar";

                                    if (!string.IsNullOrEmpty(attachedD1Dest))
                                    {
                                        txtStatus.Text = string.Format("✓ Download concluído e acoplado direto na pasta D-1!");
                                        txtStatus.Foreground = UiTheme.AccentGreen;
                                        RegistrarUsoFuncionalidade("baixou e acoplou D-1 direto na pasta D-1");
                                        RegistrarEventoHistoricoMonitoramento("Pastas", targetAmbForD1 != null ? targetAmbForD1.NomeIni : "D-1",
                                            string.Format("D-1 {0} baixado e acoplado direto em {1}.", versaoNome, attachedD1Dest));
                                        NotificarWindows("D-1 Baixado e Acoplado", string.Format("D-1 {0} acoplado direto na pasta D-1.", versaoNome));

                                        StyledDialog.Info(
                                            dlg,
                                            "Download e Acoplamento Concluídos",
                                            string.Format("D-1 versão {0} baixado e acoplado direto na pasta D-1! ({1})", versaoNome, FormatarTamanhoRpo(finalSize)),
                                            string.Format("• Salvo em Downloads:\n  {0}\n\n• Acoplado na pasta D-1:\n  {1}", rpoDest, attachedD1Dest));
                                    }
                                    else
                                    {
                                        txtStatus.Text = string.Format("✓ Download concluído! Salvo em Downloads ({0}).", finalFileName);
                                        NotificarWindows("Download D-1 Concluído", string.Format("D-1 {0} salvo em Downloads ({1}).", versaoNome, finalFileName));
                                        txtStatus.Foreground = UiTheme.AccentGreen;

                                        StyledDialog.Info(
                                            dlg,
                                            "Download Concluído",
                                            string.Format("D-1 versão {0} baixado com sucesso! ({1})", versaoNome, FormatarTamanhoRpo(finalSize)),
                                            string.Format("Arquivo salvo em:\n{0}\n\nAgora você voltará para a tela anterior e pode clicar em \"Atualizar/informar\" para aplicar o D-1 na base.", rpoDest));
                                    }

                                    try { dlg.Close(); } catch { }
                                }));
                            }
                            catch (OperationCanceledException)
                            {
                                if (!string.IsNullOrEmpty(rpoTmp) && File.Exists(rpoTmp))
                                {
                                    try { File.Delete(rpoTmp); } catch { }
                                }
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    isDownloading = false;
                                    pb.Visibility = Visibility.Collapsed;
                                    txtStatus.Text = "Download cancelado.";
                                    txtStatus.Foreground = UiTheme.AccentAmber;
                                    foreach (Border b in versionCards) b.IsEnabled = true;
                                    chkAcoplarD1.IsEnabled = true;
                                    if (cmbD1TargetEnv != null) cmbD1TargetEnv.IsEnabled = true;
                                    if (btnVoltar != null) btnVoltar.Content = "Voltar";
                                }));
                            }
                            catch (Exception ex)
                            {
                                activeD1Req = null;
                                if (!string.IsNullOrEmpty(rpoTmp) && File.Exists(rpoTmp))
                                {
                                    try { File.Delete(rpoTmp); } catch { }
                                }
                                bool wasCancelled = cancelRequested;
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    isDownloading = false;
                                    pb.Visibility = Visibility.Collapsed;
                                    txtStatus.Text = wasCancelled ? "Download cancelado." : ("Falha no download: " + ex.Message);
                                    txtStatus.Foreground = wasCancelled ? UiTheme.AccentAmber : UiTheme.AccentRed;
                                    foreach (Border b in versionCards) b.IsEnabled = true;
                                    chkAcoplarD1.IsEnabled = true;
                                    if (cmbD1TargetEnv != null) cmbD1TargetEnv.IsEnabled = true;
                                    if (btnVoltar != null) btnVoltar.Content = "Voltar";
                                }));
                            }
                        });
                    };

                    for (int i = 0; i < 4; i++)
                    {
                        int row = i / 2;
                        int col = i % 2;
                        string vNome = versoes[i, 0];
                        string vUrl = versoes[i, 1];

                        bool isDetected = !string.IsNullOrEmpty(detectedVersion) && (vNome.Equals(detectedVersion, StringComparison.OrdinalIgnoreCase) || detectedVersion.Contains(vNome.Replace("12.1.", "")));

                        Border c = new Border();
                        c.Background = isDetected ? UiTheme.BrushFromHex("#0C4A6E") : UiTheme.BgCard;
                        c.BorderBrush = isDetected ? UiTheme.AccentLightBlue : UiTheme.BorderSubtle;
                        c.BorderThickness = new Thickness(isDetected ? 2 : 1);
                        c.CornerRadius = new CornerRadius(8);
                        c.Padding = new Thickness(12);
                        c.Margin = new Thickness(col == 0 ? 0 : 6, row == 0 ? 0 : 6, col == 0 ? 6 : 0, row == 0 ? 6 : 0);
                        c.Cursor = Cursors.Hand;

                        StackPanel inner = new StackPanel();
                        inner.VerticalAlignment = VerticalAlignment.Center;
                        inner.HorizontalAlignment = HorizontalAlignment.Center;

                        TextBlock icon = new TextBlock();
                        icon.Text = isDetected ? "⭐" : "📦";
                        icon.FontSize = 18;
                        icon.HorizontalAlignment = HorizontalAlignment.Center;
                        icon.Margin = new Thickness(0, 0, 0, 4);
                        inner.Children.Add(icon);

                        TextBlock lblV = new TextBlock();
                        lblV.Text = vNome;
                        lblV.FontSize = 14;
                        lblV.FontWeight = FontWeights.Bold;
                        lblV.Foreground = UiTheme.AccentLightBlue;
                        lblV.HorizontalAlignment = HorizontalAlignment.Center;
                        inner.Children.Add(lblV);

                        TextBlock lblSubV = new TextBlock();
                        lblSubV.Text = isDetected ? "Detectada (Recomendada)" : "Panthera Onca (Latest)";
                        lblSubV.FontSize = 10;
                        lblSubV.Foreground = isDetected ? UiTheme.AccentGreen : UiTheme.TextMuted;
                        lblSubV.HorizontalAlignment = HorizontalAlignment.Center;
                        lblSubV.Margin = new Thickness(0, 2, 0, 0);
                        inner.Children.Add(lblSubV);

                        c.Child = inner;

                        c.MouseEnter += delegate { if (!isDetected) { c.Background = UiTheme.BrushFromHex("#1E293B"); c.BorderBrush = UiTheme.AccentLightBlue; } };
                        c.MouseLeave += delegate { if (!isDetected) { c.Background = UiTheme.BgCard; c.BorderBrush = UiTheme.BorderSubtle; } };
                        c.MouseLeftButtonUp += delegate { iniciarDownload(vNome, vUrl); };

                        Grid.SetRow(c, row);
                        Grid.SetColumn(c, col);
                        gridVersions.Children.Add(c);
                        versionCards.Add(c);
                    }

                    Grid.SetRow(gridVersions, 1);
                    g.Children.Add(gridVersions);

                    Grid.SetRow(d1FlagCard, 2);
                    g.Children.Add(d1FlagCard);

                    StackPanel progStack = new StackPanel();
                    progStack.Margin = new Thickness(0, 4, 0, 0);
                    progStack.Children.Add(pb);
                    progStack.Children.Add(txtStatus);
                    Grid.SetRow(progStack, 3);
                    g.Children.Add(progStack);

                    DockPanel bRow = new DockPanel();
                    bRow.Margin = new Thickness(0, 8, 0, 0);

                    btnVoltar = UiTheme.CreateActionButton("Voltar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnVoltar.Height = 32;
                    btnVoltar.Padding = new Thickness(18, 0, 18, 0);
                    btnVoltar.HorizontalAlignment = HorizontalAlignment.Right;
                    DockPanel.SetDock(btnVoltar, Dock.Right);
                    btnVoltar.Click += delegate
                    {
                        if (isDownloading)
                        {
                            cancelRequested = true;
                            try { if (activeD1Req != null) activeD1Req.Abort(); } catch { }
                            txtStatus.Text = "Cancelando download...";
                            txtStatus.Foreground = UiTheme.AccentAmber;
                            return;
                        }
                        dlg.Close();
                    };
                    bRow.Children.Add(btnVoltar);

                    Grid.SetRow(bRow, 4);
                    g.Children.Add(bRow);

                    shell.Child = g;
                    dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);

                    dlg.ShowDialog();
                    return downloadedFilePath;
                }

        private void AbrirModalSubstituirRpo(AmbienteInfo amb)
                {
                    if (amb == null) return;

                    string versaoDestino = DetectarVersaoDiagnosticsJson(amb);

                    Window dlg = new Window();
                    dlg.Title = "Substituir RPO - " + amb.NomeIni;
                    dlg.Width = 620;
                    dlg.Height = 520;
                    dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dlg.Owner = this;
                    dlg.Background = UiTheme.BgWindow;
                    dlg.WindowStyle = WindowStyle.ToolWindow;

                    Border shell = new Border();
                    shell.Padding = new Thickness(20);
                    shell.Background = UiTheme.BgWindow;

                    Grid g = new Grid();
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Mode selector
                    g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Bases list
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Manual RPO picker (for RPO mode)
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Warning box
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

                    StackPanel tStack = new StackPanel();
                    tStack.Margin = new Thickness(0, 0, 0, 12);

                    TextBlock title = new TextBlock();
                    title.Text = "Substituir RPO — " + amb.NomeIni;
                    title.FontSize = 16;
                    title.FontWeight = FontWeights.Bold;
                    title.Foreground = UiTheme.TextPrimary;
                    tStack.Children.Add(title);

                    TextBlock sub = new TextBlock();
                    sub.Text = !string.IsNullOrEmpty(versaoDestino)
                        ? string.Format("Versão detectada da base destino: {0}  •  Backup automático em totvshub_rpo_old", versaoDestino)
                        : "Versão da base destino não detectada via diagnostics.json  •  Backup automático em totvshub_rpo_old";
                    sub.FontSize = 11.5;
                    sub.Foreground = !string.IsNullOrEmpty(versaoDestino) ? UiTheme.AccentLightBlue : UiTheme.AccentAmber;
                    sub.Margin = new Thickness(0, 4, 0, 0);
                    tStack.Children.Add(sub);

                    Grid.SetRow(tStack, 0);
                    g.Children.Add(tStack);

                    // Seletor de modo: RPO Padrao (tttm120.rpo) vs D-1
                    bool isD1Mode = false;

                    StackPanel modeBar = new StackPanel();
                    modeBar.Orientation = Orientation.Horizontal;
                    modeBar.Margin = new Thickness(0, 0, 0, 10);

                    Button btnModeRpo = UiTheme.CreateActionButton("RPO Padrão (tttm120.rpo)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnModeRpo.Height = 30;
                    btnModeRpo.Padding = new Thickness(14, 0, 14, 0);
                    btnModeRpo.Margin = new Thickness(0, 0, 8, 0);

                    Button btnModeD1 = UiTheme.CreateActionButton("Trocar D-1 de outra base", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnModeD1.Height = 30;
                    btnModeD1.Padding = new Thickness(14, 0, 14, 0);

                    modeBar.Children.Add(btnModeRpo);
                    modeBar.Children.Add(btnModeD1);
                    Grid.SetRow(modeBar, 1);
                    g.Children.Add(modeBar);

                    ListBox lbBases = new ListBox();
                    lbBases.Background = UiTheme.BgCard;
                    lbBases.BorderBrush = UiTheme.BorderSubtle;
                    lbBases.BorderThickness = new Thickness(1);
                    lbBases.Foreground = UiTheme.TextPrimary;
                    lbBases.Margin = new Thickness(0, 0, 0, 8);
                    lbBases.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    Grid.SetRow(lbBases, 2);
                    g.Children.Add(lbBases);

                    // Picker manual de arquivo .rpo para modo RPO Padrao
                    Border manualBox = new Border();
                    manualBox.Background = UiTheme.BgCard;
                    manualBox.BorderBrush = UiTheme.BorderSubtle;
                    manualBox.BorderThickness = new Thickness(1);
                    manualBox.CornerRadius = new CornerRadius(6);
                    manualBox.Padding = new Thickness(10, 8, 10, 8);
                    manualBox.Margin = new Thickness(0, 0, 0, 6);

                    Grid manualGrid = new Grid();
                    manualGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    manualGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBlock lblManualFile = new TextBlock();
                    lblManualFile.Text = "Ou selecione um arquivo .rpo diretamente do computador...";
                    lblManualFile.Foreground = UiTheme.TextMuted;
                    lblManualFile.FontSize = 11.5;
                    lblManualFile.VerticalAlignment = VerticalAlignment.Center;
                    lblManualFile.TextTrimming = TextTrimming.CharacterEllipsis;
                    Grid.SetColumn(lblManualFile, 0);
                    manualGrid.Children.Add(lblManualFile);

                    string manualRpoPath = null;
                    Button btnPickManualRpo = UiTheme.CreateActionButton("Selecionar .rpo", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnPickManualRpo.Height = 28;
                    btnPickManualRpo.Padding = new Thickness(10, 0, 10, 0);
                    btnPickManualRpo.Margin = new Thickness(8, 0, 0, 0);
                    Grid.SetColumn(btnPickManualRpo, 1);
                    manualGrid.Children.Add(btnPickManualRpo);

                    manualBox.Child = manualGrid;
                    Grid.SetRow(manualBox, 3);
                    g.Children.Add(manualBox);

                    Border warningBox = new Border();
                    warningBox.Background = UiTheme.BrushFromHex("#451A03");
                    warningBox.BorderBrush = UiTheme.BrushFromHex("#F59E0B");
                    warningBox.BorderThickness = new Thickness(1);
                    warningBox.CornerRadius = new CornerRadius(6);
                    warningBox.Padding = new Thickness(12, 8, 12, 8);
                    warningBox.Margin = new Thickness(0, 4, 0, 6);
                    warningBox.Visibility = Visibility.Collapsed;

                    TextBlock txtWarning = new TextBlock();
                    txtWarning.Foreground = UiTheme.BrushFromHex("#FDE68A");
                    txtWarning.FontSize = 11.5;
                    txtWarning.TextWrapping = TextWrapping.Wrap;
                    warningBox.Child = txtWarning;
                    Grid.SetRow(warningBox, 4);
                    g.Children.Add(warningBox);

                    DockPanel bRow = new DockPanel();
                    bRow.Margin = new Thickness(0, 6, 0, 0);

                    Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnCancel.Height = 32;
                    btnCancel.Padding = new Thickness(16, 0, 16, 0);
                    DockPanel.SetDock(btnCancel, Dock.Left);
                    btnCancel.Click += delegate { dlg.Close(); };
                    bRow.Children.Add(btnCancel);

                    Button btnConfirm = UiTheme.CreateActionButton("Confirmar Substituição", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnConfirm.Height = 32;
                    btnConfirm.Padding = new Thickness(18, 0, 18, 0);
                    btnConfirm.HorizontalAlignment = HorizontalAlignment.Right;
                    btnConfirm.IsEnabled = false;
                    DockPanel.SetDock(btnConfirm, Dock.Right);
                    bRow.Children.Add(btnConfirm);

                    Grid.SetRow(bRow, 5);
                    g.Children.Add(bRow);

                    List<AmbienteInfo> outrasBases = (_ambientes ?? new List<AmbienteInfo>())
                        .Where(a => a != null && !string.Equals(a.AppDir, amb.AppDir, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    Action atualizarValidacaoSelecao = delegate
                    {
                        if (!isD1Mode && !string.IsNullOrEmpty(manualRpoPath) && File.Exists(manualRpoPath) && lbBases.SelectedItem == null)
                        {
                            warningBox.Background = UiTheme.BrushFromHex("#451A03");
                            warningBox.BorderBrush = UiTheme.BrushFromHex("#F59E0B");
                            txtWarning.Foreground = UiTheme.BrushFromHex("#FDE68A");
                            txtWarning.Text = "⚠️ Arquivo .rpo manual selecionado. Certifique-se de que ele é da mesma versão do Protheus antes de confirmar.";
                            warningBox.Visibility = Visibility.Visible;
                            btnConfirm.IsEnabled = true;
                            return;
                        }

                        ListBoxItem selected = lbBases.SelectedItem as ListBoxItem;
                        if (selected == null)
                        {
                            btnConfirm.IsEnabled = false;
                            warningBox.Visibility = Visibility.Collapsed;
                            return;
                        }

                        Border card = selected.Content as Border;
                        AmbienteInfo fonteAmb = card != null ? card.Tag as AmbienteInfo : null;
                        bool temArquivo = selected.Tag is bool && (bool)selected.Tag;

                        if (!temArquivo || fonteAmb == null)
                        {
                            warningBox.Background = UiTheme.BrushFromHex("#451A03");
                            warningBox.BorderBrush = UiTheme.BrushFromHex("#F59E0B");
                            txtWarning.Foreground = UiTheme.BrushFromHex("#FDE68A");
                            txtWarning.Text = isD1Mode
                                ? "⚠️ A base selecionada não possui arquivos D-1 disponíveis em seu repositório."
                                : "⚠️ A base selecionada não possui arquivo RPO padrão localizado na pasta /apo.";
                            warningBox.Visibility = Visibility.Visible;
                            btnConfirm.IsEnabled = false;
                            return;
                        }

                        string versaoOrigem = DetectarVersaoDiagnosticsJson(fonteAmb);
                        bool versoesDiferentes = !string.IsNullOrEmpty(versaoDestino) &&
                                                 !string.IsNullOrEmpty(versaoOrigem) &&
                                                 !string.Equals(versaoDestino, versaoOrigem, StringComparison.OrdinalIgnoreCase);

                        if (versoesDiferentes)
                        {
                            warningBox.Background = UiTheme.BrushFromHex("#450A0A");
                            warningBox.BorderBrush = UiTheme.AccentRed;
                            txtWarning.Foreground = UiTheme.BrushFromHex("#FCA5A5");
                            txtWarning.Text = string.Format(
                                "⛔ Versões incompatíveis! A base de origem ({0}) está na versão {1}, enquanto {2} está na versão {3}. Não é permitido substituir RPO entre versões diferentes.",
                                fonteAmb.NomeIni, versaoOrigem, amb.NomeIni, versaoDestino);
                            warningBox.Visibility = Visibility.Visible;
                            btnConfirm.IsEnabled = false;
                            return;
                        }

                        if (string.IsNullOrEmpty(versaoDestino) || string.IsNullOrEmpty(versaoOrigem))
                        {
                            warningBox.Background = UiTheme.BrushFromHex("#451A03");
                            warningBox.BorderBrush = UiTheme.BrushFromHex("#F59E0B");
                            txtWarning.Foreground = UiTheme.BrushFromHex("#FDE68A");
                            txtWarning.Text = "⚠️ Não foi possível detectar automaticamente a versão de uma das bases via diagnostics.json. Confirme se ambas possuem a mesma release antes de prosseguir.";
                            warningBox.Visibility = Visibility.Visible;
                            btnConfirm.IsEnabled = true;
                            return;
                        }

                        warningBox.Visibility = Visibility.Collapsed;
                        btnConfirm.IsEnabled = true;
                    };

                    Action popularListaBases = delegate
                    {
                        lbBases.Items.Clear();
                        lbBases.SelectedItem = null;
                        manualBox.Visibility = isD1Mode ? Visibility.Collapsed : Visibility.Visible;

                        if (outrasBases.Count == 0)
                        {
                            TextBlock emptyMsg = new TextBlock();
                            emptyMsg.Text = "Nenhuma outra base cadastrada no TOTVSHub.";
                            emptyMsg.Foreground = UiTheme.TextMuted;
                            emptyMsg.Margin = new Thickness(12);
                            lbBases.Items.Add(emptyMsg);
                            atualizarValidacaoSelecao();
                            return;
                        }

                        foreach (AmbienteInfo outro in outrasBases)
                        {
                            string verOutro = DetectarVersaoDiagnosticsJson(outro);
                            bool versaoIncompativel = !string.IsNullOrEmpty(versaoDestino) &&
                                                      !string.IsNullOrEmpty(verOutro) &&
                                                      !string.Equals(versaoDestino, verOutro, StringComparison.OrdinalIgnoreCase);

                            bool temArquivo = false;
                            string badgeText = "Inexistente";

                            if (isD1Mode)
                            {
                                string outroD1Dir = ObterPastaD1AppData(outro);
                                string[] rpos = Directory.Exists(outroD1Dir) ? Directory.GetFiles(outroD1Dir, "*.rpo") : new string[0];
                                temArquivo = rpos.Length > 0;
                                if (temArquivo)
                                {
                                    long sz = 0;
                                    try { sz = new FileInfo(rpos[0]).Length; } catch { }
                                    badgeText = string.Format("✓ D-1 ({0})", FormatarTamanhoRpo(sz));
                                }
                            }
                            else
                            {
                                string outroApo = LocalizarPastaApo(outro);
                                string rpoBase = LocalizarRpoBaseAtual(outroApo, "tttm120.rpo");
                                temArquivo = !string.IsNullOrEmpty(rpoBase) && File.Exists(rpoBase);
                                if (temArquivo)
                                {
                                    long sz = 0;
                                    try { sz = new FileInfo(rpoBase).Length; } catch { }
                                    badgeText = string.Format("✓ {0} ({1})", Path.GetFileName(rpoBase), FormatarTamanhoRpo(sz));
                                }
                            }

                            Border itemCard = new Border();
                            itemCard.Tag = outro;
                            itemCard.Padding = new Thickness(10, 8, 10, 8);
                            itemCard.Margin = new Thickness(0, 2, 0, 2);

                            Grid itemGrid = new Grid();
                            itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                            itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                            StackPanel itemInfo = new StackPanel();
                            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };
                            TextBlock itemNome = new TextBlock();
                            itemNome.Text = outro.NomeIni;
                            itemNome.FontWeight = FontWeights.SemiBold;
                            itemNome.Foreground = UiTheme.TextPrimary;
                            titleLine.Children.Add(itemNome);

                            if (!string.IsNullOrEmpty(verOutro))
                            {
                                Border verPill = new Border();
                                verPill.CornerRadius = new CornerRadius(4);
                                verPill.Padding = new Thickness(5, 1, 5, 1);
                                verPill.Margin = new Thickness(8, 0, 0, 0);
                                verPill.Background = versaoIncompativel ? UiTheme.BrushFromHex("#450A0A") : UiTheme.TagBg;
                                TextBlock verTxt = new TextBlock();
                                verTxt.Text = versaoIncompativel ? ("⛔ " + verOutro) : verOutro;
                                verTxt.FontSize = 10;
                                verTxt.FontWeight = FontWeights.Bold;
                                verTxt.Foreground = versaoIncompativel ? UiTheme.AccentRed : UiTheme.AccentLightBlue;
                                verPill.Child = verTxt;
                                titleLine.Children.Add(verPill);
                            }

                            itemInfo.Children.Add(titleLine);

                            TextBlock itemDir = new TextBlock();
                            itemDir.Text = outro.AppDir;
                            itemDir.FontSize = 10;
                            itemDir.Foreground = UiTheme.TextMuted;
                            itemInfo.Children.Add(itemDir);
                            Grid.SetColumn(itemInfo, 0);
                            itemGrid.Children.Add(itemInfo);

                            Border badge = new Border();
                            badge.CornerRadius = new CornerRadius(4);
                            badge.Padding = new Thickness(6, 2, 6, 2);
                            badge.VerticalAlignment = VerticalAlignment.Center;
                            badge.HorizontalAlignment = HorizontalAlignment.Right;
                            badge.Background = temArquivo ? UiTheme.BrushFromHex("#064E3B") : UiTheme.BrushFromHex("#450A0A");

                            TextBlock txtBadge = new TextBlock();
                            txtBadge.Text = badgeText;
                            txtBadge.FontSize = 10.5;
                            txtBadge.Foreground = temArquivo ? UiTheme.AccentGreen : UiTheme.AccentRed;
                            badge.Child = txtBadge;
                            Grid.SetColumn(badge, 1);
                            itemGrid.Children.Add(badge);

                            itemCard.Child = itemGrid;

                            ListBoxItem lbi = new ListBoxItem();
                            lbi.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                            lbi.Content = itemCard;
                            lbi.Tag = temArquivo;
                            lbBases.Items.Add(lbi);
                        }

                        atualizarValidacaoSelecao();
                    };

                    btnModeRpo.Click += delegate
                    {
                        isD1Mode = false;
                        btnModeRpo.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                        btnModeD1.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
                        popularListaBases();
                    };

                    btnModeD1.Click += delegate
                    {
                        isD1Mode = true;
                        manualRpoPath = null;
                        lblManualFile.Text = "Ou selecione um arquivo .rpo diretamente do computador...";
                        lblManualFile.Foreground = UiTheme.TextMuted;
                        btnModeD1.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                        btnModeRpo.Background = UiTheme.BrushFromHex(UiTheme.NeutralBtnHex);
                        popularListaBases();
                    };

                    btnPickManualRpo.Click += delegate
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Title = "Selecionar arquivo RPO (.rpo)";
                        ofd.Filter = "Arquivos RPO (*.rpo)|*.rpo";
                        ofd.CheckFileExists = true;
                        if (ofd.ShowDialog(dlg) == true && File.Exists(ofd.FileName))
                        {
                            manualRpoPath = ofd.FileName;
                            lbBases.SelectedItem = null;
                            long sz = 0;
                            try { sz = new FileInfo(manualRpoPath).Length; } catch { }
                            lblManualFile.Text = string.Format("{0} ({1})", Path.GetFileName(manualRpoPath), FormatarTamanhoRpo(sz));
                            lblManualFile.Foreground = UiTheme.AccentGreen;
                            atualizarValidacaoSelecao();
                        }
                    };

                    lbBases.SelectionChanged += delegate
                    {
                        if (lbBases.SelectedItem != null)
                        {
                            manualRpoPath = null;
                            lblManualFile.Text = "Ou selecione um arquivo .rpo diretamente do computador...";
                            lblManualFile.Foreground = UiTheme.TextMuted;
                        }
                        atualizarValidacaoSelecao();
                    };

                    btnConfirm.Click += delegate
                    {
                        if (!btnConfirm.IsEnabled) return;

                        string apoDest = LocalizarPastaApo(amb);
                        if (string.IsNullOrEmpty(apoDest) || !Directory.Exists(apoDest))
                        {
                            StyledDialog.Info(dlg, "TOTVSHub", "Não foi possível localizar a pasta /apo do ambiente destino.");
                            return;
                        }

                        try
                        {
                            if (!isD1Mode && !string.IsNullOrEmpty(manualRpoPath) && File.Exists(manualRpoPath) && lbBases.SelectedItem == null)
                            {
                                long srcSz = new FileInfo(manualRpoPath).Length;
                                string currentDestRpo = LocalizarRpoBaseAtual(apoDest, Path.GetFileName(manualRpoPath));
                                string destName = !string.IsNullOrEmpty(currentDestRpo) ? Path.GetFileName(currentDestRpo) : Path.GetFileName(manualRpoPath);
                                string destPath = Path.Combine(apoDest, destName);
                                string destInfo = File.Exists(destPath)
                                    ? string.Format("{0} ({1})", destName, FormatarTamanhoRpo(new FileInfo(destPath).Length))
                                    : destName;

                                bool ok = StyledDialog.AskYesNo(
                                    dlg,
                                    "Confirmar Substituição de RPO",
                                    string.Format("Deseja substituir o RPO de {0} pelo arquivo selecionado?", amb.NomeIni),
                                    string.Format("• Origem: {0} ({1})\n• Destino: {2}\n• Backup anterior será salvo em: totvshub_rpo_old",
                                        Path.GetFileName(manualRpoPath), FormatarTamanhoRpo(srcSz), destInfo),
                                    "Substituir",
                                    "Cancelar");
                                if (!ok) return;

                                if (File.Exists(destPath))
                                    CriarBackupEmPastaOld(destPath, apoDest, "totvshub_rpo_old");

                                File.Copy(manualRpoPath, destPath, true);
                                MarcarNecessitaReinicio(amb);
                                StyledDialog.Info(dlg, "RPO Substituído", string.Format("RPO de {0} atualizado com sucesso!\nBackup salvo em totvshub_rpo_old.", amb.NomeIni));
                                NotificarWindows("RPO Substituído", string.Format("RPO de {0} atualizado com sucesso.", amb.NomeIni));
                                dlg.Close();
                                return;
                            }

                            ListBoxItem selected = lbBases.SelectedItem as ListBoxItem;
                            if (selected == null) return;
                            Border card = selected.Content as Border;
                            AmbienteInfo fonteAmb = card != null ? card.Tag as AmbienteInfo : null;
                            if (fonteAmb == null) return;

                            string versaoOrigem = DetectarVersaoDiagnosticsJson(fonteAmb);
                            if (!string.IsNullOrEmpty(versaoDestino) && !string.IsNullOrEmpty(versaoOrigem) &&
                                !string.Equals(versaoDestino, versaoOrigem, StringComparison.OrdinalIgnoreCase))
                            {
                                StyledDialog.Info(dlg, "Versões Incompatíveis", "Não é permitido substituir RPO entre versões diferentes do Protheus.");
                                return;
                            }

                            if (isD1Mode)
                            {
                                string srcD1Dir = ObterPastaD1AppData(fonteAmb);
                                string dstD1Dir = ObterPastaD1AppData(amb);
                                string[] srcRpos = Directory.Exists(srcD1Dir) ? Directory.GetFiles(srcD1Dir, "*.rpo") : new string[0];
                                if (srcRpos.Length == 0)
                                {
                                    StyledDialog.Info(dlg, "TOTVSHub", "A base de origem não possui arquivos D-1 para copiar.");
                                    return;
                                }

                                long srcSz = new FileInfo(srcRpos[0]).Length;
                                bool ok = StyledDialog.AskYesNo(
                                    dlg,
                                    "Confirmar Troca de D-1",
                                    string.Format("Deseja copiar o D-1 de '{0}' para '{1}'?", fonteAmb.NomeIni, amb.NomeIni),
                                    string.Format("• Arquivo: {0} ({1})\n• Versão origem: {2} | Versão destino: {3}\n• Backup do RPO anterior será salvo em totvshub_rpo_old.",
                                        Path.GetFileName(srcRpos[0]), FormatarTamanhoRpo(srcSz),
                                        versaoOrigem ?? "Desconhecida", versaoDestino ?? "Desconhecida"),
                                    "Confirmar",
                                    "Cancelar");
                                if (!ok) return;

                                if (!Directory.Exists(dstD1Dir)) Directory.CreateDirectory(dstD1Dir);
                                foreach (string oldDst in Directory.GetFiles(dstD1Dir, "*.rpo"))
                                {
                                    CriarBackupEmPastaOld(oldDst, apoDest, "totvshub_rpo_old");
                                    try { File.Delete(oldDst); } catch { }
                                }

                                foreach (string f in Directory.GetFiles(srcD1Dir))
                                {
                                    File.Copy(f, Path.Combine(dstD1Dir, Path.GetFileName(f)), true);
                                }

                                if (ObterD1Ativos().Contains(amb.AppDir))
                                {
                                    string[] dstRpos = Directory.GetFiles(dstD1Dir, "*.rpo");
                                    if (dstRpos.Length > 0)
                                    {
                                        string targetRpo = Path.Combine(apoDest, Path.GetFileName(dstRpos[0]));
                                        if (File.Exists(targetRpo))
                                            CriarBackupEmPastaOld(targetRpo, apoDest, "totvshub_rpo_old");
                                        File.Copy(dstRpos[0], targetRpo, true);
                                        MarcarNecessitaReinicio(amb);
                                    }
                                }

                                StyledDialog.Info(dlg, "D-1 Substituído", string.Format("Repositório D-1 copiado de '{0}' para '{1}' com sucesso!", fonteAmb.NomeIni, amb.NomeIni));
                                NotificarWindows("D-1 Substituído", string.Format("D-1 copiado de {0} para {1}.", fonteAmb.NomeIni, amb.NomeIni));
                                dlg.Close();
                            }
                            else
                            {
                                string srcApo = LocalizarPastaApo(fonteAmb);
                                string srcRpo = LocalizarRpoBaseAtual(srcApo, "tttm120.rpo");
                                if (string.IsNullOrEmpty(srcRpo) || !File.Exists(srcRpo))
                                {
                                    StyledDialog.Info(dlg, "TOTVSHub", "Não foi possível localizar o RPO padrão da base selecionada.");
                                    return;
                                }

                                string currentDestRpo = LocalizarRpoBaseAtual(apoDest, Path.GetFileName(srcRpo));
                                string destName = !string.IsNullOrEmpty(currentDestRpo) ? Path.GetFileName(currentDestRpo) : Path.GetFileName(srcRpo);
                                string destPath = Path.Combine(apoDest, destName);

                                long srcSz = new FileInfo(srcRpo).Length;
                                string destSzTxt = File.Exists(destPath) ? FormatarTamanhoRpo(new FileInfo(destPath).Length) : "novo arquivo";

                                bool ok = StyledDialog.AskYesNo(
                                    dlg,
                                    "Confirmar Substituição de RPO",
                                    string.Format("Deseja substituir o RPO de '{0}' pelo RPO de '{1}'?", amb.NomeIni, fonteAmb.NomeIni),
                                    string.Format("• Origem: {0} ({1}) — Versão: {2}\n• Destino: {3} ({4}) — Versão: {5}\n• Backup automático será salvo em: {6}",
                                        Path.GetFileName(srcRpo), FormatarTamanhoRpo(srcSz), versaoOrigem ?? "Desconhecida",
                                        destName, destSzTxt, versaoDestino ?? "Desconhecida",
                                        Path.Combine(apoDest, "totvshub_rpo_old")),
                                    "Substituir",
                                    "Cancelar");
                                if (!ok) return;

                                if (File.Exists(destPath))
                                    CriarBackupEmPastaOld(destPath, apoDest, "totvshub_rpo_old");

                                File.Copy(srcRpo, destPath, true);
                                MarcarNecessitaReinicio(amb);

                                StyledDialog.Info(dlg, "RPO Substituído", string.Format("RPO de '{0}' substituído com sucesso!\nBackup anterior salvo em totvshub_rpo_old.", amb.NomeIni));
                                NotificarWindows("RPO Substituído", string.Format("RPO de {0} substituído pelo de {1}.", amb.NomeIni, fonteAmb.NomeIni));
                                dlg.Close();
                            }
                        }
                        catch (Exception ex)
                        {
                            StyledDialog.Info(dlg, "Erro na Substituição", "Não foi possível substituir o RPO: " + ex.Message, "Se o AppServer estiver em execução, pare o serviço antes de substituir o RPO.");
                        }
                    };

                    popularListaBases();

                    shell.Child = g;
                    dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
                    dlg.ShowDialog();
                }

        private void AbrirTelaFontesD1(AmbienteInfo amb)
                {
                    string d1Dir = ObterPastaD1AppData(amb);
                    string[] csvFiles = Directory.Exists(d1Dir) ? Directory.GetFiles(d1Dir, "*.csv") : new string[0];
        
                    
                    if (csvFiles.Length == 0)
                    {
                        string legacyDir = Path.Combine(amb.AppDir ?? "", "totvshub_d1");
                        if (Directory.Exists(legacyDir))
                            csvFiles = Directory.GetFiles(legacyDir, "*.csv");
                    }
        
                    if (csvFiles.Length == 0)
                    {
                        bool res = StyledDialog.AskYesNo(this, "TOTVSHub - Fontes D-1", string.Format("Nenhum arquivo CSV de fontes foi encontrado no repositório D-1 de '{0}'.\n\nDeseja realizar o download do D-1 agora?", amb.NomeIni));
                        if (res)
                        {
                            PerguntarBaixarOuInformarD1(amb, false);
                        }
                        return;
                    }
        
                    string csvPath = csvFiles[0];
                    string csvName = Path.GetFileName(csvPath);
                    DateTime csvDate = File.GetLastWriteTime(csvPath);
        
                    
                    List<string[]> rows = new List<string[]>();
                    try
                    {
                        string[] lines = File.ReadAllLines(csvPath);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i].Trim();
                            if (string.IsNullOrEmpty(line)) continue;
        
                            string[] parts;
                            if (line.Contains(";")) parts = line.Split(';');
                            else if (line.Contains(",")) parts = line.Split(',');
                            else if (line.Contains("\t")) parts = line.Split('\t');
                            else parts = new string[] { line, "", "" };
        
                            string col0 = parts.Length > 0 ? parts[0].Trim() : "";
                            string col1 = parts.Length > 1 ? parts[1].Trim() : "";
                            string col2 = parts.Length > 2 ? parts[2].Trim() : "";
        
                            rows.Add(new string[] { col0, col1, col2 });
                        }
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "TOTVSHub", "Erro ao ler arquivo CSV: " + ex.Message);
                        return;
                    }
        
                    Window dlg = new Window();
                    dlg.Title = string.Format("{0} - D-1 ({1:dd/MM/yyyy})", amb.NomeIni, csvDate);
                    dlg.Width = 760;
                    dlg.Height = 560;
                    dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dlg.Owner = this;
                    dlg.Background = UiTheme.BgWindow;
        
                    Border shell = new Border();
                    shell.Padding = new Thickness(20);
                    shell.Background = UiTheme.BgWindow;
        
                    Grid g = new Grid();
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); 
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); 
                    g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); 
                    g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); 
        
                    
                    DockPanel headDock = new DockPanel();
                    headDock.Margin = new Thickness(0, 0, 0, 14);
        
                    StackPanel titleGroup = new StackPanel();
                    TextBlock title = new TextBlock();
                    title.Text = string.Format("Fontes do Repositório D-1 - {0}", amb.NomeIni);
                    title.FontSize = 16;
                    title.FontWeight = FontWeights.Bold;
                    title.Foreground = UiTheme.TextPrimary;
                    titleGroup.Children.Add(title);
        
                    TextBlock sub = new TextBlock();
                    sub.Text = string.Format("Arquivo: {0} • Modificado em: {1:dd/MM/yyyy HH:mm}", csvName, csvDate);
                    sub.FontSize = 11;
                    sub.Foreground = UiTheme.TextSecondary;
                    sub.Margin = new Thickness(0, 2, 0, 0);
                    titleGroup.Children.Add(sub);
        
                    headDock.Children.Add(titleGroup);
                    Grid.SetRow(headDock, 0);
                    g.Children.Add(headDock);
        
                    
                    Grid searchGrid = new Grid();
                    searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    searchGrid.Margin = new Thickness(0, 0, 0, 10);
        
                    Border searchBorder = new Border();
                    searchBorder.Background = UiTheme.BgCard;
                    searchBorder.BorderBrush = UiTheme.BorderSubtle;
                    searchBorder.BorderThickness = new Thickness(1);
                    searchBorder.CornerRadius = new CornerRadius(6);
                    searchBorder.Padding = new Thickness(8, 4, 8, 4);
        
                    Grid sInner = new Grid();
                    sInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    sInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        
                    UIElement sIcon = UiTheme.CreateSearchIcon();
                    Grid.SetColumn(sIcon, 0);
                    sInner.Children.Add(sIcon);
        
                    TextBox txtSearch = new TextBox();
                    txtSearch.Background = Brushes.Transparent;
                    txtSearch.BorderThickness = new Thickness(0);
                    txtSearch.Foreground = UiTheme.TextPrimary;
                    txtSearch.FontSize = 12;
                    txtSearch.Margin = new Thickness(8, 0, 0, 0);
                    txtSearch.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(txtSearch, 1);
                    sInner.Children.Add(txtSearch);
        
                    searchBorder.Child = sInner;
                    Grid.SetColumn(searchBorder, 0);
                    searchGrid.Children.Add(searchBorder);
        
                    TextBlock txtTotal = new TextBlock();
                    txtTotal.Text = string.Format("Total: {0:N0} fontes", rows.Count);
                    txtTotal.Foreground = UiTheme.AccentLightBlue;
                    txtTotal.FontSize = 12;
                    txtTotal.FontWeight = FontWeights.SemiBold;
                    txtTotal.VerticalAlignment = VerticalAlignment.Center;
                    txtTotal.Margin = new Thickness(12, 0, 0, 0);
                    Grid.SetColumn(txtTotal, 1);
                    searchGrid.Children.Add(txtTotal);
        
                    Grid.SetRow(searchGrid, 1);
                    g.Children.Add(searchGrid);
        
                    
                    ListView lv = new ListView();
                    lv.Background = UiTheme.BgCard;
                    lv.BorderBrush = UiTheme.BorderSubtle;
                    lv.BorderThickness = new Thickness(1);
                    lv.Foreground = UiTheme.TextPrimary;
        
                    GridView gv = new GridView();
                    gv.Columns.Add(new GridViewColumn { Header = "Nome do Fonte / Programa", Width = 280, DisplayMemberBinding = new System.Windows.Data.Binding("[0]") });
                    gv.Columns.Add(new GridViewColumn { Header = "Data / Modificação", Width = 180, DisplayMemberBinding = new System.Windows.Data.Binding("[1]") });
                    gv.Columns.Add(new GridViewColumn { Header = "Informações Adicionais", Width = 220, DisplayMemberBinding = new System.Windows.Data.Binding("[2]") });
                    lv.View = gv;
        
                    Action atualizarLista = delegate
                    {
                        string query = (txtSearch.Text ?? "").Trim().ToLowerInvariant();
                        lv.Items.Clear();
        
                        int count = 0;
                        for (int i = 0; i < rows.Count; i++)
                        {
                            string[] r = rows[i];
                            if (string.IsNullOrEmpty(query) ||
                                r[0].ToLowerInvariant().Contains(query) ||
                                r[1].ToLowerInvariant().Contains(query) ||
                                r[2].ToLowerInvariant().Contains(query))
                            {
                                lv.Items.Add(r);
                                count++;
                            }
                        }
                        txtTotal.Text = string.Format("Exibindo {0:N0} de {1:N0} fontes", count, rows.Count);
                    };
        
                    txtSearch.TextChanged += delegate { atualizarLista(); };
                    atualizarLista();
        
                    Grid.SetRow(lv, 2);
                    g.Children.Add(lv);
        
                    
                    DockPanel bRow = new DockPanel();
                    bRow.Margin = new Thickness(0, 10, 0, 0);
        
                    Button btnCopyList = UiTheme.CreateActionButton("Copiar Lista Filtrada", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnCopyList.Height = 32;
                    btnCopyList.Padding = new Thickness(14, 0, 14, 0);
                    btnCopyList.Click += delegate
                    {
                        try
                        {
                            StringBuilder sb = new StringBuilder();
                            foreach (string[] r in lv.Items)
                            {
                                sb.AppendLine(string.Join("\t", r));
                            }
                            Clipboard.SetDataObject(sb.ToString().TrimEnd(), true);
                            StyledDialog.Info(dlg, "TOTVSHub", "Lista de fontes copiada para a área de transferência!");
                        }
                        catch { }
                    };
                    DockPanel.SetDock(btnCopyList, Dock.Left);
                    bRow.Children.Add(btnCopyList);
        
                    Button btnOpenFolder = UiTheme.CreateActionButton("📂 Abrir", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnOpenFolder.Height = 32;
                    btnOpenFolder.Padding = new Thickness(14, 0, 14, 0);
                    btnOpenFolder.Margin = new Thickness(8, 0, 0, 0);
                    btnOpenFolder.Click += delegate
                    {
                        AbrirNoExplorer(Path.GetDirectoryName(csvPath));
                    };
                    DockPanel.SetDock(btnOpenFolder, Dock.Left);
                    bRow.Children.Add(btnOpenFolder);
        
                    Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnClose.Height = 32;
                    btnClose.Padding = new Thickness(18, 0, 18, 0);
                    btnClose.HorizontalAlignment = HorizontalAlignment.Right;
                    DockPanel.SetDock(btnClose, Dock.Right);
                    btnClose.Click += delegate { dlg.Close(); };
                    bRow.Children.Add(btnClose);
        
                    Grid.SetRow(bRow, 3);
                    g.Children.Add(bRow);
        
                    shell.Child = g;
                    dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
                    dlg.ShowDialog();
                }
    }
}
