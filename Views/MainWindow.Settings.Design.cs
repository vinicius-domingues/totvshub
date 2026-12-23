using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private void ShowSettingsView()
        {
            _isInDashboardView = false;
            _isInSettingsView = true;
            AtualizarSelecaoSidebar();

            bool tempDark = UiTheme.IsDark;
            bool tempUseSidebarNav = _useSidebarNav;
            bool tempAutoStart = IsStartupEnabled();
            bool tempIgnoreOld = _ignoreOldFolders;
            bool tempShowUser = _showProcessUser;
            bool tempShowComments = _showIniComments;
            bool tempWindowsNotifications = _windowsNotificationsEnabled;
            bool tempIgnoreSameSubfolder = _ignoreSameSubfolderConflicts;

            List<ConflictRule> tempRules = _conflictRules
                .Select(r => new ConflictRule(r.SectionPattern, r.KeyName))
                .ToList();

            List<CustomLinkButton> tempLinks = _customLinks
                .Select(l => new CustomLinkButton(l.Label, l.Formula, false))
                .ToList();

            HashSet<string> tempHiddenButtons = new HashSet<string>(_hiddenCardButtons, StringComparer.OrdinalIgnoreCase);
            List<string> tempLogTags = (_configuredLogTags != null && _configuredLogTags.Count > 0)
                ? _configuredLogTags.ToList()
                : ObterLogTagsPadrao();
            bool tempLogAutoTxt = _logAutoIncludeTxtLog;
            List<string> tempLogInclude = _logIncludeNamePatterns.ToList();
            List<string> tempLogExclude = _logExcludeNamePatterns.ToList();

            Grid root = new Grid();
            RowDefinition rTop = new RowDefinition(); rTop.Height = GridLength.Auto;
            RowDefinition rBody = new RowDefinition(); rBody.Height = new GridLength(1, GridUnitType.Star);
            RowDefinition rBottom = new RowDefinition(); rBottom.Height = GridLength.Auto;
            root.RowDefinitions.Add(rTop);
            root.RowDefinitions.Add(rBody);
            root.RowDefinitions.Add(rBottom);

            StackPanel topLeft = new StackPanel();
            topLeft.Tag = "NoTabs";
            topLeft.Orientation = Orientation.Horizontal;
            topLeft.VerticalAlignment = VerticalAlignment.Center;

            if (!_useSidebarNav)
            {
                StackPanel brand = CreateBrandTitleHeader();
                topLeft.Children.Add(brand);

                Border separator = new Border();
                separator.Width = 1;
                separator.Height = 22;
                separator.Background = UiTheme.BorderSubtle;
                separator.Margin = new Thickness(18, 0, 16, 0);
                separator.VerticalAlignment = VerticalAlignment.Center;
                topLeft.Children.Add(separator);
            }

            StackPanel settingsGroup = new StackPanel();
            settingsGroup.Orientation = Orientation.Horizontal;
            settingsGroup.VerticalAlignment = VerticalAlignment.Center;

            Button btnBackArrow = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateLargeThinLeftArrowIcon(UiTheme.TextPrimary),
                "Voltar");
            btnBackArrow.Padding = new Thickness(4, 2, 4, 2);
            btnBackArrow.Margin = new Thickness(0, 0, 8, 0);
            btnBackArrow.Click += delegate
            {
                if (_needsOnboarding)
                    ShowOnboardingView();
                else
                    SwitchToTab(_currentTab);
            };

            TextBlock titleLbl = new TextBlock();
            titleLbl.Text = "Configurações";
            titleLbl.Foreground = UiTheme.TextPrimary;
            titleLbl.FontSize = 16;
            titleLbl.FontWeight = FontWeights.Bold;
            titleLbl.VerticalAlignment = VerticalAlignment.Center;

            settingsGroup.Children.Add(btnBackArrow);
            settingsGroup.Children.Add(titleLbl);
            topLeft.Children.Add(settingsGroup);

            Border topBar = BuildTopWindowBar(topLeft);
            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Padding = new Thickness(28, 18, 28, 18);

            StackPanel contentStack = new StackPanel();
            contentStack.MaxWidth = 860;

            contentStack.Children.Add(CreateSettingsSectionHeader("Aparência e Comportamento"));

            Border cardGeneral = CreateSettingsCard();
            StackPanel genStack = new StackPanel();

            DockPanel themeRow = new DockPanel();
            themeRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleTheme = UiTheme.CreateModernToggleSwitch(tempDark, "Escuro", "Claro", delegate(bool val)
            {
                tempDark = val;
            });
            DockPanel.SetDock(toggleTheme, Dock.Right);

            StackPanel themeLabels = new StackPanel();
            themeLabels.Children.Add(CreateSettingsTitle("Tema da Interface"));
            themeLabels.Children.Add(CreateSettingsDesc("Alterne entre o modo escuro e o modo claro"));
            themeRow.Children.Add(toggleTheme);
            themeRow.Children.Add(themeLabels);
            genStack.Children.Add(themeRow);

            DockPanel navModeRow = new DockPanel();
            navModeRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleNavMode = UiTheme.CreateModernToggleSwitch(tempUseSidebarNav, "Menu lateral", "Navegador", delegate(bool val)
            {
                tempUseSidebarNav = val;
            });
            DockPanel.SetDock(toggleNavMode, Dock.Right);

            StackPanel navModeLabels = new StackPanel();
            navModeLabels.Children.Add(CreateSettingsTitle("Modo de Visualização das Abas"));
            navModeLabels.Children.Add(CreateSettingsDesc("Alterne entre abas no topo (estilo navegador, padrão) e menu lateral fixo à esquerda (estilo Angular)"));
            navModeRow.Children.Add(toggleNavMode);
            navModeRow.Children.Add(navModeLabels);
            genStack.Children.Add(navModeRow);

            DockPanel startRow = new DockPanel();
            startRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleAutoStart = UiTheme.CreateModernToggleSwitch(tempAutoStart, "Sim", "Não", delegate(bool val)
            {
                tempAutoStart = val;
            });
            DockPanel.SetDock(toggleAutoStart, Dock.Right);

            StackPanel startLabels = new StackPanel();
            startLabels.Children.Add(CreateSettingsTitle("Iniciar com o Windows (Recomendado)"));
            startLabels.Children.Add(CreateSettingsDesc("Inicia o TOTVSHub automaticamente ao ligar o computador"));
            startRow.Children.Add(toggleAutoStart);
            startRow.Children.Add(startLabels);
            genStack.Children.Add(startRow);

            DockPanel ignoreOldRow = new DockPanel();
            ignoreOldRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleIgnoreOld = UiTheme.CreateModernToggleSwitch(tempIgnoreOld, "Sim", "Não", delegate(bool val)
            {
                tempIgnoreOld = val;
            });
            DockPanel.SetDock(toggleIgnoreOld, Dock.Right);

            StackPanel ignoreOldLabels = new StackPanel();
            ignoreOldLabels.Children.Add(CreateSettingsTitle("Ignorar pastas .old"));
            ignoreOldLabels.Children.Add(CreateSettingsDesc("Não carrega ambientes de diretórios que contenham .old no nome (ex: .old, .old1, appserver.old_bkp)"));
            ignoreOldRow.Children.Add(toggleIgnoreOld);
            ignoreOldRow.Children.Add(ignoreOldLabels);
            genStack.Children.Add(ignoreOldRow);

            DockPanel showCommentsRow = new DockPanel();
            showCommentsRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleShowComments = UiTheme.CreateModernToggleSwitch(tempShowComments, "Sim", "Não", delegate(bool val)
            {
                tempShowComments = val;
            });
            DockPanel.SetDock(toggleShowComments, Dock.Right);

            StackPanel showCommentsLabels = new StackPanel();
            showCommentsLabels.Children.Add(CreateSettingsTitle("Ver comentários"));
            showCommentsLabels.Children.Add(CreateSettingsDesc("Exibe linhas de comentários (;) dentro do editor do arquivo .ini"));
            showCommentsRow.Children.Add(toggleShowComments);
            showCommentsRow.Children.Add(showCommentsLabels);
            genStack.Children.Add(showCommentsRow);

            DockPanel winNotifyRow = new DockPanel();
            UIElement toggleWinNotify = UiTheme.CreateModernToggleSwitch(tempWindowsNotifications, "Sim", "Não", delegate(bool val)
            {
                tempWindowsNotifications = val;
            });
            DockPanel.SetDock(toggleWinNotify, Dock.Right);

            StackPanel winNotifyLabels = new StackPanel();
            winNotifyLabels.Children.Add(CreateSettingsTitle("Notificações do Windows"));
            winNotifyLabels.Children.Add(CreateSettingsDesc("Exibe notificações do Windows sobre status das ações (iniciar, parar, reiniciar, trocas de RPO/D-1/WebApp e atualização de binário)"));
            winNotifyRow.Children.Add(toggleWinNotify);
            winNotifyRow.Children.Add(winNotifyLabels);
            genStack.Children.Add(winNotifyRow);

            cardGeneral.Child = genStack;
            contentStack.Children.Add(cardGeneral);

            contentStack.Children.Add(CreateSettingsSectionHeader("Pastas do Sistema"));

            Border cardFolders = CreateSettingsCard();
            StackPanel foldersStack = new StackPanel();

            string tempRootPath = _rootPath;
            string tempDbAccessPath = _dbAccessConfig.FolderPath;
            string tempSmartViewPath = _smartViewDetectedFolder;

            foldersStack.Children.Add(CreateFolderSettingRow(
                "Bases Protheus / AppServer",
                "Pasta raiz onde ficam as bases dos ambientes e arquivos appserver.ini",
                tempRootPath,
                delegate(string p) { tempRootPath = p; },
                true));

            foldersStack.Children.Add(CreateFolderSettingRow(
                "DBAccess",
                "Pasta de instalação do DBAccess (contém dbaccess.ini e executável)",
                tempDbAccessPath,
                delegate(string p) { tempDbAccessPath = p; },
                true));

            foldersStack.Children.Add(CreateFolderSettingRow(
                "SmartView",
                "Pasta de instalação e execução do SmartView",
                tempSmartViewPath,
                delegate(string p) { tempSmartViewPath = p; },
                false));

            cardFolders.Child = foldersStack;
            contentStack.Children.Add(cardFolders);

            contentStack.Children.Add(CreateSettingsSectionHeader("Tempos de Monitoramento e Abertura"));

            Border cardTimers = CreateSettingsCard();
            StackPanel timersStack = new StackPanel();

            int pollMinutesVal = Math.Max(1, (int)Math.Round(_pollIntervalSeconds / 60.0));
            TextBox txtPollMin;
            UIElement pollInputWrap = CreateUnitNumericSettingBox(pollMinutesVal.ToString(), "m", out txtPollMin);
            timersStack.Children.Add(CreateTimerRowElement(
                "Reconhecimento de processos/serviços ligados",
                "Intervalo para checar se os AppServers estão ativos ou parados",
                pollInputWrap,
                true));

            TextBox txtScanMin;
            UIElement scanInputWrap = CreateUnitNumericSettingBox(_scanBasesMinutes.ToString(), "m", out txtScanMin);
            timersStack.Children.Add(CreateTimerRowElement(
                "Busca automática por novas bases",
                "Intervalo para escanear o diretório raiz em busca de novos ambientes",
                scanInputWrap,
                true));

            TextBox txtBrowserSec;
            UIElement browserInputWrap = CreateUnitNumericSettingBox(_browserDelaySeconds.ToString(), "s", out txtBrowserSec);
            timersStack.Children.Add(CreateTimerRowElement(
                "Atraso para abrir aba no navegador",
                "Tempo de espera após iniciar o AppServer antes de abrir o navegador",
                browserInputWrap,
                false));

            cardTimers.Child = timersStack;
            contentStack.Children.Add(cardTimers);

            // Item 18: Gerenciar botoes padrao dos cards (remover / acrescentar / restaurar)
            contentStack.Children.Add(CreateSettingsSectionHeader("Botões Padrão nos Cards (AppServer)"));

            Border cardBuiltInBtns = CreateSettingsCard();
            StackPanel builtInBtnsStack = new StackPanel();

            DockPanel builtInHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            Button btnRestoreBuiltInBtns = UiTheme.CreateActionButton("↺ Restaurar botões padrão", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnRestoreBuiltInBtns.Height = 28;
            btnRestoreBuiltInBtns.FontSize = 11;
            btnRestoreBuiltInBtns.Padding = new Thickness(10, 0, 10, 0);
            DockPanel.SetDock(btnRestoreBuiltInBtns, Dock.Right);
            builtInHead.Children.Add(btnRestoreBuiltInBtns);

            builtInHead.Children.Add(CreateSettingsDesc("Remova botões fixos que você não utiliza (como VS Code, REST, WebServices ou Protheus) ou acrescente-os novamente quando precisar."));
            builtInBtnsStack.Children.Add(builtInHead);

            WrapPanel builtInButtonsWrap = new WrapPanel();
            builtInBtnsStack.Children.Add(builtInButtonsWrap);

            Tuple<string, string>[] builtInDefs = new Tuple<string, string>[]
            {
                Tuple.Create("webapp", "Protheus (webapp)"),
                Tuple.Create("tcp", "Protheus (tcp)"),
                Tuple.Create("rest", "REST"),
                Tuple.Create("ws", "WebServices"),
                Tuple.Create("vscode", "Atualizar fontes (VS Code)")
            };

            Action renderBuiltInButtons = null;
            renderBuiltInButtons = delegate
            {
                builtInButtonsWrap.Children.Clear();
                foreach (Tuple<string, string> def in builtInDefs)
                {
                    string btnId = def.Item1;
                    string btnLabel = def.Item2;
                    bool isVisible = !tempHiddenButtons.Contains(btnId);

                    Border pill = new Border
                    {
                        Background = isVisible ? UiTheme.BrushFromHex(UiTheme.IsDark ? "#0C2D48" : "#E0F2FE") : UiTheme.BgInput,
                        BorderBrush = isVisible ? UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex) : UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(10, 6, 8, 6),
                        Margin = new Thickness(0, 0, 8, 8)
                    };

                    StackPanel spPill = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    spPill.Children.Add(new TextBlock
                    {
                        Text = (isVisible ? "✓ " : "✕ ") + btnLabel,
                        Foreground = isVisible ? UiTheme.TextPrimary : UiTheme.TextMuted,
                        FontSize = 12,
                        FontWeight = isVisible ? FontWeights.SemiBold : FontWeights.Normal,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 10, 0)
                    });

                    Button btnToggleVis = UiTheme.CreateActionButton(
                        isVisible ? "Remover" : "+ Acrescentar",
                        isVisible ? UiTheme.NeutralBtnHex : "#059669",
                        isVisible ? "#DC2626" : "#10B981");
                    btnToggleVis.Height = 24;
                    btnToggleVis.FontSize = 10.5;
                    btnToggleVis.Padding = new Thickness(8, 0, 8, 0);
                    btnToggleVis.Click += delegate
                    {
                        if (tempHiddenButtons.Contains(btnId))
                            tempHiddenButtons.Remove(btnId);
                        else
                            tempHiddenButtons.Add(btnId);
                        renderBuiltInButtons();
                    };
                    spPill.Children.Add(btnToggleVis);

                    pill.Child = spPill;
                    builtInButtonsWrap.Children.Add(pill);
                }
            };
            renderBuiltInButtons();

            btnRestoreBuiltInBtns.Click += delegate
            {
                tempHiddenButtons.Clear();
                renderBuiltInButtons();
            };

            cardBuiltInBtns.Child = builtInBtnsStack;
            contentStack.Children.Add(cardBuiltInBtns);

            contentStack.Children.Add(CreateSettingsSectionHeader("Botões de Acesso Rápido (Links por Fórmula)"));

            Border cardLinks = CreateSettingsCard();
            StackPanel linksCardStack = new StackPanel();

            TextBlock linksHint = CreateSettingsDesc("Crie botões personalizados que aparecerão junto a Protheus e REST nos cards. Use <SECAO:CHAVE> ou {SECAO:CHAVE} para monitorar qualquer porta ou chave do .ini (ex: localhost:<HTTPREST:PORT>/portal).");
            linksHint.Margin = new Thickness(0, 0, 0, 12);
            linksCardStack.Children.Add(linksHint);

            Border exampleBox = new Border();
            exampleBox.Background = UiTheme.BgInput;
            exampleBox.BorderBrush = UiTheme.BorderSubtle;
            exampleBox.BorderThickness = new Thickness(1);
            exampleBox.CornerRadius = new CornerRadius(7);
            exampleBox.Padding = new Thickness(10, 8, 10, 8);
            exampleBox.Margin = new Thickness(0, 0, 0, 10);

            StackPanel exampleStack = new StackPanel();

            Grid exampleGrid = new Grid();
            ColumnDefinition eg1 = new ColumnDefinition(); eg1.Width = new GridLength(160);
            ColumnDefinition eg2 = new ColumnDefinition(); eg2.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition eg3 = new ColumnDefinition(); eg3.Width = GridLength.Auto;
            exampleGrid.ColumnDefinitions.Add(eg1);
            exampleGrid.ColumnDefinitions.Add(eg2);
            exampleGrid.ColumnDefinitions.Add(eg3);

            StackPanel exColName = new StackPanel();
            exColName.Margin = new Thickness(0, 0, 8, 0);

            TextBlock lblExNameTitle = new TextBlock();
            lblExNameTitle.Text = "Nome no card";
            lblExNameTitle.Foreground = UiTheme.TextSecondary;
            lblExNameTitle.FontSize = 11;
            lblExNameTitle.FontWeight = FontWeights.SemiBold;
            lblExNameTitle.Margin = new Thickness(0, 0, 0, 4);
            exColName.Children.Add(lblExNameTitle);

            TextBox txtExLabel = CreateTextSettingBox("Nome");
            txtExLabel.Text = "Protheus (webapp)";
            txtExLabel.IsReadOnly = true;
            txtExLabel.Opacity = 0.75;
            exColName.Children.Add(txtExLabel);

            Grid.SetColumn(exColName, 0);
            exampleGrid.Children.Add(exColName);

            StackPanel exColFormula = new StackPanel();
            exColFormula.Margin = new Thickness(0, 0, 8, 0);

            TextBlock lblExFormulaTitle = new TextBlock();
            lblExFormulaTitle.Text = "Hyperlink ou fórmula";
            lblExFormulaTitle.Foreground = UiTheme.TextSecondary;
            lblExFormulaTitle.FontSize = 11;
            lblExFormulaTitle.FontWeight = FontWeights.SemiBold;
            lblExFormulaTitle.Margin = new Thickness(0, 0, 0, 4);
            exColFormula.Children.Add(lblExFormulaTitle);

            TextBox txtExFormula = CreateTextSettingBox("Fórmula");
            txtExFormula.Text = "http://localhost:<WEBAPP:PORT>";
            txtExFormula.IsReadOnly = true;
            txtExFormula.Opacity = 0.75;
            exColFormula.Children.Add(txtExFormula);

            Grid.SetColumn(exColFormula, 1);
            exampleGrid.Children.Add(exColFormula);

            Border lockBadge = new Border();
            lockBadge.Background = UiTheme.TagBg;
            lockBadge.BorderBrush = UiTheme.BorderSubtle;
            lockBadge.BorderThickness = new Thickness(1);
            lockBadge.CornerRadius = new CornerRadius(6);
            lockBadge.Padding = new Thickness(12, 6, 12, 6);
            lockBadge.Height = 32;
            lockBadge.VerticalAlignment = VerticalAlignment.Bottom;
            TextBlock lockTxt = new TextBlock();
            lockTxt.Text = "🔒 Exemplo Padrão (travado)";
            lockTxt.Foreground = UiTheme.TextMuted;
            lockTxt.FontSize = 11;
            lockTxt.FontWeight = FontWeights.Bold;
            lockTxt.VerticalAlignment = VerticalAlignment.Center;
            lockBadge.Child = lockTxt;
            Grid.SetColumn(lockBadge, 2);
            exampleGrid.Children.Add(lockBadge);

            exampleStack.Children.Add(exampleGrid);

            StackPanel exBtnPreviewRow = new StackPanel();
            exBtnPreviewRow.Orientation = Orientation.Horizontal;
            exBtnPreviewRow.VerticalAlignment = VerticalAlignment.Center;
            exBtnPreviewRow.Margin = new Thickness(2, 10, 0, 2);

            TextBlock lblExCardHint = new TextBlock();
            lblExCardHint.Text = "Resultado no card:";
            lblExCardHint.Foreground = UiTheme.TextSecondary;
            lblExCardHint.FontSize = 11;
            lblExCardHint.FontWeight = FontWeights.SemiBold;
            lblExCardHint.VerticalAlignment = VerticalAlignment.Center;
            lblExCardHint.Margin = new Thickness(0, 0, 10, 0);
            exBtnPreviewRow.Children.Add(lblExCardHint);

            Button exBtnPreview = UiTheme.CreateWebLinkButton("Protheus (webapp)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            exBtnPreview.ToolTip = "Prévia visual de como o botão do Protheus aparece no card";
            exBtnPreviewRow.Children.Add(exBtnPreview);

            exampleStack.Children.Add(exBtnPreviewRow);

            exampleBox.Child = exampleStack;
            linksCardStack.Children.Add(exampleBox);

            StackPanel userLinksPanel = new StackPanel();
            linksCardStack.Children.Add(userLinksPanel);

            Action renderUserLinks = null;
            renderUserLinks = delegate
            {
                userLinksPanel.Children.Clear();
                foreach (CustomLinkButton link in tempLinks)
                {
                    CustomLinkButton capturedLink = link;
                    Border lRow = new Border();
                    lRow.Background = UiTheme.BgInput;
                    lRow.BorderBrush = UiTheme.BorderSubtle;
                    lRow.BorderThickness = new Thickness(1);
                    lRow.CornerRadius = new CornerRadius(7);
                    lRow.Padding = new Thickness(12, 7, 8, 7);
                    lRow.Margin = new Thickness(0, 0, 0, 6);

                    StackPanel lRowStack = new StackPanel();
                    DockPanel lDock = new DockPanel();

                    StackPanel lBtns = new StackPanel();
                    lBtns.Orientation = Orientation.Horizontal;
                    DockPanel.SetDock(lBtns, Dock.Right);

                    Button btnDelLink = UiTheme.CreateActionButton("✕", UiTheme.NeutralBtnHex, "#DC2626");
                    btnDelLink.Padding = new Thickness(8, 3, 8, 3);
                    btnDelLink.FontSize = 11;
                    btnDelLink.Click += delegate
                    {
                        tempLinks.Remove(capturedLink);
                        renderUserLinks();
                    };
                    lBtns.Children.Add(btnDelLink);

                    Grid editFieldsGrid = new Grid();
                    ColumnDefinition lc1 = new ColumnDefinition(); lc1.Width = new GridLength(160);
                    ColumnDefinition lc2 = new ColumnDefinition(); lc2.Width = new GridLength(1, GridUnitType.Star);
                    editFieldsGrid.ColumnDefinitions.Add(lc1);
                    editFieldsGrid.ColumnDefinitions.Add(lc2);

                    StackPanel userBtnPreviewRow = new StackPanel();
                    userBtnPreviewRow.Orientation = Orientation.Horizontal;
                    userBtnPreviewRow.VerticalAlignment = VerticalAlignment.Center;
                    userBtnPreviewRow.Margin = new Thickness(2, 8, 0, 2);

                    TextBlock lblUserCardHint = new TextBlock();
                    lblUserCardHint.Text = "Resultado no card:";
                    lblUserCardHint.Foreground = UiTheme.TextSecondary;
                    lblUserCardHint.FontSize = 11;
                    lblUserCardHint.FontWeight = FontWeights.SemiBold;
                    lblUserCardHint.VerticalAlignment = VerticalAlignment.Center;
                    lblUserCardHint.Margin = new Thickness(0, 0, 10, 0);
                    userBtnPreviewRow.Children.Add(lblUserCardHint);

                    ContentControl userBtnHost = new ContentControl();
                    Action updateBtnPreview = delegate
                    {
                        string previewText = !string.IsNullOrWhiteSpace(capturedLink.Label) ? capturedLink.Label : "Botão";
                        Button btnPreview = UiTheme.CreateWebLinkButton(previewText, UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                        btnPreview.ToolTip = "Prévia de como este botão aparece no card";
                        userBtnHost.Content = btnPreview;
                    };
                    updateBtnPreview();
                    userBtnPreviewRow.Children.Add(userBtnHost);

                    StackPanel colName = new StackPanel();
                    colName.Margin = new Thickness(0, 0, 8, 0);

                    TextBlock lblColName = new TextBlock();
                    lblColName.Text = "Nome no card";
                    lblColName.Foreground = UiTheme.TextSecondary;
                    lblColName.FontSize = 11;
                    lblColName.FontWeight = FontWeights.SemiBold;
                    lblColName.Margin = new Thickness(0, 0, 0, 4);
                    colName.Children.Add(lblColName);

                    TextBox editLabelBox;
                    FrameworkElement boxEditLabel = CreateTextSettingBoxContainer("Digite aqui", out editLabelBox);
                    editLabelBox.Text = capturedLink.Label;
                    editLabelBox.TextChanged += delegate
                    {
                        capturedLink.Label = editLabelBox.Text.Trim();
                        updateBtnPreview();
                    };
                    colName.Children.Add(boxEditLabel);
                    Grid.SetColumn(colName, 0);
                    editFieldsGrid.Children.Add(colName);

                    StackPanel colFormula = new StackPanel();
                    colFormula.Margin = new Thickness(0, 0, 8, 0);

                    TextBlock lblColFormula = new TextBlock();
                    lblColFormula.Text = "Hyperlink ou fórmula";
                    lblColFormula.Foreground = UiTheme.TextSecondary;
                    lblColFormula.FontSize = 11;
                    lblColFormula.FontWeight = FontWeights.SemiBold;
                    lblColFormula.Margin = new Thickness(0, 0, 0, 4);
                    colFormula.Children.Add(lblColFormula);

                    TextBox editFormulaBox;
                    FrameworkElement boxEditFormula = CreateTextSettingBoxContainer("Fórmula (ex: localhost:<HTTPREST:PORT>/swagger)", out editFormulaBox);
                    editFormulaBox.Text = capturedLink.Formula;
                    editFormulaBox.TextChanged += delegate
                    {
                        capturedLink.Formula = editFormulaBox.Text.Trim();
                    };
                    colFormula.Children.Add(boxEditFormula);
                    Grid.SetColumn(colFormula, 1);
                    editFieldsGrid.Children.Add(colFormula);

                    btnDelLink.VerticalAlignment = VerticalAlignment.Bottom;
                    btnDelLink.Height = 32;

                    lDock.Children.Add(lBtns);
                    lDock.Children.Add(editFieldsGrid);
                    lRowStack.Children.Add(lDock);
                    lRowStack.Children.Add(userBtnPreviewRow);
                    lRow.Child = lRowStack;
                    userLinksPanel.Children.Add(lRow);
                }
            };

            renderUserLinks();

            Grid addLinkGrid = new Grid();
            addLinkGrid.Margin = new Thickness(0, 8, 0, 0);
            ColumnDefinition alc1 = new ColumnDefinition(); alc1.Width = new GridLength(160);
            ColumnDefinition alc2 = new ColumnDefinition(); alc2.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition alc3 = new ColumnDefinition(); alc3.Width = GridLength.Auto;
            addLinkGrid.ColumnDefinitions.Add(alc1);
            addLinkGrid.ColumnDefinitions.Add(alc2);
            addLinkGrid.ColumnDefinitions.Add(alc3);

            StackPanel addColName = new StackPanel();
            addColName.Margin = new Thickness(0, 0, 8, 0);

            TextBlock lblAddNameTitle = new TextBlock();
            lblAddNameTitle.Text = "Nome no card";
            lblAddNameTitle.Foreground = UiTheme.TextSecondary;
            lblAddNameTitle.FontSize = 11;
            lblAddNameTitle.FontWeight = FontWeights.SemiBold;
            lblAddNameTitle.Margin = new Thickness(0, 0, 0, 4);
            addColName.Children.Add(lblAddNameTitle);

            TextBox txtNewBtnLabel;
            FrameworkElement boxNewBtnLabel = CreateTextSettingBoxContainer("Digite aqui", out txtNewBtnLabel);
            txtNewBtnLabel.Text = "Digite aqui";
            addColName.Children.Add(boxNewBtnLabel);
            Grid.SetColumn(addColName, 0);
            addLinkGrid.Children.Add(addColName);

            StackPanel addColFormula = new StackPanel();
            addColFormula.Margin = new Thickness(0, 0, 8, 0);

            TextBlock lblAddFormulaTitle = new TextBlock();
            lblAddFormulaTitle.Text = "Hyperlink ou fórmula";
            lblAddFormulaTitle.Foreground = UiTheme.TextSecondary;
            lblAddFormulaTitle.FontSize = 11;
            lblAddFormulaTitle.FontWeight = FontWeights.SemiBold;
            lblAddFormulaTitle.Margin = new Thickness(0, 0, 0, 4);
            addColFormula.Children.Add(lblAddFormulaTitle);

            TextBox txtNewBtnFormula;
            FrameworkElement boxNewBtnFormula = CreateTextSettingBoxContainer("Fórmula (ex: localhost:<HTTPREST:PORT>/portal)", out txtNewBtnFormula);
            addColFormula.Children.Add(boxNewBtnFormula);
            Grid.SetColumn(addColFormula, 1);
            addLinkGrid.Children.Add(addColFormula);

            Button btnAddLink = UiTheme.CreateActionButton("+ Adicionar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnAddLink.Height = 32;
            btnAddLink.VerticalAlignment = VerticalAlignment.Bottom;
            btnAddLink.Click += delegate
            {
                TentarAdicionarCustomLink(txtNewBtnLabel, txtNewBtnFormula, tempLinks, renderUserLinks);
            };
            Grid.SetColumn(btnAddLink, 2);
            addLinkGrid.Children.Add(btnAddLink);

            linksCardStack.Children.Add(addLinkGrid);

            StackPanel addBtnPreviewRow = new StackPanel();
            addBtnPreviewRow.Orientation = Orientation.Horizontal;
            addBtnPreviewRow.VerticalAlignment = VerticalAlignment.Center;
            addBtnPreviewRow.Margin = new Thickness(2, 8, 0, 2);

            TextBlock lblAddCardHint = new TextBlock();
            lblAddCardHint.Text = "Resultado no card:";
            lblAddCardHint.Foreground = UiTheme.TextSecondary;
            lblAddCardHint.FontSize = 11;
            lblAddCardHint.FontWeight = FontWeights.SemiBold;
            lblAddCardHint.VerticalAlignment = VerticalAlignment.Center;
            lblAddCardHint.Margin = new Thickness(0, 0, 10, 0);
            addBtnPreviewRow.Children.Add(lblAddCardHint);

            ContentControl addBtnHost = new ContentControl();
            Action updateAddPreview = delegate
            {
                string previewText = !string.IsNullOrWhiteSpace(txtNewBtnLabel.Text) ? txtNewBtnLabel.Text.Trim() : "Digite aqui";
                Button btnPreview = UiTheme.CreateWebLinkButton(previewText, UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnPreview.ToolTip = "Prévia de como este botão aparecerá no card";
                addBtnHost.Content = btnPreview;
            };
            updateAddPreview();
            addBtnPreviewRow.Children.Add(addBtnHost);
            txtNewBtnLabel.TextChanged += delegate { updateAddPreview(); };

            linksCardStack.Children.Add(addBtnPreviewRow);
            cardLinks.Child = linksCardStack;
            contentStack.Children.Add(cardLinks);

            contentStack.Children.Add(CreateSettingsSectionHeader("Regras de Verificação de Duplicidade (Alertas)"));

            Border cardRules = CreateSettingsCard();
            StackPanel rulesCardStack = new StackPanel();

            DockPanel sameSubRow = new DockPanel();
            sameSubRow.Margin = new Thickness(0, 0, 0, 14);
            UIElement toggleSameSub = UiTheme.CreateModernToggleSwitch(tempIgnoreSameSubfolder, "Sim", "Não", delegate(bool val)
            {
                tempIgnoreSameSubfolder = val;
            });
            DockPanel.SetDock(toggleSameSub, Dock.Right);

            StackPanel sameSubLabels = new StackPanel();
            sameSubLabels.Children.Add(CreateSettingsTitle("Desconsiderar duplicidade na mesma subpasta"));
            sameSubLabels.Children.Add(CreateSettingsDesc("Não acusa conflito de portas/chaves entre ambientes que residem na mesma pasta raiz (ex: múltiplos AppServers de teste/portal no mesmo diretório)."));
            sameSubRow.Children.Add(toggleSameSub);
            sameSubRow.Children.Add(sameSubLabels);
            rulesCardStack.Children.Add(sameSubRow);

            TextBlock rulesHint = CreateSettingsDesc("Use <ambiente> para representar a primeira seção [nome] de cada base. Deixe a tag vazia para verificar duplicidade da própria seção.");
            rulesHint.Margin = new Thickness(0, 0, 0, 12);
            rulesCardStack.Children.Add(rulesHint);

            StackPanel rulesListPanel = new StackPanel();
            rulesCardStack.Children.Add(rulesListPanel);

            Action renderRulesList = null;
            renderRulesList = delegate
            {
                rulesListPanel.Children.Clear();
                foreach (ConflictRule rule in tempRules)
                {
                    ConflictRule capturedRule = rule;
                    Border rRow = new Border();
                    rRow.Background = UiTheme.BgInput;
                    rRow.BorderBrush = UiTheme.BorderSubtle;
                    rRow.BorderThickness = new Thickness(1);
                    rRow.CornerRadius = new CornerRadius(7);
                    rRow.Padding = new Thickness(12, 7, 8, 7);
                    rRow.Margin = new Thickness(0, 0, 0, 6);

                    DockPanel rDock = new DockPanel();

                    Button btnRemRule = UiTheme.CreateActionButton("✕", UiTheme.NeutralBtnHex, "#DC2626");
                    btnRemRule.Padding = new Thickness(8, 3, 8, 3);
                    btnRemRule.FontSize = 11;
                    DockPanel.SetDock(btnRemRule, Dock.Right);
                    btnRemRule.Click += delegate
                    {
                        tempRules.Remove(capturedRule);
                        renderRulesList();
                    };

                    StackPanel ruleTextStack = new StackPanel();
                    ruleTextStack.Orientation = Orientation.Horizontal;
                    ruleTextStack.VerticalAlignment = VerticalAlignment.Center;

                    TextBlock secLbl = new TextBlock();
                    secLbl.Text = string.Format("[{0}]", capturedRule.SectionPattern);
                    secLbl.Foreground = UiTheme.AccentLightBlue;
                    secLbl.FontWeight = FontWeights.Bold;
                    secLbl.FontSize = 13;
                    ruleTextStack.Children.Add(secLbl);

                    if (capturedRule.IsSelfSection)
                    {
                        TextBlock selfLbl = new TextBlock();
                        selfLbl.Text = "  (si mesmo)";
                        selfLbl.Foreground = UiTheme.TextSecondary;
                        selfLbl.FontStyle = FontStyles.Italic;
                        selfLbl.FontSize = 12;
                        selfLbl.VerticalAlignment = VerticalAlignment.Center;
                        ruleTextStack.Children.Add(selfLbl);
                    }
                    else
                    {
                        TextBlock arrowLbl = new TextBlock();
                        arrowLbl.Text = " : ";
                        arrowLbl.Foreground = UiTheme.TextMuted;
                        arrowLbl.FontWeight = FontWeights.Bold;
                        arrowLbl.FontSize = 13;
                        ruleTextStack.Children.Add(arrowLbl);

                        TextBlock keyLbl = new TextBlock();
                        keyLbl.Text = capturedRule.KeyName;
                        keyLbl.Foreground = UiTheme.TextPrimary;
                        keyLbl.FontWeight = FontWeights.SemiBold;
                        keyLbl.FontSize = 13;
                        ruleTextStack.Children.Add(keyLbl);
                    }

                    rDock.Children.Add(btnRemRule);
                    rDock.Children.Add(ruleTextStack);
                    rRow.Child = rDock;
                    rulesListPanel.Children.Add(rRow);
                }
            };

            renderRulesList();

            Grid addRuleGrid = new Grid();
            addRuleGrid.Margin = new Thickness(0, 8, 0, 0);
            ColumnDefinition rc1 = new ColumnDefinition(); rc1.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition rcArrow = new ColumnDefinition(); rcArrow.Width = GridLength.Auto;
            ColumnDefinition rc2 = new ColumnDefinition(); rc2.Width = new GridLength(1, GridUnitType.Star);
            ColumnDefinition rcBtn = new ColumnDefinition(); rcBtn.Width = GridLength.Auto;
            addRuleGrid.ColumnDefinitions.Add(rc1);
            addRuleGrid.ColumnDefinitions.Add(rcArrow);
            addRuleGrid.ColumnDefinitions.Add(rc2);
            addRuleGrid.ColumnDefinitions.Add(rcBtn);

            TextBox txtNewSec = CreateTextSettingBox("Seção (ex: HTTPREST ou <ambiente>)");
            Grid.SetColumn(txtNewSec, 0);
            addRuleGrid.Children.Add(txtNewSec);

            TextBlock sepArrow = new TextBlock();
            sepArrow.Text = "  :  ";
            sepArrow.Foreground = UiTheme.TextMuted;
            sepArrow.FontWeight = FontWeights.Bold;
            sepArrow.FontSize = 14;
            sepArrow.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(sepArrow, 1);
            addRuleGrid.Children.Add(sepArrow);

            TextBox txtNewKey = CreateTextSettingBox("Chave (ex: Port, ou vazio = si mesmo)");
            txtNewKey.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(txtNewKey, 2);
            addRuleGrid.Children.Add(txtNewKey);

            Button btnAddRule = UiTheme.CreateActionButton("+ Adicionar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnAddRule.Height = 32;
            btnAddRule.Click += delegate
            {
                TentarAdicionarRegraConflito(txtNewSec, txtNewKey, tempRules, renderRulesList);
            };
            Grid.SetColumn(btnAddRule, 3);
            addRuleGrid.Children.Add(btnAddRule);

            rulesCardStack.Children.Add(addRuleGrid);
            cardRules.Child = rulesCardStack;
            contentStack.Children.Add(cardRules);

            contentStack.Children.Add(CreateSettingsSectionHeader("Perfil, Equipe & Atualizações (SHA-256)"));

            Border cardProfile = CreateSettingsCard();
            StackPanel profileStack = new StackPanel();

            TextBlock profTitle = new TextBlock();
            profTitle.Text = "Exportar / Importar Perfil do TOTVSHub (.json)";
            profTitle.Foreground = UiTheme.TextPrimary;
            profTitle.FontSize = 13;
            profTitle.FontWeight = FontWeights.Bold;
            profileStack.Children.Add(profTitle);

            TextBlock profDesc = new TextBlock();
            profDesc.Text = "Salve ou compartilhe regras de alerta, links customizados, notas, favoritos, tags, caminhos e preferências com sua equipe.";
            profDesc.Foreground = UiTheme.TextSecondary;
            profDesc.FontSize = 11.5;
            profDesc.TextWrapping = TextWrapping.Wrap;
            profDesc.Margin = new Thickness(0, 3, 0, 10);
            profileStack.Children.Add(profDesc);

            StackPanel profBtns = new StackPanel();
            profBtns.Orientation = Orientation.Horizontal;
            profBtns.Margin = new Thickness(0, 0, 0, 14);

            Button btnExportProf = UiTheme.CreateActionButton("Exportar Perfil (.json)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnExportProf.Margin = new Thickness(0, 0, 8, 0);
            btnExportProf.Click += delegate { ExportarPerfilJson(); };

            Button btnImportProf = UiTheme.CreateActionButton("Importar Perfil (.json)", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnImportProf.Margin = new Thickness(0, 0, 8, 0);
            btnImportProf.Click += delegate { ImportarPerfilJson(); };

            Button btnVerifySha = UiTheme.CreateActionButton("Validar SHA-256 de arquivo", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnVerifySha.Click += delegate { AbrirDialogoValidarSha256(""); };

            profBtns.Children.Add(btnExportProf);
            profBtns.Children.Add(btnImportProf);
            profBtns.Children.Add(btnVerifySha);
            profileStack.Children.Add(profBtns);

            TextBlock updTitle = new TextBlock();
            updTitle.Text = "URL do Servidor de Atualizações (Opcional)";
            updTitle.Foreground = UiTheme.TextPrimary;
            updTitle.FontSize = 12;
            updTitle.FontWeight = FontWeights.SemiBold;
            profileStack.Children.Add(updTitle);

            TextBlock updSub = new TextBlock();
            updSub.Text = "Deixe vazio para usar a verificação padrão do TOTVSHub. Aceita JSON ou .txt.";
            updSub.Foreground = UiTheme.TextMuted;
            updSub.FontSize = 11;
            updSub.Margin = new Thickness(0, 2, 0, 6);
            profileStack.Children.Add(updSub);

            DockPanel manifestDock = new DockPanel();
            TextBox txtManifestUrl = CreateTextSettingBox("URL personalizada (opcional)");
            txtManifestUrl.Text = _updateManifestUrl ?? "";

            Button btnSaveManifest = UiTheme.CreateActionButton("Salvar URL", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnSaveManifest.Height = 32;
            btnSaveManifest.Margin = new Thickness(8, 0, 0, 0);
            btnSaveManifest.Click += delegate
            {
                SalvarUpdateManifestUrl(txtManifestUrl.Text);
                StyledDialog.Info(this, "Manifesto Salvo", "URL do manifesto de atualização salva com sucesso!");
            };
            DockPanel.SetDock(btnSaveManifest, Dock.Right);
            manifestDock.Children.Add(btnSaveManifest);
            manifestDock.Children.Add(txtManifestUrl);
            profileStack.Children.Add(manifestDock);

            cardProfile.Child = profileStack;
            contentStack.Children.Add(cardProfile);

            // Item 20: Tags detectadas nos logs
            contentStack.Children.Add(CreateSettingsSectionHeader("Tags Detectadas nos Logs"));

            Border cardLogTags = CreateSettingsCard();
            StackPanel logTagsStack = new StackPanel();

            DockPanel logTagsHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            Button btnRestoreLogTags = UiTheme.CreateActionButton("↺ Restaurar padrão", UiTheme.NeutralBtnHex, UiTheme.PrimaryBlueHex);
            btnRestoreLogTags.Height = 26;
            btnRestoreLogTags.FontSize = 11;
            btnRestoreLogTags.Padding = new Thickness(10, 0, 10, 0);
            DockPanel.SetDock(btnRestoreLogTags, Dock.Right);
            logTagsHead.Children.Add(btnRestoreLogTags);
            logTagsHead.Children.Add(CreateSettingsDesc("Configure quais palavras/tags serão detectadas automaticamente nos logs (além de THREAD ERROR e ERROR), exibidas nos alertas, filtros rápidos e Monitoramento."));
            logTagsStack.Children.Add(logTagsHead);

            WrapPanel logTagsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            logTagsStack.Children.Add(logTagsWrap);

            Action renderLogTags = null;
            renderLogTags = delegate
            {
                logTagsWrap.Children.Clear();
                foreach (string t in tempLogTags)
                {
                    string capTag = t;
                    Border tp = new Border
                    {
                        Background = UiTheme.TagBg,
                        BorderBrush = UiTheme.AccentAmber,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(10, 4, 6, 4),
                        Margin = new Thickness(0, 0, 6, 6)
                    };
                    StackPanel tpSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    tpSp.Children.Add(new TextBlock
                    {
                        Text = capTag,
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 6, 0)
                    });
                    Button btnRmTag = UiTheme.CreateActionButton("✕", "Transparent", "#DC2626");
                    btnRmTag.Width = 20;
                    btnRmTag.Height = 20;
                    btnRmTag.FontSize = 10;
                    btnRmTag.Padding = new Thickness(0);
                    btnRmTag.Click += delegate
                    {
                        tempLogTags.RemoveAll(x => string.Equals(x, capTag, StringComparison.OrdinalIgnoreCase));
                        renderLogTags();
                    };
                    tpSp.Children.Add(btnRmTag);
                    tp.Child = tpSp;
                    logTagsWrap.Children.Add(tp);
                }
            };
            renderLogTags();

            DockPanel addLogTagRow = new DockPanel();
            Button btnAddLogTag = UiTheme.CreateActionButton("+ Adicionar tag", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnAddLogTag.Height = 32;
            btnAddLogTag.Padding = new Thickness(12, 0, 12, 0);
            btnAddLogTag.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(btnAddLogTag, Dock.Right);

            TextBox txtNewLogTag;
            FrameworkElement newLogTagBox = CreateTextSettingBoxContainer("Ex: WARNING, LOCK, TIMEOUT, EXCEPTION...", out txtNewLogTag);
            addLogTagRow.Children.Add(btnAddLogTag);
            addLogTagRow.Children.Add(newLogTagBox);
            logTagsStack.Children.Add(addLogTagRow);

            btnAddLogTag.Click += delegate
            {
                string val = (txtNewLogTag.Text ?? "").Trim();
                if (string.IsNullOrEmpty(val)) return;
                if (!tempLogTags.Any(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    tempLogTags.Add(val);
                    renderLogTags();
                }
                txtNewLogTag.Text = "";
            };

            btnRestoreLogTags.Click += delegate
            {
                tempLogTags.Clear();
                tempLogTags.AddRange(ObterLogTagsPadrao());
                renderLogTags();
            };

            cardLogTags.Child = logTagsStack;
            contentStack.Children.Add(cardLogTags);

            // Item 21: Nomes de arquivos de log que entram e saem
            contentStack.Children.Add(CreateSettingsSectionHeader("Arquivos de Log Monitorados (Entra / Sai)"));

            Border cardLogFiles = CreateSettingsCard();
            StackPanel logFilesStack = new StackPanel();

            DockPanel autoExtRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            UIElement toggleAutoExt = UiTheme.CreateModernToggleSwitch(tempLogAutoTxt, "Sim", "Não", delegate(bool val)
            {
                tempLogAutoTxt = val;
            });
            DockPanel.SetDock(toggleAutoExt, Dock.Right);
            StackPanel autoExtLbl = new StackPanel();
            autoExtLbl.Children.Add(CreateSettingsTitle("Incluir automaticamente arquivos .log / .txt / .out"));
            autoExtLbl.Children.Add(CreateSettingsDesc("Mantém a descoberta padrão de .log e .txt. Desative para listar somente arquivos cujo nome contenha os trechos cadastrados em 'Entram'."));
            autoExtRow.Children.Add(toggleAutoExt);
            autoExtRow.Children.Add(autoExtLbl);
            logFilesStack.Children.Add(autoExtRow);

            // Trechos que ENTRAM
            logFilesStack.Children.Add(CreateSettingsTitle("Nomes / trechos que ENTRAM (procura se o nome do arquivo contém)"));
            logFilesStack.Children.Add(CreateSettingsDesc("Qualquer arquivo na pasta cujo nome contenha um desses trechos será exibido nos logs."));
            WrapPanel logIncWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            logFilesStack.Children.Add(logIncWrap);

            Action renderLogInc = null;
            renderLogInc = delegate
            {
                logIncWrap.Children.Clear();
                if (tempLogInclude.Count == 0)
                {
                    logIncWrap.Children.Add(new TextBlock { Text = "Nenhum trecho extra cadastrado.", Foreground = UiTheme.TextMuted, FontSize = 11 });
                    return;
                }
                foreach (string inc in tempLogInclude)
                {
                    string cap = inc;
                    Border p = new Border { Background = UiTheme.TagBg, BorderBrush = UiTheme.AccentGreen, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3, 6, 3), Margin = new Thickness(0, 0, 6, 6) };
                    StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    sp.Children.Add(new TextBlock { Text = "+ " + cap, Foreground = UiTheme.TextPrimary, FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                    Button rm = UiTheme.CreateActionButton("✕", "Transparent", "#DC2626");
                    rm.Width = 18; rm.Height = 18; rm.FontSize = 10; rm.Padding = new Thickness(0);
                    rm.Click += delegate { tempLogInclude.RemoveAll(x => string.Equals(x, cap, StringComparison.OrdinalIgnoreCase)); renderLogInc(); };
                    sp.Children.Add(rm);
                    p.Child = sp;
                    logIncWrap.Children.Add(p);
                }
            };
            renderLogInc();

            DockPanel addIncRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            Button btnAddInc = UiTheme.CreateActionButton("+ Entra", "#059669", "#10B981");
            btnAddInc.Height = 30; btnAddInc.Padding = new Thickness(12, 0, 12, 0); btnAddInc.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(btnAddInc, Dock.Right);
            TextBox txtNewInc;
            FrameworkElement newIncBox = CreateTextSettingBoxContainer("Ex: console, appserver, totvs, treports...", out txtNewInc);
            addIncRow.Children.Add(btnAddInc);
            addIncRow.Children.Add(newIncBox);
            logFilesStack.Children.Add(addIncRow);
            btnAddInc.Click += delegate
            {
                string val = (txtNewInc.Text ?? "").Trim();
                if (string.IsNullOrEmpty(val)) return;
                if (!tempLogInclude.Any(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    tempLogInclude.Add(val);
                    renderLogInc();
                }
                txtNewInc.Text = "";
            };

            // Trechos que SAEM
            logFilesStack.Children.Add(CreateSettingsTitle("Nomes / trechos que SAEM (ocultar arquivos cujo nome contém)"));
            logFilesStack.Children.Add(CreateSettingsDesc("Arquivos que contenham qualquer um desses trechos serão ignorados da lista de logs."));
            WrapPanel logExcWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            logFilesStack.Children.Add(logExcWrap);

            Action renderLogExc = null;
            renderLogExc = delegate
            {
                logExcWrap.Children.Clear();
                if (tempLogExclude.Count == 0)
                {
                    logExcWrap.Children.Add(new TextBlock { Text = "Nenhuma exclusão cadastrada.", Foreground = UiTheme.TextMuted, FontSize = 11 });
                    return;
                }
                foreach (string exc in tempLogExclude)
                {
                    string cap = exc;
                    Border p = new Border { Background = UiTheme.TagBg, BorderBrush = UiTheme.AccentRed, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3, 6, 3), Margin = new Thickness(0, 0, 6, 6) };
                    StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    sp.Children.Add(new TextBlock { Text = "− " + cap, Foreground = UiTheme.TextPrimary, FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                    Button rm = UiTheme.CreateActionButton("✕", "Transparent", "#DC2626");
                    rm.Width = 18; rm.Height = 18; rm.FontSize = 10; rm.Padding = new Thickness(0);
                    rm.Click += delegate { tempLogExclude.RemoveAll(x => string.Equals(x, cap, StringComparison.OrdinalIgnoreCase)); renderLogExc(); };
                    sp.Children.Add(rm);
                    p.Child = sp;
                    logExcWrap.Children.Add(p);
                }
            };
            renderLogExc();

            DockPanel addExcRow = new DockPanel();
            Button btnAddExc = UiTheme.CreateActionButton("+ Sai", "#DC2626", "#EF4444");
            btnAddExc.Height = 30; btnAddExc.Padding = new Thickness(12, 0, 12, 0); btnAddExc.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(btnAddExc, Dock.Right);
            TextBox txtNewExc;
            FrameworkElement newExcBox = CreateTextSettingBoxContainer("Ex: readme, old, backup, license...", out txtNewExc);
            addExcRow.Children.Add(btnAddExc);
            addExcRow.Children.Add(newExcBox);
            logFilesStack.Children.Add(addExcRow);
            btnAddExc.Click += delegate
            {
                string val = (txtNewExc.Text ?? "").Trim();
                if (string.IsNullOrEmpty(val)) return;
                if (!tempLogExclude.Any(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    tempLogExclude.Add(val);
                    renderLogExc();
                }
                txtNewExc.Text = "";
            };

            cardLogFiles.Child = logFilesStack;
            contentStack.Children.Add(cardLogFiles);

            contentStack.Children.Add(CreateSettingsSectionHeader("Sobre"));

            Border cardAbout = CreateSettingsCard();
            StackPanel aboutStack = new StackPanel();

            DockPanel aboutTopDock = new DockPanel();
            aboutTopDock.Margin = new Thickness(0, 0, 0, 10);

            StackPanel aboutRightBtns = new StackPanel();
            aboutRightBtns.Orientation = Orientation.Horizontal;
            aboutRightBtns.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(aboutRightBtns, Dock.Right);

            Button btnRestoreDefault = UiTheme.CreateActionButton("Restaurar padrão", "#DC2626", "#EF4444");
            btnRestoreDefault.Margin = new Thickness(0, 0, 8, 0);
            btnRestoreDefault.ToolTip = "Desoculta tudo e volta todas as configurações para o padrão";
            btnRestoreDefault.Click += delegate
            {
                ExecutarRestaurarConfiguracoesPadrao();
            };

            bool hasPendingUpd = !string.IsNullOrEmpty(_availableUpdateVersion);
            _settingsDownloadUpdateBtn = UiTheme.CreateActionButton(
                hasPendingUpd ? ("⬇ Baixar nova versão (v" + _availableUpdateVersion + ")") : "⬇ Baixar nova versão",
                "#059669",
                "#10B981");
            _settingsDownloadUpdateBtn.Margin = new Thickness(0, 0, 8, 0);
            _settingsDownloadUpdateBtn.Visibility = hasPendingUpd ? Visibility.Visible : Visibility.Collapsed;
            _settingsDownloadUpdateBtn.ToolTip = "Abrir pasta do Google Drive para baixar a nova versão";
            _settingsDownloadUpdateBtn.Click += delegate
            {
                IniciarDownloadEGuiaAtualizacao(_availableUpdateVersion, _availableUpdateDownloadUrl);
            };

            Button btnCheckUpdates = UiTheme.CreateActionButton("Verificar atualizações", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnCheckUpdates.ToolTip = "Consultar o servidor para verificar se há uma nova versão disponível";
            btnCheckUpdates.Click += delegate { SalvarUpdateManifestUrl(txtManifestUrl.Text); VerificarAtualizacaoComManifestoAsync(false); };

            aboutRightBtns.Children.Add(btnRestoreDefault);
            aboutRightBtns.Children.Add(_settingsDownloadUpdateBtn);
            aboutRightBtns.Children.Add(btnCheckUpdates);
            aboutTopDock.Children.Add(aboutRightBtns);

            StackPanel aboutTop = new StackPanel();
            aboutTop.Orientation = Orientation.Horizontal;
            aboutTop.Children.Add(TotvsLogo.CreateTotvsWhiteSvgLogo(_cachedSvgPath, 30));

            StackPanel aboutTitles = new StackPanel();
            aboutTitles.Margin = new Thickness(12, 0, 10, 0);
            aboutTitles.VerticalAlignment = VerticalAlignment.Center;

            TextBlock aboutName = new TextBlock();
            aboutName.Text = "TOTVSHub  •  " + UiTheme.AppVersion;
            aboutName.Foreground = UiTheme.TextPrimary;
            aboutName.FontSize = 14;
            aboutName.FontWeight = FontWeights.Bold;

            TextBlock aboutContact = new TextBlock();
            aboutContact.Text = "Dúvidas, contate vinicius.domingues@totvs.com.br";
            aboutContact.Foreground = UiTheme.AccentLightBlue;
            aboutContact.FontSize = 12;
            aboutContact.Margin = new Thickness(0, 2, 0, 0);

            aboutTitles.Children.Add(aboutName);
            aboutTitles.Children.Add(aboutContact);
            aboutTop.Children.Add(aboutTitles);
            aboutTopDock.Children.Add(aboutTop);
            aboutStack.Children.Add(aboutTopDock);

            TextBlock aboutDesc = new TextBlock();
            aboutDesc.Text = "O TOTVSHub é uma central unificada projetada para simplificar o gerenciamento diário de ambientes TOTVS AppServer (Console e Serviços do Windows). Permite monitorar estados em tempo real, detectar duplicidades de portas e chaves no appserver.ini, organizar anotações por base e editar configurações de forma visual e segura.";
            aboutDesc.Foreground = UiTheme.TextSecondary;
            aboutDesc.FontSize = 12;
            aboutDesc.TextWrapping = TextWrapping.Wrap;
            aboutDesc.LineHeight = 18;
            aboutStack.Children.Add(aboutDesc);

            cardAbout.Child = aboutStack;
            contentStack.Children.Add(cardAbout);

            scroll.Content = contentStack;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            Border bottomBar = new Border();
            bottomBar.Background = UiTheme.BgHeader;
            bottomBar.BorderBrush = UiTheme.BorderSubtle;
            bottomBar.BorderThickness = new Thickness(0, 1, 0, 0);
            bottomBar.Padding = new Thickness(24, 12, 24, 12);

            Button btnSaveSettings = UiTheme.CreateActionButton("Salvar", "#059669", "#10B981");
            btnSaveSettings.Padding = new Thickness(22, 8, 22, 8);
            btnSaveSettings.HorizontalAlignment = HorizontalAlignment.Right;
            btnSaveSettings.Click += delegate
            {
                ExecutarSalvarConfiguracoes(
                    txtPollMin.Text,
                    txtScanMin.Text,
                    txtBrowserSec.Text,
                    tempDark,
                    tempUseSidebarNav,
                    tempAutoStart,
                    tempIgnoreOld,
                    tempShowUser,
                    tempShowComments,
                    tempWindowsNotifications,
                    tempIgnoreSameSubfolder,
                    tempRootPath,
                    tempDbAccessPath,
                    tempSmartViewPath,
                    tempRules,
                    tempLinks,
                    tempHiddenButtons,
                    tempLogTags,
                    tempLogAutoTxt,
                    tempLogInclude,
                    tempLogExclude
                );
            };

            bottomBar.Child = btnSaveSettings;
            Grid.SetRow(bottomBar, 2);
            root.Children.Add(bottomBar);

            _pageHost.Content = root;
        }

        private UIElement RenderFormulaVisualPills(string formula)
        {
            WrapPanel sp = new WrapPanel();
            sp.VerticalAlignment = VerticalAlignment.Center;

            string safeFormula = formula ?? "";
            MatchCollection matches = Regex.Matches(safeFormula, @"(\{[^}]+\}|<[^>]+>)");
            int lastIdx = 0;
            foreach (Match m in matches)
            {
                if (m.Index > lastIdx)
                {
                    string literal = safeFormula.Substring(lastIdx, m.Index - lastIdx);
                    Border litPill = new Border();
                    litPill.Background = UiTheme.TagBg;
                    litPill.CornerRadius = new CornerRadius(4);
                    litPill.Padding = new Thickness(5, 1, 5, 1);
                    litPill.Margin = new Thickness(1, 0, 1, 0);

                    TextBlock litTb = new TextBlock();
                    litTb.Text = literal;
                    litTb.Foreground = UiTheme.TextSecondary;
                    litTb.FontSize = 11;
                    litTb.VerticalAlignment = VerticalAlignment.Center;
                    litPill.Child = litTb;
                    sp.Children.Add(litPill);
                }

                Border varPill = new Border();
                varPill.Background = UiTheme.BrushFromHex("#0C4A6E");
                varPill.BorderBrush = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                varPill.BorderThickness = new Thickness(1);
                varPill.CornerRadius = new CornerRadius(4);
                varPill.Padding = new Thickness(6, 1, 6, 1);
                varPill.Margin = new Thickness(2, 0, 2, 0);

                TextBlock varTb = new TextBlock();
                varTb.Text = m.Value;
                varTb.Foreground = UiTheme.AccentLightBlue;
                varTb.FontSize = 11;
                varTb.FontWeight = FontWeights.Bold;
                varPill.Child = varTb;
                sp.Children.Add(varPill);

                lastIdx = m.Index + m.Length;
            }

            if (lastIdx < safeFormula.Length)
            {
                string tail = safeFormula.Substring(lastIdx);
                Border tailPill = new Border();
                tailPill.Background = UiTheme.TagBg;
                tailPill.CornerRadius = new CornerRadius(4);
                tailPill.Padding = new Thickness(5, 1, 5, 1);
                tailPill.Margin = new Thickness(1, 0, 1, 0);

                TextBlock tailTb = new TextBlock();
                tailTb.Text = tail;
                tailTb.Foreground = UiTheme.TextSecondary;
                tailTb.FontSize = 11;
                tailTb.VerticalAlignment = VerticalAlignment.Center;
                tailPill.Child = tailTb;
                sp.Children.Add(tailPill);
            }

            return sp;
        }

        private FrameworkElement CreateTextSettingBoxContainer(string placeholder, out TextBox textBox)
        {
            Border bd = new Border();
            bd.Background = UiTheme.BgInput;
            bd.BorderBrush = UiTheme.BorderSubtle;
            bd.BorderThickness = new Thickness(1);
            bd.CornerRadius = new CornerRadius(6);
            bd.Height = 32;

            Grid grid = new Grid();

            TextBox tb = new TextBox();
            tb.Height = 32;
            tb.Foreground = UiTheme.TextPrimary;
            tb.Background = Brushes.Transparent;
            tb.BorderThickness = new Thickness(0);
            tb.CaretBrush = UiTheme.TextPrimary;
            tb.Padding = new Thickness(8, 0, 8, 0);
            tb.FontSize = 12;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.ToolTip = placeholder;

            TextBlock ph = new TextBlock();
            ph.Text = placeholder;
            ph.Foreground = UiTheme.TextMuted;
            ph.FontSize = 12;
            ph.VerticalAlignment = VerticalAlignment.Center;
            ph.Margin = new Thickness(9, 0, 8, 0);
            ph.IsHitTestVisible = false;
            ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;

            tb.TextChanged += delegate
            {
                ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };

            grid.Children.Add(ph);
            grid.Children.Add(tb);
            bd.Child = grid;

            textBox = tb;
            return bd;
        }

        private TextBox CreateTextSettingBox(string placeholder)
        {
            TextBox tb = new TextBox();
            tb.Height = 32;
            tb.Foreground = UiTheme.TextPrimary;
            tb.Background = UiTheme.BgInput;
            tb.CaretBrush = UiTheme.TextPrimary;
            tb.BorderBrush = UiTheme.BorderSubtle;
            tb.BorderThickness = new Thickness(1);
            tb.Padding = new Thickness(8, 0, 8, 0);
            tb.FontSize = 12;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.ToolTip = placeholder;
            return tb;
        }

        private TextBlock CreateSettingsSectionHeader(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text.ToUpperInvariant();
            tb.Foreground = UiTheme.TextMuted;
            tb.FontSize = 11;
            tb.FontWeight = FontWeights.Bold;
            tb.Margin = new Thickness(2, 6, 0, 8);
            return tb;
        }

        private Border CreateSettingsCard()
        {
            Border b = new Border();
            b.Background = UiTheme.BgCard;
            b.BorderBrush = UiTheme.BorderSubtle;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = new Thickness(18, 15, 18, 15);
            b.Margin = new Thickness(0, 0, 0, 16);
            return b;
        }

        private TextBlock CreateSettingsTitle(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Foreground = UiTheme.TextPrimary;
            tb.FontSize = 13;
            tb.FontWeight = FontWeights.SemiBold;
            return tb;
        }

        private TextBlock CreateSettingsDesc(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Foreground = UiTheme.TextSecondary;
            tb.FontSize = 11;
            tb.Margin = new Thickness(0, 2, 16, 0);
            tb.TextWrapping = TextWrapping.Wrap;
            return tb;
        }

        private TextBox CreateNumericSettingBox(string val)
        {
            TextBox tb = new TextBox();
            tb.Text = val;
            tb.Width = 76;
            tb.Height = 32;
            tb.Foreground = UiTheme.TextPrimary;
            tb.Background = UiTheme.BgInput;
            tb.CaretBrush = UiTheme.TextPrimary;
            tb.BorderBrush = UiTheme.BorderSubtle;
            tb.BorderThickness = new Thickness(1);
            tb.FontSize = 13;
            tb.FontWeight = FontWeights.Bold;
            tb.TextAlignment = TextAlignment.Center;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            return tb;
        }

        private UIElement CreateUnitNumericSettingBox(string val, string unitSuffix, out TextBox textBox)
        {
            Border bd = new Border();
            bd.Width = 92;
            bd.Height = 32;
            bd.Background = UiTheme.BgInput;
            bd.BorderBrush = UiTheme.BorderSubtle;
            bd.BorderThickness = new Thickness(1);
            bd.CornerRadius = new CornerRadius(6);
            bd.Padding = new Thickness(6, 0, 8, 0);

            DockPanel dp = new DockPanel();
            TextBlock unitLbl = new TextBlock();
            unitLbl.Text = unitSuffix;
            unitLbl.Foreground = UiTheme.AccentLightBlue;
            unitLbl.FontSize = 13;
            unitLbl.FontWeight = FontWeights.Bold;
            unitLbl.VerticalAlignment = VerticalAlignment.Center;
            unitLbl.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(unitLbl, Dock.Right);
            dp.Children.Add(unitLbl);

            TextBox tb = new TextBox();
            tb.Text = val;
            tb.Foreground = UiTheme.TextPrimary;
            tb.Background = Brushes.Transparent;
            tb.CaretBrush = UiTheme.TextPrimary;
            tb.BorderThickness = new Thickness(0);
            tb.FontSize = 13;
            tb.FontWeight = FontWeights.Bold;
            tb.TextAlignment = TextAlignment.Right;
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            dp.Children.Add(tb);

            bd.Child = dp;
            textBox = tb;
            return bd;
        }

        private DockPanel CreateTimerRowElement(string title, string desc, UIElement inputControl, bool bottomMargin)
        {
            DockPanel dp = new DockPanel();
            if (bottomMargin) dp.Margin = new Thickness(0, 0, 0, 14);
            DockPanel.SetDock(inputControl, Dock.Right);

            StackPanel labels = new StackPanel();
            labels.VerticalAlignment = VerticalAlignment.Center;
            labels.Children.Add(CreateSettingsTitle(title));
            labels.Children.Add(CreateSettingsDesc(desc));

            dp.Children.Add(inputControl);
            dp.Children.Add(labels);
            return dp;
        }

        private DockPanel CreateTimerRow(string title, string desc, TextBox inputBox, bool bottomMargin)
        {
            DockPanel dp = new DockPanel();
            if (bottomMargin) dp.Margin = new Thickness(0, 0, 0, 14);
            DockPanel.SetDock(inputBox, Dock.Right);

            StackPanel labels = new StackPanel();
            labels.VerticalAlignment = VerticalAlignment.Center;
            labels.Children.Add(CreateSettingsTitle(title));
            labels.Children.Add(CreateSettingsDesc(desc));

            dp.Children.Add(inputBox);
            dp.Children.Add(labels);
            return dp;
        }

        private DockPanel CreateFolderSettingRow(string title, string desc, string currentPath, Action<string> onPathChanged, bool bottomMargin)
        {
            DockPanel dp = new DockPanel();
            if (bottomMargin) dp.Margin = new Thickness(0, 0, 0, 14);

            StackPanel rightControls = new StackPanel();
            rightControls.Orientation = Orientation.Horizontal;
            rightControls.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(rightControls, Dock.Right);

            TextBox txtPath = new TextBox();
            txtPath.Text = currentPath ?? "";
            txtPath.Width = 320;
            txtPath.Height = 30;
            txtPath.Foreground = UiTheme.TextPrimary;
            txtPath.Background = UiTheme.BgInput;
            txtPath.CaretBrush = UiTheme.TextPrimary;
            txtPath.BorderBrush = UiTheme.BorderSubtle;
            txtPath.BorderThickness = new Thickness(1);
            txtPath.Padding = new Thickness(8, 0, 8, 0);
            txtPath.VerticalContentAlignment = VerticalAlignment.Center;
            txtPath.FontSize = 12;
            txtPath.Margin = new Thickness(0, 0, 6, 0);
            txtPath.TextChanged += delegate
            {
                if (onPathChanged != null) onPathChanged(txtPath.Text.Trim());
            };
            rightControls.Children.Add(txtPath);

            Button btnBrowse = UiTheme.CreateActionButton("Alterar...", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBrowse.Height = 30;
            btnBrowse.FontSize = 11;
            btnBrowse.Padding = new Thickness(12, 0, 12, 0);
            btnBrowse.Click += delegate
            {
                SelecionarPastaSetting(title, txtPath, onPathChanged);
            };
            rightControls.Children.Add(btnBrowse);

            dp.Children.Add(rightControls);

            StackPanel labels = new StackPanel();
            labels.VerticalAlignment = VerticalAlignment.Center;
            labels.Children.Add(CreateSettingsTitle(title));
            labels.Children.Add(CreateSettingsDesc(desc));
            dp.Children.Add(labels);

            return dp;
        }
    }
}
