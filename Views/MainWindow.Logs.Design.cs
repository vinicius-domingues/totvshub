using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        public void AbrirTelaCompletaLogs(string serviceOrigin, string folderPath, int pid, string logTypeHint, string initialFilter = null)
        {
            _isInDashboardView = false;
            _previousTabBeforeLogs = _currentTab;

            _activeLogServiceOrigin = !string.IsNullOrEmpty(serviceOrigin) ? serviceOrigin : "Serviço";
            _activeLogFolderPath = folderPath;
            _activeLogTypeHint = logTypeHint;
            _activeLogPid = pid;
            _activeLogAutoScroll = true;
            _logQuickChipFilter = !string.IsNullOrWhiteSpace(initialFilter) ? initialFilter.Trim() : "";
            _logActiveTagFilters.Clear();
            if (!string.IsNullOrEmpty(_logQuickChipFilter))
                _logActiveTagFilters.Add(_logQuickChipFilter);
            _activeLogLastFileLength = 0;
            _activeLogLastWriteTime = DateTime.MinValue;
            _activeLogLastCpuTime = TimeSpan.Zero;
            _activeLogLastCpuSample = DateTime.MinValue;
            _cpuHistory.Clear();
            _ramHistory.Clear();

            PararTimerLogs();

            List<string> logFiles = DescobrirArquivosDeLog(folderPath, logTypeHint);
            _activeLogFilePath = logFiles.FirstOrDefault();

            Grid rootGrid = new Grid();
            RowDefinition rowTop = new RowDefinition(); rowTop.Height = GridLength.Auto;
            RowDefinition rowBreadcrumb = new RowDefinition(); rowBreadcrumb.Height = GridLength.Auto;
            RowDefinition rowMetrics = new RowDefinition(); rowMetrics.Height = GridLength.Auto;
            RowDefinition rowSearch = new RowDefinition(); rowSearch.Height = GridLength.Auto;
            RowDefinition rowLogTabs = new RowDefinition(); rowLogTabs.Height = GridLength.Auto;
            RowDefinition rowConsole = new RowDefinition(); rowConsole.Height = new GridLength(1, GridUnitType.Star);

            rootGrid.RowDefinitions.Add(rowTop);
            rootGrid.RowDefinitions.Add(rowBreadcrumb);
            rootGrid.RowDefinitions.Add(rowMetrics);
            rootGrid.RowDefinitions.Add(rowSearch);
            rootGrid.RowDefinitions.Add(rowLogTabs);
            rootGrid.RowDefinitions.Add(rowConsole);

            StackPanel titleLeft = CreateBrandHeaderWithTabs(_currentTab);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border breadcrumbBar = new Border();
            breadcrumbBar.Background = UiTheme.BgHeader;
            breadcrumbBar.BorderBrush = UiTheme.BorderSubtle;
            breadcrumbBar.BorderThickness = new Thickness(0, 0, 0, 1);
            breadcrumbBar.Padding = new Thickness(20, 10, 20, 10);

            Grid headGrid = new Grid();
            ColumnDefinition cLeft = new ColumnDefinition(); cLeft.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition cSpacer = new ColumnDefinition(); cSpacer.Width = new GridLength(12);
            ColumnDefinition cRight = new ColumnDefinition(); cRight.Width = GridLength.Auto;
            headGrid.ColumnDefinitions.Add(cLeft);
            headGrid.ColumnDefinitions.Add(cSpacer);
            headGrid.ColumnDefinitions.Add(cRight);

            Grid breadcrumbLeft = new Grid();
            breadcrumbLeft.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            breadcrumbLeft.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            breadcrumbLeft.VerticalAlignment = VerticalAlignment.Center;

            Button btnBack = UiTheme.CreateActionButton("← Voltar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBack.Height = 28;
            btnBack.Padding = new Thickness(10, 0, 10, 0);
            btnBack.Margin = new Thickness(0, 0, 14, 0);
            btnBack.FontSize = 11;
            btnBack.FontWeight = FontWeights.SemiBold;
            btnBack.VerticalAlignment = VerticalAlignment.Center;
            btnBack.ToolTip = "Voltar para a tela anterior";
            btnBack.Click += delegate
            {
                PararTimerLogs();
                SwitchToTab(_previousTabBeforeLogs);
            };
            Grid.SetColumn(btnBack, 0);
            breadcrumbLeft.Children.Add(btnBack);

            StackPanel titleAndPathStack = new StackPanel();
            titleAndPathStack.VerticalAlignment = VerticalAlignment.Center;

            StackPanel breadcrumbStack = new StackPanel();
            breadcrumbStack.Orientation = Orientation.Horizontal;
            breadcrumbStack.VerticalAlignment = VerticalAlignment.Center;

            TextBlock txtBaseName = new TextBlock();
            txtBaseName.Text = _activeLogServiceOrigin;
            txtBaseName.Foreground = UiTheme.TextPrimary;
            txtBaseName.FontSize = 14;
            txtBaseName.FontWeight = FontWeights.Bold;
            txtBaseName.VerticalAlignment = VerticalAlignment.Center;
            breadcrumbStack.Children.Add(txtBaseName);

            TextBlock txtSep = new TextBlock();
            txtSep.Text = "  ›  ";
            txtSep.Foreground = UiTheme.TextMuted;
            txtSep.FontSize = 14;
            txtSep.FontWeight = FontWeights.Bold;
            txtSep.VerticalAlignment = VerticalAlignment.Center;
            breadcrumbStack.Children.Add(txtSep);

            _logsBreadcrumbSub = new TextBlock();
            _logsBreadcrumbSub.Text = !string.IsNullOrEmpty(_activeLogFilePath) ? Path.GetFileName(_activeLogFilePath) : "Sem logs disponíveis";
            _logsBreadcrumbSub.Foreground = UiTheme.AccentLightBlue;
            _logsBreadcrumbSub.FontSize = 14;
            _logsBreadcrumbSub.FontWeight = FontWeights.SemiBold;
            _logsBreadcrumbSub.VerticalAlignment = VerticalAlignment.Center;
            breadcrumbStack.Children.Add(_logsBreadcrumbSub);

            titleAndPathStack.Children.Add(breadcrumbStack);

            _logsBreadcrumbPathDate = new TextBlock();
            _logsBreadcrumbPathDate.FontSize = 11;
            _logsBreadcrumbPathDate.Foreground = UiTheme.TextMuted;
            _logsBreadcrumbPathDate.Margin = new Thickness(0, 2, 0, 0);
            _logsBreadcrumbPathDate.TextTrimming = TextTrimming.CharacterEllipsis;
            AtualizarCaminhoEDataLogTelaCompleta(_activeLogFilePath, null);
            titleAndPathStack.Children.Add(_logsBreadcrumbPathDate);

            Grid.SetColumn(titleAndPathStack, 1);
            breadcrumbLeft.Children.Add(titleAndPathStack);

            Grid.SetColumn(breadcrumbLeft, 0);
            headGrid.Children.Add(breadcrumbLeft);

            StackPanel actionsStack = new StackPanel();
            actionsStack.Orientation = Orientation.Horizontal;
            actionsStack.VerticalAlignment = VerticalAlignment.Center;

            Button btnFolder = UiTheme.CreateActionButton(
                UiTheme.CreateFolderIcon(Brushes.White, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnFolder.Width = 32;
            btnFolder.Height = 28;
            btnFolder.Padding = new Thickness(0);
            btnFolder.Margin = new Thickness(0, 0, 6, 0);
            btnFolder.ToolTip = "Abrir pasta de logs no Windows Explorer: " + _activeLogFolderPath;
            btnFolder.Click += delegate
            {
                if (!string.IsNullOrEmpty(_activeLogFolderPath) && Directory.Exists(_activeLogFolderPath))
                    AbrirNoExplorer(_activeLogFolderPath);
            };
            actionsStack.Children.Add(btnFolder);

            Button btnAutoScroll = UiTheme.CreateActionButton(
                UiTheme.CreateScrollIcon(UiTheme.AccentLightBlue, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnAutoScroll.Width = 32;
            btnAutoScroll.Height = 28;
            btnAutoScroll.Padding = new Thickness(0);
            btnAutoScroll.Margin = new Thickness(0, 0, 6, 0);
            btnAutoScroll.ToolTip = "Rolagem automática para novas linhas (Ativa)";
            btnAutoScroll.Click += delegate
            {
                _activeLogAutoScroll = !_activeLogAutoScroll;
                btnAutoScroll.ToolTip = _activeLogAutoScroll ? "Rolagem automática (Ativa)" : "Rolagem automática (Pausada)";
                if (_activeLogAutoScroll && _logsConsoleTextBox != null)
                {
                    _logsConsoleTextBox.ScrollToEnd();
                }
            };
            actionsStack.Children.Add(btnAutoScroll);

            Button btnDownload = UiTheme.CreateActionButton(
                UiTheme.CreateDownloadIcon(Brushes.White, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnDownload.Width = 32;
            btnDownload.Height = 28;
            btnDownload.Padding = new Thickness(0);
            btnDownload.Margin = new Thickness(0, 0, 6, 0);
            btnDownload.ToolTip = "Baixar / Salvar log em arquivo";
            btnDownload.Click += delegate
            {
                ExportarArquivoLogAtual();
            };
            actionsStack.Children.Add(btnDownload);

            Button btnCopyAll = UiTheme.CreateActionButton(
                UiTheme.CreateCopyIcon(Brushes.White, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnCopyAll.Width = 32;
            btnCopyAll.Height = 28;
            btnCopyAll.Padding = new Thickness(0);
            btnCopyAll.Margin = new Thickness(0, 0, 6, 0);
            btnCopyAll.ToolTip = "Copiar todas as linhas visíveis para a área de transferência";
            btnCopyAll.Click += delegate
            {
                CopiarTextoLogParaClipboard();
            };
            actionsStack.Children.Add(btnCopyAll);

            Button btnOpenNotepad = UiTheme.CreateActionButton(
                UiTheme.CreatePencilIcon(Brushes.White, 14),
                UiTheme.NeutralBtnHex,
                UiTheme.NeutralBtnHoverHex);
            btnOpenNotepad.Width = 32;
            btnOpenNotepad.Height = 28;
            btnOpenNotepad.Padding = new Thickness(0);
            btnOpenNotepad.Margin = new Thickness(0, 0, 6, 0);
            btnOpenNotepad.ToolTip = "Abrir arquivo completo no editor de texto padrão";
            btnOpenNotepad.Click += delegate
            {
                AbrirLogNoEditorExterno();
            };
            actionsStack.Children.Add(btnOpenNotepad);

            Button btnTruncate = UiTheme.CreateActionButton(
                UiTheme.CreateBroomIcon(Brushes.White, 14),
                "#B45309",
                "#D97706");
            btnTruncate.Width = 32;
            btnTruncate.Height = 28;
            btnTruncate.Padding = new Thickness(0);
            btnTruncate.Margin = new Thickness(0, 0, 6, 0);
            btnTruncate.ToolTip = "Truncar / Arquivar log atual (1 clique)";
            btnTruncate.Click += delegate
            {
                TruncarOuArquivarLogAtual();
            };
            actionsStack.Children.Add(btnTruncate);

            Button btnAddLog = UiTheme.CreateActionButton(
                "+",
                UiTheme.PrimaryBlueHex,
                UiTheme.PrimaryBlueHoverHex);
            btnAddLog.Width = 32;
            btnAddLog.Height = 28;
            btnAddLog.Padding = new Thickness(0);
            btnAddLog.FontSize = 16;
            btnAddLog.FontWeight = FontWeights.Bold;
            btnAddLog.ToolTip = "Acrescentar monitoramento de arquivo de log";
            btnAddLog.Click += delegate
            {
                AdicionarArquivoLogMonitorado();
            };
            actionsStack.Children.Add(btnAddLog);

            Grid.SetColumn(actionsStack, 2);
            headGrid.Children.Add(actionsStack);

            breadcrumbBar.Child = headGrid;
            Grid.SetRow(breadcrumbBar, 1);
            rootGrid.Children.Add(breadcrumbBar);

            Border metricsBar = BuildLogMetricsCards();
            Grid.SetRow(metricsBar, 2);
            rootGrid.Children.Add(metricsBar);

            Border searchBar = new Border();
            searchBar.Background = UiTheme.BgWindow;
            searchBar.Padding = new Thickness(20, 2, 20, 8);

            Border searchContainer = new Border();
            searchContainer.Background = UiTheme.BgInput;
            searchContainer.BorderBrush = UiTheme.BorderSubtle;
            searchContainer.BorderThickness = new Thickness(1);
            searchContainer.CornerRadius = new CornerRadius(6);
            searchContainer.Padding = new Thickness(12, 4, 12, 4);
            searchContainer.Height = 30;

            DockPanel searchDock = new DockPanel();
            UIElement searchIcon = UiTheme.CreateSearchIcon();
            DockPanel.SetDock(searchIcon, Dock.Left);
            searchDock.Children.Add(searchIcon);

            Grid searchInner = new Grid();
            TextBlock searchPlaceholder = new TextBlock();
            searchPlaceholder.Text = "Digite aqui o trecho do log para procurar...";
            searchPlaceholder.Foreground = UiTheme.TextMuted;
            searchPlaceholder.FontSize = 12;
            searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            searchPlaceholder.IsHitTestVisible = false;

            _logSearchBox = new TextBox();
            _logSearchBox.Background = Brushes.Transparent;
            _logSearchBox.Foreground = UiTheme.TextPrimary;
            _logSearchBox.CaretBrush = UiTheme.TextPrimary;
            _logSearchBox.BorderThickness = new Thickness(0);
            _logSearchBox.FontSize = 12;
            _logSearchBox.VerticalAlignment = VerticalAlignment.Center;
            _logSearchBox.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(_logSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                FiltrarLinhasLogVisiveis(_logSearchBox.Text);
            };

            searchInner.Children.Add(searchPlaceholder);
            searchInner.Children.Add(_logSearchBox);
            searchDock.Children.Add(searchInner);
            searchContainer.Child = searchDock;

            StackPanel searchStack = new StackPanel();
            searchStack.Children.Add(searchContainer);

            DockPanel chipsBarDock = new DockPanel();
            chipsBarDock.Margin = new Thickness(0, 7, 0, 0);

            // Direita: campo + botao "+ Tag" para acrescentar novas tags globalmente (salvo para todos ambientes)
            StackPanel rightTagControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 4)
            };

            TextBox txtQuickAddTag = new TextBox
            {
                Width = 132,
                Height = 24,
                FontSize = 11,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 0, 6, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Digite uma nova tag para monitorar em todos os ambientes (ex: LOCK, TIMEOUT)"
            };

            Button btnQuickAddTag = UiTheme.CreateActionButton("+ Tag", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnQuickAddTag.Height = 24;
            btnQuickAddTag.FontSize = 10.5;
            btnQuickAddTag.Padding = new Thickness(9, 0, 9, 0);
            btnQuickAddTag.Margin = new Thickness(5, 0, 0, 0);
            btnQuickAddTag.ToolTip = "Acrescentar tag global (salva para todos os ambientes)";

            rightTagControls.Children.Add(txtQuickAddTag);
            rightTagControls.Children.Add(btnQuickAddTag);
            DockPanel.SetDock(rightTagControls, Dock.Right);
            chipsBarDock.Children.Add(rightTagControls);

            WrapPanel chipsRow = new WrapPanel();
            chipsRow.Orientation = Orientation.Horizontal;
            chipsRow.VerticalAlignment = VerticalAlignment.Center;
            chipsBarDock.Children.Add(chipsRow);

            _logErrorCountBadge = new Border();
            _logErrorCountBadge.Background = UiTheme.TagBg;
            _logErrorCountBadge.BorderBrush = UiTheme.BorderSubtle;
            _logErrorCountBadge.BorderThickness = new Thickness(1);
            _logErrorCountBadge.CornerRadius = new CornerRadius(10);
            _logErrorCountBadge.Padding = new Thickness(8, 2, 8, 2);
            _logErrorCountBadge.Margin = new Thickness(0, 0, 6, 4);
            _logErrorCountBadgeText = new TextBlock();
            _logErrorCountBadgeText.Text = "0 erros";
            _logErrorCountBadgeText.Foreground = UiTheme.TextMuted;
            _logErrorCountBadgeText.FontSize = 10.5;
            _logErrorCountBadgeText.FontWeight = FontWeights.SemiBold;
            _logErrorCountBadge.Child = _logErrorCountBadgeText;

            _logLargeSizeBadge = new Border();
            _logLargeSizeBadge.Background = UiTheme.BrushFromHex("#7F1D1D");
            _logLargeSizeBadge.BorderBrush = UiTheme.AccentRed;
            _logLargeSizeBadge.BorderThickness = new Thickness(1);
            _logLargeSizeBadge.CornerRadius = new CornerRadius(10);
            _logLargeSizeBadge.Padding = new Thickness(8, 2, 8, 2);
            _logLargeSizeBadge.Margin = new Thickness(0, 0, 0, 4);
            _logLargeSizeBadge.Cursor = Cursors.Hand;
            _logLargeSizeBadge.Visibility = Visibility.Collapsed;
            _logLargeSizeBadge.ToolTip = "Este log ultrapassou 100 MB. Clique para arquivar/truncar agora.";
            TextBlock bigTxt = new TextBlock();
            bigTxt.Text = "⚠ Log > 100 MB (Clique para limpar)";
            bigTxt.Foreground = Brushes.White;
            bigTxt.FontSize = 10.5;
            bigTxt.FontWeight = FontWeights.Bold;
            _logLargeSizeBadge.Child = bigTxt;
            _logLargeSizeBadge.MouseLeftButtonUp += delegate { TruncarOuArquivarLogAtual(); };

            Action rebuildFilterChips = null;
            rebuildFilterChips = delegate
            {
                chipsRow.Children.Clear();

                List<string> quickFiltersList = new List<string> { "" };
                foreach (string ct in (_configuredLogTags ?? ObterLogTagsPadrao()))
                {
                    if (!string.IsNullOrWhiteSpace(ct) && !quickFiltersList.Any(x => string.Equals(x, ct, StringComparison.OrdinalIgnoreCase)))
                        quickFiltersList.Add(ct);
                }
                if (!quickFiltersList.Any(x => string.Equals(x, "REST", StringComparison.OrdinalIgnoreCase)))
                    quickFiltersList.Add("REST");

                foreach (string qf in quickFiltersList)
                {
                    string capVal = qf;
                    bool isAll = string.IsNullOrEmpty(capVal);
                    bool active = isAll
                        ? (_logActiveTagFilters.Count == 0)
                        : _logActiveTagFilters.Contains(capVal);

                    string accentHex = capVal.IndexOf("THREAD", StringComparison.OrdinalIgnoreCase) >= 0 || capVal.IndexOf("FATAL", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "#EF4444"
                        : (capVal.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0 ? "#F97316"
                        : (capVal.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0 ? "#F59E0B" : UiTheme.PrimaryBlueHex));

                    Border chip = new Border();
                    chip.Tag = capVal;
                    chip.BorderThickness = new Thickness(1);
                    chip.CornerRadius = new CornerRadius(10);
                    chip.Padding = new Thickness(9, 2, 9, 2);
                    chip.Margin = new Thickness(0, 0, 6, 4);
                    chip.Cursor = Cursors.Hand;
                    chip.Background = active ? UiTheme.BrushFromHex(accentHex) : UiTheme.TagBg;
                    chip.BorderBrush = active ? UiTheme.BrushFromHex(accentHex) : UiTheme.BorderSubtle;
                    chip.ToolTip = isAll
                        ? "Mostrar todas as linhas (limpar tags selecionadas)"
                        : "Clique para selecionar/desmarcar esta tag (permite selecionar várias tags ao mesmo tempo)";

                    TextBlock ct = new TextBlock();
                    ct.Text = isAll ? "Todos" : (active ? ("✓ " + capVal) : capVal);
                    ct.FontSize = 10.5;
                    ct.FontWeight = FontWeights.SemiBold;
                    ct.Foreground = active ? Brushes.White : UiTheme.TextSecondary;
                    chip.Child = ct;

                    chip.MouseLeftButtonUp += delegate
                    {
                        if (isAll)
                        {
                            _logActiveTagFilters.Clear();
                            _logQuickChipFilter = "";
                        }
                        else
                        {
                            if (_logActiveTagFilters.Contains(capVal))
                                _logActiveTagFilters.Remove(capVal);
                            else
                                _logActiveTagFilters.Add(capVal);
                            _logQuickChipFilter = _logActiveTagFilters.FirstOrDefault() ?? "";
                        }
                        rebuildFilterChips();
                        FiltrarLinhasLogVisiveis(_logSearchBox != null ? _logSearchBox.Text : "");
                    };

                    chipsRow.Children.Add(chip);
                }

                chipsRow.Children.Add(_logErrorCountBadge);
                chipsRow.Children.Add(_logLargeSizeBadge);
            };
            rebuildFilterChips();

            Action addNewGlobalTag = delegate
            {
                string val = (txtQuickAddTag.Text ?? "").Trim();
                if (string.IsNullOrEmpty(val)) return;
                if (_configuredLogTags == null) _configuredLogTags = ObterLogTagsPadrao();
                if (!_configuredLogTags.Any(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    _configuredLogTags.Add(val);
                    SalvarLogTagsAppData();
                }
                _logActiveTagFilters.Add(val);
                _logQuickChipFilter = val;
                txtQuickAddTag.Text = "";
                rebuildFilterChips();
                FiltrarLinhasLogVisiveis(_logSearchBox != null ? _logSearchBox.Text : "");
                RegistrarUsoFuncionalidade("adicionou tag de log global: " + val);
            };

            btnQuickAddTag.Click += delegate { addNewGlobalTag(); };
            txtQuickAddTag.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.Key == Key.Enter)
                {
                    ev.Handled = true;
                    addNewGlobalTag();
                }
            };

            searchStack.Children.Add(chipsBarDock);
            searchBar.Child = searchStack;

            Grid.SetRow(searchBar, 3);
            rootGrid.Children.Add(searchBar);

            _logTabsHost = new Border();
            _logTabsHost.Background = UiTheme.BgHeader;
            _logTabsHost.BorderBrush = UiTheme.BorderSubtle;
            _logTabsHost.BorderThickness = new Thickness(0, 1, 0, 0);
            _logTabsHost.Padding = new Thickness(20, 6, 20, 0);
            PreencherAbasArquivosLog(_logTabsHost, logFiles);
            Grid.SetRow(_logTabsHost, 4);
            rootGrid.Children.Add(_logTabsHost);

            Border consoleContainer = new Border();
            consoleContainer.Background = UiTheme.BrushFromHex("#060A10");
            consoleContainer.BorderBrush = UiTheme.BorderSubtle;
            consoleContainer.BorderThickness = new Thickness(0, 1, 0, 0);
            consoleContainer.Padding = new Thickness(14, 10, 14, 10);

            _logsConsoleTextBox = new TextBox();
            _logsConsoleTextBox.Background = Brushes.Transparent;
            _logsConsoleTextBox.Foreground = UiTheme.BrushFromHex("#E2E8F0");
            _logsConsoleTextBox.CaretBrush = UiTheme.AccentLightBlue;
            _logsConsoleTextBox.BorderThickness = new Thickness(0);
            _logsConsoleTextBox.FontFamily = new FontFamily("Consolas, Courier New, monospace");
            _logsConsoleTextBox.FontSize = 12;
            _logsConsoleTextBox.IsReadOnly = true;
            _logsConsoleTextBox.TextWrapping = TextWrapping.NoWrap;
            _logsConsoleTextBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _logsConsoleTextBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            _logsConsoleTextBox.AcceptsReturn = true;

            consoleContainer.Child = _logsConsoleTextBox;
            Grid.SetRow(consoleContainer, 5);
            rootGrid.Children.Add(consoleContainer);

            _pageHost.Content = rootGrid;

            RecarregarLogSelecionadoAsync();
            IniciarTimerLogs();
            RegistrarUsoFuncionalidade("abriu logs");
        }

        private Border BuildLogMetricsCards()
        {
            Border bar = new Border();
            bar.Background = UiTheme.BgWindow;
            bar.Padding = new Thickness(20, 10, 20, 8);

            Grid grid = new Grid();
            for (int i = 0; i < 4; i++)
            {
                ColumnDefinition c = new ColumnDefinition();
                c.Width = new GridLength(1, GridUnitType.Star);
                grid.ColumnDefinitions.Add(c);
                if (i < 3)
                {
                    ColumnDefinition spacer = new ColumnDefinition();
                    spacer.Width = new GridLength(12);
                    grid.ColumnDefinitions.Add(spacer);
                }
            }

            _logCardCpuValue = new TextBlock();
            _logCardCpuValue.Text = "0.0%";
            _logCardCpuValue.FontSize = 17;
            _logCardCpuValue.FontWeight = FontWeights.Bold;
            _logCardCpuValue.Foreground = UiTheme.AccentLightBlue;

            _cpuSparklineCanvas = new Canvas();
            _cpuSparklineCanvas.Height = 22;
            _cpuSparklineCanvas.ClipToBounds = true;
            _cpuSparklineCanvas.Margin = new Thickness(0, 4, 0, 0);

            Border cardCpu = CriarCardMetricaComGrafico("CPU", _logCardCpuValue, _cpuSparklineCanvas, "Uso do processador pelo serviço em tempo real");
            Grid.SetColumn(cardCpu, 0);
            grid.Children.Add(cardCpu);

            _logCardRamValue = new TextBlock();
            _logCardRamValue.Text = "0 MB";
            _logCardRamValue.FontSize = 17;
            _logCardRamValue.FontWeight = FontWeights.Bold;
            _logCardRamValue.Foreground = UiTheme.AccentGreen;

            _ramSparklineCanvas = new Canvas();
            _ramSparklineCanvas.Height = 22;
            _ramSparklineCanvas.ClipToBounds = true;
            _ramSparklineCanvas.Margin = new Thickness(0, 4, 0, 0);

            Border cardRam = CriarCardMetricaComGrafico("RAM", _logCardRamValue, _ramSparklineCanvas, "Memória física de trabalho (Working Set)");
            Grid.SetColumn(cardRam, 2);
            grid.Children.Add(cardRam);

            _logCardStatusValue = new TextBlock();
            _logCardStatusValue.Text = _activeLogPid > 0 ? "Ativo (PID " + _activeLogPid + ")" : "Parado / Offline";
            _logCardStatusValue.FontSize = 14;
            _logCardStatusValue.FontWeight = FontWeights.Bold;
            _logCardStatusValue.Foreground = _activeLogPid > 0 ? UiTheme.AccentGreen : UiTheme.TextMuted;
            Border cardStatus = CriarCardMetricaLog("🟢 Status / PID", _logCardStatusValue, "Identificador do processo no Windows");
            Grid.SetColumn(cardStatus, 4);
            grid.Children.Add(cardStatus);

            _logCardSizeValue = new TextBlock();
            _logCardSizeValue.Text = "0 KB";
            _logCardSizeValue.FontSize = 15;
            _logCardSizeValue.FontWeight = FontWeights.Bold;
            _logCardSizeValue.Foreground = UiTheme.TextPrimary;
            Border cardSize = CriarCardMetricaLog("📄 Tamanho do Arquivo", _logCardSizeValue, "Tamanho no disco e volume do log");
            Grid.SetColumn(cardSize, 6);
            grid.Children.Add(cardSize);

            bar.Child = grid;
            return bar;
        }

        private Border CriarCardMetricaComGrafico(string title, TextBlock valBlock, Canvas sparkline, string tooltip)
        {
            Border card = new Border();
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(12, 8, 12, 6);
            card.ToolTip = tooltip;

            StackPanel sp = new StackPanel();

            DockPanel top = new DockPanel();
            TextBlock lblTitle = new TextBlock();
            lblTitle.Text = title;
            lblTitle.FontSize = 11;
            lblTitle.FontWeight = FontWeights.SemiBold;
            lblTitle.Foreground = UiTheme.TextSecondary;
            DockPanel.SetDock(lblTitle, Dock.Left);
            top.Children.Add(lblTitle);

            valBlock.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(valBlock, Dock.Right);
            top.Children.Add(valBlock);
            sp.Children.Add(top);

            sp.Children.Add(sparkline);

            card.Child = sp;
            return card;
        }

        private Border CriarCardMetricaLog(string title, TextBlock valBlock, string tooltip)
        {
            Border card = new Border();
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(12, 10, 12, 10);
            card.ToolTip = tooltip;

            StackPanel sp = new StackPanel();
            TextBlock lblTitle = new TextBlock();
            lblTitle.Text = title;
            lblTitle.FontSize = 11;
            lblTitle.FontWeight = FontWeights.SemiBold;
            lblTitle.Foreground = UiTheme.TextSecondary;
            lblTitle.Margin = new Thickness(0, 0, 0, 4);
            sp.Children.Add(lblTitle);

            valBlock.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(valBlock);

            card.Child = sp;
            return card;
        }

        private void DesenharSparkline(Canvas canvas, List<double> history, Brush strokeBrush)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            if (history.Count < 2) return;

            double width = canvas.ActualWidth > 0 ? canvas.ActualWidth : 140;
            double height = canvas.ActualHeight > 0 ? canvas.ActualHeight : 22;

            double max = history.Max();
            if (max <= 0) max = 1.0;

            Polyline poly = new Polyline();
            poly.Stroke = strokeBrush;
            poly.StrokeThickness = 1.5;
            poly.StrokeLineJoin = PenLineJoin.Round;

            double step = width / (MaxHistorySamples - 1);
            int startIdx = Math.Max(0, history.Count - MaxHistorySamples);
            int sampleCount = history.Count - startIdx;
            double xOffset = width - (sampleCount - 1) * step;

            for (int i = 0; i < sampleCount; i++)
            {
                double val = history[startIdx + i];
                double x = xOffset + (i * step);
                double y = height - (val / max * (height - 4)) - 2;
                poly.Points.Add(new Point(x, y));
            }

            canvas.Children.Add(poly);
        }

        private void AtualizarAbasArquivosLog()
        {
            if (_logTabsHost == null) return;
            List<string> logFiles = DescobrirArquivosDeLog(_activeLogFolderPath, _activeLogTypeHint);
            PreencherAbasArquivosLog(_logTabsHost, logFiles);
        }

        private UIElement CriarBarraAbasLogsEstiloNotepad(
            List<string> logFiles,
            Func<string> getActivePath,
            Action<string> onSelectPath,
            bool allowRemoveCustom,
            Brush activeBgBrush,
            Color fadeBaseColor,
            string emptyMessage)
        {
            if (logFiles == null || logFiles.Count == 0)
            {
                return new TextBlock
                {
                    Text = emptyMessage ?? "Nenhum arquivo de log encontrado.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(2, 6, 2, 6)
                };
            }

            Grid stripGrid = new Grid();
            stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Seta esquerda
            stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Abas + fades
            stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Seta direita

            ScrollViewer tabScroll = new ScrollViewer();
            tabScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            tabScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            tabScroll.CanContentScroll = false;

            StackPanel tabsContainer = new StackPanel();
            tabsContainer.Orientation = Orientation.Horizontal;

            List<Action> updateTabVisuals = new List<Action>();

            foreach (string filePath in logFiles)
            {
                string capturedPath = filePath;
                string fileName = Path.GetFileName(capturedPath);
                bool isCustom = allowRemoveCustom && EhLogCustomizado(_activeLogFolderPath, capturedPath);

                Border tabItem = new Border();
                tabItem.Height = 30;
                tabItem.Padding = new Thickness(10, 0, isCustom ? 6 : 12, 0);
                tabItem.Margin = new Thickness(0, 0, 5, 0);
                tabItem.CornerRadius = new CornerRadius(6, 6, 0, 0);
                tabItem.Cursor = Cursors.Hand;
                tabItem.BorderThickness = new Thickness(1, 1, 1, 0);
                tabItem.ToolTip = FormatarCaminhoComDataHoraLog(capturedPath, null);

                StackPanel inner = new StackPanel();
                inner.Orientation = Orientation.Horizontal;
                inner.VerticalAlignment = VerticalAlignment.Center;

                TextBlock icon = new TextBlock();
                icon.Text = "📄 ";
                icon.FontSize = 10.5;
                icon.VerticalAlignment = VerticalAlignment.Center;
                inner.Children.Add(icon);

                TextBlock label = new TextBlock();
                label.Text = fileName;
                label.FontSize = 11.5;
                label.VerticalAlignment = VerticalAlignment.Center;
                inner.Children.Add(label);

                if (isCustom)
                {
                    Button btnRemove = UiTheme.CreateFramelessIconButton(
                        new TextBlock
                        {
                            Text = "✕",
                            FontSize = 10,
                            FontWeight = FontWeights.Bold,
                            Foreground = UiTheme.TextMuted,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        "Remover monitoramento deste arquivo de log");
                    btnRemove.Padding = new Thickness(4, 2, 2, 2);
                    btnRemove.Margin = new Thickness(5, 0, 0, 0);
                    btnRemove.Click += delegate(object s, RoutedEventArgs e)
                    {
                        e.Handled = true;
                        RemoverArquivoLogMonitorado(capturedPath);
                    };
                    inner.Children.Add(btnRemove);
                }

                tabItem.Child = inner;

                Action refreshTabState = delegate
                {
                    string cur = getActivePath != null ? getActivePath() : null;
                    bool isSelected = string.Equals(cur, capturedPath, StringComparison.OrdinalIgnoreCase);
                    tabItem.Background = isSelected ? activeBgBrush : Brushes.Transparent;
                    tabItem.BorderBrush = isSelected ? UiTheme.BorderSubtle : Brushes.Transparent;
                    label.FontWeight = isSelected ? FontWeights.Bold : FontWeights.Normal;
                    label.Foreground = isSelected ? UiTheme.AccentLightBlue : UiTheme.TextSecondary;
                };

                refreshTabState();
                updateTabVisuals.Add(refreshTabState);

                tabItem.MouseLeftButtonUp += delegate
                {
                    try
                    {
                        if (onSelectPath != null) onSelectPath(capturedPath);
                        foreach (Action act in updateTabVisuals) act();
                    }
                    catch { }
                };

                tabsContainer.Children.Add(tabItem);
            }

            tabScroll.Content = tabsContainer;

            // Roda do mouse rola horizontalmente sobre a barra de abas
            tabScroll.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                if (tabScroll.ScrollableWidth > 1)
                {
                    double next = tabScroll.HorizontalOffset - (e.Delta > 0 ? 120 : -120);
                    tabScroll.ScrollToHorizontalOffset(Math.Max(0, Math.Min(tabScroll.ScrollableWidth, next)));
                    e.Handled = true;
                }
            };

            // Camada de abas + gradientes de esmaecimento (esquerda e direita)
            Grid tabsLayer = new Grid { ClipToBounds = true };
            tabsLayer.Children.Add(tabScroll);

            Color fadeOpaque = Color.FromArgb(255, fadeBaseColor.R, fadeBaseColor.G, fadeBaseColor.B);
            Color fadeClear = Color.FromArgb(0, fadeBaseColor.R, fadeBaseColor.G, fadeBaseColor.B);

            Rectangle leftFade = new Rectangle
            {
                Width = 30,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Fill = new LinearGradientBrush(fadeOpaque, fadeClear, new Point(0, 0.5), new Point(1, 0.5))
            };
            tabsLayer.Children.Add(leftFade);

            Rectangle rightFade = new Rectangle
            {
                Width = 34,
                HorizontalAlignment = HorizontalAlignment.Right,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Fill = new LinearGradientBrush(fadeClear, fadeOpaque, new Point(0, 0.5), new Point(1, 0.5))
            };
            tabsLayer.Children.Add(rightFade);

            // Botoes de seta estilo Notepad++ (esquerda e direita)
            Button btnLeft = UiTheme.CreateActionButton("◀", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnLeft.Width = 24;
            btnLeft.Height = 26;
            btnLeft.Padding = new Thickness(0);
            btnLeft.FontSize = 9.5;
            btnLeft.Margin = new Thickness(0, 0, 4, 2);
            btnLeft.VerticalAlignment = VerticalAlignment.Center;
            btnLeft.ToolTip = "Mover abas para a esquerda";
            btnLeft.Visibility = Visibility.Collapsed;
            btnLeft.Click += delegate
            {
                double next = Math.Max(0, tabScroll.HorizontalOffset - 180);
                tabScroll.ScrollToHorizontalOffset(next);
            };

            Button btnRight = UiTheme.CreateActionButton("▶", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnRight.Width = 24;
            btnRight.Height = 26;
            btnRight.Padding = new Thickness(0);
            btnRight.FontSize = 9.5;
            btnRight.Margin = new Thickness(4, 0, 0, 2);
            btnRight.VerticalAlignment = VerticalAlignment.Center;
            btnRight.ToolTip = "Mover abas para a direita";
            btnRight.Visibility = Visibility.Collapsed;
            btnRight.Click += delegate
            {
                double next = Math.Min(tabScroll.ScrollableWidth, tabScroll.HorizontalOffset + 180);
                tabScroll.ScrollToHorizontalOffset(next);
            };

            Action updateScrollArrowsAndFade = delegate
            {
                bool hasOverflow = tabScroll.ScrollableWidth > 1.0;
                bool canLeft = tabScroll.HorizontalOffset > 1.0;
                bool canRight = tabScroll.HorizontalOffset < (tabScroll.ScrollableWidth - 1.0);

                btnLeft.Visibility = hasOverflow ? Visibility.Visible : Visibility.Collapsed;
                btnRight.Visibility = hasOverflow ? Visibility.Visible : Visibility.Collapsed;
                btnLeft.IsEnabled = canLeft;
                btnRight.IsEnabled = canRight;
                btnLeft.Opacity = canLeft ? 1.0 : 0.35;
                btnRight.Opacity = canRight ? 1.0 : 0.35;

                leftFade.Visibility = canLeft ? Visibility.Visible : Visibility.Collapsed;
                rightFade.Visibility = canRight ? Visibility.Visible : Visibility.Collapsed;
            };

            tabScroll.ScrollChanged += delegate { updateScrollArrowsAndFade(); };
            tabScroll.SizeChanged += delegate { updateScrollArrowsAndFade(); };
            tabScroll.Loaded += delegate { updateScrollArrowsAndFade(); };

            Grid.SetColumn(btnLeft, 0);
            Grid.SetColumn(tabsLayer, 1);
            Grid.SetColumn(btnRight, 2);
            stripGrid.Children.Add(btnLeft);
            stripGrid.Children.Add(tabsLayer);
            stripGrid.Children.Add(btnRight);

            return stripGrid;
        }

        private void PreencherAbasArquivosLog(Border host, List<string> logFiles)
        {
            SolidColorBrush hdrBrush = UiTheme.BgHeader as SolidColorBrush;
            Color fadeColor = hdrBrush != null ? hdrBrush.Color : Color.FromRgb(15, 23, 42);

            host.Child = CriarBarraAbasLogsEstiloNotepad(
                logFiles,
                delegate { return _activeLogFilePath; },
                delegate(string capturedPath)
                {
                    if (!string.Equals(_activeLogFilePath, capturedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeLogFilePath = capturedPath;
                        if (_logsBreadcrumbSub != null) _logsBreadcrumbSub.Text = Path.GetFileName(capturedPath);
                        _activeLogLastFileLength = 0;
                        _activeLogLastWriteTime = DateTime.MinValue;
                        AtualizarCaminhoEDataLogTelaCompleta(capturedPath, null);
                        RecarregarLogSelecionadoAsync();
                    }
                },
                true,
                UiTheme.BrushFromHex("#060A10"),
                fadeColor,
                "Nenhum arquivo de log encontrado na pasta: " + _activeLogFolderPath);
        }
    }
}
