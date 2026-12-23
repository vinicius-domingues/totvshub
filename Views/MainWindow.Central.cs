using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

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
                Title = title ?? "";
                Subtitle = subtitle ?? "";
                Badge = badge ?? "";
                Url = url ?? "";
            }
        }

        private class CentralCardItem
        {
            public string Id;
            public string Title;
            public string Description;
            public string Category;
            public string AccentHex;
            public string IconKey;
            public string DirectUrl;
            public bool IsBuiltIn;
            public List<CentralDownloadOption> Options;
            public Action CustomAction;
            public Func<Brush, double, UIElement> IconFactory;

            public CentralCardItem()
            {
                Options = new List<CentralDownloadOption>();
            }
        }

        private TextBox _centralSearchBox;
        private TextBlock _centralSearchPlaceholder;
        private WrapPanel _centralCardsWrap;
        private TextBlock _centralCountLabel;
        private List<CentralCardItem> _centralCardsCache;

        private const string TotvsDownloadsPortalUrl = "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads";

        private static readonly string[] _centralAccentPalette = new string[]
        {
            "#0284C7", "#0EA5E9", "#10B981", "#14B8A6",
            "#6366F1", "#A855F7", "#EC4899", "#F59E0B", "#F97316", "#EF4444"
        };

        private string ObterCaminhoCentralJson()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "TOTVSHub", "central_downloads.json");
        }

        private Func<Brush, double, UIElement> ResolverIconeCentral(string iconKey)
        {
            string k = (iconKey ?? "").Trim().ToLowerInvariant();
            if (k == "server") return delegate(Brush b, double s) { return CreateCentralServerIcon(b, s); };
            if (k == "agent") return delegate(Brush b, double s) { return CreateCentralAgentIcon(b, s); };
            if (k == "globe") return delegate(Brush b, double s) { return CreateTabGlobeCentralIcon(b, s); };
            if (k == "database") return delegate(Brush b, double s) { return CreateTabDatabaseIcon(b, s); };
            if (k == "chart") return delegate(Brush b, double s) { return CreateTabChartIcon(b, s); };
            if (k == "download") return delegate(Brush b, double s) { return UiTheme.CreateDownloadIcon(b, s); };
            if (k == "package") return delegate(Brush b, double s) { return CreateCentralPackageIcon(b, s); };
            if (k == "book") return delegate(Brush b, double s) { return CreateCentralBookIcon(b, s); };
            if (k == "help") return delegate(Brush b, double s) { return CreateCentralHelpIcon(b, s); };
            if (k == "repo") return delegate(Brush b, double s) { return CreateCentralRepoIcon(b, s); };
            return delegate(Brush b, double s) { return CreateCentralCustomLinkIcon(b, s); };
        }

        private void ReanexarFabricasCentral(CentralCardItem item)
        {
            if (item == null) return;
            if (string.IsNullOrWhiteSpace(item.AccentHex))
                item.AccentHex = "#0284C7";
            item.IconFactory = ResolverIconeCentral(item.IconKey);
            if (string.Equals(item.Id, "central_d1", StringComparison.OrdinalIgnoreCase))
            {
                item.CustomAction = delegate
                {
                    RegistrarUsoFuncionalidade("abriu download D-1 pela Central");
                    AbrirModalDownloadD1(null);
                };
            }
            else
            {
                item.CustomAction = null;
            }
        }

        private List<CentralCardItem> ObterCardsCentralPadrao()
        {
            List<CentralCardItem> items = new List<CentralCardItem>();

            // 1. Baixar AppServer
            CentralCardItem appServer = new CentralCardItem();
            appServer.Id = "central_appserver";
            appServer.IsBuiltIn = true;
            appServer.IconKey = "server";
            appServer.Title = "Baixar AppServer";
            appServer.Description = "Binário oficial do TOTVS Application Server para releases 12.1.2410, 12.1.2510 e 12.1.2610+.";
            appServer.Category = "Binários";
            appServer.AccentHex = "#0284C7";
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
            ReanexarFabricasCentral(appServer);
            items.Add(appServer);

            // 2. Baixar WebAgent
            CentralCardItem webAgent = new CentralCardItem();
            webAgent.Id = "central_webagent";
            webAgent.IsBuiltIn = true;
            webAgent.IconKey = "agent";
            webAgent.Title = "Baixar WebAgent";
            webAgent.Description = "Agente local do Protheus WebApp para Windows, Linux e macOS.";
            webAgent.Category = "Web / Cliente";
            webAgent.AccentHex = "#0EA5E9";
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
            ReanexarFabricasCentral(webAgent);
            items.Add(webAgent);

            // 3. Baixar WebApp
            CentralCardItem webApp = new CentralCardItem();
            webApp.Id = "central_webapp";
            webApp.IsBuiltIn = true;
            webApp.IconKey = "globe";
            webApp.Title = "Baixar WebApp";
            webApp.Description = "Pacote WebApp oficial nas gerações Harpia, Onça e Arara.";
            webApp.Category = "Web / Cliente";
            webApp.AccentHex = "#38BDF8";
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
            ReanexarFabricasCentral(webApp);
            items.Add(webApp);

            // 4. Baixar DBAccess (link direto)
            CentralCardItem dbAccess = new CentralCardItem();
            dbAccess.Id = "central_dbaccess";
            dbAccess.IsBuiltIn = true;
            dbAccess.IconKey = "database";
            dbAccess.Title = "Baixar DBAccess";
            dbAccess.Description = "Download direto do pacote oficial TOTVS DBAccess no Portal do Cliente.";
            dbAccess.Category = "Banco / Infra";
            dbAccess.AccentHex = "#F59E0B";
            dbAccess.DirectUrl = "https://suporte.totvs.com/portal/p/10098/customer-portal-dashboard/services/downloads?e=1276004";
            ReanexarFabricasCentral(dbAccess);
            items.Add(dbAccess);

            // 5. Baixar SmartView
            CentralCardItem smartView = new CentralCardItem();
            smartView.Id = "central_smartview";
            smartView.IsBuiltIn = true;
            smartView.IconKey = "chart";
            smartView.Title = "Baixar SmartView";
            smartView.Description = "Acesse a central de downloads TOTVS para baixar o instalador do SmartView.";
            smartView.Category = "Relatórios / BI";
            smartView.AccentHex = "#A855F7";
            smartView.DirectUrl = TotvsDownloadsPortalUrl;
            ReanexarFabricasCentral(smartView);
            items.Add(smartView);

            // 6. Baixar D-1 (abre os 4 cards perguntando a versao)
            CentralCardItem d1 = new CentralCardItem();
            d1.Id = "central_d1";
            d1.IsBuiltIn = true;
            d1.IconKey = "download";
            d1.Title = "Baixar D-1";
            d1.Description = "Baixe o RPO D-1 oficial (tttm120.rpo) selecionando entre 12.1.2310, 12.1.2410, 12.1.2510 ou 12.1.2610.";
            d1.Category = "Repositório";
            d1.AccentHex = "#10B981";
            ReanexarFabricasCentral(d1);
            items.Add(d1);

            // 7. Baixar Expedicao Continua
            CentralCardItem expContinua = new CentralCardItem();
            expContinua.Id = "central_expedicao";
            expContinua.IsBuiltIn = true;
            expContinua.IconKey = "package";
            expContinua.Title = "Baixar Expedição Contínua";
            expContinua.Description = "Pacotes acumulados da Expedição Contínua para 12.1.2410, 12.1.2510 e 12.1.2610.";
            expContinua.Category = "Atualizações";
            expContinua.AccentHex = "#14B8A6";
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
            ReanexarFabricasCentral(expContinua);
            items.Add(expContinua);

            // 8. Baixar LIB
            CentralCardItem libItem = new CentralCardItem();
            libItem.Id = "central_lib";
            libItem.IsBuiltIn = true;
            libItem.IconKey = "book";
            libItem.Title = "Baixar LIB";
            libItem.Description = "Framework / LIB Label Protheus (Lobo, Harpia, Onça e Arara-azul).";
            libItem.Category = "Atualizações";
            libItem.AccentHex = "#6366F1";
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
            ReanexarFabricasCentral(libItem);
            items.Add(libItem);

            // 9. Baixar Helps
            CentralCardItem helps = new CentralCardItem();
            helps.Id = "central_helps";
            helps.IsBuiltIn = true;
            helps.IconKey = "help";
            helps.Title = "Baixar Helps";
            helps.Description = "Pacotes de Help Diferencial e Completo para 12.1.2510 e 12.1.2610.";
            helps.Category = "Documentação";
            helps.AccentHex = "#EC4899";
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
            ReanexarFabricasCentral(helps);
            items.Add(helps);

            // 10. Baixar Repositorio
            CentralCardItem repo = new CentralCardItem();
            repo.Id = "central_repositorio";
            repo.IsBuiltIn = true;
            repo.IconKey = "repo";
            repo.Title = "Baixar Repositório";
            repo.Description = "Repositório oficial (RPO) Brasil Multi Idioma para 12.1.2510 e 12.1.2610.";
            repo.Category = "Repositório";
            repo.AccentHex = "#F97316";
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
            ReanexarFabricasCentral(repo);
            items.Add(repo);

            // 11. Bundles (Protheus Engenharia)
            string bundlesBase = "https://arte.engpro.totvs.com.br/engenharia/bundles/protheus/";
            CentralCardItem bundles = new CentralCardItem();
            bundles.Id = "central_bundles";
            bundles.IsBuiltIn = true;
            bundles.IconKey = "package";
            bundles.Title = "Bundles";
            bundles.Description = "Pacotes completos (Bundles) do Protheus Windows e Linux direto do repositório oficial de Engenharia.";
            bundles.Category = "Pacotes / Bundles";
            bundles.AccentHex = "#0EA5E9";
            bundles.DirectUrl = bundlesBase;
            bundles.Options = new List<CentralDownloadOption>
            {
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.2610-win-top-bra.zip",
                    "886 MiB • 23/12/2026, 06:01:41",
                    "12.1.2610 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.2610-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.2510-win-top-bra.zip",
                    "943 MiB • 23/12/2026, 06:01:53",
                    "12.1.2510 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.2510-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.2410-win-top-bra.zip",
                    "1015 MiB • 23/12/2026, 06:02:07",
                    "12.1.2410 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.2410-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.2310-win-top-bra.zip",
                    "1.3 GiB • 23/12/2026, 06:02:48",
                    "12.1.2310 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.2310-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.2210-win-top-bra.zip",
                    "1.0 GiB • 29/10/2026, 06:03:11",
                    "12.1.2210 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.2210-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.33-win-top-bra.zip",
                    "435 MiB • 29/10/2026, 05:02:35",
                    "12.1.33 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.33-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.27-win-top-bra.zip",
                    "637 MiB • 19/09/2024, 05:04:33",
                    "12.1.27 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.27-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.27-lnx-top-bra.tar.gz",
                    "426 MiB • 19/09/2024, 05:04:07",
                    "12.1.27 LNX",
                    bundlesBase + "protheus_bundle_x64-12.1.27-lnx-top-bra.tar.gz"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.25-win-top-bra.zip",
                    "676 MiB • 31/01/2024, 05:06:51",
                    "12.1.25 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.25-win-top-bra.zip"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.25-lnx-top-bra.tar.gz",
                    "847 MiB • 31/01/2024, 05:08:08",
                    "12.1.25 LNX",
                    bundlesBase + "protheus_bundle_x64-12.1.25-lnx-top-bra.tar.gz"),
                new CentralDownloadOption(
                    "protheus_bundle_x64-12.1.23-win-top-bra.zip",
                    "590 MiB • 18/01/2024, 05:05:36",
                    "12.1.23 WIN",
                    bundlesBase + "protheus_bundle_x64-12.1.23-win-top-bra.zip")
            };
            ReanexarFabricasCentral(bundles);
            items.Add(bundles);

            return items;
        }

        private List<CentralCardItem> ObterCardsCentral()
        {
            if (_centralCardsCache != null)
                return _centralCardsCache;

            string jsonPath = ObterCaminhoCentralJson();
            if (File.Exists(jsonPath))
            {
                try
                {
                    string raw = File.ReadAllText(jsonPath, Encoding.UTF8);
                    JavaScriptSerializer jss = new JavaScriptSerializer();
                    jss.MaxJsonLength = 10 * 1024 * 1024;
                    object parsed = jss.DeserializeObject(raw);
                    object[] arr = parsed as object[];
                    if (arr != null)
                    {
                        List<CentralCardItem> loaded = new List<CentralCardItem>();
                        for (int i = 0; i < arr.Length; i++)
                        {
                            Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                            if (d == null) continue;

                            CentralCardItem card = new CentralCardItem();
                            card.Id = CentralDictStr(d, "id");
                            if (string.IsNullOrWhiteSpace(card.Id))
                                card.Id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                            card.Title = CentralDictStr(d, "title");
                            card.Description = CentralDictStr(d, "description");
                            card.Category = CentralDictStr(d, "category");
                            if (string.IsNullOrWhiteSpace(card.Category)) card.Category = "Personalizado";
                            card.AccentHex = CentralDictStr(d, "accentHex");
                            if (string.IsNullOrWhiteSpace(card.AccentHex)) card.AccentHex = "#0284C7";
                            card.IconKey = CentralDictStr(d, "iconKey");
                            card.DirectUrl = CentralDictStr(d, "directUrl");
                            card.IsBuiltIn = CentralDictBool(d, "isBuiltIn");
                            card.Options = new List<CentralDownloadOption>();

                            object optsObj;
                            if (d.TryGetValue("options", out optsObj) && optsObj is object[])
                            {
                                object[] optsArr = (object[])optsObj;
                                for (int j = 0; j < optsArr.Length; j++)
                                {
                                    Dictionary<string, object> od = optsArr[j] as Dictionary<string, object>;
                                    if (od == null) continue;
                                    string ot = CentralDictStr(od, "title");
                                    string os = CentralDictStr(od, "subtitle");
                                    string ob = CentralDictStr(od, "badge");
                                    string ou = CentralDictStr(od, "url");
                                    if (!string.IsNullOrWhiteSpace(ot) && !string.IsNullOrWhiteSpace(ou))
                                        card.Options.Add(new CentralDownloadOption(ot, os, ob, ou));
                                }
                            }

                            ReanexarFabricasCentral(card);
                            loaded.Add(card);
                        }

                        // Garante que novos cards nativos adicionados em atualizacoes (ex: Bundles) aparecam automaticamente
                        if (!loaded.Any(c => string.Equals(c.Id, "central_bundles", StringComparison.OrdinalIgnoreCase)))
                        {
                            CentralCardItem defBundles = ObterCardsCentralPadrao()
                                .FirstOrDefault(c => string.Equals(c.Id, "central_bundles", StringComparison.OrdinalIgnoreCase));
                            if (defBundles != null)
                                loaded.Add(defBundles);
                        }

                        _centralCardsCache = loaded;
                        return _centralCardsCache;
                    }
                }
                catch { }
            }

            _centralCardsCache = ObterCardsCentralPadrao();
            return _centralCardsCache;
        }

        private void SalvarCardsCentral()
        {
            if (_centralCardsCache == null) return;
            try
            {
                string jsonPath = ObterCaminhoCentralJson();
                string dir = Path.GetDirectoryName(jsonPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                List<Dictionary<string, object>> payload = new List<Dictionary<string, object>>();
                foreach (CentralCardItem c in _centralCardsCache)
                {
                    Dictionary<string, object> dc = new Dictionary<string, object>();
                    dc["id"] = c.Id ?? "";
                    dc["title"] = c.Title ?? "";
                    dc["description"] = c.Description ?? "";
                    dc["category"] = c.Category ?? "Personalizado";
                    dc["accentHex"] = c.AccentHex ?? "#0284C7";
                    dc["iconKey"] = c.IconKey ?? "custom";
                    dc["directUrl"] = c.DirectUrl ?? "";
                    dc["isBuiltIn"] = c.IsBuiltIn;

                    List<Dictionary<string, object>> optsList = new List<Dictionary<string, object>>();
                    if (c.Options != null)
                    {
                        foreach (CentralDownloadOption o in c.Options)
                        {
                            Dictionary<string, object> dobj = new Dictionary<string, object>();
                            dobj["title"] = o.Title ?? "";
                            dobj["subtitle"] = o.Subtitle ?? "";
                            dobj["badge"] = o.Badge ?? "";
                            dobj["url"] = o.Url ?? "";
                            optsList.Add(dobj);
                        }
                    }
                    dc["options"] = optsList;
                    payload.Add(dc);
                }

                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = 10 * 1024 * 1024;
                File.WriteAllText(jsonPath, jss.Serialize(payload), Encoding.UTF8);
            }
            catch { }
        }

        private static string CentralDictStr(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
                return v.ToString();
            return "";
        }

        private static bool CentralDictBool(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                if (v is bool) return (bool)v;
                bool b;
                if (bool.TryParse(v.ToString(), out b)) return b;
            }
            return false;
        }

        private static string NormalizarUrlCentral(string rawUrl)
        {
            string u = (rawUrl ?? "").Trim();
            if (string.IsNullOrEmpty(u)) return "";
            if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                u = "https://" + u;
            }
            return u;
        }

        private bool RestaurarCardOriginalCentral(CentralCardItem card)
        {
            if (card == null || !card.IsBuiltIn) return false;
            List<CentralCardItem> defaults = ObterCardsCentralPadrao();
            CentralCardItem orig = defaults.FirstOrDefault(x => string.Equals(x.Id, card.Id, StringComparison.OrdinalIgnoreCase));
            if (orig == null) return false;

            card.Title = orig.Title;
            card.Description = orig.Description;
            card.Category = orig.Category;
            card.AccentHex = orig.AccentHex;
            card.IconKey = orig.IconKey;
            card.DirectUrl = orig.DirectUrl;
            card.Options = new List<CentralDownloadOption>();
            foreach (CentralDownloadOption o in orig.Options)
                card.Options.Add(new CentralDownloadOption(o.Title, o.Subtitle, o.Badge, o.Url));
            ReanexarFabricasCentral(card);

            SalvarCardsCentral();
            RenderizarCardsCentral();
            RegistrarUsoFuncionalidade("restaurou card da Central: " + card.Title);
            return true;
        }

        private void RestaurarCentralGeral()
        {
            bool ok = StyledDialog.AskYesNo(this,
                "Restaurar Central de Downloads",
                "Deseja restaurar toda a Central de Downloads para o padrão original?",
                "Todos os cards originais e suas opções padrão serão restaurados, e os cards/opções personalizados serão removidos.");
            if (!ok) return;

            try
            {
                string jsonPath = ObterCaminhoCentralJson();
                if (File.Exists(jsonPath))
                    File.Delete(jsonPath);
            }
            catch { }

            _centralCardsCache = ObterCardsCentralPadrao();
            RenderizarCardsCentral();
            RegistrarUsoFuncionalidade("restaurou Central de Downloads");
            NotificarWindows("Central Restaurada", "Todos os cards e opções voltaram ao padrão original.");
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

            // Sub-toolbar de busca + Novo Card + Restaurar geral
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

            StackPanel rightControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Border searchBoxBorder = new Border();
            searchBoxBorder.Background = UiTheme.BgInput;
            searchBoxBorder.BorderBrush = UiTheme.BorderSubtle;
            searchBoxBorder.BorderThickness = new Thickness(1);
            searchBoxBorder.CornerRadius = new CornerRadius(8);
            searchBoxBorder.Height = 34;
            searchBoxBorder.Width = 215;
            searchBoxBorder.Padding = new Thickness(10, 0, 10, 0);
            searchBoxBorder.Margin = new Thickness(0, 0, 8, 0);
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
            rightControls.Children.Add(searchBoxBorder);

            Button btnNewCard = UiTheme.CreateActionButton("+ Novo card", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnNewCard.Height = 34;
            btnNewCard.Padding = new Thickness(12, 0, 12, 0);
            btnNewCard.Margin = new Thickness(0, 0, 8, 0);
            btnNewCard.ToolTip = "Criar um novo card personalizado na Central de Downloads";
            btnNewCard.Click += delegate { AbrirModalCriarOuEditarCardCentral(null); };
            rightControls.Children.Add(btnNewCard);

            StackPanel restoreBtnContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement restoreIcon = UiTheme.CreateRestartIcon(UiTheme.TextPrimary, 12);
            FrameworkElement feRest = restoreIcon as FrameworkElement;
            if (feRest != null) feRest.Margin = new Thickness(0, 0, 6, 0);
            restoreBtnContent.Children.Add(restoreIcon);
            restoreBtnContent.Children.Add(new TextBlock
            {
                Text = "Restaurar padrão",
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button btnRestoreAll = UiTheme.CreateActionButton(restoreBtnContent, UiTheme.NeutralBtnHex, "#D97706");
            btnRestoreAll.Height = 34;
            btnRestoreAll.Padding = new Thickness(11, 0, 11, 0);
            btnRestoreAll.ToolTip = "Restaurar todos os cards e opções da Central de Downloads para o padrão original";
            btnRestoreAll.Click += delegate { RestaurarCentralGeral(); };
            rightControls.Children.Add(btnRestoreAll);

            DockPanel.SetDock(rightControls, Dock.Right);
            barDock.Children.Add(rightControls);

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
                        (item.Title ?? "").ToLowerInvariant().Contains(q) ||
                        (item.Description ?? "").ToLowerInvariant().Contains(q) ||
                        (item.Category ?? "").ToLowerInvariant().Contains(q) ||
                        (item.Options != null && item.Options.Any(o =>
                            (o.Title ?? "").ToLowerInvariant().Contains(q) ||
                            (o.Subtitle ?? "").ToLowerInvariant().Contains(q) ||
                            (o.Badge ?? "").ToLowerInvariant().Contains(q) ||
                            (o.Url ?? "").ToLowerInvariant().Contains(q)));
                    if (!match) continue;
                }
                filtered.Add(item);
            }

            if (_centralCountLabel != null)
            {
                _centralCountLabel.Text = string.Format(
                    "{0} {1}  •  Clique em um card para baixar ou em ⋮ para gerenciar opções",
                    filtered.Count,
                    filtered.Count == 1 ? "card disponível" : "cards disponíveis");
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

        private static bool OrigemDentroDeBotao(DependencyObject source, DependencyObject stopAt)
        {
            DependencyObject cur = source;
            while (cur != null && cur != stopAt)
            {
                if (cur is Button) return true;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return false;
        }

        private Border CriarCardCentral(CentralCardItem item)
        {
            CentralCardItem captured = item;
            Brush accent = UiTheme.BrushFromHex(string.IsNullOrWhiteSpace(captured.AccentHex) ? "#0284C7" : captured.AccentHex);

            Border card = new Border();
            card.Width = 328;
            card.MinHeight = 152;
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

            // Direita: pilula de categoria + menu 3 pontos (gerenciar/restaurar/remover)
            StackPanel rightTop = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 0, 0, 0)
            };

            Border catPill = new Border();
            catPill.Background = UiTheme.TagBg;
            catPill.CornerRadius = new CornerRadius(8);
            catPill.Padding = new Thickness(7, 2, 7, 2);
            catPill.VerticalAlignment = VerticalAlignment.Center;
            catPill.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(captured.Category) ? "Personalizado" : captured.Category,
                Foreground = UiTheme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            };
            rightTop.Children.Add(catPill);

            Button btnCardDots = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateThreeDotsIcon(UiTheme.TextSecondary, 14),
                "Gerenciar card e opções");
            btnCardDots.Padding = new Thickness(4, 2, 2, 2);
            btnCardDots.Margin = new Thickness(4, 0, 0, 0);
            btnCardDots.VerticalAlignment = VerticalAlignment.Center;

            ContextMenu cardMenu = UiTheme.CreateDarkContextMenu();
            cardMenu.Items.Add(UiTheme.CreateDarkMenuItem("Gerenciar opções (minicards)", UiTheme.CreateSourcesListIcon(UiTheme.AccentLightBlue, 14), delegate
            {
                AbrirModalSelecaoDownloadCentral(captured);
            }));
            cardMenu.Items.Add(UiTheme.CreateDarkMenuItem("Adicionar opção (minicard)", UiTheme.CreateDownloadIcon(UiTheme.AccentGreen, 14), delegate
            {
                if (AbrirModalAdicionarOpcaoCentral(captured))
                {
                    SalvarCardsCentral();
                    RenderizarCardsCentral();
                }
            }));
            cardMenu.Items.Add(UiTheme.CreateDarkMenuItem("Editar card", UiTheme.CreatePencilIcon(UiTheme.TextSecondary, 14), delegate
            {
                AbrirModalCriarOuEditarCardCentral(captured);
            }));

            if (captured.IsBuiltIn)
            {
                cardMenu.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });
                cardMenu.Items.Add(UiTheme.CreateDarkMenuItem("Restaurar original deste card", UiTheme.CreateRestartIcon(UiTheme.AccentAmber, 14), delegate
                {
                    bool okRest = StyledDialog.AskYesNo(this,
                        "Restaurar Card",
                        string.Format("Deseja restaurar o card \"{0}\" para o padrão original?", captured.Title),
                        "O título, descrição, link e todas as opções (minicards) deste card voltarão ao estado original.");
                    if (okRest)
                    {
                        RestaurarCardOriginalCentral(captured);
                        NotificarWindows("Card Restaurado", string.Format("\"{0}\" voltou ao padrão original.", captured.Title));
                    }
                }));
            }

            cardMenu.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });
            cardMenu.Items.Add(UiTheme.CreateDarkMenuItem("Remover card", UiTheme.CreateStopXIcon(UiTheme.AccentRed, 13), delegate
            {
                bool okDel = StyledDialog.AskYesNo(this,
                    "Remover Card",
                    string.Format("Deseja remover o card \"{0}\" da Central de Downloads?", captured.Title),
                    captured.IsBuiltIn
                        ? "Você poderá recuperá-lo a qualquer momento clicando em \"Restaurar padrão\" no topo da Central."
                        : "Este card personalizado e suas opções serão removidos permanentemente.");
                if (okDel)
                {
                    List<CentralCardItem> list = ObterCardsCentral();
                    list.Remove(captured);
                    SalvarCardsCentral();
                    RenderizarCardsCentral();
                    RegistrarUsoFuncionalidade("removeu card da Central: " + captured.Title);
                }
            }));

            btnCardDots.ContextMenu = cardMenu;
            btnCardDots.Click += delegate(object s, RoutedEventArgs ev)
            {
                ev.Handled = true;
                cardMenu.PlacementTarget = btnCardDots;
                cardMenu.Placement = PlacementMode.Bottom;
                cardMenu.IsOpen = true;
            };
            rightTop.Children.Add(btnCardDots);

            DockPanel.SetDock(rightTop, Dock.Right);
            topRow.Children.Add(rightTop);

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
            string subSummary;
            if (optCount > 0)
                subSummary = string.Format("{0} {1}", optCount, optCount == 1 ? "opção" : "opções");
            else if (captured.CustomAction != null)
                subSummary = "4 versões oficiais (12.1.2310 a 12.1.2610)";
            else if (!string.IsNullOrWhiteSpace(captured.DirectUrl))
                subSummary = "Link direto";
            else
                subSummary = "0 opções — clique para adicionar";

            titleStack.Children.Add(new TextBlock
            {
                Text = subSummary,
                Foreground = accent,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            });
            topRow.Children.Add(titleStack);

            Grid.SetRow(topRow, 0);
            g.Children.Add(topRow);

            TextBlock desc = new TextBlock();
            desc.Text = string.IsNullOrWhiteSpace(captured.Description)
                ? "Clique para abrir e gerenciar os links deste card."
                : captured.Description;
            desc.Foreground = UiTheme.TextSecondary;
            desc.FontSize = 11.5;
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new Thickness(0, 10, 0, 2);
            Grid.SetRow(desc, 1);
            g.Children.Add(desc);

            card.Child = g;

            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                if (OrigemDentroDeBotao(ev.OriginalSource as DependencyObject, card))
                    return;

                if (captured.CustomAction != null && (captured.Options == null || captured.Options.Count == 0))
                {
                    captured.CustomAction();
                }
                else if ((captured.Options != null && captured.Options.Count > 0) || string.IsNullOrWhiteSpace(captured.DirectUrl))
                {
                    AbrirModalSelecaoDownloadCentral(captured);
                }
                else
                {
                    RegistrarUsoFuncionalidade("abriu download na Central: " + captured.Title);
                    AbrirNavegadorPadraoDoSistema(captured.DirectUrl);
                }
            };

            return card;
        }

        private void AbrirModalSelecaoDownloadCentral(CentralCardItem item)
        {
            if (item == null) return;
            if (item.Options == null) item.Options = new List<CentralDownloadOption>();

            Window dlg = new Window();
            dlg.Title = item.Title;
            dlg.Owner = this;
            dlg.Width = 640;
            dlg.Height = 480;
            dlg.MinWidth = 500;
            dlg.MinHeight = 340;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Brush accent = UiTheme.BrushFromHex(string.IsNullOrWhiteSpace(item.AccentHex) ? "#0284C7" : item.AccentHex);

            Border shell = new Border();
            shell.Background = UiTheme.BgWindow;
            shell.Padding = new Thickness(20);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel headerDock = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };

            StackPanel headerBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button btnAddOpt = UiTheme.CreateActionButton("+ Nova opção", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnAddOpt.Height = 30;
            btnAddOpt.Padding = new Thickness(12, 0, 12, 0);
            btnAddOpt.ToolTip = "Criar novo minicard com título e link dentro deste card";
            headerBtns.Children.Add(btnAddOpt);

            Button btnRestoreCard = null;
            if (item.IsBuiltIn)
            {
                btnRestoreCard = UiTheme.CreateActionButton("↺ Restaurar original", UiTheme.NeutralBtnHex, "#D97706");
                btnRestoreCard.Height = 30;
                btnRestoreCard.Padding = new Thickness(10, 0, 10, 0);
                btnRestoreCard.Margin = new Thickness(8, 0, 0, 0);
                btnRestoreCard.ToolTip = "Restaura as opções originais deste card";
                headerBtns.Children.Add(btnRestoreCard);
            }

            DockPanel.SetDock(headerBtns, Dock.Right);
            headerDock.Children.Add(headerBtns);

            StackPanel headerTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            TextBlock lblModalTitle = new TextBlock
            {
                Text = item.Title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            };
            headerTitles.Children.Add(lblModalTitle);
            headerTitles.Children.Add(new TextBlock
            {
                Text = "Clique em uma opção para abrir o download no navegador, ou adicione/remova minicards:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });
            headerDock.Children.Add(headerTitles);

            Grid.SetRow(headerDock, 0);
            root.Children.Add(headerDock);

            ScrollViewer sc = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            StackPanel modalBodyStack = new StackPanel();
            sc.Content = modalBodyStack;
            Grid.SetRow(sc, 1);
            root.Children.Add(sc);

            bool isExpedicaoCard = string.Equals(item.Id, "central_expedicao", StringComparison.OrdinalIgnoreCase);
            CheckBox chkExpAutoSystemload = null;
            ComboBox cmbExpTargetEnv = null;
            List<AmbienteInfo> expTargetEnvs = null;

            Action renderOptions = null;
            renderOptions = delegate
            {
                modalBodyStack.Children.Clear();
                lblModalTitle.Text = item.Title;
                accent = UiTheme.BrushFromHex(string.IsNullOrWhiteSpace(item.AccentHex) ? "#0284C7" : item.AccentHex);

                if (isExpedicaoCard)
                {
                    Border expFlagBox = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = accent,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(14, 10, 14, 10),
                        Margin = new Thickness(0, 0, 0, 12)
                    };
                    StackPanel expFlagSp = new StackPanel();
                    chkExpAutoSystemload = new CheckBox
                    {
                        IsChecked = true,
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Cursor = Cursors.Hand,
                        Content = "Enviar SDF / bra direto para a pasta systemload assim que o download concluir"
                    };
                    expFlagSp.Children.Add(chkExpAutoSystemload);

                    expTargetEnvs = _ambientes != null
                        ? _ambientes.Where(a => a != null && !string.IsNullOrEmpty(LocalizarPastaSystemLoad(a))).ToList()
                        : new List<AmbienteInfo>();

                    DockPanel envRow = new DockPanel { Margin = new Thickness(22, 6, 0, 0) };
                    TextBlock lblDest = new TextBlock
                    {
                        Text = "Ambiente destino:",
                        Foreground = UiTheme.TextSecondary,
                        FontSize = 11,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    DockPanel.SetDock(lblDest, Dock.Left);
                    envRow.Children.Add(lblDest);

                    cmbExpTargetEnv = new ComboBox { Height = 26, FontSize = 11.5, VerticalContentAlignment = VerticalAlignment.Center };
                    if (expTargetEnvs.Count > 0)
                    {
                        foreach (AmbienteInfo ea in expTargetEnvs)
                            cmbExpTargetEnv.Items.Add(ea.NomeIni + " (" + ea.PastaBase + ")");
                        cmbExpTargetEnv.SelectedIndex = 0;
                    }
                    else
                    {
                        cmbExpTargetEnv.Items.Add("Nenhum ambiente com ROOTPATH localizado");
                        cmbExpTargetEnv.SelectedIndex = 0;
                        cmbExpTargetEnv.IsEnabled = false;
                        chkExpAutoSystemload.IsChecked = false;
                    }
                    envRow.Children.Add(cmbExpTargetEnv);
                    expFlagSp.Children.Add(envRow);

                    expFlagSp.Children.Add(new TextBlock
                    {
                        Text = "Ao clicar em uma versão abaixo, o TOTVSHub monitora a pasta Downloads e, quando o .ZIP com SDF/bra terminar de baixar, extrai automaticamente na pasta systemload do ambiente selecionado.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 10.5,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(22, 4, 0, 0)
                    });

                    chkExpAutoSystemload.Checked += delegate { if (expTargetEnvs.Count > 0) { envRow.IsEnabled = true; envRow.Opacity = 1.0; } };
                    chkExpAutoSystemload.Unchecked += delegate { envRow.IsEnabled = false; envRow.Opacity = 0.5; };

                    expFlagBox.Child = expFlagSp;
                    modalBodyStack.Children.Add(expFlagBox);
                }

                // Se for o card oficial D-1 ou tiver link direto alem das opcoes, mostra atalho rapido no topo
                if (item.CustomAction != null)
                {
                    Border d1Shortcut = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = accent,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(14, 10, 14, 10),
                        Margin = new Thickness(0, 0, 0, 12),
                        Cursor = Cursors.Hand
                    };
                    DockPanel d1Dock = new DockPanel();
                    TextBlock d1Arrow = new TextBlock
                    {
                        Text = "Abrir seletor D-1 →",
                        Foreground = accent,
                        FontSize = 11.5,
                        FontWeight = FontWeights.Bold,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    DockPanel.SetDock(d1Arrow, Dock.Right);
                    d1Dock.Children.Add(d1Arrow);
                    d1Dock.Children.Add(new TextBlock
                    {
                        Text = "Download oficial RPO D-1 (12.1.2310, 12.1.2410, 12.1.2510 e 12.1.2610)",
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    d1Shortcut.Child = d1Dock;
                    d1Shortcut.MouseLeftButtonUp += delegate
                    {
                        dlg.Close();
                        item.CustomAction();
                    };
                    modalBodyStack.Children.Add(d1Shortcut);
                }
                else if (!string.IsNullOrWhiteSpace(item.DirectUrl))
                {
                    Border directBanner = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(14, 10, 14, 10),
                        Margin = new Thickness(0, 0, 0, 12),
                        Cursor = Cursors.Hand
                    };
                    DockPanel dirDock = new DockPanel();
                    TextBlock dirArrow = new TextBlock
                    {
                        Text = "Abrir link direto →",
                        Foreground = UiTheme.AccentLightBlue,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    DockPanel.SetDock(dirArrow, Dock.Right);
                    dirDock.Children.Add(dirArrow);
                    StackPanel dirInfo = new StackPanel();
                    dirInfo.Children.Add(new TextBlock
                    {
                        Text = "Link principal do card",
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold
                    });
                    dirInfo.Children.Add(new TextBlock
                    {
                        Text = item.DirectUrl,
                        Foreground = UiTheme.TextMuted,
                        FontSize = 10.5,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    dirDock.Children.Add(dirInfo);
                    directBanner.Child = dirDock;
                    directBanner.MouseLeftButtonUp += delegate
                    {
                        RegistrarUsoFuncionalidade("abriu download na Central: " + item.Title);
                        AbrirNavegadorPadraoDoSistema(item.DirectUrl);
                    };
                    modalBodyStack.Children.Add(directBanner);
                }

                if (item.Options == null || item.Options.Count == 0)
                {
                    Border emptyBox = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(20),
                        Margin = new Thickness(0, 4, 0, 0)
                    };
                    StackPanel emptySp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                    emptySp.Children.Add(new TextBlock
                    {
                        Text = "Nenhuma opção (minicard) cadastrada neste card.",
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    emptySp.Children.Add(new TextBlock
                    {
                        Text = "Clique em \"+ Nova opção\" acima para criar minicards com título e link.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11.5,
                        Margin = new Thickness(0, 4, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    emptyBox.Child = emptySp;
                    modalBodyStack.Children.Add(emptyBox);
                    return;
                }

                UniformGrid optGrid = new UniformGrid();
                optGrid.Columns = item.Options.Count == 1 ? 1 : 2;
                optGrid.VerticalAlignment = VerticalAlignment.Top;

                for (int i = 0; i < item.Options.Count; i++)
                {
                    CentralDownloadOption capturedOpt = item.Options[i];

                    Border optCard = new Border();
                    optCard.Background = UiTheme.BgCard;
                    optCard.BorderBrush = UiTheme.BorderSubtle;
                    optCard.BorderThickness = new Thickness(1);
                    optCard.CornerRadius = new CornerRadius(10);
                    optCard.Padding = new Thickness(14, 12, 12, 12);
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

                    StackPanel topRightIcons = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    UIElement dlIcon = UiTheme.CreateDownloadIcon(UiTheme.TextMuted, 13);
                    FrameworkElement feDl = dlIcon as FrameworkElement;
                    if (feDl != null)
                    {
                        feDl.VerticalAlignment = VerticalAlignment.Center;
                        feDl.Margin = new Thickness(0, 0, 6, 0);
                    }
                    topRightIcons.Children.Add(dlIcon);

                    Button btnRemoveOpt = UiTheme.CreateFramelessIconButton(
                        UiTheme.CreateStopXIcon(UiTheme.TextMuted, 11),
                        "Remover esta opção");
                    btnRemoveOpt.Padding = new Thickness(3);
                    btnRemoveOpt.VerticalAlignment = VerticalAlignment.Center;
                    btnRemoveOpt.MouseEnter += delegate { btnRemoveOpt.Content = UiTheme.CreateStopXIcon(UiTheme.AccentRed, 11); };
                    btnRemoveOpt.MouseLeave += delegate { btnRemoveOpt.Content = UiTheme.CreateStopXIcon(UiTheme.TextMuted, 11); };
                    btnRemoveOpt.Click += delegate(object s, RoutedEventArgs ev)
                    {
                        ev.Handled = true;
                        bool confirmDel = StyledDialog.AskYesNo(dlg,
                            "Remover Opção",
                            string.Format("Deseja remover a opção \"{0}\" de \"{1}\"?", capturedOpt.Title, item.Title),
                            item.IsBuiltIn ? "Você pode restaurar as opções originais deste card a qualquer momento." : null);
                        if (!confirmDel) return;

                        item.Options.Remove(capturedOpt);
                        SalvarCardsCentral();
                        RenderizarCardsCentral();
                        renderOptions();
                        RegistrarUsoFuncionalidade("removeu opção na Central");
                    };
                    topRightIcons.Children.Add(btnRemoveOpt);

                    DockPanel.SetDock(topRightIcons, Dock.Right);
                    top.Children.Add(topRightIcons);

                    string badgeText = !string.IsNullOrWhiteSpace(capturedOpt.Badge) ? capturedOpt.Badge : "LINK";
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
                        Text = badgeText,
                        Foreground = accent,
                        FontSize = 10,
                        FontWeight = FontWeights.Bold
                    };
                    DockPanel.SetDock(badge, Dock.Left);
                    top.Children.Add(badge);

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

                    string subDisplay = !string.IsNullOrWhiteSpace(capturedOpt.Subtitle)
                        ? capturedOpt.Subtitle
                        : capturedOpt.Url;
                    sp.Children.Add(new TextBlock
                    {
                        Text = subDisplay,
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxHeight = 36
                    });

                    optCard.Child = sp;
                    optCard.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
                    {
                        if (OrigemDentroDeBotao(ev.OriginalSource as DependencyObject, optCard))
                            return;
                        RegistrarUsoFuncionalidade("abriu download na Central: " + item.Title + " (" + capturedOpt.Title + ")");
                        if (isExpedicaoCard && chkExpAutoSystemload != null && chkExpAutoSystemload.IsChecked == true &&
                            cmbExpTargetEnv != null && expTargetEnvs != null && cmbExpTargetEnv.SelectedIndex >= 0 && cmbExpTargetEnv.SelectedIndex < expTargetEnvs.Count)
                        {
                            AmbienteInfo targetAmb = expTargetEnvs[cmbExpTargetEnv.SelectedIndex];
                            IniciarMonitoramentoDownloadExpedicaoSdf(targetAmb);
                        }
                        AbrirNavegadorPadraoDoSistema(capturedOpt.Url);
                    };

                    optGrid.Children.Add(optCard);
                }

                modalBodyStack.Children.Add(optGrid);
            };

            btnAddOpt.Click += delegate
            {
                if (AbrirModalAdicionarOpcaoCentral(item, dlg))
                {
                    SalvarCardsCentral();
                    RenderizarCardsCentral();
                    renderOptions();
                }
            };

            if (btnRestoreCard != null)
            {
                btnRestoreCard.Click += delegate
                {
                    bool okRest = StyledDialog.AskYesNo(dlg,
                        "Restaurar Card",
                        string.Format("Deseja restaurar \"{0}\" para as opções originais?", item.Title),
                        "As opções customizadas deste card serão substituídas pelo padrão original.");
                    if (!okRest) return;
                    RestaurarCardOriginalCentral(item);
                    renderOptions();
                };
            }

            renderOptions();

            StackPanel footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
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

        private bool AbrirModalAdicionarOpcaoCentral(CentralCardItem card, Window ownerWin = null)
        {
            if (card == null) return false;
            bool added = false;

            Window dlg = new Window();
            dlg.Title = "Nova opção — " + card.Title;
            dlg.Owner = ownerWin ?? this;
            dlg.Width = 480;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border body = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(20) };
            StackPanel stack = new StackPanel();

            stack.Children.Add(new TextBlock
            {
                Text = "Título da opção *",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            TextBox txtTitle = CriarInputModalCentral("");
            stack.Children.Add(txtTitle);

            stack.Children.Add(new TextBlock
            {
                Text = "Link (URL) *",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtUrl = CriarInputModalCentral("");
            stack.Children.Add(txtUrl);

            stack.Children.Add(new TextBlock
            {
                Text = "Descrição / subtítulo (opcional)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtSub = CriarInputModalCentral("");
            stack.Children.Add(txtSub);

            stack.Children.Add(new TextBlock
            {
                Text = "Etiqueta / Badge (opcional — ex: 12.1.2610, WIN x64)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtBadge = CriarInputModalCentral("");
            stack.Children.Add(txtBadge);

            StackPanel btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 32;
            btnCancel.Padding = new Thickness(14, 0, 14, 0);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton("Adicionar opção", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSave.Height = 32;
            btnSave.Padding = new Thickness(14, 0, 14, 0);
            btnSave.Click += delegate
            {
                string t = (txtTitle.Text ?? "").Trim();
                string u = NormalizarUrlCentral(txtUrl.Text);
                if (string.IsNullOrWhiteSpace(t))
                {
                    StyledDialog.Info(dlg, "Campo obrigatório", "Informe o título da opção.");
                    txtTitle.Focus();
                    return;
                }
                if (string.IsNullOrWhiteSpace(u))
                {
                    StyledDialog.Info(dlg, "Campo obrigatório", "Informe o link (URL) da opção.");
                    txtUrl.Focus();
                    return;
                }

                string sub = (txtSub.Text ?? "").Trim();
                string bdg = (txtBadge.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(bdg)) bdg = "LINK";

                if (card.Options == null) card.Options = new List<CentralDownloadOption>();
                card.Options.Add(new CentralDownloadOption(t, sub, bdg, u));
                added = true;
                RegistrarUsoFuncionalidade("criou opção na Central");
                dlg.Close();
            };

            btns.Children.Add(btnCancel);
            btns.Children.Add(btnSave);
            stack.Children.Add(btns);

            body.Child = stack;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body);
            dlg.Loaded += delegate { txtTitle.Focus(); };
            dlg.ShowDialog();
            return added;
        }

        private void AbrirModalCriarOuEditarCardCentral(CentralCardItem existingCard)
        {
            bool isEdit = (existingCard != null);
            string selectedHex = isEdit && !string.IsNullOrWhiteSpace(existingCard.AccentHex)
                ? existingCard.AccentHex
                : _centralAccentPalette[0];

            Window dlg = new Window();
            dlg.Title = isEdit ? ("Editar card — " + existingCard.Title) : "Novo card — Central de Downloads";
            dlg.Owner = this;
            dlg.Width = 500;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border body = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(20) };
            StackPanel stack = new StackPanel();

            stack.Children.Add(new TextBlock
            {
                Text = "Título do card *",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            TextBox txtTitle = CriarInputModalCentral(isEdit ? existingCard.Title : "");
            stack.Children.Add(txtTitle);

            stack.Children.Add(new TextBlock
            {
                Text = "Categoria (ex: Binários, Atualizações, Personalizado)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtCategory = CriarInputModalCentral(isEdit ? existingCard.Category : "Personalizado");
            stack.Children.Add(txtCategory);

            stack.Children.Add(new TextBlock
            {
                Text = "Descrição",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtDesc = CriarInputModalCentral(isEdit ? existingCard.Description : "");
            stack.Children.Add(txtDesc);

            stack.Children.Add(new TextBlock
            {
                Text = "Link direto (opcional — deixe vazio para usar minicards de opções dentro do card)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtDirectUrl = CriarInputModalCentral(isEdit ? existingCard.DirectUrl : "");
            stack.Children.Add(txtDirectUrl);

            stack.Children.Add(new TextBlock
            {
                Text = "Cor de destaque",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 12, 0, 6)
            });

            WrapPanel colorRow = new WrapPanel { Orientation = Orientation.Horizontal };
            List<Border> colorSwatches = new List<Border>();
            Action refreshSwatches = delegate
            {
                for (int i = 0; i < colorSwatches.Count; i++)
                {
                    string h = colorSwatches[i].Tag as string;
                    bool isSel = string.Equals(h, selectedHex, StringComparison.OrdinalIgnoreCase);
                    colorSwatches[i].BorderBrush = isSel ? Brushes.White : Brushes.Transparent;
                    colorSwatches[i].BorderThickness = new Thickness(isSel ? 2.5 : 1);
                }
            };

            for (int i = 0; i < _centralAccentPalette.Length; i++)
            {
                string hex = _centralAccentPalette[i];
                Border sw = new Border
                {
                    Width = 24,
                    Height = 24,
                    CornerRadius = new CornerRadius(12),
                    Background = UiTheme.BrushFromHex(hex),
                    Margin = new Thickness(0, 0, 8, 4),
                    Cursor = Cursors.Hand,
                    Tag = hex,
                    ToolTip = hex
                };
                sw.MouseLeftButtonUp += delegate
                {
                    selectedHex = hex;
                    refreshSwatches();
                };
                colorSwatches.Add(sw);
                colorRow.Children.Add(sw);
            }
            refreshSwatches();
            stack.Children.Add(colorRow);

            StackPanel btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 32;
            btnCancel.Padding = new Thickness(14, 0, 14, 0);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Button btnSave = UiTheme.CreateActionButton(isEdit ? "Salvar alterações" : "Criar card", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSave.Height = 32;
            btnSave.Padding = new Thickness(16, 0, 16, 0);
            btnSave.Click += delegate
            {
                string title = (txtTitle.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(title))
                {
                    StyledDialog.Info(dlg, "Campo obrigatório", "Informe o título do card.");
                    txtTitle.Focus();
                    return;
                }

                string cat = (txtCategory.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(cat)) cat = "Personalizado";
                string desc = (txtDesc.Text ?? "").Trim();
                string directUrl = NormalizarUrlCentral(txtDirectUrl.Text);

                if (isEdit)
                {
                    existingCard.Title = title;
                    existingCard.Category = cat;
                    existingCard.Description = desc;
                    existingCard.DirectUrl = directUrl;
                    existingCard.AccentHex = selectedHex;
                    ReanexarFabricasCentral(existingCard);
                    SalvarCardsCentral();
                    RenderizarCardsCentral();
                    RegistrarUsoFuncionalidade("editou card na Central");
                    dlg.Close();
                }
                else
                {
                    CentralCardItem newCard = new CentralCardItem();
                    newCard.Id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    newCard.IsBuiltIn = false;
                    newCard.IconKey = "custom";
                    newCard.Title = title;
                    newCard.Category = cat;
                    newCard.Description = desc;
                    newCard.DirectUrl = directUrl;
                    newCard.AccentHex = selectedHex;
                    newCard.Options = new List<CentralDownloadOption>();
                    ReanexarFabricasCentral(newCard);

                    List<CentralCardItem> list = ObterCardsCentral();
                    list.Add(newCard);
                    SalvarCardsCentral();
                    RenderizarCardsCentral();
                    RegistrarUsoFuncionalidade("criou card na Central");
                    dlg.Close();

                    // Se nao tiver link direto, abre automaticamente o modal de minicards para ja adicionar opcoes
                    if (string.IsNullOrWhiteSpace(directUrl))
                    {
                        AbrirModalSelecaoDownloadCentral(newCard);
                    }
                }
            };

            btns.Children.Add(btnCancel);
            btns.Children.Add(btnSave);
            stack.Children.Add(btns);

            body.Child = stack;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body);
            dlg.Loaded += delegate { txtTitle.Focus(); };
            dlg.ShowDialog();
        }

        private static TextBox CriarInputModalCentral(string initialValue)
        {
            TextBox tb = new TextBox();
            tb.Text = initialValue ?? "";
            tb.Background = UiTheme.BgInput;
            tb.Foreground = UiTheme.TextPrimary;
            tb.BorderBrush = UiTheme.BorderSubtle;
            tb.BorderThickness = new Thickness(1);
            tb.CaretBrush = UiTheme.AccentLightBlue;
            tb.FontSize = 12.5;
            tb.Padding = new Thickness(10, 7, 10, 7);
            return tb;
        }

        private static UIElement CreateCentralCustomLinkIcon(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M10,13 A5,5 0 0 0 17.54,13.54 L20.54,10.54 A5,5 0 0 0 13.46,3.46 L11.75,5.17 M14,11 A5,5 0 0 0 6.46,10.46 L3.46,13.46 A5,5 0 0 0 10.54,20.54 L12.25,18.83"),
                Stroke = strokeBrush,
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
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

        private int _expDownloadWatchToken = 0;

        private void IniciarMonitoramentoDownloadExpedicaoSdf(AmbienteInfo targetAmb)
        {
            if (targetAmb == null) return;
            string systemLoadDir = LocalizarPastaSystemLoad(targetAmb);
            if (string.IsNullOrWhiteSpace(systemLoadDir)) return;

            int myToken = System.Threading.Interlocked.Increment(ref _expDownloadWatchToken);
            string downloadsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
            if (!Directory.Exists(downloadsDir)) return;

            DateTime startUtc = DateTime.UtcNow.AddSeconds(-5);
            HashSet<string> existingZips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string f in Directory.GetFiles(downloadsDir, "*.zip", SearchOption.TopDirectoryOnly))
                    existingZips.Add(f);
            }
            catch { }

            NotificarWindows("Monitorando Download da Expedição",
                string.Format("Aguardando .ZIP com SDF/bra finalizar em Downloads para enviar direto para systemload de {0}.", targetAmb.NomeIni));

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                DateTime deadlineUtc = DateTime.UtcNow.AddMinutes(25);
                while (DateTime.UtcNow < deadlineUtc && _expDownloadWatchToken == myToken)
                {
                    System.Threading.Thread.Sleep(2500);
                    if (_expDownloadWatchToken != myToken) return;

                    try
                    {
                        string[] zips = Directory.GetFiles(downloadsDir, "*.zip", SearchOption.TopDirectoryOnly);
                        foreach (string zipPath in zips)
                        {
                            FileInfo fi = new FileInfo(zipPath);
                            bool isNew = !existingZips.Contains(zipPath) || fi.LastWriteTimeUtc >= startUtc;
                            if (!isNew || fi.Length < 1024) continue;

                            // Ignora se ainda existir arquivo temporario de download correspondente
                            if (File.Exists(zipPath + ".crdownload") || File.Exists(zipPath + ".part") || File.Exists(zipPath + ".tmp"))
                                continue;

                            // Verifica se o tamanho estabilizou e o arquivo pode ser aberto para leitura
                            long len1 = fi.Length;
                            System.Threading.Thread.Sleep(1200);
                            fi.Refresh();
                            if (!fi.Exists || fi.Length != len1) continue;

                            // Testa se contem SDF ou bra dentro do ZIP
                            bool hasSdfOrBra = false;
                            try
                            {
                                using (System.IO.Compression.ZipArchive arch = System.IO.Compression.ZipFile.OpenRead(zipPath))
                                {
                                    foreach (var entry in arch.Entries)
                                    {
                                        if (string.IsNullOrEmpty(entry.Name)) continue;
                                        string full = entry.FullName.Replace('\\', '/').ToLowerInvariant();
                                        string nm = entry.Name.ToLowerInvariant();
                                        if (full.StartsWith("bra/") || full.Contains("/bra/") ||
                                            nm.EndsWith(".sdf") || nm.StartsWith("sdf") ||
                                            full.StartsWith("sdf/") || full.Contains("/sdf/"))
                                        {
                                            hasSdfOrBra = true;
                                            break;
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                continue; // ainda gravando ou nao e zip valido
                            }

                            if (!hasSdfOrBra)
                            {
                                existingZips.Add(zipPath);
                                continue;
                            }

                            int copiedCount;
                            long totalBytes;
                            string originDesc;
                            string errMsg;
                            bool ok = ExtrairOuCopiarSdfParaSystemLoad(zipPath, systemLoadDir, true, out copiedCount, out totalBytes, out originDesc, out errMsg);

                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                if (ok && copiedCount > 0)
                                {
                                    double mb = totalBytes / (1024.0 * 1024.0);
                                    RegistrarUsoFuncionalidade("acoplou Expedição SDF direto na systemload");
                                    RegistrarEventoHistoricoMonitoramento("Pastas", targetAmb.NomeIni,
                                        string.Format("Download da Expedição ({0}) detectado e acoplado direto em systemload ({1} arquivo(s), {2:0.0} MB).",
                                            Path.GetFileName(zipPath), copiedCount, mb));
                                    NotificarWindows("Expedição SDF Acoplada!",
                                        string.Format("{0}: {1} arquivo(s) extraído(s) de {2} direto para systemload.", targetAmb.NomeIni, copiedCount, Path.GetFileName(zipPath)));
                                    StyledDialog.Info(this,
                                        "Expedição Acoplada em systemload",
                                        string.Format("Download '{0}' finalizado e acoplado em {1}!", Path.GetFileName(zipPath), targetAmb.NomeIni),
                                        string.Format("• Arquivos extraídos: {0} ({1:0.0} MB)\n• Destino: {2}", copiedCount, mb, systemLoadDir));
                                }
                            }));
                            return;
                        }
                    }
                    catch { }
                }
            });
        }
    }
}
