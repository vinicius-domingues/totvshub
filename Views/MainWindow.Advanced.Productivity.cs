using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        // ====================================================================
        // FEATURE 9A: FAVORITOS (PIN) E TAGS COLORIDAS POR PROJETO / CLIENTE
        // ====================================================================
        private void CarregarFavoritosETagsAppData()
        {
            _favoriteDirs.Clear();
            try
            {
                if (!string.IsNullOrEmpty(_favoritesPrefPath) && File.Exists(_favoritesPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_favoritesPrefPath, Encoding.UTF8))
                    {
                        string clean = (line ?? "").Trim();
                        if (!string.IsNullOrEmpty(clean))
                            _favoriteDirs.Add(clean);
                    }
                }
            }
            catch { }

            _envTags.Clear();
            try
            {
                if (!string.IsNullOrEmpty(_envTagsPrefPath) && File.Exists(_envTagsPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_envTagsPrefPath, Encoding.UTF8))
                    {
                        int sep = line.IndexOf('|');
                        if (sep > 0)
                        {
                            string dir = line.Substring(0, sep).Trim();
                            string rawTags = line.Substring(sep + 1).Trim();
                            if (!string.IsNullOrEmpty(dir) && !string.IsNullOrEmpty(rawTags))
                            {
                                List<string> tagList = new List<string>();
                                foreach (string t in rawTags.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    string cleanTag = t.Trim();
                                    if (!string.IsNullOrEmpty(cleanTag) && !tagList.Any(x => string.Equals(x, cleanTag, StringComparison.OrdinalIgnoreCase)))
                                        tagList.Add(cleanTag);
                                }
                                if (tagList.Count > 0)
                                    _envTags[dir] = tagList;
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                if (!string.IsNullOrEmpty(_updateManifestUrlPrefPath) && File.Exists(_updateManifestUrlPrefPath))
                {
                    _updateManifestUrl = File.ReadAllText(_updateManifestUrlPrefPath, Encoding.UTF8).Trim();
                }
            }
            catch { }
        }

        private void SalvarFavoritosAppData()
        {
            try
            {
                if (!string.IsNullOrEmpty(_favoritesPrefPath))
                    File.WriteAllLines(_favoritesPrefPath, _favoriteDirs.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarTagsAppData()
        {
            try
            {
                if (string.IsNullOrEmpty(_envTagsPrefPath)) return;
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, List<string>> kv in _envTags)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null && kv.Value.Count > 0)
                    {
                        lines.Add(kv.Key + "|" + string.Join(",", kv.Value.ToArray()));
                    }
                }
                File.WriteAllLines(_envTagsPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarUpdateManifestUrl(string url)
        {
            _updateManifestUrl = (url ?? "").Trim();
            try
            {
                if (!string.IsNullOrEmpty(_updateManifestUrlPrefPath))
                    File.WriteAllText(_updateManifestUrlPrefPath, _updateManifestUrl, Encoding.UTF8);
            }
            catch { }
        }

        private bool EhAmbienteFavorito(AmbienteInfo amb)
        {
            if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return false;
            return _favoriteDirs.Contains(amb.AppDir);
        }

        private List<string> ObterTagsAmbiente(AmbienteInfo amb)
        {
            if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return new List<string>();
            List<string> list;
            if (_envTags.TryGetValue(amb.AppDir, out list) && list != null)
                return list;
            return new List<string>();
        }

        private List<string> ObterTodasTagsUnicas()
        {
            List<string> all = new List<string>();
            foreach (KeyValuePair<string, List<string>> kv in _envTags)
            {
                if (kv.Value == null) continue;
                foreach (string t in kv.Value)
                {
                    if (!string.IsNullOrWhiteSpace(t) && !all.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                        all.Add(t);
                }
            }
            all.Sort(StringComparer.OrdinalIgnoreCase);
            return all;
        }

        private static string ObterCorHexTag(string tag)
        {
            string upper = (tag ?? "").Trim().ToUpperInvariant();
            if (upper == "PRD" || upper == "PROD" || upper == "PRODUCAO" || upper == "PRODUÇÃO") return "#EF4444";
            if (upper == "HML" || upper == "HOMOLOG" || upper == "HOMOLOGACAO" || upper == "HOMOLOGAÇÃO") return "#F59E0B";
            if (upper == "DEV" || upper == "DESENV") return "#3B82F6";
            if (upper == "TLPP" || upper == "ADVPL") return "#8B5CF6";
            if (upper == "ESTUDO" || upper == "LAB" || upper == "TESTE") return "#10B981";

            string[] palette = new string[]
            {
                "#0EA5E9", "#8B5CF6", "#10B981", "#F59E0B",
                "#EC4899", "#06B6D4", "#6366F1", "#14B8A6"
            };
            int hash = 0;
            for (int i = 0; i < upper.Length; i++)
                hash = (hash * 31 + upper[i]) & 0x7FFFFFFF;
            return palette[hash % palette.Length];
        }

        private void AlternarFavoritoAmbiente(AmbienteInfo amb)
        {
            if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return;
            if (_favoriteDirs.Contains(amb.AppDir))
                _favoriteDirs.Remove(amb.AppDir);
            else
                _favoriteDirs.Add(amb.AppDir);

            SalvarFavoritosAppData();
            _lastRenderedOrderKey = null;
            if (_isInDashboardView)
                RenderizarCards();
        }

        private void AbrirModalEditarTags(AmbienteInfo amb)
        {
            if (amb == null) return;

            List<string> currentTags = new List<string>(ObterTagsAmbiente(amb));

            Window dlg = new Window();
            dlg.Title = "Tags do Ambiente";
            dlg.Owner = this;
            dlg.Width = 480;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border shell = new Border();
            shell.Background = UiTheme.BgCard;
            shell.BorderBrush = UiTheme.BorderSubtle;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(12);
            shell.Padding = new Thickness(20);

            StackPanel root = new StackPanel();

            TextBlock title = new TextBlock();
            title.Text = "Tags — " + amb.NomeIni;
            title.Foreground = UiTheme.TextPrimary;
            title.FontSize = 16;
            title.FontWeight = FontWeights.Bold;
            root.Children.Add(title);

            TextBlock sub = new TextBlock();
            sub.Text = "Categorize o ambiente por cliente, projeto ou tipo (ex.: HML, TLPP, Cliente A).";
            sub.Foreground = UiTheme.TextSecondary;
            sub.FontSize = 11.5;
            sub.TextWrapping = TextWrapping.Wrap;
            sub.Margin = new Thickness(0, 4, 0, 12);
            root.Children.Add(sub);

            WrapPanel activeWrap = new WrapPanel();
            activeWrap.Margin = new Thickness(0, 0, 0, 12);
            root.Children.Add(activeWrap);

            Action rebuildChips = null;
            rebuildChips = delegate
            {
                activeWrap.Children.Clear();
                if (currentTags.Count == 0)
                {
                    TextBlock empty = new TextBlock();
                    empty.Text = "Nenhuma tag atribuída.";
                    empty.Foreground = UiTheme.TextMuted;
                    empty.FontSize = 11.5;
                    activeWrap.Children.Add(empty);
                    return;
                }

                foreach (string t in currentTags)
                {
                    string captured = t;
                    string hex = ObterCorHexTag(captured);
                    Border chip = new Border();
                    chip.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#1E293B" : "#F1F5F9");
                    chip.BorderBrush = UiTheme.BrushFromHex(hex);
                    chip.BorderThickness = new Thickness(1);
                    chip.CornerRadius = new CornerRadius(10);
                    chip.Padding = new Thickness(8, 3, 6, 3);
                    chip.Margin = new Thickness(0, 0, 6, 6);

                    StackPanel sp = new StackPanel();
                    sp.Orientation = Orientation.Horizontal;

                    Border dot = new Border();
                    dot.Width = 7;
                    dot.Height = 7;
                    dot.CornerRadius = new CornerRadius(4);
                    dot.Background = UiTheme.BrushFromHex(hex);
                    dot.VerticalAlignment = VerticalAlignment.Center;
                    dot.Margin = new Thickness(0, 0, 5, 0);
                    sp.Children.Add(dot);

                    TextBlock lbl = new TextBlock();
                    lbl.Text = captured;
                    lbl.Foreground = UiTheme.TextPrimary;
                    lbl.FontSize = 11;
                    lbl.FontWeight = FontWeights.SemiBold;
                    lbl.VerticalAlignment = VerticalAlignment.Center;
                    sp.Children.Add(lbl);

                    Button btnRem = new Button();
                    btnRem.Content = "×";
                    btnRem.Foreground = UiTheme.TextMuted;
                    btnRem.Background = Brushes.Transparent;
                    btnRem.BorderThickness = new Thickness(0);
                    btnRem.FontSize = 12;
                    btnRem.FontWeight = FontWeights.Bold;
                    btnRem.Cursor = Cursors.Hand;
                    btnRem.Margin = new Thickness(6, 0, 0, 0);
                    btnRem.Padding = new Thickness(2, 0, 2, 0);
                    btnRem.Click += delegate
                    {
                        currentTags.RemoveAll(x => string.Equals(x, captured, StringComparison.OrdinalIgnoreCase));
                        rebuildChips();
                    };
                    sp.Children.Add(btnRem);

                    chip.Child = sp;
                    activeWrap.Children.Add(chip);
                }
            };
            rebuildChips();

            DockPanel addRow = new DockPanel();
            addRow.Margin = new Thickness(0, 0, 0, 10);

            TextBox txtNew = new TextBox();
            txtNew.Height = 32;
            txtNew.Background = UiTheme.BgInput;
            txtNew.Foreground = UiTheme.TextPrimary;
            txtNew.CaretBrush = UiTheme.TextPrimary;
            txtNew.BorderBrush = UiTheme.BorderSubtle;
            txtNew.BorderThickness = new Thickness(1);
            txtNew.Padding = new Thickness(8, 5, 8, 5);
            txtNew.FontSize = 12;

            Action addFromInput = delegate
            {
                string val = (txtNew.Text ?? "").Trim().Replace("|", "").Replace(",", "");
                if (!string.IsNullOrEmpty(val) && !currentTags.Any(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    currentTags.Add(val);
                    txtNew.Text = "";
                    rebuildChips();
                }
            };

            Button btnAdd = UiTheme.CreateActionButton("Adicionar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnAdd.Height = 32;
            btnAdd.Margin = new Thickness(8, 0, 0, 0);
            btnAdd.Click += delegate { addFromInput(); };
            DockPanel.SetDock(btnAdd, Dock.Right);

            txtNew.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    addFromInput();
                }
            };

            addRow.Children.Add(btnAdd);
            addRow.Children.Add(txtNew);
            root.Children.Add(addRow);

            TextBlock sugLbl = new TextBlock();
            sugLbl.Text = "Sugestões rápidas:";
            sugLbl.Foreground = UiTheme.TextMuted;
            sugLbl.FontSize = 11;
            sugLbl.Margin = new Thickness(0, 0, 0, 6);
            root.Children.Add(sugLbl);

            WrapPanel sugWrap = new WrapPanel();
            sugWrap.Margin = new Thickness(0, 0, 0, 14);
            List<string> presets = new List<string> { "HML", "DEV", "PRD", "TLPP", "Estudo", "Cliente" };
            foreach (string existing in ObterTodasTagsUnicas())
            {
                if (!presets.Any(x => string.Equals(x, existing, StringComparison.OrdinalIgnoreCase)))
                    presets.Add(existing);
            }
            foreach (string preset in presets)
            {
                string capPreset = preset;
                Button b = UiTheme.CreateActionButton("+ " + capPreset, UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                b.Height = 24;
                b.FontSize = 10.5;
                b.Padding = new Thickness(8, 0, 8, 0);
                b.Margin = new Thickness(0, 0, 5, 5);
                b.Click += delegate
                {
                    if (!currentTags.Any(x => string.Equals(x, capPreset, StringComparison.OrdinalIgnoreCase)))
                    {
                        currentTags.Add(capPreset);
                        rebuildChips();
                    }
                };
                sugWrap.Children.Add(b);
            }
            root.Children.Add(sugWrap);

            StackPanel footer = new StackPanel();
            footer.Orientation = Orientation.Horizontal;
            footer.HorizontalAlignment = HorizontalAlignment.Right;

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Salvar Tags", "#059669", "#10B981");
            btnSave.Click += delegate
            {
                if (currentTags.Count > 0)
                    _envTags[amb.AppDir] = currentTags;
                else
                    _envTags.Remove(amb.AppDir);

                SalvarTagsAppData();
                if (!string.IsNullOrEmpty(_activeTagFilter) && !ObterTodasTagsUnicas().Any(x => string.Equals(x, _activeTagFilter, StringComparison.OrdinalIgnoreCase)))
                    _activeTagFilter = null;

                dlg.Close();
                if (_isInDashboardView)
                    ShowDashboardView();
            };

            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            root.Children.Add(footer);

            shell.BorderThickness = new Thickness(0);
            shell.CornerRadius = new CornerRadius(0);
            shell.Child = root;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();
        }

        // ====================================================================
        // FEATURE 9B: COMMAND PALETTE (CTRL+K)
        // ====================================================================
        private class PaletteCommandItem
        {
            public string Title;
            public string Subtitle;
            public string Category;
            public string SearchBlob;
            public Action Execute;
        }

        private void AbrirCommandPalette()
        {
            List<PaletteCommandItem> allItems = new List<PaletteCommandItem>();

            // Acoes globais
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para Monitoramento (Home)",
                Subtitle = "Visão geral de ambientes e serviços ativos",
                Category = "Navegação",
                SearchBlob = "home overview monitoramento inicio",
                Execute = delegate { SwitchToTab(HubActiveTab.HomeOverview); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para Ambientes (protheus + tec)",
                Subtitle = "Comparar pastas/arquivos e clonar ambientes completos",
                Category = "Navegação",
                SearchBlob = "ambientes pastas protheus tec clonar comparar completo",
                Execute = delegate { SwitchToTab(HubActiveTab.BasesAmbientes); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para AppServer",
                Subtitle = "Listar todos os AppServers Protheus",
                Category = "Navegação",
                SearchBlob = "ambientes appserver protheus cards",
                Execute = delegate { SwitchToTab(HubActiveTab.Ambientes); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para DBAccess",
                Subtitle = "Gerenciar serviço, ambientes e binário do DBAccess",
                Category = "Navegação",
                SearchBlob = "dbaccess banco topconnect",
                Execute = delegate { SwitchToTab(HubActiveTab.DbAccess); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para SmartView",
                Subtitle = "Monitorar portas 7017 e 7019",
                Category = "Navegação",
                SearchBlob = "smartview relatorios 7017 7019",
                Execute = delegate { SwitchToTab(HubActiveTab.SmartView); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para License Server",
                Subtitle = "Monitorar TOTVS License Server (local ou remoto)",
                Category = "Navegação",
                SearchBlob = "license licenca 5555 totvslicense",
                Execute = delegate { SwitchToTab(HubActiveTab.License); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Ir para TDS VSCode",
                Subtitle = "Visualizar e editar servers.json e launch.json (com histórico)",
                Category = "Navegação",
                SearchBlob = "tds vscode servers.json launch.json debug",
                Execute = delegate { SwitchToTab(HubActiveTab.TdsVsCode); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Abrir Central de Alertas",
                Subtitle = string.Format("{0} {1}", _alertasAtivos.Count, _alertasAtivos.Count == 1 ? "alerta ativo" : "alertas ativos"),
                Category = "Diagnóstico",
                SearchBlob = "alertas conflitos portas caminhos dbaccess",
                Execute = delegate { AbrirCentralAlertas(); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Comparar ambiente",
                Subtitle = "Selecionar dois ambientes e comparar diferenças lado a lado",
                Category = "Ferramentas",
                SearchBlob = "diff comparar ini diferencas ambientes",
                Execute = delegate { AbrirModalDiffIni(null); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Abrir Logs do DBAccess",
                Subtitle = _dbAccessConfig != null ? (_dbAccessConfig.FolderPath ?? "") : "",
                Category = "DBAccess",
                SearchBlob = "log logs dbaccess console",
                Execute = delegate
                {
                    if (_dbAccessConfig != null && !string.IsNullOrEmpty(_dbAccessConfig.FolderPath))
                        AbrirTelaCompletaLogs("DBAccess", _dbAccessConfig.FolderPath, _dbAccessConfig.ProcessId, "dbaccess");
                    else
                        SwitchToTab(HubActiveTab.DbAccess);
                }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Iniciar / Reiniciar DBAccess",
                Subtitle = _dbAccessConfig != null && _dbAccessConfig.IsRunning ? "DBAccess está rodando — Reiniciar" : "DBAccess está parado — Iniciar",
                Category = "DBAccess",
                SearchBlob = "iniciar subir reiniciar dbaccess",
                Execute = delegate
                {
                    if (_dbAccessConfig != null && _dbAccessConfig.IsRunning)
                        ReiniciarDbAccessAsync();
                    else
                        IniciarDbAccessAsync();
                }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Parar DBAccess",
                Subtitle = "Encerrar serviço/processo do DBAccess",
                Category = "DBAccess",
                SearchBlob = "parar encerrar stop dbaccess",
                Execute = delegate { PararDbAccessAsync(); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Configurações do TOTVSHub",
                Subtitle = "Tema, timers, regras, perfil JSON e atualizações",
                Category = "Sistema",
                SearchBlob = "configuracoes settings tema opcoes",
                Execute = delegate { ShowSettingsView(); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Exportar Perfil do TOTVSHub (.json)",
                Subtitle = "Salvar regras, links, notas, tags, favoritos e caminhos",
                Category = "Equipe",
                SearchBlob = "exportar perfil json backup equipe",
                Execute = delegate { ExportarPerfilJson(); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Importar Perfil do TOTVSHub (.json)",
                Subtitle = "Carregar configurações compartilhadas pela equipe",
                Category = "Equipe",
                SearchBlob = "importar perfil json restaurar equipe",
                Execute = delegate { ImportarPerfilJson(); }
            });
            allItems.Add(new PaletteCommandItem
            {
                Title = "Verificar Atualizações (SHA-256)",
                Subtitle = "Checar nova versão e validar integridade",
                Category = "Sistema",
                SearchBlob = "atualizacao update versao sha256",
                Execute = delegate { VerificarAtualizacaoComManifestoAsync(false); }
            });

            // Acoes por ambiente visivel
            foreach (AmbienteInfo amb in _ambientes)
            {
                if (_hiddenDirs.Contains(amb.AppDir)) continue;
                AmbienteInfo captured = amb;
                string tagsJoined = string.Join(" ", ObterTagsAmbiente(captured).ToArray());
                string envSearch = string.Format("{0} {1} {2} {3} {4}",
                    captured.NomeIni ?? "",
                    captured.PastaBase ?? "",
                    captured.TcpPort ?? "",
                    captured.WebAppPort ?? "",
                    tagsJoined).ToLowerInvariant();

                if (captured.State != EnvRunState.Active)
                {
                    allItems.Add(new PaletteCommandItem
                    {
                        Title = "Iniciar " + captured.NomeIni,
                        Subtitle = string.Format("{0} • TCP {1} • WebApp {2}", captured.PastaBase, captured.TcpPort ?? "-", captured.WebAppPort ?? "-"),
                        Category = "Iniciar",
                        SearchBlob = "iniciar subir start rodar play " + envSearch,
                        Execute = delegate { IniciarAmbienteAsync(captured, null); }
                    });
                }
                else
                {
                    allItems.Add(new PaletteCommandItem
                    {
                        Title = "Parar " + captured.NomeIni,
                        Subtitle = string.Format("{0} • PID {1}", captured.PastaBase, captured.Pid),
                        Category = "Parar",
                        SearchBlob = "parar stop encerrar matar " + envSearch,
                        Execute = delegate { EncerrarAmbienteAsync(captured); }
                    });
                    allItems.Add(new PaletteCommandItem
                    {
                        Title = "Reiniciar " + captured.NomeIni,
                        Subtitle = string.Format("{0} • PID {1}", captured.PastaBase, captured.Pid),
                        Category = "Reiniciar",
                        SearchBlob = "reiniciar restart " + envSearch,
                        Execute = delegate { ReiniciarAmbienteAsync(captured); }
                    });
                }

                allItems.Add(new PaletteCommandItem
                {
                    Title = "Editar appserver.ini — " + captured.NomeIni,
                    Subtitle = captured.IniPath,
                    Category = "INI",
                    SearchBlob = "ini editar configurar appserver " + envSearch,
                    Execute = delegate { ShowIniEditorView(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Monitoramento / Logs — " + captured.NomeIni,
                    Subtitle = captured.AppDir,
                    Category = "Logs",
                    SearchBlob = "log logs console monitoramento " + envSearch,
                    Execute = delegate { AbrirTelaCompletaLogs(captured.NomeIni, captured.AppDir, captured.Pid, "appserver"); }
                });
                if (!string.IsNullOrEmpty(captured.WebAppPort))
                {
                    allItems.Add(new PaletteCommandItem
                    {
                        Title = "Abrir WebApp — " + captured.NomeIni,
                        Subtitle = "http://localhost:" + captured.WebAppPort,
                        Category = "WebApp",
                        SearchBlob = "webapp navegador browser abrir protheus " + envSearch,
                        Execute = delegate { AbrirNavegador(captured); }
                    });
                }
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Adicionar servidor ao VSCode — " + captured.NomeIni,
                    Subtitle = "Injetar/atualizar servidor em servers.json",
                    Category = "VSCode",
                    SearchBlob = "vscode tds servidor servers.json adicionar " + envSearch,
                    Execute = delegate { AdicionarServidorAoVsCode(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Configurar debug VSCode — " + captured.NomeIni,
                    Subtitle = "Adicionar/editar configuração em launch.json",
                    Category = "VSCode",
                    SearchBlob = "vscode tds debug launch.json configurar " + envSearch,
                    Execute = delegate { ConfigurarDebugVsCode(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Comparar ambiente — " + captured.NomeIni,
                    Subtitle = "Comparar com outro ambiente",
                    Category = "Comparar",
                    SearchBlob = "diff comparar ambiente ini " + envSearch,
                    Execute = delegate { AbrirModalDiffIni(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Clonar appserver — " + captured.NomeIni,
                    Subtitle = "Copiar estrutura, sortear portas livres e remover seções/tags",
                    Category = "Clonar",
                    SearchBlob = "clonar duplicar copiar appserver ambiente " + envSearch,
                    Execute = delegate { AbrirWizardClonarAmbiente(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = (EhAmbienteFavorito(captured) ? "Desafixar " : "Fixar no topo ") + captured.NomeIni,
                    Subtitle = "Favoritos (Pin)",
                    Category = "Pin",
                    SearchBlob = "pin fixar favorito topo " + envSearch,
                    Execute = delegate { AlternarFavoritoAmbiente(captured); }
                });
                allItems.Add(new PaletteCommandItem
                {
                    Title = "Editar Tags — " + captured.NomeIni,
                    Subtitle = string.IsNullOrEmpty(tagsJoined) ? "Sem tags" : "Tags: " + tagsJoined,
                    Category = "Tags",
                    SearchBlob = "tag tags etiqueta projeto cliente " + envSearch,
                    Execute = delegate { AbrirModalEditarTags(captured); }
                });
            }

            Window dlg = new Window();
            dlg.Title = "Command Palette";
            dlg.Owner = this;
            dlg.Width = 660;
            dlg.Height = 460;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border shell = new Border();
            shell.Background = UiTheme.BgCard;
            shell.BorderBrush = UiTheme.PrimaryBlueBrush;
            shell.BorderThickness = new Thickness(1.5);
            shell.CornerRadius = new CornerRadius(12);
            shell.Padding = new Thickness(14);

            Grid root = new Grid();
            RowDefinition r0 = new RowDefinition(); r0.Height = GridLength.Auto;
            RowDefinition r1 = new RowDefinition(); r1.Height = new GridLength(1, GridUnitType.Star);
            RowDefinition r2 = new RowDefinition(); r2.Height = GridLength.Auto;
            root.RowDefinitions.Add(r0);
            root.RowDefinitions.Add(r1);
            root.RowDefinitions.Add(r2);

            Border inputBox = new Border();
            inputBox.Background = UiTheme.BgInput;
            inputBox.BorderBrush = UiTheme.BorderSubtle;
            inputBox.BorderThickness = new Thickness(1);
            inputBox.CornerRadius = new CornerRadius(8);
            inputBox.Padding = new Thickness(10, 6, 10, 6);
            inputBox.Margin = new Thickness(0, 0, 0, 10);

            Grid searchGrid = new Grid();
            TextBox txtQuery = new TextBox();
            txtQuery.Background = Brushes.Transparent;
            txtQuery.BorderThickness = new Thickness(0);
            txtQuery.Foreground = UiTheme.TextPrimary;
            txtQuery.CaretBrush = UiTheme.TextPrimary;
            txtQuery.FontSize = 14;
            txtQuery.VerticalContentAlignment = VerticalAlignment.Center;

            TextBlock placeholder = new TextBlock();
            placeholder.Text = "Digite um comando ou ambiente (ex.: iniciar p12, ini homolog, log dbaccess, diff)...";
            placeholder.Foreground = UiTheme.TextMuted;
            placeholder.FontSize = 13;
            placeholder.VerticalAlignment = VerticalAlignment.Center;
            placeholder.IsHitTestVisible = false;

            searchGrid.Children.Add(placeholder);
            searchGrid.Children.Add(txtQuery);
            inputBox.Child = searchGrid;
            Grid.SetRow(inputBox, 0);
            root.Children.Add(inputBox);

            ListBox listBox = new ListBox();
            listBox.Background = Brushes.Transparent;
            listBox.BorderThickness = new Thickness(0);
            listBox.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ScrollViewer.SetHorizontalScrollBarVisibility(listBox, ScrollBarVisibility.Disabled);
            Grid.SetRow(listBox, 1);
            root.Children.Add(listBox);

            TextBlock hint = new TextBlock();
            hint.Text = "↑↓ navegar   •   Enter executar   •   Esc fechar";
            hint.Foreground = UiTheme.TextMuted;
            hint.FontSize = 11;
            hint.Margin = new Thickness(4, 8, 4, 0);
            Grid.SetRow(hint, 2);
            root.Children.Add(hint);

            List<PaletteCommandItem> filtered = new List<PaletteCommandItem>();

            Action<string> refreshList = delegate(string q)
            {
                placeholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
                string[] tokens = (q ?? "").Trim().ToLowerInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                filtered.Clear();
                foreach (PaletteCommandItem item in allItems)
                {
                    bool match = true;
                    string full = (item.Title + " " + item.Subtitle + " " + item.Category + " " + item.SearchBlob).ToLowerInvariant();
                    foreach (string tok in tokens)
                    {
                        if (!full.Contains(tok))
                        {
                            match = false;
                            break;
                        }
                    }
                    if (match)
                        filtered.Add(item);
                    if (filtered.Count >= 40) break;
                }

                listBox.Items.Clear();
                foreach (PaletteCommandItem item in filtered)
                {
                    DockPanel row = new DockPanel();
                    row.Margin = new Thickness(4, 4, 4, 4);

                    Border catBadge = new Border();
                    catBadge.Background = UiTheme.TagBg;
                    catBadge.CornerRadius = new CornerRadius(5);
                    catBadge.Padding = new Thickness(7, 2, 7, 2);
                    catBadge.VerticalAlignment = VerticalAlignment.Center;
                    TextBlock catTxt = new TextBlock();
                    catTxt.Text = item.Category;
                    catTxt.Foreground = UiTheme.AccentLightBlue;
                    catTxt.FontSize = 10;
                    catTxt.FontWeight = FontWeights.SemiBold;
                    catBadge.Child = catTxt;
                    DockPanel.SetDock(catBadge, Dock.Right);
                    row.Children.Add(catBadge);

                    StackPanel left = new StackPanel();
                    TextBlock t1 = new TextBlock();
                    t1.Text = item.Title;
                    t1.Foreground = UiTheme.TextPrimary;
                    t1.FontSize = 12.5;
                    t1.FontWeight = FontWeights.SemiBold;
                    left.Children.Add(t1);

                    if (!string.IsNullOrWhiteSpace(item.Subtitle))
                    {
                        TextBlock t2 = new TextBlock();
                        t2.Text = item.Subtitle;
                        t2.Foreground = UiTheme.TextMuted;
                        t2.FontSize = 10.5;
                        t2.TextTrimming = TextTrimming.CharacterEllipsis;
                        left.Children.Add(t2);
                    }
                    row.Children.Add(left);

                    ListBoxItem lbi = new ListBoxItem();
                    lbi.Content = row;
                    lbi.Tag = item;
                    lbi.Padding = new Thickness(6, 3, 6, 3);
                    listBox.Items.Add(lbi);
                }

                if (listBox.Items.Count > 0)
                    listBox.SelectedIndex = 0;
            };

            Action executeSelected = delegate
            {
                ListBoxItem lbi = listBox.SelectedItem as ListBoxItem;
                if (lbi != null && lbi.Tag is PaletteCommandItem)
                {
                    PaletteCommandItem cmd = (PaletteCommandItem)lbi.Tag;
                    dlg.Close();
                    if (cmd.Execute != null)
                        cmd.Execute();
                }
            };

            txtQuery.TextChanged += delegate { refreshList(txtQuery.Text); };
            listBox.MouseDoubleClick += delegate { executeSelected(); };
            dlg.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    dlg.Close();
                }
                else if (e.Key == Key.Down)
                {
                    e.Handled = true;
                    if (listBox.Items.Count > 0)
                    {
                        int next = Math.Min(listBox.Items.Count - 1, listBox.SelectedIndex + 1);
                        listBox.SelectedIndex = next;
                        listBox.ScrollIntoView(listBox.SelectedItem);
                    }
                }
                else if (e.Key == Key.Up)
                {
                    e.Handled = true;
                    if (listBox.Items.Count > 0)
                    {
                        int prev = Math.Max(0, listBox.SelectedIndex - 1);
                        listBox.SelectedIndex = prev;
                        listBox.ScrollIntoView(listBox.SelectedItem);
                    }
                }
                else if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    executeSelected();
                }
            };

            dlg.Loaded += delegate
            {
                refreshList("");
                txtQuery.Focus();
            };

            shell.BorderThickness = new Thickness(0);
            shell.CornerRadius = new CornerRadius(0);
            shell.Child = root;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();
        }

        // ====================================================================
        // FEATURE 9C: EXPORTAR / IMPORTAR PERFIL DO TOTVSHUB (.JSON)
        // ====================================================================
        private void ExportarPerfilJson()
        {
            try
            {
                SaveFileDialog sfd = new SaveFileDialog();
                sfd.Title = "Exportar Perfil do TOTVSHub";
                sfd.Filter = "Perfil TOTVSHub (*.json)|*.json";
                sfd.FileName = string.Format("TOTVSHub_Perfil_{0}.json", DateTime.Now.ToString("yyyyMMdd"));
                if (sfd.ShowDialog(this) != true) return;

                Dictionary<string, object> profile = new Dictionary<string, object>();
                profile["schemaVersion"] = 1;
                profile["appVersion"] = UiTheme.AppVersion;
                profile["exportedAt"] = DateTime.Now.ToString("o");
                profile["rootPath"] = _rootPath ?? "";
                profile["dbAccessPath"] = _dbAccessConfig != null ? (_dbAccessConfig.FolderPath ?? "") : "";
                profile["smartViewPath"] = _smartViewDetectedFolder ?? "";
                profile["licensePath"] = _licenseLocalFolder ?? "";
                profile["isDark"] = UiTheme.IsDark;
                profile["useSidebarNav"] = _useSidebarNav;
                profile["pollIntervalSeconds"] = _pollIntervalSeconds;
                profile["scanBasesMinutes"] = _scanBasesMinutes;
                profile["browserDelaySeconds"] = _browserDelaySeconds;
                profile["ignoreOldFolders"] = _ignoreOldFolders;
                profile["showProcessUser"] = _showProcessUser;
                profile["showIniComments"] = _showIniComments;
                profile["windowsNotificationsEnabled"] = _windowsNotificationsEnabled;
                profile["ignoreSameSubfolderConflicts"] = _ignoreSameSubfolderConflicts;
                profile["updateDriveUrl"] = _updateDriveUrl ?? "";
                profile["updateManifestUrl"] = _updateManifestUrl ?? "";

                List<Dictionary<string, object>> rules = new List<Dictionary<string, object>>();
                foreach (ConflictRule r in _conflictRules)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["section"] = r.SectionPattern ?? "";
                    d["key"] = r.KeyName ?? "";
                    rules.Add(d);
                }
                profile["conflictRules"] = rules;

                List<Dictionary<string, object>> links = new List<Dictionary<string, object>>();
                foreach (CustomLinkButton l in _customLinks)
                {
                    if (!l.IsBuiltIn)
                    {
                        Dictionary<string, object> d = new Dictionary<string, object>();
                        d["label"] = l.Label ?? "";
                        d["formula"] = l.Formula ?? "";
                        links.Add(d);
                    }
                }
                profile["customLinks"] = links;

                profile["cardNotes"] = _cardNotes;
                profile["favorites"] = _favoriteDirs.ToList();
                profile["envTags"] = _envTags;
                profile["hiddenDirs"] = _hiddenDirs.ToList();
                profile["protheusModePrefs"] = _protheusModePrefs;

                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 10 * 1024 * 1024;
                string raw = js.Serialize(profile);
                string formatted = PrettyPrintJson(raw);
                File.WriteAllText(sfd.FileName, formatted, Encoding.UTF8);

                RegistrarUsoFuncionalidade("exportou perfil JSON"); NotificarWindows("Perfil Exportado", "Perfil salvo em " + Path.GetFileName(sfd.FileName));
                StyledDialog.Info(this, "Perfil Exportado",
                    "Perfil do TOTVSHub exportado com sucesso!",
                    "Arquivo: " + sfd.FileName + "\n\nVocê pode compartilhar este JSON com sua equipe ou importar em outra máquina.");
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Exportar Perfil", "Não foi possível gerar o arquivo JSON de perfil.", ex.Message);
            }
        }

        private void ImportarPerfilJson()
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Importar Perfil do TOTVSHub";
                ofd.Filter = "Perfil TOTVSHub (*.json)|*.json";
                if (ofd.ShowDialog(this) != true) return;

                string json = File.ReadAllText(ofd.FileName, Encoding.UTF8);
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 10 * 1024 * 1024;
                Dictionary<string, object> profile = js.Deserialize<Dictionary<string, object>>(json);
                if (profile == null)
                {
                    StyledDialog.Info(this, "Arquivo Inválido", "O JSON selecionado não contém um perfil válido do TOTVSHub.");
                    return;
                }

                if (!StyledDialog.AskYesNo(this, "Importar Perfil",
                    "Deseja aplicar as configurações do perfil selecionado?",
                    "Arquivo: " + Path.GetFileName(ofd.FileName) + "\nRegras de alerta, links customizados, notas, tags, favoritos e preferências serão atualizados."))
                    return;

                string rootPath = GetDictString(profile, "rootPath");
                if (!string.IsNullOrWhiteSpace(rootPath) && Directory.Exists(rootPath))
                {
                    _rootPath = rootPath.Trim();
                    File.WriteAllText(_configPath, _rootPath, Encoding.UTF8);
                }

                string dbPath = GetDictString(profile, "dbAccessPath");
                if (!string.IsNullOrWhiteSpace(dbPath) && Directory.Exists(dbPath))
                {
                    SalvarDbAccessPathAppData(dbPath.Trim());
                    _dbAccessConfig.FolderPath = NormalizePath(dbPath.Trim());
                }

                string svPath = GetDictString(profile, "smartViewPath");
                if (!string.IsNullOrWhiteSpace(svPath) && Directory.Exists(svPath))
                {
                    _smartViewDetectedFolder = NormalizePath(svPath.Trim());
                    if (!string.IsNullOrEmpty(_smartViewSavedFolderPrefPath))
                        File.WriteAllText(_smartViewSavedFolderPrefPath, _smartViewDetectedFolder, Encoding.UTF8);
                }

                string licPath = GetDictString(profile, "licensePath");
                if (!string.IsNullOrWhiteSpace(licPath) && Directory.Exists(licPath))
                {
                    _licenseLocalFolder = NormalizePath(licPath.Trim());
                    SalvarLicensePathAppData(_licenseLocalFolder);
                }

                if (profile.ContainsKey("isDark"))
                {
                    bool isDark = Convert.ToBoolean(profile["isDark"]);
                    UiTheme.ApplyTheme(isDark);
                    File.WriteAllText(_themePrefPath, isDark ? "dark" : "light", Encoding.UTF8);
                }

                int poll = GetDictInt(profile, "pollIntervalSeconds", _pollIntervalSeconds);
                int scan = GetDictInt(profile, "scanBasesMinutes", _scanBasesMinutes);
                int delay = GetDictInt(profile, "browserDelaySeconds", _browserDelaySeconds);
                if (poll >= 5) _pollIntervalSeconds = poll;
                if (scan >= 1) _scanBasesMinutes = scan;
                if (delay >= 0) _browserDelaySeconds = delay;
                File.WriteAllText(_timersPrefPath, string.Format("{0};{1};{2}", _pollIntervalSeconds, _scanBasesMinutes, _browserDelaySeconds), Encoding.UTF8);
                if (_monitorTimer != null) _monitorTimer.Interval = TimeSpan.FromSeconds(_pollIntervalSeconds);
                if (_basesRefreshTimer != null) _basesRefreshTimer.Interval = TimeSpan.FromMinutes(_scanBasesMinutes);

                if (profile.ContainsKey("ignoreOldFolders"))
                {
                    _ignoreOldFolders = Convert.ToBoolean(profile["ignoreOldFolders"]);
                    File.WriteAllText(_ignoreOldPrefPath, _ignoreOldFolders ? "1" : "0", Encoding.UTF8);
                }
                if (profile.ContainsKey("showProcessUser"))
                {
                    _showProcessUser = Convert.ToBoolean(profile["showProcessUser"]);
                    File.WriteAllText(_showUserPrefPath, _showProcessUser ? "1" : "0", Encoding.UTF8);
                }
                if (profile.ContainsKey("showIniComments"))
                {
                    _showIniComments = Convert.ToBoolean(profile["showIniComments"]);
                    File.WriteAllText(_showCommentsPrefPath, _showIniComments ? "1" : "0", Encoding.UTF8);
                }
                if (profile.ContainsKey("useSidebarNav"))
                {
                    _useSidebarNav = Convert.ToBoolean(profile["useSidebarNav"]);
                    File.WriteAllText(_navModePrefPath, _useSidebarNav ? "sidebar" : "browser", Encoding.UTF8);
                    ReconstruirSidebarNav();
                }
                if (profile.ContainsKey("windowsNotificationsEnabled"))
                {
                    _windowsNotificationsEnabled = Convert.ToBoolean(profile["windowsNotificationsEnabled"]);
                    File.WriteAllText(_windowsNotificationsPrefPath, _windowsNotificationsEnabled ? "1" : "0", Encoding.UTF8);
                }
                if (profile.ContainsKey("ignoreSameSubfolderConflicts"))
                {
                    _ignoreSameSubfolderConflicts = Convert.ToBoolean(profile["ignoreSameSubfolderConflicts"]);
                    File.WriteAllText(_ignoreSameSubfolderPrefPath, _ignoreSameSubfolderConflicts ? "1" : "0", Encoding.UTF8);
                }

                string driveUrl = GetDictString(profile, "updateDriveUrl");
                if (!string.IsNullOrWhiteSpace(driveUrl))
                {
                    _updateDriveUrl = driveUrl.Trim();
                    File.WriteAllText(_driveUrlPrefPath, _updateDriveUrl, Encoding.UTF8);
                }
                if (profile.ContainsKey("updateManifestUrl"))
                {
                    SalvarUpdateManifestUrl(GetDictString(profile, "updateManifestUrl"));
                }

                if (profile.ContainsKey("conflictRules") && profile["conflictRules"] is ArrayList)
                {
                    List<ConflictRule> newRules = new List<ConflictRule>();
                    foreach (object obj in (ArrayList)profile["conflictRules"])
                    {
                        Dictionary<string, object> rd = obj as Dictionary<string, object>;
                        if (rd != null)
                        {
                            string sec = GetDictString(rd, "section");
                            string key = GetDictString(rd, "key");
                            if (!string.IsNullOrWhiteSpace(sec))
                                newRules.Add(new ConflictRule(sec.Trim(), (key ?? "").Trim()));
                        }
                    }
                    if (newRules.Count > 0)
                    {
                        _conflictRules = newRules;
                        SalvarRegrasAppData();
                    }
                }

                if (profile.ContainsKey("customLinks") && profile["customLinks"] is ArrayList)
                {
                    _customLinks.Clear();
                    foreach (object obj in (ArrayList)profile["customLinks"])
                    {
                        Dictionary<string, object> ld = obj as Dictionary<string, object>;
                        if (ld != null)
                        {
                            string lbl = GetDictString(ld, "label");
                            string form = GetDictString(ld, "formula");
                            if (!string.IsNullOrWhiteSpace(lbl) && !string.IsNullOrWhiteSpace(form))
                                _customLinks.Add(new CustomLinkButton(lbl.Trim(), form.Trim(), false));
                        }
                    }
                    SalvarCustomLinksAppData();
                }

                if (profile.ContainsKey("cardNotes") && profile["cardNotes"] is Dictionary<string, object>)
                {
                    _cardNotes.Clear();
                    foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)profile["cardNotes"])
                    {
                        if (kv.Value != null && !string.IsNullOrWhiteSpace(kv.Value.ToString()))
                            _cardNotes[kv.Key] = kv.Value.ToString();
                    }
                    SalvarNotasAppData();
                }

                if (profile.ContainsKey("favorites") && profile["favorites"] is ArrayList)
                {
                    _favoriteDirs.Clear();
                    foreach (object obj in (ArrayList)profile["favorites"])
                    {
                        if (obj != null && !string.IsNullOrWhiteSpace(obj.ToString()))
                            _favoriteDirs.Add(obj.ToString().Trim());
                    }
                    SalvarFavoritosAppData();
                }

                if (profile.ContainsKey("envTags") && profile["envTags"] is Dictionary<string, object>)
                {
                    _envTags.Clear();
                    foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)profile["envTags"])
                    {
                        ArrayList arr = kv.Value as ArrayList;
                        if (arr != null)
                        {
                            List<string> list = new List<string>();
                            foreach (object item in arr)
                            {
                                string t = item != null ? item.ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(t) && !list.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                                    list.Add(t);
                            }
                            if (list.Count > 0)
                                _envTags[kv.Key] = list;
                        }
                    }
                    SalvarTagsAppData();
                }

                if (profile.ContainsKey("hiddenDirs") && profile["hiddenDirs"] is ArrayList)
                {
                    _hiddenDirs.Clear();
                    foreach (object obj in (ArrayList)profile["hiddenDirs"])
                    {
                        if (obj != null && !string.IsNullOrWhiteSpace(obj.ToString()))
                            _hiddenDirs.Add(obj.ToString().Trim());
                    }
                    SalvarOcultosAppData();
                }

                RegistrarUsoFuncionalidade("importou perfil JSON"); NotificarWindows("Perfil Importado", "Configurações aplicadas com sucesso.");
                CarregarAmbientesAsync(true);
                ShowSettingsView();
                StyledDialog.Info(this, "Perfil Importado",
                    "Perfil importado e aplicado com sucesso!",
                    "Os ambientes e preferências foram recarregados.");
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Importar Perfil", "Não foi possível ler o arquivo JSON informado.", ex.Message);
            }
        }

        private static string GetDictString(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return dict[key].ToString();
        }

        private static int GetDictInt(Dictionary<string, object> dict, string key, int fallback)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return fallback;
            int val;
            if (int.TryParse(dict[key].ToString(), out val)) return val;
            return fallback;
        }

        private static string PrettyPrintJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inQuotes)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        // ====================================================================
        // FEATURE 9D: VERIFICADOR AUTOMATICO DE ATUALIZACAO COM SHA-256
        // ====================================================================
        private static int CompararVersoesSemVer(string v1, string v2)
        {
            string c1 = (v1 ?? "0.0.0").Trim().TrimStart('v', 'V');
            string c2 = (v2 ?? "0.0.0").Trim().TrimStart('v', 'V');
            string[] p1 = c1.Split('.');
            string[] p2 = c2.Split('.');
            int max = Math.Max(p1.Length, p2.Length);
            for (int i = 0; i < max; i++)
            {
                int n1 = 0, n2 = 0;
                if (i < p1.Length) int.TryParse(Regex.Match(p1[i], @"\d+").Value, out n1);
                if (i < p2.Length) int.TryParse(Regex.Match(p2[i], @"\d+").Value, out n2);
                if (n1 != n2) return n1.CompareTo(n2);
            }
            return 0;
        }

        private static string CalcularSha256Arquivo(string filePath)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private string ObterUrlVerificacaoVersaoServidor()
        {
            string custom = (_updateManifestUrl ?? "").Trim();
            if (!string.IsNullOrEmpty(custom))
                return custom;

            return "http://10.171.83.139:7777/api/totvshub/version";
        }

        private static bool EhBinarioCorpAtual()
        {
#if CORP
            return true;
#else
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName ?? "";
                return Path.GetFileName(exe).IndexOf("corp", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
#endif
        }

        private bool _selfUpdateInProgress = false;
        private string _availableUpdateExpectedSha256 = "";

        private static string BaixarTextoHttpComTimeout(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "TOTVSHub/" + UiTheme.AppVersion;
            req.KeepAlive = false;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private void VerificarAtualizacaoComManifestoAsync(bool silencioso)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string latestVersion = null;
                string downloadUrl = !string.IsNullOrWhiteSpace(_updateDriveUrl) ? _updateDriveUrl : UiTheme.DefaultUpdateDriveUrl;
                string expectedSha256 = null;
                string changelog = null;
                string targetUrl = ObterUrlVerificacaoVersaoServidor();
                string sourceLabel = targetUrl;
                string errorMsg = null;

                try
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                    }
                    catch { }

                    string rawPayload = BaixarTextoHttpComTimeout(targetUrl, 5000);
                    string trimmed = (rawPayload ?? "").Trim().TrimStart('\uFEFF');

                    if (trimmed.StartsWith("{"))
                    {
                        JavaScriptSerializer js = new JavaScriptSerializer();
                        Dictionary<string, object> data = js.Deserialize<Dictionary<string, object>>(trimmed);
                        if (data != null)
                        {
                            latestVersion = GetDictString(data, "version");
                            if (string.IsNullOrEmpty(latestVersion))
                                latestVersion = GetDictString(data, "versao");
                            if (string.IsNullOrEmpty(latestVersion))
                                latestVersion = GetDictString(data, "tag_name");

                            string dl = GetDictString(data, "downloadUrl");
                            if (string.IsNullOrEmpty(dl)) dl = GetDictString(data, "url");
                            string corpDl = GetDictString(data, "corpDownloadUrl");

                            string shaStd = GetDictString(data, "sha256");
                            string shaCorp = GetDictString(data, "corpSha256");

                            bool isCorp = EhBinarioCorpAtual();
                            if (isCorp && !string.IsNullOrEmpty(corpDl))
                            {
                                downloadUrl = corpDl;
                                expectedSha256 = !string.IsNullOrEmpty(shaCorp) ? shaCorp : shaStd;
                            }
                            else
                            {
                                if (!string.IsNullOrEmpty(dl)) downloadUrl = dl;
                                expectedSha256 = shaStd;
                            }

                            changelog = GetDictString(data, "changelog");
                            if (string.IsNullOrEmpty(changelog))
                                changelog = GetDictString(data, "body");
                        }
                    }
                    else if (!string.IsNullOrEmpty(trimmed))
                    {
                        // Suporte direto a arquivo .txt (ex: versao.txt com "3.4.1" na primeira linha)
                        List<string> notes = new List<string>();
                        string[] lines = trimmed.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
                        foreach (string rawLine in lines)
                        {
                            string line = (rawLine ?? "").Trim();
                            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";"))
                                continue;

                            int eq = line.IndexOf('=');
                            if (eq > 0)
                            {
                                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                                string v = line.Substring(eq + 1).Trim();
                                if (k == "version" || k == "versao") { latestVersion = v; continue; }
                                if (k == "url" || k == "downloadurl" || k == "download_url" || k == "drive") { if (!string.IsNullOrEmpty(v)) downloadUrl = v; continue; }
                                if (k == "sha256") { expectedSha256 = v; continue; }
                                if (k == "changelog" || k == "notas" || k == "notes") { if (!string.IsNullOrEmpty(v)) notes.Add(v); continue; }
                            }

                            if (string.IsNullOrEmpty(latestVersion))
                                latestVersion = line;
                            else
                                notes.Add(line);
                        }
                        if (notes.Count > 0)
                            changelog = string.Join(Environment.NewLine, notes.ToArray());
                    }
                }
                catch (Exception ex)
                {
                    errorMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.IsNullOrEmpty(errorMsg))
                    {
                        if (!silencioso)
                        {
                            if (StyledDialog.AskYesNo(this, "Verificador de Atualizações",
                                "Não foi possível consultar atualizações no portal no momento.",
                                "Retorno: " + errorMsg + "\n\nDeseja abrir o portal de downloads (http://10.171.83.139:7777/viniciusdomingues/totvshub) no navegador?"))
                            {
                                AbrirNavegadorPadraoDoSistema("http://10.171.83.139:7777/viniciusdomingues/totvshub");
                            }
                        }
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(latestVersion))
                    {
                        if (!silencioso)
                            StyledDialog.Info(this, "Verificador de Atualizações", "Nenhuma versão disponível foi retornada no momento.");
                        return;
                    }

                    string cleanLatest = latestVersion.Trim().TrimStart('v', 'V');
                    string finalDriveUrl = !string.IsNullOrWhiteSpace(downloadUrl) ? downloadUrl.Trim() : UiTheme.DefaultUpdateDriveUrl;
                    int cmp = CompararVersoesSemVer(cleanLatest, UiTheme.AppVersion);

                    if (cmp > 0)
                    {
                        _availableUpdateVersion = cleanLatest;
                        _availableUpdateDownloadUrl = finalDriveUrl;
                        _availableUpdateExpectedSha256 = expectedSha256 ?? "";
                        _availableUpdateChangelog = changelog ?? "";
                        _availableUpdateSource = sourceLabel ?? "";
                        SincronizarBotaoAtualizacaoEmCache();

                        bool isDirectExe = finalDriveUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                        if (isDirectExe)
                        {
                            // Baixa automaticamente direto do portal 7777, valida SHA-256, substitui o binario e reinicia sozinho
                            BaixarEAtualizarAutomaticamenteAsync(cleanLatest, finalDriveUrl, expectedSha256, silencioso);
                        }
                        else
                        {
                            NotificarWindows("Nova Versão Disponível",
                                string.Format("TOTVSHub v{0} disponível (atual: v{1}).", cleanLatest, UiTheme.AppVersion));

                            if (!silencioso || !_startupUpdatePopupShown)
                            {
                                _startupUpdatePopupShown = true;
                                ExibirModalAtualizacaoDisponivel(cleanLatest, finalDriveUrl, expectedSha256, changelog, sourceLabel);
                            }
                        }
                    }
                    else
                    {
                        _availableUpdateVersion = "";
                        _availableUpdateDownloadUrl = "";
                        _availableUpdateChangelog = "";
                        SincronizarBotaoAtualizacaoEmCache();

                        if (!silencioso)
                        {
                            string detail = string.Format("Versão instalada: v{0}\nVersão disponível: v{1}",
                                UiTheme.AppVersion, cleanLatest);
                            if (!string.IsNullOrEmpty(expectedSha256))
                                detail += "\nSHA-256 oficial: " + expectedSha256;
                            StyledDialog.Info(this, "TOTVSHub Atualizado", "Você já está usando a versão mais recente!", detail);
                        }
                    }
                }));
            });
        }

        private void ExibirModalAtualizacaoDisponivel(string latestVersion, string downloadUrl, string expectedSha256, string changelog, string sourceLabel)
        {
            Window dlg = new Window();
            dlg.Title = "Nova Versão Disponível";
            if (IsVisible)
            {
                dlg.Owner = this;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            dlg.Width = 580;
            dlg.Height = 440;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border shell = new Border();
            shell.Background = UiTheme.BgCard;
            shell.BorderBrush = UiTheme.PrimaryBlueBrush;
            shell.BorderThickness = new Thickness(1.5);
            shell.CornerRadius = new CornerRadius(12);
            shell.Padding = new Thickness(20);

            Grid root = new Grid();
            RowDefinition r0 = new RowDefinition(); r0.Height = GridLength.Auto;
            RowDefinition r1 = new RowDefinition(); r1.Height = new GridLength(1, GridUnitType.Star);
            RowDefinition r2 = new RowDefinition(); r2.Height = GridLength.Auto;
            root.RowDefinitions.Add(r0);
            root.RowDefinitions.Add(r1);
            root.RowDefinitions.Add(r2);

            StackPanel header = new StackPanel();
            TextBlock title = new TextBlock();
            title.Text = string.Format("Nova versão disponível: v{0}", latestVersion.TrimStart('v', 'V'));
            title.Foreground = UiTheme.AccentGreen;
            title.FontSize = 17;
            title.FontWeight = FontWeights.Bold;
            header.Children.Add(title);

            TextBlock sub = new TextBlock();
            sub.Text = string.Format("Versão atual: v{0}", UiTheme.AppVersion);
            sub.Foreground = UiTheme.TextSecondary;
            sub.FontSize = 11.5;
            sub.Margin = new Thickness(0, 4, 0, 8);
            header.Children.Add(sub);

            if (!string.IsNullOrEmpty(expectedSha256))
            {
                Border shaBox = new Border();
                shaBox.Background = UiTheme.BgInput;
                shaBox.BorderBrush = UiTheme.BorderSubtle;
                shaBox.BorderThickness = new Thickness(1);
                shaBox.CornerRadius = new CornerRadius(6);
                shaBox.Padding = new Thickness(8, 5, 8, 5);
                shaBox.Margin = new Thickness(0, 0, 0, 10);

                TextBlock shaTxt = new TextBlock();
                shaTxt.Text = "SHA-256 esperado: " + expectedSha256;
                shaTxt.Foreground = UiTheme.AccentLightBlue;
                shaTxt.FontFamily = new FontFamily("Consolas");
                shaTxt.FontSize = 10.5;
                shaTxt.TextWrapping = TextWrapping.Wrap;
                shaBox.Child = shaTxt;
                header.Children.Add(shaBox);
            }
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            TextBox txtNotes = new TextBox();
            txtNotes.Text = !string.IsNullOrWhiteSpace(changelog) ? changelog : "Sem notas de versão detalhadas.";
            txtNotes.IsReadOnly = true;
            txtNotes.TextWrapping = TextWrapping.Wrap;
            txtNotes.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            txtNotes.Background = UiTheme.BgInput;
            txtNotes.Foreground = UiTheme.TextSecondary;
            txtNotes.BorderBrush = UiTheme.BorderSubtle;
            txtNotes.BorderThickness = new Thickness(1);
            txtNotes.Padding = new Thickness(10);
            txtNotes.FontSize = 12;
            txtNotes.Margin = new Thickness(0, 0, 0, 14);
            Grid.SetRow(txtNotes, 1);
            root.Children.Add(txtNotes);

            DockPanel footer = new DockPanel();
            if (!string.IsNullOrEmpty(expectedSha256))
            {
                Button btnVerify = UiTheme.CreateActionButton("Validar SHA-256 do arquivo", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnVerify.Click += delegate { AbrirDialogoValidarSha256(expectedSha256); };
                DockPanel.SetDock(btnVerify, Dock.Left);
                footer.Children.Add(btnVerify);
            }

            StackPanel rightBtns = new StackPanel();
            rightBtns.Orientation = Orientation.Horizontal;
            rightBtns.HorizontalAlignment = HorizontalAlignment.Right;

            Button btnClose = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClose.Margin = new Thickness(0, 0, 8, 0);
            btnClose.Click += delegate { dlg.Close(); };

            bool openGuideAfterClose = false;
            Button btnDownload = UiTheme.CreateActionButton("⬇ Baixar Nova Versão", "#059669", "#10B981");
            btnDownload.ToolTip = "Abrir pasta do Google Drive e ver o passo a passo de atualização";
            btnDownload.Click += delegate
            {
                openGuideAfterClose = true;
                dlg.Close();
            };

            rightBtns.Children.Add(btnClose);
            rightBtns.Children.Add(btnDownload);
            footer.Children.Add(rightBtns);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            shell.BorderThickness = new Thickness(0);
            shell.CornerRadius = new CornerRadius(0);
            shell.Child = root;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();

            if (openGuideAfterClose)
            {
                IniciarDownloadEGuiaAtualizacao(latestVersion, downloadUrl);
            }
        }

        private void IniciarDownloadEGuiaAtualizacao(string newVersion, string downloadUrl)
        {
            string target = !string.IsNullOrWhiteSpace(downloadUrl)
                ? downloadUrl.Trim()
                : (!string.IsNullOrWhiteSpace(_updateDriveUrl) ? _updateDriveUrl.Trim() : UiTheme.DefaultUpdateDriveUrl);

            if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                BaixarEAtualizarAutomaticamenteAsync(newVersion, target, _availableUpdateExpectedSha256, false);
                return;
            }

            AbrirNavegadorPadraoDoSistema(target);
            MostrarTelaGuiaAtualizacao(newVersion, target);
        }

        private void BaixarEAtualizarAutomaticamenteAsync(string newVersion, string exeUrl, string expectedSha256, bool silencioso)
        {
            if (_selfUpdateInProgress) return;
            _selfUpdateInProgress = true;

            string cleanVer = (newVersion ?? "").Trim().TrimStart('v', 'V');
            Window progressDlg = null;
            ProgressBar pb = null;
            TextBlock lblStatus = null;

            if (!silencioso)
            {
                progressDlg = new Window();
                progressDlg.Title = "Atualizando TOTVSHub para v" + cleanVer;
                progressDlg.Width = 480;
                progressDlg.SizeToContent = SizeToContent.Height;
                progressDlg.WindowStartupLocation = IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
                if (IsVisible) progressDlg.Owner = this;
                progressDlg.Background = UiTheme.BgWindow;
                progressDlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

                Border shell = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(20) };
                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("Atualização automática — TOTVSHub v{0}", cleanVer),
                    Foreground = UiTheme.AccentGreen,
                    FontSize = 15,
                    FontWeight = FontWeights.Bold
                });
                lblStatus = new TextBlock
                {
                    Text = "Baixando nova versão do portal...",
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 12)
                };
                sp.Children.Add(lblStatus);

                pb = new ProgressBar
                {
                    Height = 10,
                    Minimum = 0,
                    Maximum = 100,
                    IsIndeterminate = true,
                    Foreground = UiTheme.AccentLightBlue
                };
                sp.Children.Add(pb);

                shell.Child = sp;
                progressDlg.Content = UiTheme.WrapWithStandardModalChrome(progressDlg, progressDlg.Title, shell);
                progressDlg.Show();
            }
            else
            {
                NotificarWindows("Atualizando TOTVSHub",
                    string.Format("Nova versão v{0} encontrada! Baixando automaticamente em segundo plano...", cleanVer));
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                string tempNewExe = null;
                string errMsg = null;

                try
                {
                    string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                    string currentDir = Path.GetDirectoryName(currentExe);
                    int currentPid = Process.GetCurrentProcess().Id;

                    // Tenta gravar na mesma pasta do executavel; se sem permissao, usa TEMP
                    string preferredTemp = Path.Combine(currentDir, string.Format(".totvshub_update_{0}.exe.tmp", currentPid));
                    try
                    {
                        using (FileStream testFs = File.Create(preferredTemp)) { }
                        File.Delete(preferredTemp);
                        tempNewExe = preferredTemp;
                    }
                    catch
                    {
                        tempNewExe = Path.Combine(Path.GetTempPath(), string.Format("totvshub_update_{0}.exe", currentPid));
                    }

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(exeUrl);
                    req.Method = "GET";
                    req.Timeout = 20000;
                    req.ReadWriteTimeout = 30000;
                    req.UserAgent = "TOTVSHub-AutoUpdater/" + UiTheme.AppVersion;

                    long totalBytes = -1;
                    long readTotal = 0;
                    Stopwatch sw = Stopwatch.StartNew();
                    long lastUiMs = 0;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        totalBytes = resp.ContentLength;
                        using (Stream rs = resp.GetResponseStream())
                        using (FileStream fs = new FileStream(tempNewExe, FileMode.Create, FileAccess.Write, FileShare.None, 131072))
                        {
                            byte[] buf = new byte[131072];
                            int n;
                            while ((n = rs.Read(buf, 0, buf.Length)) > 0)
                            {
                                fs.Write(buf, 0, n);
                                readTotal += n;
                                if (progressDlg != null && sw.ElapsedMilliseconds - lastUiMs >= 120)
                                {
                                    lastUiMs = sw.ElapsedMilliseconds;
                                    long capRead = readTotal;
                                    long capTotal = totalBytes;
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        if (pb != null && capTotal > 0)
                                        {
                                            pb.IsIndeterminate = false;
                                            pb.Value = Math.Min(100.0, (capRead * 100.0) / capTotal);
                                        }
                                        if (lblStatus != null)
                                        {
                                            lblStatus.Text = capTotal > 0
                                                ? string.Format("Baixando v{0}: {1:0}% ({2} / {3})...", cleanVer, (capRead * 100.0) / capTotal, FormatarTamanhoRpo(capRead), FormatarTamanhoRpo(capTotal))
                                                : string.Format("Baixando v{0}: {1}...", cleanVer, FormatarTamanhoRpo(capRead));
                                        }
                                    }));
                                }
                            }
                        }
                    }

                    // 1. Valida tamanho minimo e assinatura PE ("MZ")
                    FileInfo fi = new FileInfo(tempNewExe);
                    if (!fi.Exists || fi.Length < 200 * 1024)
                        throw new Exception("Arquivo baixado incompleto ou inválido (" + (fi.Exists ? fi.Length.ToString() : "0") + " bytes).");

                    byte[] mz = new byte[2];
                    using (FileStream fsCheck = File.OpenRead(tempNewExe))
                        fsCheck.Read(mz, 0, 2);
                    if (mz[0] != 0x4D || mz[1] != 0x5A)
                        throw new Exception("O arquivo baixado não é um executável Windows válido (PE/MZ).");

                    // 2. Valida SHA-256 quando informado pelo portal
                    if (!string.IsNullOrWhiteSpace(expectedSha256))
                    {
                        string actualSha = CalcularSha256Arquivo(tempNewExe);
                        if (!string.Equals(actualSha, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                            throw new Exception("Integridade SHA-256 divergente! Atualização cancelada por segurança.");
                    }

                    // 3. Gera script atomico de substituicao e reinicio automatico
                    // Se o executavel atual contiver versao no nome (ex: TOTVSHub_v3.19.2.exe), atualiza o nome para a nova versao
                    string currentFileName = Path.GetFileName(currentExe);
                    string targetExe = currentExe;
                    if (!string.IsNullOrEmpty(cleanVer) &&
                        Regex.IsMatch(currentFileName, @"^TOTVSHub_v\d+(\.\d+)*\.exe$", RegexOptions.IgnoreCase))
                    {
                        targetExe = Path.Combine(currentDir, "TOTVSHub_v" + cleanVer + ".exe");
                    }
                    bool sameTarget = string.Equals(currentExe, targetExe, StringComparison.OrdinalIgnoreCase);

                    string updaterBat = Path.Combine(Path.GetTempPath(), string.Format("totvshub_selfupdate_{0}.cmd", currentPid));
                    StringBuilder bat = new StringBuilder();
                    bat.AppendLine("@echo off");
                    bat.AppendLine("setlocal");
                    bat.AppendLine("set \"PID=" + currentPid + "\"");
                    bat.AppendLine("set \"SRC=" + tempNewExe + "\"");
                    bat.AppendLine("set \"CUR=" + currentExe + "\"");
                    bat.AppendLine("set \"DST=" + targetExe + "\"");
                    bat.AppendLine("set \"DSTDIR=" + currentDir + "\"");
                    bat.AppendLine("set \"OLD=" + currentExe + ".old\"");
                    bat.AppendLine("set /a TRIES=0");
                    bat.AppendLine(":wait_exit");
                    bat.AppendLine("tasklist /NH /FI \"PID eq %PID%\" 2>nul | find /I \"%PID%\" >nul");
                    bat.AppendLine("if %errorlevel%==0 (");
                    bat.AppendLine("  set /a TRIES+=1");
                    bat.AppendLine("  if %TRIES% LSS 30 (");
                    bat.AppendLine("    ping -n 2 127.0.0.1 >nul");
                    bat.AppendLine("    goto :wait_exit");
                    bat.AppendLine("  )");
                    bat.AppendLine(")");
                    bat.AppendLine("set /a CTRIES=0");
                    bat.AppendLine(":try_copy");
                    bat.AppendLine("if exist \"%OLD%\" del /F /Q \"%OLD%\" >nul 2>&1");
                    bat.AppendLine("move /Y \"%CUR%\" \"%OLD%\" >nul 2>&1");
                    bat.AppendLine("copy /Y \"%SRC%\" \"%DST%\" >nul 2>&1");
                    bat.AppendLine("if %errorlevel% neq 0 (");
                    bat.AppendLine("  set /a CTRIES+=1");
                    bat.AppendLine("  if %CTRIES% LSS 12 (");
                    bat.AppendLine("    ping -n 2 127.0.0.1 >nul");
                    bat.AppendLine("    goto :try_copy");
                    bat.AppendLine("  )");
                    bat.AppendLine("  if exist \"%OLD%\" if not exist \"%CUR%\" move /Y \"%OLD%\" \"%CUR%\" >nul 2>&1");
                    bat.AppendLine("  goto :cleanup");
                    bat.AppendLine(")");
                    bat.AppendLine("del /F /Q \"%SRC%\" >nul 2>&1");
                    bat.AppendLine("del /F /Q \"%OLD%\" >nul 2>&1");
                    if (!sameTarget)
                        bat.AppendLine("if exist \"%CUR%\" del /F /Q \"%CUR%\" >nul 2>&1");
                    bat.AppendLine("start \"\" /D \"%DSTDIR%\" \"%DST%\"");
                    bat.AppendLine(":cleanup");
                    bat.AppendLine("del /F /Q \"%~f0\" >nul 2>&1");
                    File.WriteAllText(updaterBat, bat.ToString(), Encoding.Default);

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (lblStatus != null) lblStatus.Text = string.Format("✓ v{0} verificada! Aplicando e reiniciando TOTVSHub...", cleanVer);
                        NotificarWindows("Reiniciando TOTVSHub",
                            string.Format("TOTVSHub v{0} baixado e validado. Reiniciando automaticamente...", cleanVer));

                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = "cmd.exe";
                            psi.Arguments = string.Format("/c \"{0}\"", updaterBat);
                            psi.UseShellExecute = false;
                            psi.CreateNoWindow = true;
                            psi.WindowStyle = ProcessWindowStyle.Hidden;
                            Process.Start(psi);
                        }
                        catch (Exception exStart)
                        {
                            _selfUpdateInProgress = false;
                            if (progressDlg != null) { try { progressDlg.Close(); } catch { } }
                            StyledDialog.Info(this, "Erro ao Reiniciar", "Não foi possível iniciar o atualizador automático.", exStart.Message);
                            return;
                        }

                        _isRealExit = true;
                        if (_trayIcon != null)
                        {
                            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
                        }
                        if (progressDlg != null) { try { progressDlg.Close(); } catch { } }
                        Application.Current.Shutdown();
                        Environment.Exit(0);
                    }));
                    return;
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                    if (!string.IsNullOrEmpty(tempNewExe) && File.Exists(tempNewExe))
                    {
                        try { File.Delete(tempNewExe); } catch { }
                    }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _selfUpdateInProgress = false;
                    if (progressDlg != null) { try { progressDlg.Close(); } catch { } }
                    if (!silencioso && !string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Falha na Atualização Automática",
                            "Não foi possível baixar ou validar a nova versão automaticamente.", errMsg);
                    }
                }));
            });
        }

        private void MostrarTelaGuiaAtualizacao(string newVersion, string downloadUrl)
        {
            PararOverviewTimer();
            PararTimerLogs();
            _isInDashboardView = false;
            _previousTabBeforeUpdateGuide = _currentTab;

            string cleanNewVer = string.IsNullOrWhiteSpace(newVersion)
                ? (!string.IsNullOrWhiteSpace(_availableUpdateVersion) ? _availableUpdateVersion : "Nova versão")
                : newVersion.Trim().TrimStart('v', 'V');

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(_currentTab);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            // Breadcrumb bar
            Border breadcrumbBar = new Border();
            breadcrumbBar.Background = UiTheme.BgHeader;
            breadcrumbBar.BorderBrush = UiTheme.BorderSubtle;
            breadcrumbBar.BorderThickness = new Thickness(0, 0, 0, 1);
            breadcrumbBar.Padding = new Thickness(20, 10, 20, 10);

            DockPanel headDock = new DockPanel();

            Button btnBack = UiTheme.CreateActionButton("← Voltar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBack.Height = 28;
            btnBack.Padding = new Thickness(12, 0, 12, 0);
            btnBack.Margin = new Thickness(0, 0, 14, 0);
            btnBack.FontSize = 11.5;
            btnBack.FontWeight = FontWeights.SemiBold;
            btnBack.Click += delegate { SwitchToTab(_previousTabBeforeUpdateGuide); };
            DockPanel.SetDock(btnBack, Dock.Left);
            headDock.Children.Add(btnBack);

            Border verPill = new Border();
            verPill.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5");
            verPill.BorderBrush = UiTheme.AccentGreen;
            verPill.BorderThickness = new Thickness(1);
            verPill.CornerRadius = new CornerRadius(12);
            verPill.Padding = new Thickness(10, 4, 10, 4);
            verPill.VerticalAlignment = VerticalAlignment.Center;
            verPill.Child = new TextBlock
            {
                Text = string.Format("v{0}  →  v{1}", UiTheme.AppVersion, cleanNewVer),
                Foreground = UiTheme.IsDark ? UiTheme.BrushFromHex("#6EE7B7") : UiTheme.BrushFromHex("#047857"),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold
            };
            DockPanel.SetDock(verPill, Dock.Right);
            headDock.Children.Add(verPill);

            TextBlock headTitle = new TextBlock();
            headTitle.Text = "Como Atualizar o TOTVSHub";
            headTitle.Foreground = UiTheme.TextPrimary;
            headTitle.FontSize = 15;
            headTitle.FontWeight = FontWeights.Bold;
            headTitle.VerticalAlignment = VerticalAlignment.Center;
            headDock.Children.Add(headTitle);

            breadcrumbBar.Child = headDock;
            Grid.SetRow(breadcrumbBar, 1);
            rootGrid.Children.Add(breadcrumbBar);

            // Body scrollable
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Padding = new Thickness(28, 24, 28, 28);

            StackPanel centerStack = new StackPanel();
            centerStack.MaxWidth = 820;
            centerStack.HorizontalAlignment = HorizontalAlignment.Center;

            // Banner de introducao
            Border hero = new Border();
            hero.Background = UiTheme.BgCard;
            hero.BorderBrush = UiTheme.AccentGreen;
            hero.BorderThickness = new Thickness(1);
            hero.CornerRadius = new CornerRadius(12);
            hero.Padding = new Thickness(20, 16, 20, 16);
            hero.Margin = new Thickness(0, 0, 0, 18);

            StackPanel heroSp = new StackPanel();
            heroSp.Children.Add(new TextBlock
            {
                Text = string.Format("Atualização para a versão v{0}", cleanNewVer),
                Foreground = UiTheme.AccentGreen,
                FontSize = 18,
                FontWeight = FontWeights.Bold
            });
            heroSp.Children.Add(new TextBlock
            {
                Text = "A pasta do Google Drive foi aberta no seu navegador. Siga os 3 passos abaixo para atualizar o TOTVSHub com segurança:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });
            hero.Child = heroSp;
            centerStack.Children.Add(hero);

            // Passo 1 - Botao direito na bandeja encerrando o aplicativo
            centerStack.Children.Add(CriarCardPassoAtualizacao(
                1,
                "Encerrar o aplicativo pela bandeja",
                "Clique com o botão direito no ícone do TOTVSHub na bandeja do Windows (próximo ao relógio, no canto inferior direito) e selecione \"Encerrar\".",
                CriarIconePassoBandejaEncerrar(UiTheme.BrushFromHex("#F87171"), 26),
                "#EF4444",
                UiTheme.IsDark ? "#2A1215" : "#FEF2F2"));

            // Passo 2 - Baixar o novo na Area de Trabalho
            centerStack.Children.Add(CriarCardPassoAtualizacao(
                2,
                "Baixar a nova versão na Área de Trabalho",
                string.Format("Na pasta do Google Drive aberta no navegador, baixe o arquivo da versão v{0} e salve-o diretamente na sua Área de Trabalho.", cleanNewVer),
                CriarIconePassoDownloadDesktop(UiTheme.BrushFromHex("#38BDF8"), 26),
                "#0284C7",
                UiTheme.IsDark ? "#0C2239" : "#EFF6FF"));

            // Passo 3 - Executar o novo aplicativo
            centerStack.Children.Add(CriarCardPassoAtualizacao(
                3,
                "Executar o novo aplicativo",
                "Dê um duplo clique no novo arquivo baixado na Área de Trabalho para abrir o TOTVSHub já atualizado. Todas as suas configurações serão mantidas automaticamente.",
                CriarIconePassoExecutar(UiTheme.BrushFromHex("#34D399"), 26),
                "#10B981",
                UiTheme.IsDark ? "#062C22" : "#ECFDF5"));

            // Rodape de acoes
            Border actionBar = new Border();
            actionBar.Background = UiTheme.BgCard;
            actionBar.BorderBrush = UiTheme.BorderSubtle;
            actionBar.BorderThickness = new Thickness(1);
            actionBar.CornerRadius = new CornerRadius(10);
            actionBar.Padding = new Thickness(16, 12, 16, 12);
            actionBar.Margin = new Thickness(0, 6, 0, 0);

            DockPanel footerDock = new DockPanel();

            Button btnExitNow = UiTheme.CreateActionButton("Encerrar aplicativo agora", "#DC2626", "#EF4444");
            btnExitNow.Height = 34;
            btnExitNow.Padding = new Thickness(14, 0, 14, 0);
            btnExitNow.ToolTip = "Encerra o TOTVSHub completamente (equivalente ao passo 1 na bandeja)";
            btnExitNow.Click += delegate
            {
                _isRealExit = true;
                DescartarBandeja();
                Application.Current.Shutdown();
            };
            DockPanel.SetDock(btnExitNow, Dock.Left);
            footerDock.Children.Add(btnExitNow);

            StackPanel rightActions = new StackPanel();
            rightActions.Orientation = Orientation.Horizontal;
            rightActions.HorizontalAlignment = HorizontalAlignment.Right;

            Button btnReopenDrive = UiTheme.CreateActionButton("⬇ Abrir Google Drive novamente", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnReopenDrive.Height = 34;
            btnReopenDrive.Padding = new Thickness(14, 0, 14, 0);
            btnReopenDrive.Margin = new Thickness(0, 0, 8, 0);
            btnReopenDrive.Click += delegate
            {
                string target = !string.IsNullOrWhiteSpace(downloadUrl) ? downloadUrl : UiTheme.DefaultUpdateDriveUrl;
                AbrirNavegadorPadraoDoSistema(target);
            };
            rightActions.Children.Add(btnReopenDrive);

            Button btnReturn = UiTheme.CreateActionButton("Voltar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnReturn.Height = 34;
            btnReturn.Padding = new Thickness(16, 0, 16, 0);
            btnReturn.Click += delegate { SwitchToTab(_previousTabBeforeUpdateGuide); };
            rightActions.Children.Add(btnReturn);

            footerDock.Children.Add(rightActions);
            actionBar.Child = footerDock;
            centerStack.Children.Add(actionBar);

            scroll.Content = centerStack;
            Grid.SetRow(scroll, 2);
            rootGrid.Children.Add(scroll);

            _pageHost.Content = rootGrid;
        }

        private Border CriarCardPassoAtualizacao(int stepNumber, string title, string description, UIElement stepIcon, string accentHex, string iconBgHex)
        {
            Border card = new Border();
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(18, 16, 18, 16);
            card.Margin = new Thickness(0, 0, 0, 12);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border iconBox = new Border();
            iconBox.Width = 54;
            iconBox.Height = 54;
            iconBox.CornerRadius = new CornerRadius(12);
            iconBox.Background = UiTheme.BrushFromHex(iconBgHex);
            iconBox.BorderBrush = UiTheme.BrushFromHex(accentHex);
            iconBox.BorderThickness = new Thickness(1.2);
            iconBox.Margin = new Thickness(0, 0, 16, 0);
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Child = stepIcon;
            Grid.SetColumn(iconBox, 0);
            g.Children.Add(iconBox);

            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;

            StackPanel titleRow = new StackPanel();
            titleRow.Orientation = Orientation.Horizontal;
            titleRow.VerticalAlignment = VerticalAlignment.Center;

            Border numBadge = new Border();
            numBadge.Background = UiTheme.BrushFromHex(accentHex);
            numBadge.CornerRadius = new CornerRadius(10);
            numBadge.Padding = new Thickness(8, 2, 8, 2);
            numBadge.Margin = new Thickness(0, 0, 10, 0);
            numBadge.VerticalAlignment = VerticalAlignment.Center;
            numBadge.Child = new TextBlock
            {
                Text = "PASSO " + stepNumber,
                Foreground = Brushes.White,
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            titleRow.Children.Add(numBadge);

            titleRow.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            textCol.Children.Add(titleRow);

            textCol.Children.Add(new TextBlock
            {
                Text = description,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });

            Grid.SetColumn(textCol, 1);
            g.Children.Add(textCol);

            card.Child = g;
            return card;
        }

        private static UIElement CriarIconePassoBandejaEncerrar(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            // Simbolo de power (encerrar na bandeja)
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M12,3 L12,11"),
                Stroke = strokeBrush,
                StrokeThickness = 2.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M17.5,6.5 A7.5,7.5 0 1 1 6.5,6.5"),
                Stroke = strokeBrush,
                StrokeThickness = 2.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconePassoDownloadDesktop(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            // Monitor/Area de Trabalho + seta de download
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,4 L20,4 A2,2 0 0 1 22,6 L22,15 A2,2 0 0 1 20,17 L4,17 A2,2 0 0 1 2,15 L2,6 A2,2 0 0 1 4,4 Z M8,21 L16,21 M12,17 L12,21"),
                Stroke = strokeBrush,
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M12,7 L12,13 M9.5,10.5 L12,13.5 L14.5,10.5"),
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconePassoExecutar(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            // Circulo com triangulo Play (executar)
            cv.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = 20,
                Height = 20,
                Stroke = strokeBrush,
                StrokeThickness = 2.0
            });
            Canvas.SetLeft(cv.Children[0], 2);
            Canvas.SetTop(cv.Children[0], 2);

            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M10,8 L16.5,12 L10,16 Z"),
                Fill = strokeBrush,
                Stroke = strokeBrush,
                StrokeThickness = 1.2,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private void AbrirDialogoValidarSha256(string expectedSha256)
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Selecionar executável ou instalador baixado para validar SHA-256";
                ofd.Filter = "Executáveis e Arquivos (*.*)|*.*";
                if (ofd.ShowDialog(this) != true) return;

                string actual = CalcularSha256Arquivo(ofd.FileName);
                string expected = (expectedSha256 ?? "").Trim().ToLowerInvariant();

                if (string.IsNullOrEmpty(expected))
                {
                    Clipboard.SetText(actual);
                    StyledDialog.Info(this, "SHA-256 Calculado",
                        "Hash SHA-256 calculado e copiado para a área de transferência!",
                        "Arquivo: " + Path.GetFileName(ofd.FileName) + "\nSHA-256: " + actual);
                }
                else if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                {
                    StyledDialog.Info(this, "Integridade Verificada (SHA-256 OK)",
                        "O arquivo baixado é íntegro e corresponde exatamente ao hash oficial!",
                        "Arquivo: " + Path.GetFileName(ofd.FileName) + "\nSHA-256: " + actual);
                }
                else
                {
                    StyledDialog.Info(this, "ALERTA: Hash SHA-256 Divergente!",
                        "O hash do arquivo selecionado NÃO corresponde ao hash oficial esperado!",
                        string.Format("Arquivo: {0}\nEsperado: {1}\nCalculado: {2}",
                            Path.GetFileName(ofd.FileName), expected, actual));
                }
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro na Validação SHA-256", "Não foi possível calcular o hash do arquivo.", ex.Message);
            }
        }
    }
}
