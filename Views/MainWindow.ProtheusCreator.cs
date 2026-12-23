using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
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
        private const string ProtheusBundlesBaseUrl = "https://arte.engpro.totvs.com.br/engenharia/bundles/protheus/";

        private class ProtheusBundleItem
        {
            public string FileName { get; set; }
            public string Version { get; set; }
            public string OsCode { get; set; } // "win" ou "lnx"
            public string SizeLabel { get; set; }
            public string ModifiedLabel { get; set; }
            public string DownloadUrl { get; set; }

            public string DisplayTitle
            {
                get
                {
                    string osName = string.Equals(OsCode, "lnx", StringComparison.OrdinalIgnoreCase) ? "Linux" : "Windows";
                    return string.Format("Protheus {0}  •  {1} ({2})", Version, osName, SizeLabel);
                }
            }
        }

        private class ProtheusCreatorState
        {
            public ProtheusBundleItem SelectedBundle;
            public string LocalArchivePath;
            public bool UseLocalArchive;
            public bool ForceRedownload;

            public string RootBasePath;
            public string EnvName;
            public string DestEnvDir { get { return Path.Combine(RootBasePath ?? "", EnvName ?? ""); } }

            public AmbienteInfo ModelEnv; // null = template limpo
            public string TcpPort;
            public string WebAppPort;
            public string RestPort;
            public string DbAlias;
            public string DbPort;
            public string SpecialKey;

            public bool CleanBundleRootFiles = true;
            public bool CleanMenuNonXnu = true;
            public bool CreateShortcuts = true;
            public bool CreateDesktopShortcut = true;
            public bool ShortcutRunAsAdmin = false;

            public string IniPreviewContent;

            public bool CreateSqlDatabase = true;
            public string SqlServer;
            public bool SqlUseSqlAuth = true;
            public string SqlUser = "sa";
            public string SqlPassword = "";
            public string SqlDbName;
            public string SqlCollation = "Latin1_General_BIN";
            public bool SqlTrustCert = true;

            public bool CreateOdbcDsn = true;
            public string OdbcDriver;
            public string OdbcDsnName;
            public bool OdbcSystemDsn = true;

            public bool RegisterDbAccessIni = true;
        }

        private static List<ProtheusBundleItem> ObterCatalogoPadraoBundlesProtheus()
        {
            return new List<ProtheusBundleItem>
            {
                CriarBundleItem("protheus_bundle_x64-12.1.2610-win-top-bra.zip", "12.1.2610", "win", "886 MiB", "23/12/2026, 06:01:41"),
                CriarBundleItem("protheus_bundle_x64-12.1.2510-win-top-bra.zip", "12.1.2510", "win", "943 MiB", "23/12/2026, 06:01:53"),
                CriarBundleItem("protheus_bundle_x64-12.1.2410-win-top-bra.zip", "12.1.2410", "win", "1015 MiB", "23/12/2026, 06:02:07"),
                CriarBundleItem("protheus_bundle_x64-12.1.2310-win-top-bra.zip", "12.1.2310", "win", "1.3 GiB", "23/12/2026, 06:02:48"),
                CriarBundleItem("protheus_bundle_x64-12.1.2210-win-top-bra.zip", "12.1.2210", "win", "1.0 GiB", "29/10/2026, 06:03:11"),
                CriarBundleItem("protheus_bundle_x64-12.1.33-win-top-bra.zip", "12.1.33", "win", "—", "Oficial"),
                CriarBundleItem("protheus_bundle_x64-12.1.27-win-top-bra.zip", "12.1.27", "win", "637 MiB", "19/09/2024, 05:04:33"),
                CriarBundleItem("protheus_bundle_x64-12.1.27-lnx-top-bra.tar.gz", "12.1.27", "lnx", "426 MiB", "19/09/2024, 05:04:07"),
                CriarBundleItem("protheus_bundle_x64-12.1.25-win-top-bra.zip", "12.1.25", "win", "676 MiB", "31/01/2024, 05:06:51"),
                CriarBundleItem("protheus_bundle_x64-12.1.25-lnx-top-bra.tar.gz", "12.1.25", "lnx", "847 MiB", "31/01/2024, 05:08:08"),
                CriarBundleItem("protheus_bundle_x64-12.1.23-win-top-bra.zip", "12.1.23", "win", "590 MiB", "18/01/2024, 05:05:36")
            };
        }

        private static ProtheusBundleItem CriarBundleItem(string fileName, string version, string osCode, string sizeLabel, string modifiedLabel)
        {
            return new ProtheusBundleItem
            {
                FileName = fileName,
                Version = version,
                OsCode = osCode,
                SizeLabel = sizeLabel,
                ModifiedLabel = modifiedLabel,
                DownloadUrl = ProtheusBundlesBaseUrl + fileName
            };
        }

        private static List<ProtheusBundleItem> BuscarCatalogoOnlineBundlesProtheus()
        {
            ConfigurarProtocoloTls();
            List<ProtheusBundleItem> found = new List<ProtheusBundleItem>();
            using (WebClient wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TOTVSHub");
                string html = wc.DownloadString(ProtheusBundlesBaseUrl);

                MatchCollection matches = Regex.Matches(
                    html,
                    @"href=""([^""]*protheus_bundle_[^""]+\.(?:zip|tar\.gz))""",
                    RegexOptions.IgnoreCase);

                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in matches)
                {
                    string href = m.Groups[1].Value.Trim();
                    string fileName = Path.GetFileName(href.TrimEnd('/'));
                    if (string.IsNullOrEmpty(fileName) || !seen.Add(fileName))
                        continue;

                    string version = "Desconhecida";
                    string osCode = fileName.IndexOf("-lnx-", StringComparison.OrdinalIgnoreCase) >= 0 ? "lnx" : "win";
                    Match vm = Regex.Match(fileName, @"protheus_bundle_[^-]+-([0-9\.]+)-(win|lnx)", RegexOptions.IgnoreCase);
                    if (vm.Success)
                    {
                        version = vm.Groups[1].Value;
                        osCode = vm.Groups[2].Value.ToLowerInvariant();
                    }

                    string sizeLbl = "Arte";
                    string modLbl = "Online";
                    int pos = m.Index + m.Length;
                    int snippetLen = Math.Min(300, Math.Max(0, html.Length - pos));
                    if (snippetLen > 0)
                    {
                        string snippet = html.Substring(pos, snippetLen);
                        Match szM = Regex.Match(snippet, @"(\d+(?:[\.,]\d+)?\s*(?:GiB|MiB|GB|MB))", RegexOptions.IgnoreCase);
                        if (szM.Success) sizeLbl = szM.Groups[1].Value;
                        Match dtM = Regex.Match(snippet, @"(\d{2}/\d{2}/\d{4}[,\s]+\d{2}:\d{2}(?::\d{2})?)");
                        if (dtM.Success) modLbl = dtM.Groups[1].Value;
                    }

                    found.Add(CriarBundleItem(fileName, version, osCode, sizeLbl, modLbl));
                }
            }

            return found
                .OrderByDescending(b => b.Version, StringComparer.OrdinalIgnoreCase)
                .ThenBy(b => b.OsCode, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private string ObterPastaCacheBundles()
        {
            string dir = Path.Combine(_appDataDir, "bundles_cache");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        private int SugerirProximaPortaLivre(int startPort, HashSet<int> extraReserved)
        {
            HashSet<int> used = new HashSet<int>();
            if (extraReserved != null)
            {
                foreach (int r in extraReserved) used.Add(r);
            }

            if (_ambientes != null)
            {
                foreach (AmbienteInfo amb in _ambientes)
                {
                    int p;
                    if (int.TryParse(amb.TcpPort, out p) && p > 0) used.Add(p);
                    if (int.TryParse(amb.WebAppPort, out p) && p > 0) used.Add(p);
                    if (int.TryParse(amb.RestPort, out p) && p > 0) used.Add(p);
                    if (int.TryParse(amb.WebServicesPort, out p) && p > 0) used.Add(p);
                }
            }

            int candidate = startPort;
            while (used.Contains(candidate) && candidate < 65000)
                candidate++;
            return candidate;
        }

        private static List<string> ListarDriversOdbcSqlServer64()
        {
            List<string> drivers = new List<string>();
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ODBC\ODBCINST.INI\ODBC Drivers", false))
                {
                    if (key != null)
                    {
                        foreach (string name in key.GetValueNames())
                        {
                            if (name.IndexOf("SQL Server", StringComparison.OrdinalIgnoreCase) >= 0)
                                drivers.Add(name);
                        }
                    }
                }
            }
            catch { }

            List<string> preferredOrder = new List<string>
            {
                "SQL Server Native Client 11.0",
                "ODBC Driver 18 for SQL Server",
                "ODBC Driver 17 for SQL Server",
                "ODBC Driver 13 for SQL Server",
                "SQL Server Native Client 10.0",
                "SQL Server"
            };

            drivers = drivers
                .OrderBy(d =>
                {
                    int idx = preferredOrder.FindIndex(p => string.Equals(p, d, StringComparison.OrdinalIgnoreCase));
                    return idx >= 0 ? idx : 999;
                })
                .ThenBy(d => d, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (drivers.Count == 0)
            {
                drivers.Add("SQL Server Native Client 11.0");
                drivers.Add("ODBC Driver 17 for SQL Server");
                drivers.Add("SQL Server");
            }

            return drivers;
        }

        private string GerarPreviewAppServerIni(ProtheusCreatorState st)
        {
            string envName = string.IsNullOrWhiteSpace(st.EnvName) ? "PROTHEUS_NEW" : st.EnvName.Trim();
            string destDir = NormalizePath(st.DestEnvDir);
            string apoPath = Path.Combine(destDir, "protheus", "apo");
            string rootDataPath = Path.Combine(destDir, "protheus", "protheus_data");
            string appServerDir = Path.Combine(destDir, "tec", "appserver");
            string logsDir = Path.Combine(appServerDir, "logs");
            string consoleLogPath = Path.Combine(logsDir, "console.log");

            string tcpPort = string.IsNullOrWhiteSpace(st.TcpPort) ? "1234" : st.TcpPort.Trim();
            string webAppPort = (st.WebAppPort ?? "").Trim();
            string restPort = (st.RestPort ?? "").Trim();
            string dbAlias = string.IsNullOrWhiteSpace(st.DbAlias) ? envName : st.DbAlias.Trim();
            string dbPort = string.IsNullOrWhiteSpace(st.DbPort) ? "7890" : st.DbPort.Trim();
            string specialKey = string.IsNullOrWhiteSpace(st.SpecialKey) ? envName : st.SpecialKey.Trim();

            if (st.ModelEnv != null && !string.IsNullOrEmpty(st.ModelEnv.IniPath) && File.Exists(st.ModelEnv.IniPath))
            {
                try
                {
                    string rawText = File.ReadAllText(st.ModelEnv.IniPath, Encoding.Default);
                    string oldBaseDir = ObterCaminhoSubpastaBase(st.ModelEnv);
                    string oldEnvName = st.ModelEnv.NomeIni ?? "";

                    if (!string.IsNullOrEmpty(oldBaseDir))
                    {
                        rawText = Regex.Replace(
                            rawText,
                            Regex.Escape(NormalizePath(oldBaseDir)),
                            destDir.Replace("$", "$$"),
                            RegexOptions.IgnoreCase);
                    }

                    string[] lines = rawText.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
                    StringBuilder sb = new StringBuilder();
                    string currentSection = "";
                    bool renamedFirstSection = false;
                    bool hasTcpSection = false;
                    bool hasWebAppSection = false;

                    for (int i = 0; i < lines.Length; i++)
                    {
                        string raw = lines[i];
                        string trimmed = raw.Trim();

                        if (trimmed.StartsWith("[") && trimmed.Contains("]") && !trimmed.StartsWith(";"))
                        {
                            int endBr = trimmed.IndexOf(']');
                            string secName = trimmed.Substring(1, endBr - 1).Trim();
                            if (!renamedFirstSection && !string.IsNullOrEmpty(secName))
                            {
                                renamedFirstSection = true;
                                currentSection = envName;
                                sb.AppendLine("[" + envName + "]");
                                continue;
                            }
                            currentSection = secName;
                            if (string.Equals(secName, "TCP", StringComparison.OrdinalIgnoreCase)) hasTcpSection = true;
                            if (string.Equals(secName, "WEBAPP", StringComparison.OrdinalIgnoreCase)) hasWebAppSection = true;
                            sb.AppendLine(raw);
                            continue;
                        }

                        if (trimmed.StartsWith(";") || !trimmed.Contains("="))
                        {
                            sb.AppendLine(raw);
                            continue;
                        }

                        int eq = raw.IndexOf('=');
                        string key = raw.Substring(0, eq).Trim();
                        string val = raw.Substring(eq + 1).Trim();

                        if (string.Equals(currentSection, envName, StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "SourcePath", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + apoPath;
                            else if (string.Equals(key, "RootPath", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + rootDataPath;
                            else if (string.Equals(key, "RPOCustom", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + Path.Combine(apoPath, "custom.rpo");
                            else if (string.Equals(key, "DBAlias", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + dbAlias;
                            else if (string.Equals(key, "DBPort", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + dbPort;
                            else if (string.Equals(key, "SpecialKey", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + specialKey;
                        }
                        else if (string.Equals(currentSection, "TCP", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + tcpPort;
                        }
                        else if (string.Equals(currentSection, "WEBAPP", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(webAppPort))
                                raw = key + "=" + webAppPort;
                        }
                        else if (string.Equals(currentSection, "HTTPREST", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(currentSection, "REST", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(restPort))
                                raw = key + "=" + restPort;
                        }
                        else if (string.Equals(currentSection, "TopConnect", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(currentSection, "DBAccess", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "Alias", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(key, "DBAlias", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + dbAlias;
                            else if (string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(key, "DBPort", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + dbPort;
                        }
                        else if (string.Equals(currentSection, "GENERAL", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "InstallPath", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + appServerDir;
                            else if (string.Equals(key, "ConsoleFile", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + consoleLogPath;
                            else if (string.Equals(key, "App_Environment", StringComparison.OrdinalIgnoreCase))
                                raw = key + "=" + envName;
                        }
                        else if (string.Equals(currentSection, "ONSTART", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(currentSection, "HTTPJOB", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(currentSection, "HTTPURI", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(key, "Environment", StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrEmpty(oldEnvName) &&
                                string.Equals(val, oldEnvName, StringComparison.OrdinalIgnoreCase))
                            {
                                raw = key + "=" + envName;
                            }
                        }

                        sb.AppendLine(raw);
                    }

                    if (!hasTcpSection)
                    {
                        sb.AppendLine();
                        sb.AppendLine("[TCP]");
                        sb.AppendLine("TYPE=TCPIP");
                        sb.AppendLine("Port=" + tcpPort);
                    }
                    if (!hasWebAppSection && !string.IsNullOrEmpty(webAppPort))
                    {
                        sb.AppendLine();
                        sb.AppendLine("[WEBAPP]");
                        sb.AppendLine("Port=" + webAppPort);
                    }

                    return sb.ToString().TrimEnd() + "\r\n";
                }
                catch { }
            }

            // Template padrao limpo
            StringBuilder tpl = new StringBuilder();
            tpl.AppendLine("[" + envName + "]");
            tpl.AppendLine("SourcePath=" + apoPath);
            tpl.AppendLine("RootPath=" + rootDataPath);
            tpl.AppendLine("StartPath=\\system\\");
            tpl.AppendLine("x2_path=");
            tpl.AppendLine("RpoDb=TOP");
            tpl.AppendLine("RpoLanguage=portuguese");
            tpl.AppendLine("RpoVersion=120");
            tpl.AppendLine("LocalFiles=CTREE");
            tpl.AppendLine("Trace=0");
            tpl.AppendLine("LocalDBExtension=.dtc");
            tpl.AppendLine("PictFormat=DEFAULT");
            tpl.AppendLine("DateFormat=DEFAULT");
            tpl.AppendLine("RegionalLanguage=BRA");
            tpl.AppendLine("RPOCustom=" + Path.Combine(apoPath, "custom.rpo"));
            tpl.AppendLine("DBDatabase=MSSQL");
            tpl.AppendLine("DBServer=localhost");
            tpl.AppendLine("DBPort=" + dbPort);
            tpl.AppendLine("DBAlias=" + dbAlias);
            tpl.AppendLine("SpecialKey=" + specialKey);
            tpl.AppendLine("HelpServer=localhost:8080");
            tpl.AppendLine();
            tpl.AppendLine("[DBAccess]");
            tpl.AppendLine("DataBase=MSSQL");
            tpl.AppendLine("Server=localhost");
            tpl.AppendLine("Alias=" + dbAlias);
            tpl.AppendLine("Port=" + dbPort);
            tpl.AppendLine("ProtheusOnly=0");
            tpl.AppendLine();
            tpl.AppendLine("[Drivers]");
            tpl.AppendLine("Active=TCP");
            tpl.AppendLine("MultiProtocolPort=1");
            tpl.AppendLine("MultiProtocolPortSecure=0");
            tpl.AppendLine();
            tpl.AppendLine("[TCP]");
            tpl.AppendLine("TYPE=TCPIP");
            tpl.AppendLine("Port=" + tcpPort);
            tpl.AppendLine();
            if (!string.IsNullOrEmpty(webAppPort))
            {
                tpl.AppendLine("[WEBAPP]");
                tpl.AppendLine("Port=" + webAppPort);
                tpl.AppendLine();
            }
            if (!string.IsNullOrEmpty(restPort))
            {
                tpl.AppendLine("[HTTPREST]");
                tpl.AppendLine("Port=" + restPort);
                tpl.AppendLine("URIs=HTTPURI");
                tpl.AppendLine("Security=0");
                tpl.AppendLine();
                tpl.AppendLine("[HTTPURI]");
                tpl.AppendLine("URL=/rest");
                tpl.AppendLine("PrepareIn=All");
                tpl.AppendLine("Instances=1,1");
                tpl.AppendLine("CORSEnable=1");
                tpl.AppendLine("AllowOrigin=*");
                tpl.AppendLine();
            }
            tpl.AppendLine("[GENERAL]");
            tpl.AppendLine("InstallPath=" + appServerDir);
            tpl.AppendLine("ConsoleLog=1");
            tpl.AppendLine("ConsoleFile=" + consoleLogPath);
            tpl.AppendLine("ConsoleMaxSize=10485760");
            tpl.AppendLine("MaxStringSize=50");
            tpl.AppendLine("App_Environment=" + envName);
            tpl.AppendLine();
            tpl.AppendLine("[LICENSESERVER]");
            tpl.AppendLine("Enable=1");
            tpl.AppendLine("Port=5555");
            tpl.AppendLine("Server=localhost");
            tpl.AppendLine("ShowStatus=1");
            return tpl.ToString();
        }

        private static void CriarAtalhoWindowsCom(string lnkPath, string targetExe, string arguments, string workingDir, string description, bool runAsAdmin)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                throw new InvalidOperationException("WScript.Shell indisponível neste Windows.");

            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
            scType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
            scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { workingDir ?? "" });
            scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
            scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
            scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);

            if (runAsAdmin && File.Exists(lnkPath))
            {
                // Marca flag SLDF_RUNAS_USER (bit 0x20 no byte 0x15 do header .lnk)
                byte[] bytes = File.ReadAllBytes(lnkPath);
                if (bytes.Length > 21)
                {
                    bytes[21] = (byte)(bytes[21] | 0x20);
                    File.WriteAllBytes(lnkPath, bytes);
                }
            }
        }

        private static bool CriarDsnOdbc64(string dsnName, string driverName, string server, string database, string description, bool systemDsn, out string detailMsg)
        {
            detailMsg = "";
            string driverDll = "";
            try
            {
                using (RegistryKey drvKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ODBC\ODBCINST.INI\" + driverName, false))
                {
                    if (drvKey != null)
                    {
                        object dObj = drvKey.GetValue("Driver");
                        if (dObj != null) driverDll = dObj.ToString();
                    }
                }
            }
            catch { }

            RegistryKey rootHive = systemDsn ? Registry.LocalMachine : Registry.CurrentUser;
            string scopeLabel = systemDsn ? "Sistema (HKLM 64-bit)" : "Usuário (HKCU 64-bit)";

            try
            {
                using (RegistryKey sourcesKey = rootHive.CreateSubKey(@"SOFTWARE\ODBC\ODBC.INI\ODBC Data Sources"))
                {
                    if (sourcesKey == null)
                    {
                        detailMsg = "Sem permissão para abrir ODBC Data Sources em " + scopeLabel + ".";
                        return false;
                    }
                    sourcesKey.SetValue(dsnName, driverName, RegistryValueKind.String);
                }

                using (RegistryKey dsnKey = rootHive.CreateSubKey(@"SOFTWARE\ODBC\ODBC.INI\" + dsnName))
                {
                    if (dsnKey == null)
                    {
                        detailMsg = "Sem permissão para criar a chave do DSN em " + scopeLabel + ".";
                        return false;
                    }
                    if (!string.IsNullOrEmpty(driverDll))
                        dsnKey.SetValue("Driver", driverDll, RegistryValueKind.String);
                    dsnKey.SetValue("Description", string.IsNullOrEmpty(description) ? dsnName : description, RegistryValueKind.String);
                    dsnKey.SetValue("Server", string.IsNullOrEmpty(server) ? Environment.MachineName : server, RegistryValueKind.String);
                    dsnKey.SetValue("Database", string.IsNullOrEmpty(database) ? dsnName : database, RegistryValueKind.String);
                    dsnKey.SetValue("Trusted_Connection", "No", RegistryValueKind.String);
                    dsnKey.SetValue("TrustServerCertificate", "Yes", RegistryValueKind.String);
                }

                detailMsg = string.Format("DSN '{0}' criado em {1} usando driver '{2}'.", dsnName, scopeLabel, driverName);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                detailMsg = "Acesso negado ao gravar DSN de Sistema (requer Administrador).";
                return false;
            }
            catch (Exception ex)
            {
                detailMsg = ex.Message;
                return false;
            }
        }

        private bool RegistrarAmbienteNoDbAccessIni(string aliasName, string sqlServer, string dbName, string sqlUser, out string detailMsg)
        {
            detailMsg = "";
            if (_dbAccessConfig == null || string.IsNullOrEmpty(_dbAccessConfig.IniPath) || !File.Exists(_dbAccessConfig.IniPath))
            {
                detailMsg = "dbaccess.ini não localizado (configure a pasta do DBAccess na aba DBAccess).";
                return false;
            }

            try
            {
                List<IniSection> sections = ParseIniFile(_dbAccessConfig.IniPath);
                IniSection mssqlSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, "MSSQL", StringComparison.OrdinalIgnoreCase));
                if (mssqlSec == null)
                {
                    mssqlSec = new IniSection { Name = "MSSQL" };
                    sections.Add(mssqlSec);
                }

                IniEntry envsEntry = mssqlSec.Entries.FirstOrDefault(e => !e.IsPureComment && string.Equals(e.Key, "environments", StringComparison.OrdinalIgnoreCase));
                if (envsEntry == null)
                {
                    envsEntry = new IniEntry { Key = "environments", Value = aliasName };
                    mssqlSec.Entries.Add(envsEntry);
                }
                else
                {
                    List<string> envList = (envsEntry.Value ?? "")
                        .Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => x.Trim())
                        .Where(x => !string.IsNullOrEmpty(x))
                        .ToList();
                    if (!envList.Any(x => string.Equals(x, aliasName, StringComparison.OrdinalIgnoreCase)))
                    {
                        envList.Add(aliasName);
                        envsEntry.Value = string.Join(",", envList.ToArray());
                        envsEntry.IsCommented = false;
                    }
                }

                string targetSecName = "MSSQL/" + aliasName;
                IniSection envSec = sections.FirstOrDefault(s => string.Equals(s.Name, targetSecName, StringComparison.OrdinalIgnoreCase));
                if (envSec == null)
                {
                    envSec = new IniSection { Name = targetSecName };
                    sections.Add(envSec);
                }
                envSec.IsCommented = false;

                AtualizarOuAdicionarChave(envSec, "user", string.IsNullOrWhiteSpace(sqlUser) ? "sa" : sqlUser.Trim());
                AtualizarOuAdicionarChave(envSec, "Disable", "0");
                AtualizarOuAdicionarChave(envSec, "Server", string.IsNullOrWhiteSpace(sqlServer) ? Environment.MachineName : sqlServer.Trim());
                AtualizarOuAdicionarChave(envSec, "Database", string.IsNullOrWhiteSpace(dbName) ? aliasName : dbName.Trim());
                AtualizarOuAdicionarChave(envSec, "Alias", aliasName);

                SalvarArquivoIni(_dbAccessConfig.IniPath, sections);
                ParseDbAccessIni();
                detailMsg = string.Format("Seção [{0}] gravada em {1}. Abra o DBMonitor para salvar a senha criptografada e validar a conexão.", targetSecName, _dbAccessConfig.IniPath);
                return true;
            }
            catch (Exception ex)
            {
                detailMsg = "Erro ao atualizar dbaccess.ini: " + ex.Message;
                return false;
            }
        }

        private void AbrirDbMonitorExterno()
        {
            try
            {
                string dir = (_dbAccessConfig != null && !string.IsNullOrEmpty(_dbAccessConfig.FolderPath))
                    ? _dbAccessConfig.FolderPath
                    : @"C:\totvs\dbaccess";
                string exe = Path.Combine(dir, "dbmonitor.exe");
                if (!File.Exists(exe)) exe = Path.Combine(dir, "dbmonitor64.exe");
                if (File.Exists(exe))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(exe);
                    psi.WorkingDirectory = dir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                else
                {
                    StyledDialog.Info(this, "DBMonitor", "dbmonitor.exe não encontrado em: " + dir, "Configure a pasta do DBAccess na aba DBAccess ou abra-o manualmente.");
                }
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "DBMonitor", "Não foi possível abrir o DBMonitor: " + ex.Message);
            }
        }

        private void AbrirOdbc64Externo()
        {
            try
            {
                string odbcExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "odbcad32.exe");
                ProcessStartInfo psi = new ProcessStartInfo(File.Exists(odbcExe) ? odbcExe : "odbcad32.exe");
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "ODBC 64 bits", "Não foi possível abrir o Administrador ODBC 64 bits: " + ex.Message);
            }
        }

        private static void ExtrairBundleParaPastaDestino(string archivePath, string destEnvDir, Action<string> logCallback)
        {
            if (!Directory.Exists(destEnvDir))
                Directory.CreateDirectory(destEnvDir);

            string tempExtractDir = Path.Combine(Path.GetDirectoryName(destEnvDir), "_totvshub_extract_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempExtractDir);

            try
            {
                if (archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    logCallback("Extraindo arquivo ZIP via System.IO.Compression...");
                    ZipFile.ExtractToDirectory(archivePath, tempExtractDir);
                }
                else if (archivePath.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || archivePath.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
                {
                    logCallback("Extraindo arquivo .tar.gz via tar.exe do Windows...");
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "tar.exe";
                    psi.Arguments = string.Format("-xzf \"{0}\" -C \"{1}\"", archivePath, tempExtractDir);
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        string err = p.StandardError.ReadToEnd();
                        p.WaitForExit();
                        if (p.ExitCode != 0)
                            throw new IOException("Falha ao extrair .tar.gz via tar.exe: " + err);
                    }
                }
                else
                {
                    throw new NotSupportedException("Formato de bundle não suportado: " + Path.GetExtension(archivePath));
                }

                // Localiza o nivel onde residem "protheus" e "tec"
                string sourceRoot = tempExtractDir;
                if (!Directory.Exists(Path.Combine(sourceRoot, "protheus")) && !Directory.Exists(Path.Combine(sourceRoot, "tec")))
                {
                    string[] topDirs = Directory.GetDirectories(tempExtractDir);
                    if (topDirs.Length == 1 &&
                        (Directory.Exists(Path.Combine(topDirs[0], "protheus")) || Directory.Exists(Path.Combine(topDirs[0], "tec"))))
                    {
                        sourceRoot = topDirs[0];
                    }
                }

                logCallback("Organizando pastas do bundle em: " + destEnvDir);
                foreach (string sub in Directory.GetDirectories(sourceRoot))
                {
                    string name = Path.GetFileName(sub);
                    string targetSub = Path.Combine(destEnvDir, name);
                    if (Directory.Exists(targetSub))
                        CopiarDiretorioRecursivo(sub, targetSub, true);
                    else
                        Directory.Move(sub, targetSub);
                }

                foreach (string file in Directory.GetFiles(sourceRoot))
                {
                    string destFile = Path.Combine(destEnvDir, Path.GetFileName(file));
                    File.Copy(file, destFile, true);
                }
            }
            finally
            {
                try { if (Directory.Exists(tempExtractDir)) Directory.Delete(tempExtractDir, true); } catch { }
            }
        }

        private static int LimparArquivosSoltosEMenuPosBundle(string destEnvDir, bool cleanRootLoose, bool cleanMenus, Action<string> logCallback)
        {
            int removed = 0;

            if (cleanRootLoose)
            {
                string[] looseFiles = new string[] { "init.bat", "contents.txt" };
                foreach (string lf in looseFiles)
                {
                    string p = Path.Combine(destEnvDir, lf);
                    if (File.Exists(p))
                    {
                        try { File.Delete(p); removed++; logCallback("Removido arquivo solto: " + lf); } catch { }
                    }
                }
            }

            if (cleanMenus)
            {
                string dataDir = Path.Combine(destEnvDir, "protheus", "protheus_data");
                if (!Directory.Exists(dataDir))
                    dataDir = Path.Combine(destEnvDir, "protheus_data");

                if (Directory.Exists(dataDir))
                {
                    // Em system: remove apenas .pfs e .pss (preserva sigamat.emp, sx*.dtc e demais arquivos de sistema!)
                    string systemDir = Path.Combine(dataDir, "system");
                    if (Directory.Exists(systemDir))
                    {
                        try
                        {
                            foreach (string f in Directory.GetFiles(systemDir))
                            {
                                string ext = Path.GetExtension(f);
                                if (string.Equals(ext, ".pfs", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(ext, ".pss", StringComparison.OrdinalIgnoreCase))
                                {
                                    try { File.Delete(f); removed++; } catch { }
                                }
                            }
                        }
                        catch { }
                    }

                    // Em menu / fwbackup\menu / system\menu: remove qualquer arquivo que nao seja .xnu
                    string[] menuDirs = new string[]
                    {
                        Path.Combine(dataDir, "fwbackup", "menu"),
                        Path.Combine(dataDir, "menu"),
                        Path.Combine(dataDir, "system", "menu")
                    };
                    foreach (string md in menuDirs)
                    {
                        if (!Directory.Exists(md)) continue;
                        try
                        {
                            foreach (string f in Directory.GetFiles(md))
                            {
                                if (!string.Equals(Path.GetExtension(f), ".xnu", StringComparison.OrdinalIgnoreCase))
                                {
                                    try { File.Delete(f); removed++; } catch { }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }

            return removed;
        }

        // =====================================================================
        // WIZARD COMPLETO: CRIADOR DE AMBIENTES PROTHEUS
        // =====================================================================
        public void AbrirCriadorAmbienteProtheus()
        {
            CarregarSsmsPreferenciasEHistorico();

            List<ProtheusBundleItem> catalog = ObterCatalogoPadraoBundlesProtheus();
            ProtheusCreatorState st = new ProtheusCreatorState();
            st.SelectedBundle = catalog.FirstOrDefault(b => string.Equals(b.OsCode, "win", StringComparison.OrdinalIgnoreCase)) ?? catalog.FirstOrDefault();
            st.RootBasePath = (!string.IsNullOrEmpty(_rootPath) && Directory.Exists(_rootPath)) ? NormalizePath(_rootPath) : @"C:\bases";
            st.EnvName = st.SelectedBundle != null ? st.SelectedBundle.Version : "12.1.2610";

            HashSet<int> reserved = new HashSet<int>();
            int tcpP = SugerirProximaPortaLivre(1234, reserved); reserved.Add(tcpP);
            int webP = SugerirProximaPortaLivre(8080, reserved); reserved.Add(webP);
            int restP = SugerirProximaPortaLivre(8090, reserved); reserved.Add(restP);

            st.TcpPort = tcpP.ToString();
            st.WebAppPort = webP.ToString();
            st.RestPort = restP.ToString();
            st.DbAlias = st.EnvName;
            st.DbPort = (_dbAccessConfig != null && _dbAccessConfig.MonitorPort > 0) ? _dbAccessConfig.MonitorPort.ToString() : "7890";
            st.SpecialKey = st.EnvName;

            if (_ambientes != null && _ambientes.Count > 0)
                st.ModelEnv = _ambientes.FirstOrDefault(a => !string.IsNullOrEmpty(a.IniPath) && File.Exists(a.IniPath));

            st.SqlServer = !string.IsNullOrWhiteSpace(_ssmsServer) ? _ssmsServer : Environment.MachineName;
            st.SqlUseSqlAuth = _ssmsHasSavedConn ? _ssmsUseSqlAuth : true;
            st.SqlUser = !string.IsNullOrWhiteSpace(_ssmsUser) ? _ssmsUser : "sa";
            st.SqlPassword = _ssmsPassword ?? "";
            st.SqlTrustCert = _ssmsTrustServerCert;
            st.SqlDbName = st.EnvName;
            st.OdbcDsnName = st.EnvName;

            List<string> odbcDrivers = ListarDriversOdbcSqlServer64();
            st.OdbcDriver = odbcDrivers.FirstOrDefault();

            Window dlg = new Window();
            dlg.Title = "Criador de Ambientes Protheus — TOTVSHub";
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
            dlg.Owner = this;
            dlg.Width = 1040;
            dlg.Height = 740;
            dlg.MinWidth = 880;
            dlg.MinHeight = 620;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Background = UiTheme.BgWindow;
            dlg.FontFamily = new FontFamily("Segoe UI");

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header + Stepper
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // Top Header + Stepper
            Border header = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(22, 14, 22, 14)
            };

            StackPanel headerStack = new StackPanel();
            DockPanel titleDock = new DockPanel();

            TextBlock mainTitle = new TextBlock
            {
                Text = "Criador de Ambientes Protheus Completo",
                Foreground = UiTheme.TextPrimary,
                FontSize = 17,
                FontWeight = FontWeights.Bold
            };
            TextBlock mainSub = new TextBlock
            {
                Text = "Baixa bundles oficiais do Arte, organiza pastas e appserver.ini, cria banco SQL Server, vincula ODBC/DBAccess e prepara o primeiro acesso.",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 12)
            };
            headerStack.Children.Add(mainTitle);
            headerStack.Children.Add(mainSub);

            string[] stepTitles = new string[]
            {
                "1. Bundle & Ambiente",
                "2. Preview appserver.ini",
                "3. Banco SQL Server",
                "4. ODBC & DBAccess",
                "5. Criar Ambiente",
                "6. Primeiro Acesso"
            };

            Grid stepperGrid = new Grid();
            List<Border> stepPills = new List<Border>();
            List<TextBlock> stepLabels = new List<TextBlock>();
            for (int i = 0; i < stepTitles.Length; i++)
            {
                stepperGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(i == 0 ? 0 : 4, 0, i == stepTitles.Length - 1 ? 0 : 4, 0),
                    BorderThickness = new Thickness(1)
                };
                TextBlock lbl = new TextBlock
                {
                    Text = stepTitles[i],
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                pill.Child = lbl;
                Grid.SetColumn(pill, i);
                stepperGrid.Children.Add(pill);
                stepPills.Add(pill);
                stepLabels.Add(lbl);
            }

            headerStack.Children.Add(stepperGrid);
            header.Child = headerStack;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Body host
            ContentControl bodyHost = new ContentControl { Margin = new Thickness(22, 16, 22, 12) };
            Grid.SetRow(bodyHost, 1);
            root.Children.Add(bodyHost);

            // Footer
            Border footer = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 12, 22, 12)
            };

            DockPanel footerDock = new DockPanel();
            Button btnPrev = UiTheme.CreateActionButton("← Anterior", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnPrev.Height = 34;
            btnPrev.Padding = new Thickness(16, 0, 16, 0);
            DockPanel.SetDock(btnPrev, Dock.Left);

            StackPanel footerRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(footerRight, Dock.Right);

            Button btnCancel = UiTheme.CreateActionButton("Fechar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 34;
            btnCancel.Padding = new Thickness(16, 0, 16, 0);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);

            Button btnNext = UiTheme.CreateActionButton("Próximo →", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnNext.Height = 34;
            btnNext.Padding = new Thickness(20, 0, 20, 0);

            footerRight.Children.Add(btnCancel);
            footerRight.Children.Add(btnNext);

            footerDock.Children.Add(btnPrev);
            footerDock.Children.Add(footerRight);
            footer.Child = footerDock;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            int currentStep = 0;
            bool isRunningCreation = false;
            bool creationFinishedOk = false;
            WebClient activeDownloadClient = null;
            bool cancelRequested = false;

            // Controles compartilhados do Step 2 (Preview INI)
            TextBox txtIniPreview = null;
            bool iniManuallyEdited = false;

            Action updateStepperUi = delegate
            {
                for (int i = 0; i < stepPills.Count; i++)
                {
                    if (i == currentStep)
                    {
                        stepPills[i].Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                        stepPills[i].BorderBrush = UiTheme.AccentLightBlue;
                        stepLabels[i].Foreground = Brushes.White;
                    }
                    else if (i < currentStep)
                    {
                        stepPills[i].Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5");
                        stepPills[i].BorderBrush = UiTheme.AccentGreen;
                        stepLabels[i].Foreground = UiTheme.IsDark ? UiTheme.AccentGreen : UiTheme.BrushFromHex("#065F46");
                    }
                    else
                    {
                        stepPills[i].Background = UiTheme.BgCard;
                        stepPills[i].BorderBrush = UiTheme.BorderSubtle;
                        stepLabels[i].Foreground = UiTheme.TextMuted;
                    }
                }

                btnPrev.Visibility = (currentStep > 0 && currentStep < 5 && !isRunningCreation) ? Visibility.Visible : Visibility.Collapsed;
                if (currentStep < 3)
                {
                    btnNext.Content = "Próximo →";
                    btnNext.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                    btnNext.IsEnabled = true;
                    btnNext.Visibility = Visibility.Visible;
                }
                else if (currentStep == 3)
                {
                    btnNext.Content = "▶ Criar Ambiente Agora";
                    btnNext.Background = UiTheme.BrushFromHex("#059669");
                    btnNext.IsEnabled = true;
                    btnNext.Visibility = Visibility.Visible;
                }
                else if (currentStep == 4)
                {
                    btnNext.Content = creationFinishedOk ? "Primeiro Acesso →" : "Aguardando...";
                    btnNext.Background = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex);
                    btnNext.IsEnabled = creationFinishedOk && !isRunningCreation;
                    btnNext.Visibility = Visibility.Visible;
                }
                else
                {
                    btnNext.Visibility = Visibility.Collapsed;
                }

                btnCancel.Content = isRunningCreation ? "Cancelar Download" : "Fechar";
            };

            Action renderStep = null;

            // =================================================================
            // STEP 1 VIEW: BUNDLE, PASTA, NOME, BASE MODELO E PORTAS
            // =================================================================
            Func<UIElement> buildStep1 = delegate
            {
                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48, GridUnitType.Star) });

                // Esquerda: Seleção de Bundle do Arte / Arquivo Local
                Border leftCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(14)
                };

                Grid lg = new Grid();
                lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                lg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                DockPanel bHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                Button btnRefreshArte = UiTheme.CreateActionButton("🔄 Atualizar do Arte", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnRefreshArte.Height = 26;
                btnRefreshArte.FontSize = 11;
                btnRefreshArte.Padding = new Thickness(10, 0, 10, 0);
                DockPanel.SetDock(btnRefreshArte, Dock.Right);

                TextBlock lblBTitle = new TextBlock
                {
                    Text = "1. Selecione o Bundle (Arte TOTVS)",
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                bHead.Children.Add(btnRefreshArte);
                bHead.Children.Add(lblBTitle);
                Grid.SetRow(bHead, 0);
                lg.Children.Add(bHead);

                // Filtro de SO
                StackPanel osFilterRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                string selectedOsFilter = "win";

                Button btnOsWin = UiTheme.CreateActionButton("Windows (.zip)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnOsWin.Height = 26; btnOsWin.FontSize = 11; btnOsWin.Padding = new Thickness(10, 0, 10, 0); btnOsWin.Margin = new Thickness(0, 0, 6, 0);
                Button btnOsLnx = UiTheme.CreateActionButton("Linux (.tar.gz)", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnOsLnx.Height = 26; btnOsLnx.FontSize = 11; btnOsLnx.Padding = new Thickness(10, 0, 10, 0); btnOsLnx.Margin = new Thickness(0, 0, 6, 0);
                Button btnOsAll = UiTheme.CreateActionButton("Todos", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnOsAll.Height = 26; btnOsAll.FontSize = 11; btnOsAll.Padding = new Thickness(10, 0, 10, 0);

                TextBlock lblArteStatus = new TextBlock
                {
                    Text = "",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0)
                };
                osFilterRow.Children.Add(btnOsWin);
                osFilterRow.Children.Add(btnOsLnx);
                osFilterRow.Children.Add(btnOsAll);
                osFilterRow.Children.Add(lblArteStatus);
                Grid.SetRow(osFilterRow, 1);
                lg.Children.Add(osFilterRow);

                ListBox lbBundles = new ListBox
                {
                    Background = UiTheme.BgInput,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    Foreground = UiTheme.TextPrimary,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                Grid.SetRow(lbBundles, 2);
                lg.Children.Add(lbBundles);

                // Secao de cache / arquivo local
                StackPanel bottomBundleStack = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                CheckBox chkForceRedownload = new CheckBox
                {
                    Content = "Forçar novo download (ignorar cache local do bundle)",
                    IsChecked = st.ForceRedownload,
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                chkForceRedownload.Checked += delegate { st.ForceRedownload = true; };
                chkForceRedownload.Unchecked += delegate { st.ForceRedownload = false; };
                bottomBundleStack.Children.Add(chkForceRedownload);

                Grid localFileRow = new Grid();
                localFileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                localFileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock lblLocalFile = new TextBlock
                {
                    Text = st.UseLocalArchive && !string.IsNullOrEmpty(st.LocalArchivePath)
                        ? ("Arquivo local: " + Path.GetFileName(st.LocalArchivePath))
                        : "Ou use um bundle (.zip / .tar.gz) já baixado no PC...",
                    Foreground = st.UseLocalArchive ? UiTheme.AccentGreen : UiTheme.TextMuted,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Button btnPickLocal = UiTheme.CreateActionButton("📂 Arquivo Local", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnPickLocal.Height = 28;
                btnPickLocal.FontSize = 11;
                btnPickLocal.Padding = new Thickness(10, 0, 10, 0);
                btnPickLocal.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(lblLocalFile, 0);
                Grid.SetColumn(btnPickLocal, 1);
                localFileRow.Children.Add(lblLocalFile);
                localFileRow.Children.Add(btnPickLocal);
                bottomBundleStack.Children.Add(localFileRow);

                Grid.SetRow(bottomBundleStack, 3);
                lg.Children.Add(bottomBundleStack);
                leftCard.Child = lg;
                Grid.SetColumn(leftCard, 0);
                g.Children.Add(leftCard);

                // Direita: Configurações do Novo Ambiente
                Border rightCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(14)
                };

                ScrollViewer rightScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                StackPanel rs = new StackPanel();

                rs.Children.Add(new TextBlock
                {
                    Text = "2. Dados do Novo Ambiente",
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                // Pasta raiz
                rs.Children.Add(new TextBlock { Text = "Pasta raiz dos ambientes (onde a nova pasta será criada):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                Grid rootDirGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                rootDirGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rootDirGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBox txtRootDir = CreateCreatorTextBox(st.RootBasePath);
                txtRootDir.TextChanged += delegate { st.RootBasePath = (txtRootDir.Text ?? "").Trim(); };
                Button btnPickRoot = UiTheme.CreateActionButton("📂", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnPickRoot.Width = 34; btnPickRoot.Height = 30; btnPickRoot.Margin = new Thickness(6, 0, 0, 0);
                btnPickRoot.Click += delegate
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.Description = "Selecione a pasta raiz dos ambientes Protheus";
                        if (Directory.Exists(st.RootBasePath)) fbd.SelectedPath = st.RootBasePath;
                        if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            st.RootBasePath = NormalizePath(fbd.SelectedPath);
                            txtRootDir.Text = st.RootBasePath;
                        }
                    }
                };
                Grid.SetColumn(txtRootDir, 0);
                Grid.SetColumn(btnPickRoot, 1);
                rootDirGrid.Children.Add(txtRootDir);
                rootDirGrid.Children.Add(btnPickRoot);
                rs.Children.Add(rootDirGrid);

                // Nome do ambiente + DBAlias
                Grid nameGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                StackPanel spName = new StackPanel();
                spName.Children.Add(new TextBlock { Text = "Nome do ambiente / pasta (ex: 12.1.2410X):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtEnvName = CreateCreatorTextBox(st.EnvName);
                spName.Children.Add(txtEnvName);
                Grid.SetColumn(spName, 0);
                nameGrid.Children.Add(spName);

                StackPanel spAlias = new StackPanel();
                spAlias.Children.Add(new TextBlock { Text = "DBAlias / Nome Banco SQL / DSN:", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtDbAlias = CreateCreatorTextBox(st.DbAlias);
                spAlias.Children.Add(txtDbAlias);
                Grid.SetColumn(spAlias, 2);
                nameGrid.Children.Add(spAlias);
                rs.Children.Add(nameGrid);

                bool aliasManuallyEdited = false;
                txtDbAlias.GotKeyboardFocus += delegate { aliasManuallyEdited = true; };
                txtDbAlias.TextChanged += delegate
                {
                    st.DbAlias = (txtDbAlias.Text ?? "").Trim();
                    st.SqlDbName = st.DbAlias;
                    st.OdbcDsnName = st.DbAlias;
                    iniManuallyEdited = false;
                };
                txtEnvName.TextChanged += delegate
                {
                    st.EnvName = (txtEnvName.Text ?? "").Trim();
                    st.SpecialKey = st.EnvName;
                    if (!aliasManuallyEdited)
                    {
                        txtDbAlias.Text = st.EnvName;
                        st.DbAlias = st.EnvName;
                        st.SqlDbName = st.EnvName;
                        st.OdbcDsnName = st.EnvName;
                    }
                    iniManuallyEdited = false;
                };

                // Base modelo para appserver.ini
                rs.Children.Add(new TextBlock { Text = "Copiar appserver.ini de uma base modelo (ou gerar limpo):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                ComboBox cmbModel = new ComboBox
                {
                    Height = 30,
                    Margin = new Thickness(0, 0, 0, 10),
                    FontSize = 11.5
                };
                cmbModel.Items.Add(new ComboBoxItem { Content = "(Gerar appserver.ini padrão limpo)", Tag = null });
                int selectedModelIdx = 0;
                if (_ambientes != null)
                {
                    int idxM = 1;
                    foreach (AmbienteInfo a in _ambientes)
                    {
                        if (a == null || string.IsNullOrEmpty(a.IniPath) || !File.Exists(a.IniPath)) continue;
                        cmbModel.Items.Add(new ComboBoxItem
                        {
                            Content = string.Format("{0}  ({1})", a.NomeIni, a.PastaBase ?? a.AppDir),
                            Tag = a
                        });
                        if (st.ModelEnv != null && string.Equals(st.ModelEnv.AppDir, a.AppDir, StringComparison.OrdinalIgnoreCase))
                            selectedModelIdx = idxM;
                        idxM++;
                    }
                }
                cmbModel.SelectedIndex = selectedModelIdx;
                cmbModel.SelectionChanged += delegate
                {
                    ComboBoxItem sel = cmbModel.SelectedItem as ComboBoxItem;
                    st.ModelEnv = sel != null ? sel.Tag as AmbienteInfo : null;
                    iniManuallyEdited = false;
                };
                rs.Children.Add(cmbModel);

                // Portas (TCP, WebApp, REST, DBPort)
                rs.Children.Add(new TextBlock { Text = "Portas novas (sugeridas automaticamente sem conflito):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 4) });
                Grid portsGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                for (int c = 0; c < 7; c++)
                    portsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = (c % 2 == 0) ? new GridLength(1, GridUnitType.Star) : new GridLength(8) });

                TextBox txtTcp = CreateCreatorTextBox(st.TcpPort);
                txtTcp.TextChanged += delegate { st.TcpPort = (txtTcp.Text ?? "").Trim(); iniManuallyEdited = false; };
                TextBox txtWeb = CreateCreatorTextBox(st.WebAppPort);
                txtWeb.TextChanged += delegate { st.WebAppPort = (txtWeb.Text ?? "").Trim(); iniManuallyEdited = false; };
                TextBox txtRest = CreateCreatorTextBox(st.RestPort);
                txtRest.TextChanged += delegate { st.RestPort = (txtRest.Text ?? "").Trim(); iniManuallyEdited = false; };
                TextBox txtDbP = CreateCreatorTextBox(st.DbPort);
                txtDbP.TextChanged += delegate { st.DbPort = (txtDbP.Text ?? "").Trim(); iniManuallyEdited = false; };

                Action<string, TextBox, int> addPortCol = delegate(string lblText, TextBox box, int col)
                {
                    StackPanel sp = new StackPanel();
                    sp.Children.Add(new TextBlock { Text = lblText, Foreground = UiTheme.AccentLightBlue, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 2) });
                    sp.Children.Add(box);
                    Grid.SetColumn(sp, col);
                    portsGrid.Children.Add(sp);
                };
                addPortCol("TCP (WebApp)", txtTcp, 0);
                addPortCol("WebApp", txtWeb, 2);
                addPortCol("REST", txtRest, 4);
                addPortCol("DBAccess", txtDbP, 6);
                rs.Children.Add(portsGrid);

                // Checkboxes de organizacao
                CheckBox chkCleanRoot = new CheckBox { Content = "Excluir arquivos soltos do bundle (init.bat, contents.txt)", IsChecked = st.CleanBundleRootFiles, Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 5) };
                chkCleanRoot.Checked += delegate { st.CleanBundleRootFiles = true; };
                chkCleanRoot.Unchecked += delegate { st.CleanBundleRootFiles = false; };
                rs.Children.Add(chkCleanRoot);

                CheckBox chkCleanMenus = new CheckBox { Content = "Limpar arquivos .pfs/.pss em system e não-.xnu em menu", IsChecked = st.CleanMenuNonXnu, Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 5) };
                chkCleanMenus.Checked += delegate { st.CleanMenuNonXnu = true; };
                chkCleanMenus.Unchecked += delegate { st.CleanMenuNonXnu = false; };
                rs.Children.Add(chkCleanMenus);

                CheckBox chkShortcut = new CheckBox { Content = "Criar atalho appserver.exe -console na pasta e Área de Trabalho", IsChecked = st.CreateShortcuts, Foreground = UiTheme.TextPrimary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 5) };
                chkShortcut.Checked += delegate { st.CreateShortcuts = true; st.CreateDesktopShortcut = true; };
                chkShortcut.Unchecked += delegate { st.CreateShortcuts = false; st.CreateDesktopShortcut = false; };
                rs.Children.Add(chkShortcut);

                CheckBox chkAdminLnk = new CheckBox { Content = "Marcar atalho como 'Executar como administrador' (opcional)", IsChecked = st.ShortcutRunAsAdmin, Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(18, 0, 0, 6) };
                chkAdminLnk.Checked += delegate { st.ShortcutRunAsAdmin = true; };
                chkAdminLnk.Unchecked += delegate { st.ShortcutRunAsAdmin = false; };
                rs.Children.Add(chkAdminLnk);

                rightScroll.Content = rs;
                rightCard.Child = rightScroll;
                Grid.SetColumn(rightCard, 2);
                g.Children.Add(rightCard);

                // Funcao para popular lista de bundles filtrada por SO
                Action populateBundles = delegate
                {
                    lbBundles.Items.Clear();
                    string cacheDir = ObterPastaCacheBundles();
                    List<ProtheusBundleItem> filtered = catalog.Where(b =>
                        selectedOsFilter == "all" || string.Equals(b.OsCode, selectedOsFilter, StringComparison.OrdinalIgnoreCase)).ToList();

                    ListBoxItem toSelect = null;
                    foreach (ProtheusBundleItem b in filtered)
                    {
                        bool inCache = File.Exists(Path.Combine(cacheDir, b.FileName));
                        Border itemBorder = new Border
                        {
                            Padding = new Thickness(10, 7, 10, 7),
                            Margin = new Thickness(0, 2, 0, 2),
                            CornerRadius = new CornerRadius(6)
                        };
                        Grid ig = new Grid();
                        ig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        ig.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                        StackPanel leftTxt = new StackPanel();
                        leftTxt.Children.Add(new TextBlock
                        {
                            Text = b.DisplayTitle,
                            Foreground = UiTheme.TextPrimary,
                            FontSize = 12,
                            FontWeight = FontWeights.SemiBold
                        });
                        leftTxt.Children.Add(new TextBlock
                        {
                            Text = string.Format("{0}  •  {1}", b.FileName, b.ModifiedLabel),
                            Foreground = UiTheme.TextMuted,
                            FontSize = 10
                        });
                        Grid.SetColumn(leftTxt, 0);
                        ig.Children.Add(leftTxt);

                        if (inCache)
                        {
                            Border cBadge = new Border
                            {
                                Background = UiTheme.BrushFromHex("#064E3B"),
                                CornerRadius = new CornerRadius(4),
                                Padding = new Thickness(6, 2, 6, 2),
                                VerticalAlignment = VerticalAlignment.Center
                            };
                            cBadge.Child = new TextBlock { Text = "✓ Em cache", Foreground = UiTheme.AccentGreen, FontSize = 10, FontWeight = FontWeights.Bold };
                            Grid.SetColumn(cBadge, 1);
                            ig.Children.Add(cBadge);
                        }

                        itemBorder.Child = ig;
                        ListBoxItem lbi = new ListBoxItem { Content = itemBorder, Tag = b, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                        lbBundles.Items.Add(lbi);
                        if (st.SelectedBundle != null && string.Equals(b.FileName, st.SelectedBundle.FileName, StringComparison.OrdinalIgnoreCase))
                            toSelect = lbi;
                    }
                    if (toSelect != null) lbBundles.SelectedItem = toSelect;
                    else if (lbBundles.Items.Count > 0) lbBundles.SelectedIndex = 0;
                };

                Action<string> setOsFilter = delegate(string f)
                {
                    selectedOsFilter = f;
                    btnOsWin.Background = UiTheme.BrushFromHex(f == "win" ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                    btnOsLnx.Background = UiTheme.BrushFromHex(f == "lnx" ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                    btnOsAll.Background = UiTheme.BrushFromHex(f == "all" ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex);
                    populateBundles();
                };
                btnOsWin.Click += delegate { setOsFilter("win"); };
                btnOsLnx.Click += delegate { setOsFilter("lnx"); };
                btnOsAll.Click += delegate { setOsFilter("all"); };

                lbBundles.SelectionChanged += delegate
                {
                    ListBoxItem sel = lbBundles.SelectedItem as ListBoxItem;
                    ProtheusBundleItem b = sel != null ? sel.Tag as ProtheusBundleItem : null;
                    if (b != null)
                    {
                        st.SelectedBundle = b;
                        st.UseLocalArchive = false;
                        lblLocalFile.Text = "Ou use um bundle (.zip / .tar.gz) já baixado no PC...";
                        lblLocalFile.Foreground = UiTheme.TextMuted;
                        if (string.IsNullOrWhiteSpace(txtEnvName.Text) || catalog.Any(x => string.Equals(x.Version, txtEnvName.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                        {
                            txtEnvName.Text = b.Version;
                        }
                    }
                };

                btnPickLocal.Click += delegate
                {
                    OpenFileDialog ofd = new OpenFileDialog();
                    ofd.Title = "Selecionar bundle Protheus já baixado";
                    ofd.Filter = "Bundles Protheus (*.zip;*.tar.gz;*.tgz)|*.zip;*.tar.gz;*.tgz|Todos os arquivos (*.*)|*.*";
                    ofd.CheckFileExists = true;
                    if (ofd.ShowDialog(dlg) == true && File.Exists(ofd.FileName))
                    {
                        st.LocalArchivePath = ofd.FileName;
                        st.UseLocalArchive = true;
                        lblLocalFile.Text = "✓ Arquivo local: " + Path.GetFileName(ofd.FileName);
                        lblLocalFile.Foreground = UiTheme.AccentGreen;
                    }
                };

                btnRefreshArte.Click += delegate
                {
                    btnRefreshArte.IsEnabled = false;
                    lblArteStatus.Text = "Consultando Arte...";
                    lblArteStatus.Foreground = UiTheme.AccentLightBlue;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            List<ProtheusBundleItem> online = BuscarCatalogoOnlineBundlesProtheus();
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                btnRefreshArte.IsEnabled = true;
                                if (online.Count > 0)
                                {
                                    catalog = online;
                                    lblArteStatus.Text = string.Format("✓ {0} bundles encontrados", online.Count);
                                    lblArteStatus.Foreground = UiTheme.AccentGreen;
                                    populateBundles();
                                }
                                else
                                {
                                    lblArteStatus.Text = "Nenhum bundle listado; mantendo catálogo padrão.";
                                    lblArteStatus.Foreground = UiTheme.AccentAmber;
                                }
                            }));
                        }
                        catch (Exception ex)
                        {
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                btnRefreshArte.IsEnabled = true;
                                lblArteStatus.Text = "Offline/Arte inacessível (" + ex.Message + ")";
                                lblArteStatus.Foreground = UiTheme.AccentAmber;
                            }));
                        }
                    });
                };

                populateBundles();
                return g;
            };

            // =================================================================
            // STEP 2 VIEW: PREVIEW INTERATIVO DO APPSERVER.INI
            // =================================================================
            Func<UIElement> buildStep2 = delegate
            {
                if (!iniManuallyEdited || string.IsNullOrWhiteSpace(st.IniPreviewContent))
                {
                    st.IniPreviewContent = GerarPreviewAppServerIni(st);
                }

                Grid g = new Grid();
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                Button btnRegen = UiTheme.CreateActionButton("♻ Regerar Preview", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnRegen.Height = 30;
                btnRegen.Padding = new Thickness(12, 0, 12, 0);
                DockPanel.SetDock(btnRegen, Dock.Right);

                StackPanel titles = new StackPanel();
                titles.Children.Add(new TextBlock
                {
                    Text = "Preview do appserver.ini (editável antes de gravar)",
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold
                });
                titles.Children.Add(new TextBlock
                {
                    Text = string.Format("Destino: {0}  •  TCP: {1}  •  WebApp: {2}  •  DBAlias: {3}",
                        Path.Combine(st.DestEnvDir, "tec", "appserver", "appserver.ini"),
                        st.TcpPort,
                        string.IsNullOrEmpty(st.WebAppPort) ? "-" : st.WebAppPort,
                        st.DbAlias),
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                top.Children.Add(btnRegen);
                top.Children.Add(titles);
                Grid.SetRow(top, 0);
                g.Children.Add(top);

                Border editorBorder = new Border
                {
                    Background = UiTheme.BrushFromHex("#0B0F19"),
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10)
                };

                txtIniPreview = new TextBox
                {
                    Text = st.IniPreviewContent,
                    Background = Brushes.Transparent,
                    Foreground = UiTheme.BrushFromHex("#E2E8F0"),
                    CaretBrush = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 12,
                    AcceptsReturn = true,
                    AcceptsTab = true,
                    TextWrapping = TextWrapping.NoWrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
                };
                txtIniPreview.TextChanged += delegate
                {
                    st.IniPreviewContent = txtIniPreview.Text;
                    iniManuallyEdited = true;
                };

                btnRegen.Click += delegate
                {
                    st.IniPreviewContent = GerarPreviewAppServerIni(st);
                    iniManuallyEdited = false;
                    txtIniPreview.Text = st.IniPreviewContent;
                };

                editorBorder.Child = txtIniPreview;
                Grid.SetRow(editorBorder, 1);
                g.Children.Add(editorBorder);
                return g;
            };

            // =================================================================
            // STEP 3 VIEW: BANCO DE DADOS SQL SERVER
            // =================================================================
            Func<UIElement> buildStep3 = delegate
            {
                ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                StackPanel s = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };

                CheckBox chkCreateDb = new CheckBox
                {
                    Content = "Criar banco de dados automaticamente no Microsoft SQL Server",
                    IsChecked = st.CreateSqlDatabase,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                s.Children.Add(chkCreateDb);

                Border card = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(18)
                };

                StackPanel cs = new StackPanel();
                cs.Children.Add(new TextBlock
                {
                    Text = "Cria o banco diretamente via SqlClient (equivale ao SSMS → New Database com Collation Latin1_General_BIN).",
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 14)
                });

                Grid g1 = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                StackPanel spSrv = new StackPanel();
                spSrv.Children.Add(new TextBlock { Text = "Servidor SQL Server (ex: SPON123456 ou localhost):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtSqlServer = CreateCreatorTextBox(st.SqlServer);
                txtSqlServer.TextChanged += delegate { st.SqlServer = (txtSqlServer.Text ?? "").Trim(); };
                spSrv.Children.Add(txtSqlServer);
                Grid.SetColumn(spSrv, 0);
                g1.Children.Add(spSrv);

                StackPanel spDb = new StackPanel();
                spDb.Children.Add(new TextBlock { Text = "Nome do Banco de Dados:", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtSqlDb = CreateCreatorTextBox(st.SqlDbName);
                txtSqlDb.TextChanged += delegate { st.SqlDbName = (txtSqlDb.Text ?? "").Trim(); };
                spDb.Children.Add(txtSqlDb);
                Grid.SetColumn(spDb, 2);
                g1.Children.Add(spDb);
                cs.Children.Add(g1);

                Grid g2 = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                StackPanel spCol = new StackPanel();
                spCol.Children.Add(new TextBlock { Text = "Collation (padrão Protheus):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtCollation = CreateCreatorTextBox(st.SqlCollation);
                txtCollation.TextChanged += delegate { st.SqlCollation = (txtCollation.Text ?? "").Trim(); };
                spCol.Children.Add(txtCollation);
                Grid.SetColumn(spCol, 0);
                g2.Children.Add(spCol);

                StackPanel spAuth = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
                CheckBox chkSqlAuth = new CheckBox
                {
                    Content = "Usar autenticação SQL Server (Login sa + senha)",
                    IsChecked = st.SqlUseSqlAuth,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                spAuth.Children.Add(chkSqlAuth);
                Grid.SetColumn(spAuth, 2);
                g2.Children.Add(spAuth);
                cs.Children.Add(g2);

                Grid gCreds = new Grid { Margin = new Thickness(0, 0, 0, 12) };
                gCreds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                gCreds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                gCreds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                StackPanel spUser = new StackPanel();
                spUser.Children.Add(new TextBlock { Text = "Usuário SQL (ex: sa):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtSqlUser = CreateCreatorTextBox(st.SqlUser);
                txtSqlUser.TextChanged += delegate { st.SqlUser = (txtSqlUser.Text ?? "").Trim(); };
                spUser.Children.Add(txtSqlUser);
                Grid.SetColumn(spUser, 0);
                gCreds.Children.Add(spUser);

                StackPanel spPass = new StackPanel();
                spPass.Children.Add(new TextBlock { Text = "Senha SQL:", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                PasswordBox pwdSql = new PasswordBox
                {
                    Password = st.SqlPassword ?? "",
                    Height = 30,
                    Background = UiTheme.BgInput,
                    Foreground = UiTheme.TextPrimary,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 4, 8, 4),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                pwdSql.PasswordChanged += delegate { st.SqlPassword = pwdSql.Password; };
                spPass.Children.Add(pwdSql);
                Grid.SetColumn(spPass, 2);
                gCreds.Children.Add(spPass);
                gCreds.IsEnabled = st.SqlUseSqlAuth;
                cs.Children.Add(gCreds);

                chkSqlAuth.Checked += delegate { st.SqlUseSqlAuth = true; gCreds.IsEnabled = true; };
                chkSqlAuth.Unchecked += delegate { st.SqlUseSqlAuth = false; gCreds.IsEnabled = false; };

                StackPanel testRow = new StackPanel { Orientation = Orientation.Horizontal };
                Button btnTestSql = UiTheme.CreateActionButton("🔌 Testar Conexão SQL", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnTestSql.Height = 32;
                btnTestSql.Padding = new Thickness(14, 0, 14, 0);

                TextBlock lblSqlTestStatus = new TextBlock
                {
                    Text = "",
                    FontSize = 11.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                };
                btnTestSql.Click += delegate
                {
                    btnTestSql.IsEnabled = false;
                    lblSqlTestStatus.Text = "Testando conexão...";
                    lblSqlTestStatus.Foreground = UiTheme.AccentLightBlue;
                    string connStr = ConstruirConnectionStringSsms(st.SqlServer, st.SqlUseSqlAuth, st.SqlUser, st.SqlPassword, "master", "Opcional", true);
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            using (SqlConnection conn = new SqlConnection(connStr))
                            {
                                conn.Open();
                                string ver = conn.ServerVersion;
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    btnTestSql.IsEnabled = true;
                                    lblSqlTestStatus.Text = "✓ Conectado com sucesso! (SQL Server " + ver + ")";
                                    lblSqlTestStatus.Foreground = UiTheme.AccentGreen;
                                }));
                            }
                        }
                        catch (Exception ex)
                        {
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                btnTestSql.IsEnabled = true;
                                lblSqlTestStatus.Text = "✕ Falha: " + ex.Message;
                                lblSqlTestStatus.Foreground = UiTheme.AccentRed;
                            }));
                        }
                    });
                };
                testRow.Children.Add(btnTestSql);
                testRow.Children.Add(lblSqlTestStatus);
                cs.Children.Add(testRow);

                card.Child = cs;
                card.IsEnabled = st.CreateSqlDatabase;
                card.Opacity = st.CreateSqlDatabase ? 1.0 : 0.45;
                chkCreateDb.Checked += delegate { st.CreateSqlDatabase = true; card.IsEnabled = true; card.Opacity = 1.0; };
                chkCreateDb.Unchecked += delegate { st.CreateSqlDatabase = false; card.IsEnabled = false; card.Opacity = 0.45; };

                s.Children.Add(card);
                sv.Content = s;
                return sv;
            };

            // =================================================================
            // STEP 4 VIEW: ODBC 64 BITS & DBACCESS / DBMONITOR
            // =================================================================
            Func<UIElement> buildStep4 = delegate
            {
                ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                StackPanel s = new StackPanel { MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left };

                // Card ODBC
                Border odbcCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16),
                    Margin = new Thickness(0, 0, 0, 14)
                };
                StackPanel os = new StackPanel();
                CheckBox chkOdbc = new CheckBox
                {
                    Content = "Criar DSN ODBC 64 bits automaticamente",
                    IsChecked = st.CreateOdbcDsn,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                os.Children.Add(chkOdbc);

                Grid og = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                og.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                og.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                og.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                StackPanel spDsn = new StackPanel();
                spDsn.Children.Add(new TextBlock { Text = "Nome do DSN (Alias ODBC):", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                TextBox txtDsn = CreateCreatorTextBox(st.OdbcDsnName);
                txtDsn.TextChanged += delegate { st.OdbcDsnName = (txtDsn.Text ?? "").Trim(); };
                spDsn.Children.Add(txtDsn);
                Grid.SetColumn(spDsn, 0);
                og.Children.Add(spDsn);

                StackPanel spDrv = new StackPanel();
                spDrv.Children.Add(new TextBlock { Text = "Driver SQL Server 64 bits instalado:", Foreground = UiTheme.TextSecondary, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
                ComboBox cmbDrv = new ComboBox { Height = 30, FontSize = 11.5 };
                foreach (string d in odbcDrivers) cmbDrv.Items.Add(d);
                cmbDrv.SelectedItem = st.OdbcDriver;
                if (cmbDrv.SelectedIndex < 0 && cmbDrv.Items.Count > 0) cmbDrv.SelectedIndex = 0;
                cmbDrv.SelectionChanged += delegate
                {
                    if (cmbDrv.SelectedItem != null) st.OdbcDriver = cmbDrv.SelectedItem.ToString();
                };
                spDrv.Children.Add(cmbDrv);
                Grid.SetColumn(spDrv, 2);
                og.Children.Add(spDrv);
                os.Children.Add(og);

                CheckBox chkSysDsn = new CheckBox
                {
                    Content = "DSN de Sistema (recomendado para serviço DBAccess; requer Administrador — se rodar sem Admin, faz fallback para DSN de Usuário)",
                    IsChecked = st.OdbcSystemDsn,
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                chkSysDsn.Checked += delegate { st.OdbcSystemDsn = true; };
                chkSysDsn.Unchecked += delegate { st.OdbcSystemDsn = false; };
                os.Children.Add(chkSysDsn);

                Button btnOpenOdbc = UiTheme.CreateActionButton("⚙ Abrir ODBC 64 bits (odbcad32.exe)", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnOpenOdbc.Height = 28;
                btnOpenOdbc.FontSize = 11;
                btnOpenOdbc.Padding = new Thickness(12, 0, 12, 0);
                btnOpenOdbc.HorizontalAlignment = HorizontalAlignment.Left;
                btnOpenOdbc.Click += delegate { AbrirOdbc64Externo(); };
                os.Children.Add(btnOpenOdbc);

                chkOdbc.Checked += delegate { st.CreateOdbcDsn = true; og.IsEnabled = true; chkSysDsn.IsEnabled = true; };
                chkOdbc.Unchecked += delegate { st.CreateOdbcDsn = false; og.IsEnabled = false; chkSysDsn.IsEnabled = false; };

                odbcCard.Child = os;
                s.Children.Add(odbcCard);

                // Card DBAccess
                Border dbCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16)
                };
                StackPanel ds = new StackPanel();
                CheckBox chkDbIni = new CheckBox
                {
                    Content = "Registrar ambiente automaticamente no dbaccess.ini ([MSSQL/" + (st.DbAlias ?? "") + "])",
                    IsChecked = st.RegisterDbAccessIni,
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                chkDbIni.Checked += delegate { st.RegisterDbAccessIni = true; };
                chkDbIni.Unchecked += delegate { st.RegisterDbAccessIni = false; };
                ds.Children.Add(chkDbIni);

                string dbIniPath = (_dbAccessConfig != null && !string.IsNullOrEmpty(_dbAccessConfig.IniPath))
                    ? _dbAccessConfig.IniPath
                    : "(Não configurado — configure na aba DBAccess)";
                ds.Children.Add(new TextBlock
                {
                    Text = "Arquivo dbaccess.ini: " + dbIniPath,
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                ds.Children.Add(new TextBlock
                {
                    Text = "Nota: O DBAccess usa criptografia proprietária para a senha SQL quando gravada pelo DBMonitor. Após criar o ambiente, você poderá abrir o DBMonitor em 1 clique na tela final para salvar a senha e clicar em 'Validação de Conexão'.",
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                Button btnOpenDbMon = UiTheme.CreateActionButton("🖥 Abrir DBMonitor agora", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnOpenDbMon.Height = 28;
                btnOpenDbMon.FontSize = 11;
                btnOpenDbMon.Padding = new Thickness(12, 0, 12, 0);
                btnOpenDbMon.HorizontalAlignment = HorizontalAlignment.Left;
                btnOpenDbMon.Click += delegate { AbrirDbMonitorExterno(); };
                ds.Children.Add(btnOpenDbMon);

                dbCard.Child = ds;
                s.Children.Add(dbCard);

                sv.Content = s;
                return sv;
            };

            // =================================================================
            // STEP 5 VIEW: EXECUÇÃO AUTOMATIZADA COM PROGRESSO AO VIVO
            // =================================================================
            Action startExecutionStep = null;
            Func<UIElement> buildStep5 = delegate
            {
                Grid g = new Grid();
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                StackPanel progHead = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
                TextBlock lblExecTitle = new TextBlock
                {
                    Text = "Criando ambiente " + st.EnvName + "...",
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 15,
                    FontWeight = FontWeights.Bold
                };
                TextBlock lblExecSub = new TextBlock
                {
                    Text = "Preparando execução...",
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 12,
                    Margin = new Thickness(0, 3, 0, 8)
                };
                ProgressBar pbExec = new ProgressBar
                {
                    Height = 10,
                    Minimum = 0,
                    Maximum = 100,
                    Foreground = UiTheme.BrushFromHex(UiTheme.PrimaryBlueHex),
                    Background = UiTheme.BgInput
                };
                progHead.Children.Add(lblExecTitle);
                progHead.Children.Add(lblExecSub);
                progHead.Children.Add(pbExec);
                Grid.SetRow(progHead, 0);
                g.Children.Add(progHead);

                // Checklist visual de etapas
                string[] execLabels = new string[]
                {
                    "1. Obter / Baixar bundle Protheus",
                    "2. Extrair e organizar pastas (protheus + tec)",
                    "3. Limpar arquivos soltos (init.bat, contents.txt) e menus (.pfs/.pss)",
                    "4. Gravar appserver.ini configurado",
                    "5. Criar atalhos appserver.exe -console",
                    "6. Criar Banco de Dados SQL Server (Latin1_General_BIN)",
                    "7. Configurar DSN ODBC 64 bits",
                    "8. Registrar ambiente no DBAccess e atualizar TOTVSHub"
                };

                Border listCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 10)
                };
                StackPanel stepsListPanel = new StackPanel();
                List<TextBlock> stepStatusTbs = new List<TextBlock>();
                for (int i = 0; i < execLabels.Length; i++)
                {
                    TextBlock tb = new TextBlock
                    {
                        Text = "⏳  " + execLabels[i],
                        Foreground = UiTheme.TextMuted,
                        FontSize = 12,
                        Margin = new Thickness(0, 2, 0, 2)
                    };
                    stepsListPanel.Children.Add(tb);
                    stepStatusTbs.Add(tb);
                }
                listCard.Child = stepsListPanel;
                Grid.SetRow(listCard, 1);
                g.Children.Add(listCard);

                // Console de logs ao vivo
                Border logBoxBorder = new Border
                {
                    Background = UiTheme.BrushFromHex("#060A10"),
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10)
                };
                TextBox txtExecLog = new TextBox
                {
                    Background = Brushes.Transparent,
                    Foreground = UiTheme.BrushFromHex("#CBD5E1"),
                    BorderThickness = new Thickness(0),
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 11,
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                };
                logBoxBorder.Child = txtExecLog;
                Grid.SetRow(logBoxBorder, 2);
                g.Children.Add(logBoxBorder);

                Action<string> appendLog = delegate(string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        txtExecLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine));
                        txtExecLog.ScrollToEnd();
                    }));
                };

                Action<int, string, Brush> setStepState = delegate(int idx, string prefix, Brush color)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (idx >= 0 && idx < stepStatusTbs.Count)
                        {
                            stepStatusTbs[idx].Text = prefix + "  " + execLabels[idx];
                            stepStatusTbs[idx].Foreground = color;
                        }
                    }));
                };

                startExecutionStep = delegate
                {
                    isRunningCreation = true;
                    creationFinishedOk = false;
                    cancelRequested = false;
                    updateStepperUi();

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            // ETAPA 1: Obter / Baixar bundle
                            setStepState(0, "🔄", UiTheme.AccentLightBlue);
                            string archivePath = null;
                            if (st.UseLocalArchive && !string.IsNullOrEmpty(st.LocalArchivePath) && File.Exists(st.LocalArchivePath))
                            {
                                archivePath = st.LocalArchivePath;
                                appendLog("Usando bundle local: " + archivePath);
                            }
                            else
                            {
                                if (st.SelectedBundle == null)
                                    throw new InvalidOperationException("Nenhum bundle selecionado.");

                                string cacheDir = ObterPastaCacheBundles();
                                archivePath = Path.Combine(cacheDir, st.SelectedBundle.FileName);

                                if (!st.ForceRedownload && File.Exists(archivePath) && new FileInfo(archivePath).Length > 1024 * 1024)
                                {
                                    appendLog("Bundle encontrado no cache local: " + archivePath);
                                }
                                else
                                {
                                    ConfigurarProtocoloTls();
                                    string tmpPath = archivePath + ".downloading";
                                    if (File.Exists(tmpPath)) { try { File.Delete(tmpPath); } catch { } }

                                    appendLog("Iniciando download: " + st.SelectedBundle.DownloadUrl);
                                    ManualResetEvent dlDone = new ManualResetEvent(false);
                                    Exception dlError = null;
                                    Stopwatch sw = Stopwatch.StartNew();

                                    using (WebClient wc = new WebClient())
                                    {
                                        activeDownloadClient = wc;
                                        wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) TOTVSHub");
                                        wc.DownloadProgressChanged += delegate(object sObj, DownloadProgressChangedEventArgs eArgs)
                                        {
                                            double mbRec = eArgs.BytesReceived / (1024.0 * 1024.0);
                                            double mbTot = eArgs.TotalBytesToReceive > 0 ? (eArgs.TotalBytesToReceive / (1024.0 * 1024.0)) : 0;
                                            double secs = Math.Max(0.2, sw.Elapsed.TotalSeconds);
                                            double speed = mbRec / secs;
                                            int pct = eArgs.ProgressPercentage;
                                            Dispatcher.BeginInvoke(new Action(delegate
                                            {
                                                pbExec.IsIndeterminate = (mbTot <= 0);
                                                if (mbTot > 0) pbExec.Value = pct;
                                                lblExecSub.Text = mbTot > 0
                                                    ? string.Format("Baixando {0}: {1:0.0} MB / {2:0.0} MB ({3}%) — {4:0.1} MB/s", st.SelectedBundle.FileName, mbRec, mbTot, pct, speed)
                                                    : string.Format("Baixando {0}: {1:0.0} MB — {2:0.1} MB/s", st.SelectedBundle.FileName, mbRec, speed);
                                            }));
                                        };
                                        wc.DownloadFileCompleted += delegate(object sObj, System.ComponentModel.AsyncCompletedEventArgs eArgs)
                                        {
                                            if (eArgs.Cancelled) dlError = new OperationCanceledException("Download cancelado pelo usuário.");
                                            else if (eArgs.Error != null) dlError = eArgs.Error;
                                            dlDone.Set();
                                        };

                                        wc.DownloadFileAsync(new Uri(st.SelectedBundle.DownloadUrl), tmpPath);
                                        dlDone.WaitOne();
                                        activeDownloadClient = null;
                                    }

                                    if (dlError != null)
                                    {
                                        try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                                        throw dlError;
                                    }

                                    if (File.Exists(archivePath)) File.Delete(archivePath);
                                    File.Move(tmpPath, archivePath);
                                    appendLog("Download concluído e salvo em cache: " + archivePath);
                                }
                            }
                            if (cancelRequested) throw new OperationCanceledException("Operação cancelada.");
                            setStepState(0, "✅", UiTheme.AccentGreen);

                            // ETAPA 2: Extrair e organizar pastas
                            setStepState(1, "🔄", UiTheme.AccentLightBlue);
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                pbExec.IsIndeterminate = true;
                                lblExecSub.Text = "Extraindo bundle para " + st.DestEnvDir + " (pode levar 1-2 minutos)...";
                            }));
                            ExtrairBundleParaPastaDestino(archivePath, st.DestEnvDir, appendLog);
                            setStepState(1, "✅", UiTheme.AccentGreen);

                            // ETAPA 3: Limpar arquivos soltos e menus
                            setStepState(2, "🔄", UiTheme.AccentLightBlue);
                            int cleaned = LimparArquivosSoltosEMenuPosBundle(st.DestEnvDir, st.CleanBundleRootFiles, st.CleanMenuNonXnu, appendLog);
                            appendLog("Limpeza concluída (" + cleaned + " arquivos removidos).");
                            setStepState(2, "✅", UiTheme.AccentGreen);

                            // ETAPA 4: Gravar appserver.ini
                            setStepState(3, "🔄", UiTheme.AccentLightBlue);
                            string appServerDir = Path.Combine(st.DestEnvDir, "tec", "appserver");
                            if (!Directory.Exists(appServerDir))
                            {
                                // Procura onde appserver.exe caiu dentro do bundle
                                string[] foundExes = Directory.GetFiles(st.DestEnvDir, "appserver.exe", SearchOption.AllDirectories);
                                if (foundExes.Length > 0)
                                    appServerDir = Path.GetDirectoryName(foundExes[0]);
                                else
                                    Directory.CreateDirectory(appServerDir);
                            }
                            string logsDir = Path.Combine(appServerDir, "logs");
                            if (!Directory.Exists(logsDir)) Directory.CreateDirectory(logsDir);

                            string iniFinalPath = Path.Combine(appServerDir, "appserver.ini");
                            string iniToWrite = string.IsNullOrWhiteSpace(st.IniPreviewContent) ? GerarPreviewAppServerIni(st) : st.IniPreviewContent;
                            File.WriteAllText(iniFinalPath, iniToWrite, Encoding.Default);
                            appendLog("appserver.ini gravado com sucesso em: " + iniFinalPath);
                            setStepState(3, "✅", UiTheme.AccentGreen);

                            // ETAPA 5: Criar atalhos
                            if (st.CreateShortcuts)
                            {
                                setStepState(4, "🔄", UiTheme.AccentLightBlue);
                                string appExe = Path.Combine(appServerDir, "appserver.exe");
                                if (File.Exists(appExe))
                                {
                                    try
                                    {
                                        string localLnk = Path.Combine(appServerDir, "appserver_" + st.EnvName + ".lnk");
                                        CriarAtalhoWindowsCom(localLnk, appExe, "-console", appServerDir, "TOTVS AppServer " + st.EnvName, st.ShortcutRunAsAdmin);
                                        appendLog("Atalho criado em: " + localLnk);

                                        if (st.CreateDesktopShortcut)
                                        {
                                            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Protheus " + st.EnvName + ".lnk");
                                            CriarAtalhoWindowsCom(desktopLnk, appExe, "-console", appServerDir, "TOTVS AppServer " + st.EnvName, st.ShortcutRunAsAdmin);
                                            appendLog("Atalho criado na Área de Trabalho: " + desktopLnk);
                                        }
                                        setStepState(4, "✅", UiTheme.AccentGreen);
                                    }
                                    catch (Exception exLnk)
                                    {
                                        appendLog("Aviso ao criar atalho: " + exLnk.Message);
                                        setStepState(4, "⚠", UiTheme.AccentAmber);
                                    }
                                }
                                else
                                {
                                    appendLog("Aviso: appserver.exe não localizado em " + appServerDir + " (bundle Linux ou estrutura diferente).");
                                    setStepState(4, "⚠", UiTheme.AccentAmber);
                                }
                            }
                            else
                            {
                                setStepState(4, "⏭", UiTheme.TextMuted);
                            }

                            // ETAPA 6: Criar Banco de Dados SQL Server
                            if (st.CreateSqlDatabase && !string.IsNullOrWhiteSpace(st.SqlDbName))
                            {
                                setStepState(5, "🔄", UiTheme.AccentLightBlue);
                                try
                                {
                                    string connStr = ConstruirConnectionStringSsms(st.SqlServer, st.SqlUseSqlAuth, st.SqlUser, st.SqlPassword, "master", "Opcional", true);
                                    string safeDb = st.SqlDbName.Replace("]", "]]");
                                    string safeCol = string.IsNullOrWhiteSpace(st.SqlCollation) ? "Latin1_General_BIN" : Regex.Replace(st.SqlCollation, @"[^A-Za-z0-9_]", "");
                                    using (SqlConnection conn = new SqlConnection(connStr))
                                    {
                                        conn.Open();
                                        using (SqlCommand checkCmd = new SqlCommand("SELECT DB_ID(@n)", conn))
                                        {
                                            checkCmd.Parameters.AddWithValue("@n", st.SqlDbName);
                                            object existsObj = checkCmd.ExecuteScalar();
                                            if (existsObj != null && existsObj != DBNull.Value)
                                            {
                                                appendLog("Banco SQL '" + st.SqlDbName + "' já existia — mantido intacto.");
                                            }
                                            else
                                            {
                                                string createSql = string.Format("CREATE DATABASE [{0}] COLLATE {1};", safeDb, safeCol);
                                                using (SqlCommand createCmd = new SqlCommand(createSql, conn))
                                                {
                                                    createCmd.CommandTimeout = 120;
                                                    createCmd.ExecuteNonQuery();
                                                }
                                                appendLog(string.Format("Banco SQL '{0}' criado com Collation {1}!", st.SqlDbName, safeCol));
                                            }
                                        }
                                    }
                                    setStepState(5, "✅", UiTheme.AccentGreen);
                                }
                                catch (Exception exSql)
                                {
                                    appendLog("Aviso ao criar banco SQL: " + exSql.Message);
                                    setStepState(5, "⚠", UiTheme.AccentAmber);
                                }
                            }
                            else
                            {
                                setStepState(5, "⏭", UiTheme.TextMuted);
                            }

                            // ETAPA 7: Criar DSN ODBC 64 bits
                            if (st.CreateOdbcDsn && !string.IsNullOrWhiteSpace(st.OdbcDsnName))
                            {
                                setStepState(6, "🔄", UiTheme.AccentLightBlue);
                                string odbcMsg;
                                bool okOdbc = CriarDsnOdbc64(st.OdbcDsnName, st.OdbcDriver, st.SqlServer, st.SqlDbName, st.SqlDbName, st.OdbcSystemDsn, out odbcMsg);
                                if (!okOdbc && st.OdbcSystemDsn)
                                {
                                    appendLog("Aviso: " + odbcMsg + " Tentando fallback em DSN de Usuário...");
                                    okOdbc = CriarDsnOdbc64(st.OdbcDsnName, st.OdbcDriver, st.SqlServer, st.SqlDbName, st.SqlDbName, false, out odbcMsg);
                                }
                                appendLog(odbcMsg);
                                setStepState(6, okOdbc ? "✅" : "⚠", okOdbc ? UiTheme.AccentGreen : UiTheme.AccentAmber);
                            }
                            else
                            {
                                setStepState(6, "⏭", UiTheme.TextMuted);
                            }

                            // ETAPA 8: Registrar no DBAccess e atualizar TOTVSHub
                            setStepState(7, "🔄", UiTheme.AccentLightBlue);
                            if (st.RegisterDbAccessIni)
                            {
                                string dbMsg;
                                bool okDbIni = RegistrarAmbienteNoDbAccessIni(st.DbAlias, st.SqlServer, st.SqlDbName, st.SqlUser, out dbMsg);
                                appendLog(dbMsg);
                            }
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                CarregarAmbientesAsync(true);
                                RecarregarListaAmbientesCompletos();
                                RenderizarCardsAmbientesCompletos();
                            }));
                            setStepState(7, "✅", UiTheme.AccentGreen);

                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                pbExec.IsIndeterminate = false;
                                pbExec.Value = 100;
                                lblExecTitle.Text = "✓ Ambiente " + st.EnvName + " criado com sucesso!";
                                lblExecTitle.Foreground = UiTheme.AccentGreen;
                                lblExecSub.Text = "Clique em 'Primeiro Acesso →' para iniciar o AppServer, abrir o WebApp (SIGACFG / SIGAMDI) e validar o DBMonitor.";
                                isRunningCreation = false;
                                creationFinishedOk = true;
                                updateStepperUi();
                            }));
                        }
                        catch (Exception ex)
                        {
                            appendLog("ERRO: " + ex.Message);
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                pbExec.IsIndeterminate = false;
                                pbExec.Value = 0;
                                lblExecTitle.Text = "Falha durante a criação do ambiente";
                                lblExecTitle.Foreground = UiTheme.AccentRed;
                                lblExecSub.Text = ex.Message;
                                isRunningCreation = false;
                                creationFinishedOk = false;
                                updateStepperUi();
                            }));
                        }
                    });
                };

                return g;
            };

            // =================================================================
            // STEP 6 VIEW: PRIMEIRO ACESSO (PASSOS 5 E 6 DO GUIA)
            // =================================================================
            Func<UIElement> buildStep6 = delegate
            {
                ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                StackPanel s = new StackPanel { MaxWidth = 840, HorizontalAlignment = HorizontalAlignment.Left };

                Border okBanner = new Border
                {
                    Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5"),
                    BorderBrush = UiTheme.AccentGreen,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16),
                    Margin = new Thickness(0, 0, 0, 14)
                };
                StackPanel bs = new StackPanel();
                bs.Children.Add(new TextBlock
                {
                    Text = "🎉 Ambiente Protheus '" + st.EnvName + "' pronto para o primeiro acesso!",
                    Foreground = UiTheme.IsDark ? UiTheme.AccentGreen : UiTheme.BrushFromHex("#065F46"),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold
                });
                string accessPort = !string.IsNullOrEmpty(st.TcpPort) ? st.TcpPort : st.WebAppPort;
                string webUrl = string.Format("http://localhost:{0}/webapp", accessPort);
                bs.Children.Add(new TextBlock
                {
                    Text = string.Format("Pasta: {0}  •  URL WebApp (TCP): {1}  •  DBAlias: {2}", st.DestEnvDir, webUrl, st.DbAlias),
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 4, 0, 0)
                });
                okBanner.Child = bs;
                s.Children.Add(okBanner);

                // Acoes rapidas de 1 clique
                WrapPanel actionsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };

                Button btnStartNew = UiTheme.CreateActionButton("▶ Iniciar AppServer", "#059669", "#10B981");
                btnStartNew.Height = 36; btnStartNew.Padding = new Thickness(14, 0, 14, 0); btnStartNew.Margin = new Thickness(0, 0, 8, 8);
                btnStartNew.Click += delegate
                {
                    string appDir = Path.Combine(st.DestEnvDir, "tec", "appserver");
                    string exe = Path.Combine(appDir, "appserver.exe");
                    if (File.Exists(exe))
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(exe, "-console");
                            psi.WorkingDirectory = appDir;
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch (Exception ex) { StyledDialog.Info(dlg, "AppServer", "Erro ao iniciar AppServer: " + ex.Message); }
                    }
                    else
                    {
                        StyledDialog.Info(dlg, "AppServer", "appserver.exe não localizado em " + appDir);
                    }
                };
                actionsWrap.Children.Add(btnStartNew);

                Button btnOpenCfg = UiTheme.CreateActionButton("🌐 Abrir WebApp (SIGACFG)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnOpenCfg.Height = 36; btnOpenCfg.Padding = new Thickness(14, 0, 14, 0); btnOpenCfg.Margin = new Thickness(0, 0, 8, 8);
                btnOpenCfg.Click += delegate { AbrirUrlNoNavegador(webUrl, 0); };
                actionsWrap.Children.Add(btnOpenCfg);

                Button btnOpenMdi = UiTheme.CreateActionButton("🌐 Nova Aba WebApp (SIGAMDI)", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                btnOpenMdi.Height = 36; btnOpenMdi.Padding = new Thickness(14, 0, 14, 0); btnOpenMdi.Margin = new Thickness(0, 0, 8, 8);
                btnOpenMdi.Click += delegate { AbrirUrlNoNavegador(webUrl, 0); };
                actionsWrap.Children.Add(btnOpenMdi);

                Button btnDbMonEnd = UiTheme.CreateActionButton("🖥 Abrir DBMonitor", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnDbMonEnd.Height = 36; btnDbMonEnd.Padding = new Thickness(14, 0, 14, 0); btnDbMonEnd.Margin = new Thickness(0, 0, 8, 8);
                btnDbMonEnd.Click += delegate { AbrirDbMonitorExterno(); };
                actionsWrap.Children.Add(btnDbMonEnd);

                Button btnOpenEnvDir = UiTheme.CreateActionButton("📂 Abrir Pasta do Ambiente", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                btnOpenEnvDir.Height = 36; btnOpenEnvDir.Padding = new Thickness(14, 0, 14, 0); btnOpenEnvDir.Margin = new Thickness(0, 0, 8, 8);
                btnOpenEnvDir.Click += delegate { AbrirNoExplorer(st.DestEnvDir); };
                actionsWrap.Children.Add(btnOpenEnvDir);

                s.Children.Add(actionsWrap);

                // Checklist guiado dos passos 4, 5 e 6
                Border checkCard = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16)
                };
                StackPanel cs = new StackPanel();
                cs.Children.Add(new TextBlock
                {
                    Text = "Checklist de Primeiro Acesso (DBMonitor, SIGACFG e Event Viewer)",
                    Foreground = UiTheme.TextPrimary,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                string[] checks = new string[]
                {
                    string.Format("1. Abrir DBMonitor → Configurações → Microsoft SQL → Ambiente '{0}' → preencher Usuário/Senha SQL → Salvar → Assistentes → Validação de Conexão ('{0}').", st.DbAlias),
                    string.Format("2. Iniciar o AppServer e abrir {0} informando Ambiente '{1}' e Programa Inicial 'SIGACFG' (aguardar primeira carga completa).", webUrl, st.EnvName),
                    string.Format("3. Abrir nova aba em {0} com Programa Inicial 'SIGAMDI'.", webUrl),
                    "4. No SIGAMDI, entrar na rotina 'Inscr. Event Viewer (CFGA040)', preencher os campos obrigatórios e Salvar (caso não tenha gerado registro).",
                    "5. Pronto! O ambiente já está mapeado e pronto para uso no TOTVSHub."
                };

                foreach (string ck in checks)
                {
                    cs.Children.Add(new CheckBox
                    {
                        Content = new TextBlock { Text = ck, TextWrapping = TextWrapping.Wrap, Foreground = UiTheme.TextPrimary, FontSize = 12 },
                        Margin = new Thickness(0, 0, 0, 8)
                    });
                }

                checkCard.Child = cs;
                s.Children.Add(checkCard);

                sv.Content = s;
                return sv;
            };

            renderStep = delegate
            {
                updateStepperUi();
                switch (currentStep)
                {
                    case 0: bodyHost.Content = buildStep1(); break;
                    case 1: bodyHost.Content = buildStep2(); break;
                    case 2: bodyHost.Content = buildStep3(); break;
                    case 3: bodyHost.Content = buildStep4(); break;
                    case 4:
                        bodyHost.Content = buildStep5();
                        if (startExecutionStep != null) startExecutionStep();
                        break;
                    case 5: bodyHost.Content = buildStep6(); break;
                }
            };

            btnPrev.Click += delegate
            {
                if (isRunningCreation || currentStep <= 0) return;
                currentStep--;
                renderStep();
            };

            btnNext.Click += delegate
            {
                if (isRunningCreation) return;

                if (currentStep == 0)
                {
                    if (!st.UseLocalArchive && st.SelectedBundle == null)
                    {
                        StyledDialog.Info(dlg, "Bundle Necessário", "Selecione um bundle da lista ou informe um arquivo local (.zip / .tar.gz).");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(st.RootBasePath))
                    {
                        StyledDialog.Info(dlg, "Pasta Raiz", "Informe a pasta raiz onde o ambiente será criado.");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(st.EnvName))
                    {
                        StyledDialog.Info(dlg, "Nome do Ambiente", "Informe um nome válido para o novo ambiente (ex: 12.1.2410X).");
                        return;
                    }
                    if (Directory.Exists(st.DestEnvDir) && Directory.GetFileSystemEntries(st.DestEnvDir).Length > 0)
                    {
                        bool overwriteDir = StyledDialog.AskYesNo(
                            dlg,
                            "Pasta já Existe",
                            "A pasta de destino já existe e contém arquivos: " + st.DestEnvDir,
                            "Deseja continuar e mesclar/sobrescrever o conteúdo nela?",
                            "Continuar",
                            "Cancelar");
                        if (!overwriteDir) return;
                    }
                }

                if (currentStep < 5)
                {
                    currentStep++;
                    renderStep();
                }
            };

            btnCancel.Click += delegate
            {
                if (isRunningCreation)
                {
                    cancelRequested = true;
                    try { if (activeDownloadClient != null) activeDownloadClient.CancelAsync(); } catch { }
                    return;
                }
                dlg.Close();
            };

            dlg.Closing += delegate(object sObj, System.ComponentModel.CancelEventArgs eArgs)
            {
                if (isRunningCreation)
                {
                    cancelRequested = true;
                    try { if (activeDownloadClient != null) activeDownloadClient.CancelAsync(); } catch { }
                }
            };

            dlg.Content = root;
            renderStep();
            dlg.ShowDialog();
        }

        private static TextBox CreateCreatorTextBox(string initialText)
        {
            return new TextBox
            {
                Text = initialText ?? "",
                Height = 30,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.TextPrimary,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }
    }
}
