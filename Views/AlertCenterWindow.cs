using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TOTVSHub
{
    public class AlertCenterWindow : Window
    {
        public Action<AmbienteInfo> OnOpenIniRequested { get; set; }
        public Func<AmbienteInfo, AlertaConflito, bool> OnReallocatePortRequested { get; set; }

        public AlertCenterWindow(List<AlertaConflito> alertas)
        {
            Title = string.Format("Alertas ({0})", alertas.Count);
            Icon = TotvsLogo.CreateTotvsWindowImageSource(null);
            Width = 740;
            Height = 560;
            MinWidth = 580;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            Background = UiTheme.BgWindow;
            FontFamily = new FontFamily("Segoe UI");

            UiTheme.ApplyWindowChromeState(this, false);

            Border shell = new Border();
            shell.Background = UiTheme.BgWindow;
            shell.BorderBrush = UiTheme.BorderSubtle;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(12);

            Grid root = new Grid();
            RowDefinition r0 = new RowDefinition(); r0.Height = GridLength.Auto;
            RowDefinition r1 = new RowDefinition(); r1.Height = new GridLength(1, GridUnitType.Star);
            root.RowDefinitions.Add(r0);
            root.RowDefinitions.Add(r1);

            Border header = new Border();
            header.Background = UiTheme.BgHeader;
            header.BorderBrush = UiTheme.BorderSubtle;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(18, 12, 14, 12);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 1)
                {
                    try { DragMove(); } catch { }
                }
            };

            DockPanel dock = new DockPanel();
            StackPanel winBtns = UiTheme.CreateStandardWindowControlButtons(this);
            DockPanel.SetDock(winBtns, Dock.Right);
            dock.Children.Add(winBtns);

            StackPanel titleStack = new StackPanel();
            titleStack.Orientation = Orientation.Horizontal;
            titleStack.VerticalAlignment = VerticalAlignment.Center;

            titleStack.Children.Add(UiTheme.CreateThinBellIcon(UiTheme.TextPrimary));

            TextBlock lblTitle = new TextBlock();
            lblTitle.Text = string.Format("Central de Alertas ({0})", alertas.Count);
            lblTitle.Foreground = UiTheme.TextPrimary;
            lblTitle.FontSize = 15;
            lblTitle.FontWeight = FontWeights.Bold;
            lblTitle.Margin = new Thickness(10, 0, 0, 0);
            titleStack.Children.Add(lblTitle);

            dock.Children.Add(titleStack);
            header.Child = dock;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Padding = new Thickness(18, 14, 18, 18);

            StackPanel listPanel = new StackPanel();

            if (alertas.Count == 0)
            {
                Border okBox = new Border();
                okBox.Background = UiTheme.BgCard;
                okBox.BorderBrush = UiTheme.BorderSubtle;
                okBox.BorderThickness = new Thickness(1);
                okBox.CornerRadius = new CornerRadius(10);
                okBox.Padding = new Thickness(24);
                okBox.Margin = new Thickness(0, 20, 0, 0);

                StackPanel okStack = new StackPanel();
                okStack.HorizontalAlignment = HorizontalAlignment.Center;

                TextBlock okTitle = new TextBlock();
                okTitle.Text = "✓ Nenhum alerta ou conflito detectado";
                okTitle.Foreground = UiTheme.TextPrimary;
                okTitle.FontSize = 14;
                okTitle.FontWeight = FontWeights.Bold;
                okTitle.HorizontalAlignment = HorizontalAlignment.Center;

                TextBlock okSub = new TextBlock();
                okSub.Text = "Portas, DBAccess, caminhos e regras dos ambientes estão consistentes.";
                okSub.Foreground = UiTheme.TextSecondary;
                okSub.FontSize = 12;
                okSub.Margin = new Thickness(0, 6, 0, 0);
                okSub.HorizontalAlignment = HorizontalAlignment.Center;

                okStack.Children.Add(okTitle);
                okStack.Children.Add(okSub);
                okBox.Child = okStack;
                listPanel.Children.Add(okBox);
            }
            else
            {
                foreach (AlertaConflito alerta in alertas)
                {
                    AlertaConflito capturedAlerta = alerta;

                    Border card = new Border();
                    card.Background = UiTheme.BgCard;
                    card.BorderBrush = UiTheme.BorderSubtle;
                    card.BorderThickness = new Thickness(1);
                    card.CornerRadius = new CornerRadius(10);
                    card.Padding = new Thickness(14, 12, 14, 12);
                    card.Margin = new Thickness(0, 0, 0, 10);

                    StackPanel cardStack = new StackPanel();

                    DockPanel titleDock = new DockPanel();
                    string cat = string.IsNullOrWhiteSpace(alerta.Categoria) ? "Conflito" : alerta.Categoria;
                    string catHex = "#EF4444";
                    string catLabel = "Conflito";
                    if (string.Equals(cat, "DBAccess", StringComparison.OrdinalIgnoreCase))
                    {
                        catHex = "#F59E0B";
                        catLabel = "DBAccess";
                    }
                    else if (string.Equals(cat, "Caminho", StringComparison.OrdinalIgnoreCase))
                    {
                        catHex = "#FB923C";
                        catLabel = "Caminho";
                    }
                    else if (string.Equals(cat, "PortaExterna", StringComparison.OrdinalIgnoreCase))
                    {
                        catHex = "#8B5CF6";
                        catLabel = "Porta Externa";
                    }
                    else if (string.Equals(cat, "SqlLock", StringComparison.OrdinalIgnoreCase))
                    {
                        catHex = "#EF4444";
                        catLabel = "SQL Lock";
                    }

                    Border catPill = new Border();
                    catPill.Background = UiTheme.TagBg;
                    catPill.BorderBrush = UiTheme.BrushFromHex(catHex);
                    catPill.BorderThickness = new Thickness(1);
                    catPill.CornerRadius = new CornerRadius(6);
                    catPill.Padding = new Thickness(7, 2, 7, 2);
                    catPill.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(catPill, Dock.Right);

                    TextBlock catTxt = new TextBlock();
                    catTxt.Text = catLabel;
                    catTxt.Foreground = UiTheme.BrushFromHex(catHex);
                    catTxt.FontSize = 10;
                    catTxt.FontWeight = FontWeights.Bold;
                    catPill.Child = catTxt;
                    titleDock.Children.Add(catPill);

                    TextBlock tTitle = new TextBlock();
                    tTitle.Text = alerta.Titulo;
                    tTitle.Foreground = UiTheme.TextPrimary;
                    tTitle.FontSize = 13;
                    tTitle.FontWeight = FontWeights.Bold;
                    tTitle.TextWrapping = TextWrapping.Wrap;
                    titleDock.Children.Add(tTitle);

                    cardStack.Children.Add(titleDock);

                    TextBlock tDesc = new TextBlock();
                    tDesc.Text = alerta.Descricao;
                    tDesc.Foreground = UiTheme.TextSecondary;
                    tDesc.FontSize = 12;
                    tDesc.TextWrapping = TextWrapping.Wrap;
                    tDesc.Margin = new Thickness(0, 4, 0, 8);
                    cardStack.Children.Add(tDesc);

                    foreach (AmbienteInfo env in alerta.Envolvidos)
                    {
                        AmbienteInfo capturedEnv = env;
                        Border envRow = new Border();
                        envRow.Background = UiTheme.BgInput;
                        envRow.BorderBrush = UiTheme.BorderSubtle;
                        envRow.BorderThickness = new Thickness(1);
                        envRow.CornerRadius = new CornerRadius(6);
                        envRow.Padding = new Thickness(10, 6, 8, 6);
                        envRow.Margin = new Thickness(0, 0, 0, 4);

                        DockPanel envDock = new DockPanel();

                        StackPanel actionsPanel = new StackPanel();
                        actionsPanel.Orientation = Orientation.Horizontal;
                        actionsPanel.VerticalAlignment = VerticalAlignment.Center;
                        DockPanel.SetDock(actionsPanel, Dock.Right);

                        if (capturedAlerta.CanAutoReallocatePort)
                        {
                            Button btnRealloc = UiTheme.CreateActionButton("Realocar porta livre", "#059669", "#10B981");
                            btnRealloc.Padding = new Thickness(9, 4, 9, 4);
                            btnRealloc.FontSize = 11;
                            btnRealloc.Margin = new Thickness(0, 0, 6, 0);
                            btnRealloc.ToolTip = "Calcula automaticamente a próxima porta TCP livre e atualiza o appserver.ini com backup";
                            btnRealloc.Click += delegate
                            {
                                if (OnReallocatePortRequested != null)
                                {
                                    bool ok = OnReallocatePortRequested(capturedEnv, capturedAlerta);
                                    if (ok)
                                        Close();
                                }
                            };
                            actionsPanel.Children.Add(btnRealloc);
                        }

                        Button btnFix = UiTheme.CreateActionButton("Configurar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                        btnFix.Padding = new Thickness(9, 4, 9, 4);
                        btnFix.FontSize = 11;
                        btnFix.Click += delegate
                        {
                            if (OnOpenIniRequested != null)
                            {
                                Close();
                                OnOpenIniRequested(capturedEnv);
                            }
                        };
                        actionsPanel.Children.Add(btnFix);

                        StackPanel envInfo = new StackPanel();
                        envInfo.VerticalAlignment = VerticalAlignment.Center;

                        TextBlock eName = new TextBlock();
                        eName.Text = string.Format("{0}  ({1})", capturedEnv.NomeIni, capturedEnv.PastaBase);
                        eName.Foreground = UiTheme.TextPrimary;
                        eName.FontSize = 12;
                        eName.FontWeight = FontWeights.SemiBold;

                        TextBlock ePath = new TextBlock();
                        ePath.Text = capturedEnv.AppDir;
                        ePath.Foreground = UiTheme.TextMuted;
                        ePath.FontSize = 11;

                        envInfo.Children.Add(eName);
                        envInfo.Children.Add(ePath);

                        envDock.Children.Add(actionsPanel);
                        envDock.Children.Add(envInfo);
                        envRow.Child = envDock;
                        cardStack.Children.Add(envRow);
                    }

                    card.Child = cardStack;
                    listPanel.Children.Add(card);
                }
            }

            scroll.Content = listPanel;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            shell.Child = root;
            Content = shell;
        }
    }
}
