using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private enum SsmsViewMode
        {
            ToolsHome = 0,
            SsmsMenu = 1,
            SsmsQueries = 2,
            SsmsBackup = 3,
            SsmsTransactions = 4,
            ApiTester = 5
        }

        private class CustomToolEntry
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public string Category { get; set; }
            public string TargetPath { get; set; }
            public string Arguments { get; set; }
            public string AccentHex { get; set; }
        }

        private bool _customToolsLoaded = false;
        private List<CustomToolEntry> _customTools = new List<CustomToolEntry>();
        private HashSet<string> _hiddenBuiltInTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private class SsmsLockHistoryEntry
        {
            public string Timestamp { get; set; }
            public string Server { get; set; }
            public string Database { get; set; }
            public int BlockedSpid { get; set; }
            public int BlockingSpid { get; set; }
            public string Login { get; set; }
            public string Host { get; set; }
            public string ProgramName { get; set; }
            public string WaitType { get; set; }
            public long WaitMs { get; set; }
            public string BlockedSql { get; set; }
            public string BlockingSql { get; set; }
        }

        private List<SsmsLockHistoryEntry> _ssmsLockHistory = new List<SsmsLockHistoryEntry>();
        private List<AlertaConflito> _ssmsActiveLockAlerts = new List<AlertaConflito>();
        private Dictionary<string, DateTime> _ssmsLockNotifyCooldown = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private DispatcherTimer _ssmsBgLockTimer;
        private bool _ssmsBgLockChecking = false;
        private TabControl _ssmsTransTabs;
        private TabItem _ssmsLockHistTab;
        private DataGrid _ssmsLockHistGrid;

        private class SsmsHistoryEntry
        {
            public string Timestamp { get; set; }
            public string Server { get; set; }
            public string Database { get; set; }
            public string Sql { get; set; }
            public bool Success { get; set; }
            public string Summary { get; set; }
        }

        private class SsmsBackupHistoryEntry
        {
            public string Timestamp { get; set; }
            public string Database { get; set; }
            public string FileName { get; set; }
            public string FullPath { get; set; }
            public long SizeBytes { get; set; }
            public string BackupType { get; set; }
            public string Source { get; set; }
            public DateTime SortDate { get; set; }
        }

        private class SsmsParsedBatch
        {
            public List<string> Statements = new List<string>();
            public bool HasUnterminatedTrailingSql = false;
        }

        private class SsmsResultSetInfo
        {
            public string TabTitle;
            public DataTable Table;
            public int QueryIndex;
        }

        private const string DefaultSqlBackupFolder = @"C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup";

        private SsmsViewMode _ssmsViewMode = SsmsViewMode.ToolsHome;
        private bool _ssmsPrefsLoaded = false;

        private string _ssmsServer = "";
        private bool _ssmsUseSqlAuth = false;
        private string _ssmsUser = "sa";
        private string _ssmsPassword = "";
        private bool _ssmsRememberPassword = true;
        private string _ssmsEncryptionMode = "Obrigatório";
        private bool _ssmsTrustServerCert = true;
        private string _ssmsDatabase = "master";
        private string _ssmsServerVersion = "";
        private string _ssmsBackupFolder = DefaultSqlBackupFolder;
        private List<string> _ssmsOnlineDatabases = new List<string>();

        private bool _ssmsConnected = false;
        private bool _ssmsHasSavedConn = false;
        private bool _ssmsAutoConnecting = false;
        private string _ssmsLastFeature = "menu";
        private Border _ssmsToolCardStatusBadge;
        private TextBlock _ssmsToolCardStatusText;
        private TextBlock _ssmsToolCardSubText;
        private TextBlock _ssmsToolCardOpenText;
        private bool _ssmsExecuting = false;
        private bool _ssmsBackupRunning = false;
        private SqlCommand _ssmsActiveCommand = null;
        private readonly object _ssmsCmdLock = new object();

        private List<SsmsHistoryEntry> _ssmsHistory = new List<SsmsHistoryEntry>();
        private List<SsmsResultSetInfo> _ssmsLastResults = new List<SsmsResultSetInfo>();
        private string _ssmsLastEditorText = "SELECT TOP 50 name, database_id, state_desc\r\nFROM sys.databases\r\nORDER BY name;";

        // Queries UI refs
        private ComboBox _ssmsDbCombo;
        private TextBox _ssmsEditorBox;
        private TextBlock _ssmsQueryCountBadgeText;
        private Border _ssmsQueryCountBadge;
        private Button _ssmsRunBtn;
        private Button _ssmsCancelBtn;
        private Button _ssmsExportCsvBtn;
        private TabControl _ssmsResultsTabs;
        private TextBox _ssmsMessagesBox;
        private TextBox _ssmsHistorySearchBox;
        private StackPanel _ssmsHistoryListPanel;
        private TextBlock _ssmsHistoryCountText;

        // Backup UI refs
        private ComboBox _ssmsBackupDbCombo;
        private TextBox _ssmsBackupFolderBox;
        private TextBox _ssmsBackupFileNameBox;
        private CheckBox _ssmsBackupCompressionChk;
        private Button _ssmsBackupStartBtn;
        private ProgressBar _ssmsBackupProgressBar;
        private TextBlock _ssmsBackupStatusText;
        private StackPanel _ssmsBackupHistoryListPanel;
        private TextBlock _ssmsBackupHistoryCountText;

        // Transactions UI refs
        private DispatcherTimer _ssmsTransTimer;
        private bool _ssmsTransAutoRefresh = true;
        private bool _ssmsTransOnlyActive = true;
        private bool _ssmsTransLoading = false;
        private string _ssmsTransFilterDb = "(Todos os bancos)";
        private DataGrid _ssmsTransGrid;
        private TextBox _ssmsTransSqlDetailBox;
        private TextBlock _ssmsTransActiveCountTxt;
        private TextBlock _ssmsTransBlockedCountTxt;
        private TextBlock _ssmsTransOpenCountTxt;
        private TextBlock _ssmsTransLastUpdateTxt;
        private Button _ssmsTransKillBtn;
        private int _ssmsTransSelectedSpid = 0;

        private string ObterCaminhoSsmsConnPref()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_conn.json") : null;
        }

        private string ObterCaminhoSsmsHistory()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_history.json") : null;
        }

        private string ObterCaminhoSsmsLockHistory()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ssms_lock_history.json") : null;
        }

        private static string ProtegerSenhaDpapi(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return "";
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(plainText);
                byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(enc);
            }
            catch
            {
                return "";
            }
        }

        private static string DesprotegerSenhaDpapi(string protectedBase64)
        {
            if (string.IsNullOrEmpty(protectedBase64)) return "";
            try
            {
                byte[] enc = Convert.FromBase64String(protectedBase64);
                byte[] raw = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch
            {
                return "";
            }
        }

        private static string DetectarPastaBackupPadraoLocal()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup",
                @"C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup",
                @"C:\Program Files\Microsoft SQL Server\MSSQL15.MSSQLSERVER\MSSQL\Backup",
                @"C:\Program Files\Microsoft SQL Server\MSSQL14.MSSQLSERVER\MSSQL\Backup",
                @"C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup",
                @"C:\Program Files\Microsoft SQL Server\MSSQL15.SQLEXPRESS\MSSQL\Backup"
            };
            foreach (string c in candidates)
            {
                try { if (Directory.Exists(c)) return c; } catch { }
            }
            return DefaultSqlBackupFolder;
        }

        private void CarregarSsmsPreferenciasEHistorico()
        {
            if (_ssmsPrefsLoaded) return;
            _ssmsPrefsLoaded = true;
            _ssmsServer = Environment.MachineName;
            _ssmsBackupFolder = DetectarPastaBackupPadraoLocal();

            try
            {
                string connPath = ObterCaminhoSsmsConnPref();
                if (!string.IsNullOrEmpty(connPath) && File.Exists(connPath))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    Dictionary<string, object> d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(connPath, Encoding.UTF8));
                    if (d != null)
                    {
                        if (d.ContainsKey("server") && d["server"] != null && !string.IsNullOrWhiteSpace(d["server"].ToString()))
                        {
                            _ssmsServer = d["server"].ToString().Trim();
                        }
                        if (d.ContainsKey("useSqlAuth") && d["useSqlAuth"] != null)
                            _ssmsUseSqlAuth = Convert.ToBoolean(d["useSqlAuth"]);
                        if (d.ContainsKey("user") && d["user"] != null)
                            _ssmsUser = d["user"].ToString().Trim();
                        if (d.ContainsKey("rememberPassword") && d["rememberPassword"] != null)
                            _ssmsRememberPassword = Convert.ToBoolean(d["rememberPassword"]);
                        if (_ssmsRememberPassword && d.ContainsKey("passwordEnc") && d["passwordEnc"] != null)
                            _ssmsPassword = DesprotegerSenhaDpapi(d["passwordEnc"].ToString());
                        if (d.ContainsKey("encryption") && d["encryption"] != null && !string.IsNullOrWhiteSpace(d["encryption"].ToString()))
                            _ssmsEncryptionMode = d["encryption"].ToString().Trim();
                        if (d.ContainsKey("trustCert") && d["trustCert"] != null)
                            _ssmsTrustServerCert = Convert.ToBoolean(d["trustCert"]);
                        if (d.ContainsKey("database") && d["database"] != null && !string.IsNullOrWhiteSpace(d["database"].ToString()))
                            _ssmsDatabase = d["database"].ToString().Trim();
                        if (d.ContainsKey("backupFolder") && d["backupFolder"] != null && !string.IsNullOrWhiteSpace(d["backupFolder"].ToString()))
                            _ssmsBackupFolder = d["backupFolder"].ToString().Trim();
                        if (d.ContainsKey("lastFeature") && d["lastFeature"] != null && !string.IsNullOrWhiteSpace(d["lastFeature"].ToString()))
                            _ssmsLastFeature = d["lastFeature"].ToString().Trim().ToLowerInvariant();
                        if (d.ContainsKey("hasSavedConnection") && d["hasSavedConnection"] != null)
                        {
                            _ssmsHasSavedConn = Convert.ToBoolean(d["hasSavedConnection"]);
                        }
                        else
                        {
                            // Retrocompatibilidade: se ja existe ssms_conn.json com servidor e credenciais validas, conecta automatico
                            _ssmsHasSavedConn = !string.IsNullOrWhiteSpace(_ssmsServer) &&
                                (!_ssmsUseSqlAuth || (_ssmsRememberPassword && !string.IsNullOrEmpty(_ssmsPassword)));
                        }
                    }
                }
            }
            catch { }

            try
            {
                string histPath = ObterCaminhoSsmsHistory();
                if (!string.IsNullOrEmpty(histPath) && File.Exists(histPath))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    js.MaxJsonLength = 10 * 1024 * 1024;
                    List<SsmsHistoryEntry> loaded = js.Deserialize<List<SsmsHistoryEntry>>(File.ReadAllText(histPath, Encoding.UTF8));
                    if (loaded != null)
                        _ssmsHistory = loaded;
                }
            }
            catch { }

            try
            {
                string lockPath = ObterCaminhoSsmsLockHistory();
                if (!string.IsNullOrEmpty(lockPath) && File.Exists(lockPath))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    js.MaxJsonLength = 10 * 1024 * 1024;
                    List<SsmsLockHistoryEntry> loadedLocks = js.Deserialize<List<SsmsLockHistoryEntry>>(File.ReadAllText(lockPath, Encoding.UTF8));
                    if (loadedLocks != null)
                        _ssmsLockHistory = loadedLocks;
                }
            }
            catch { }
        }

        private void SalvarSsmsLockHistoricoAsync()
        {
            List<SsmsLockHistoryEntry> snap = new List<SsmsLockHistoryEntry>(_ssmsLockHistory.Take(200));
            string lockPath = ObterCaminhoSsmsLockHistory();
            if (string.IsNullOrEmpty(lockPath)) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    js.MaxJsonLength = 10 * 1024 * 1024;
                    File.WriteAllText(lockPath, js.Serialize(snap), Encoding.UTF8);
                }
                catch { }
            });
        }

        private void AdicionarAlertasLocksSqlAtivos()
        {
            if (_ssmsActiveLockAlerts == null || _ssmsActiveLockAlerts.Count == 0) return;
            foreach (AlertaConflito al in _ssmsActiveLockAlerts)
            {
                if (al != null && !_alertasAtivos.Any(x => string.Equals(x.Titulo, al.Titulo, StringComparison.OrdinalIgnoreCase)))
                    _alertasAtivos.Add(al);
            }
        }

        private void IniciarMonitorLocksBackgroundSsms()
        {
            if (_ssmsBgLockTimer != null) return;
            _ssmsBgLockTimer = new DispatcherTimer();
            _ssmsBgLockTimer.Interval = TimeSpan.FromSeconds(15);
            _ssmsBgLockTimer.Tick += delegate
            {
                if (_ssmsConnected && !_ssmsBgLockChecking && !(_currentTab == HubActiveTab.Ferramentas && _ssmsViewMode == SsmsViewMode.SsmsTransactions && _ssmsTransAutoRefresh))
                {
                    VerificarLocksBackgroundSsmsAsync();
                }
            };
            _ssmsBgLockTimer.Start();
        }

        private void VerificarLocksBackgroundSsmsAsync()
        {
            if (!_ssmsConnected || _ssmsBgLockChecking) return;
            _ssmsBgLockChecking = true;

            string srv = _ssmsServer;
            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<SsmsLockHistoryEntry> detected = new List<SsmsLockHistoryEntry>();
                bool queryOk = false;
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        string sql = @"
                            SELECT TOP 50
                                r.session_id AS BlockedSpid,
                                r.blocking_session_id AS BlockingSpid,
                                ISNULL(DB_NAME(ISNULL(r.database_id, s.database_id)), '-') AS Banco,
                                ISNULL(s.login_name, '-') AS Login,
                                ISNULL(s.host_name, '-') AS Host,
                                ISNULL(s.program_name, '-') AS Programa,
                                ISNULL(r.wait_type, '-') AS WaitType,
                                ISNULL(r.wait_time, 0) AS WaitMs,
                                ISNULL(SUBSTRING(t.text,
                                    (CASE WHEN r.statement_start_offset > 0 THEN r.statement_start_offset / 2 + 1 ELSE 1 END),
                                    (CASE WHEN r.statement_end_offset > 0 THEN (r.statement_end_offset - r.statement_start_offset) / 2 + 1 ELSE LEN(t.text) END)
                                ), '') AS BlockedSql,
                                ISNULL(bt.text, '') AS BlockingSql
                            FROM sys.dm_exec_requests r
                            INNER JOIN sys.dm_exec_sessions s ON r.session_id = s.session_id
                            OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) t
                            LEFT JOIN sys.dm_exec_connections bc ON bc.session_id = r.blocking_session_id
                            OUTER APPLY sys.dm_exec_sql_text(bc.most_recent_sql_handle) bt
                            WHERE s.is_user_process = 1
                              AND r.blocking_session_id > 0
                              AND r.session_id <> @@SPID;";

                        using (SqlCommand cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 6;
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                string ts = DateTime.Now.ToString("dd/MM HH:mm:ss");
                                while (rdr.Read())
                                {
                                    SsmsLockHistoryEntry item = new SsmsLockHistoryEntry();
                                    item.Timestamp = ts;
                                    item.Server = srv ?? "";
                                    item.BlockedSpid = rdr.IsDBNull(0) ? 0 : Convert.ToInt32(rdr.GetValue(0));
                                    item.BlockingSpid = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                                    item.Database = rdr.IsDBNull(2) ? "-" : Convert.ToString(rdr.GetValue(2));
                                    item.Login = rdr.IsDBNull(3) ? "-" : Convert.ToString(rdr.GetValue(3));
                                    item.Host = rdr.IsDBNull(4) ? "-" : Convert.ToString(rdr.GetValue(4));
                                    item.ProgramName = rdr.IsDBNull(5) ? "-" : Convert.ToString(rdr.GetValue(5));
                                    item.WaitType = rdr.IsDBNull(6) ? "-" : Convert.ToString(rdr.GetValue(6));
                                    item.WaitMs = rdr.IsDBNull(7) ? 0 : Convert.ToInt64(rdr.GetValue(7));
                                    item.BlockedSql = rdr.IsDBNull(8) ? "" : Convert.ToString(rdr.GetValue(8)).Trim();
                                    item.BlockingSql = rdr.IsDBNull(9) ? "" : Convert.ToString(rdr.GetValue(9)).Trim();
                                    detected.Add(item);
                                }
                            }
                        }
                        queryOk = true;
                    }
                }
                catch { }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsBgLockChecking = false;
                    if (queryOk)
                        ProcessarLocksDetectadosSsms(detected);
                }));
            });
        }

        private void ProcessarLocksDetectadosSsms(List<SsmsLockHistoryEntry> detected)
        {
            if (detected == null) detected = new List<SsmsLockHistoryEntry>();
            DateTime nowUtc = DateTime.UtcNow;

            bool hadActiveAlerts = (_ssmsActiveLockAlerts.Count > 0);
            _ssmsActiveLockAlerts.Clear();

            bool historyChanged = false;
            List<SsmsLockHistoryEntry> newlyNotified = new List<SsmsLockHistoryEntry>();

            foreach (SsmsLockHistoryEntry lk in detected)
            {
                if (lk == null || lk.BlockingSpid <= 0) continue;

                string key = string.Format("{0}|{1}|{2}|{3}", lk.Server, lk.Database, lk.BlockedSpid, lk.BlockingSpid);
                DateTime lastNotified;
                bool isNewOrExpired = (!_ssmsLockNotifyCooldown.TryGetValue(key, out lastNotified) || (nowUtc - lastNotified).TotalSeconds >= 60);

                AlertaConflito al = new AlertaConflito();
                al.Categoria = "SqlLock";
                al.Titulo = string.Format("Lock SQL Server: SPID {0} bloqueado por SPID {1}", lk.BlockedSpid, lk.BlockingSpid);
                string sqlPreview = !string.IsNullOrWhiteSpace(lk.BlockedSql)
                    ? (lk.BlockedSql.Length > 140 ? lk.BlockedSql.Substring(0, 140) + "..." : lk.BlockedSql)
                    : "(sem SQL capturado)";
                al.Descricao = string.Format("Servidor: {0} • Banco: [{1}] • Wait: {2} ({3} ms) • Login: {4} • Programa: {5}\nSQL bloqueado: {6}",
                    lk.Server, lk.Database, lk.WaitType, lk.WaitMs, lk.Login, lk.ProgramName, sqlPreview);
                _ssmsActiveLockAlerts.Add(al);

                if (isNewOrExpired)
                {
                    _ssmsLockNotifyCooldown[key] = nowUtc;
                    _ssmsLockHistory.Insert(0, lk);
                    if (_ssmsLockHistory.Count > 200)
                        _ssmsLockHistory.RemoveRange(200, _ssmsLockHistory.Count - 200);
                    RegistrarEventoHistoricoMonitoramento("Lock", lk.Database ?? lk.Server,
                        string.Format("Lock detectado no banco: SPID {0} bloqueado por SPID {1} ({2} • {3} ms • {4}).",
                            lk.BlockedSpid, lk.BlockingSpid, lk.WaitType, lk.WaitMs, lk.Login));
                    historyChanged = true;
                    newlyNotified.Add(lk);
                }
            }

            if (historyChanged)
            {
                SalvarSsmsLockHistoricoAsync();
                AtualizarGridHistoricoLocksSsms();
            }

            if (_ssmsActiveLockAlerts.Count > 0 || hadActiveAlerts)
            {
                RecalcularAlertas();
            }

            if (newlyNotified.Count > 0)
            {
                SsmsLockHistoryEntry first = newlyNotified[0];
                string msg = newlyNotified.Count == 1
                    ? string.Format("SPID {0} bloqueado por SPID {1} em [{2}] ({3} • {4} ms).",
                        first.BlockedSpid, first.BlockingSpid, first.Database, first.WaitType, first.WaitMs)
                    : string.Format("{0} locks ativos detectados (ex: SPID {1} bloqueado por SPID {2} em [{3}]).",
                        newlyNotified.Count, first.BlockedSpid, first.BlockingSpid, first.Database);

                NotificarWindows("⚠ Lock Detectado no SQL Server", msg, System.Windows.Forms.ToolTipIcon.Warning, true);
            }
        }

        private void SalvarSsmsConexaoPref()
        {
            try
            {
                string connPath = ObterCaminhoSsmsConnPref();
                if (string.IsNullOrEmpty(connPath)) return;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["server"] = _ssmsServer ?? Environment.MachineName;
                d["useSqlAuth"] = _ssmsUseSqlAuth;
                d["user"] = _ssmsUser ?? "";
                d["rememberPassword"] = _ssmsRememberPassword;
                d["passwordEnc"] = (_ssmsUseSqlAuth && _ssmsRememberPassword) ? ProtegerSenhaDpapi(_ssmsPassword) : "";
                d["encryption"] = _ssmsEncryptionMode ?? "Obrigatório";
                d["trustCert"] = _ssmsTrustServerCert;
                d["database"] = _ssmsDatabase ?? "master";
                d["backupFolder"] = _ssmsBackupFolder ?? DefaultSqlBackupFolder;
                d["hasSavedConnection"] = _ssmsHasSavedConn;
                d["lastFeature"] = string.IsNullOrWhiteSpace(_ssmsLastFeature) ? "menu" : _ssmsLastFeature;
                JavaScriptSerializer js = new JavaScriptSerializer();
                File.WriteAllText(connPath, js.Serialize(d), Encoding.UTF8);
            }
            catch { }
        }

        private void SalvarSsmsHistorico()
        {
            try
            {
                string histPath = ObterCaminhoSsmsHistory();
                if (string.IsNullOrEmpty(histPath)) return;
                if (_ssmsHistory.Count > 100)
                    _ssmsHistory = _ssmsHistory.Take(100).ToList();
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = 10 * 1024 * 1024;
                File.WriteAllText(histPath, js.Serialize(_ssmsHistory), Encoding.UTF8);
            }
            catch { }
        }

        private void PararTimerTransacoesSsms()
        {
            if (_ssmsTransTimer != null)
            {
                _ssmsTransTimer.Stop();
                _ssmsTransTimer = null;
            }
        }

        private List<string> ObterServidoresSqlSugeridos()
        {
            List<string> servers = new List<string>();
            Action<string> addUnique = delegate(string s)
            {
                string t = (s ?? "").Trim();
                if (!string.IsNullOrEmpty(t) && !servers.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                    servers.Add(t);
            };

            addUnique(_ssmsServer);
            addUnique(Environment.MachineName);
            addUnique("localhost");
            addUnique(@".\SQLEXPRESS");
            addUnique("(local)");
            addUnique("127.0.0.1");

            if (_dbAccessConfig != null && _dbAccessConfig.Environments != null)
            {
                foreach (DbAccessEnvironment env in _dbAccessConfig.Environments)
                {
                    if (env != null && !string.IsNullOrWhiteSpace(env.Server))
                        addUnique(env.Server);
                }
            }
            return servers;
        }

        private string ConstruirConnectionStringSsms(string server, bool useSqlAuth, string user, string pass, string database, string encMode, bool trustCert)
        {
            SqlConnectionStringBuilder csb = new SqlConnectionStringBuilder();
            csb.DataSource = string.IsNullOrWhiteSpace(server) ? Environment.MachineName : server.Trim();
            csb.InitialCatalog = string.IsNullOrWhiteSpace(database) ? "master" : database.Trim();
            csb.ConnectTimeout = 8;
            csb.Encrypt = !string.Equals(encMode, "Opcional", StringComparison.OrdinalIgnoreCase);
            csb.TrustServerCertificate = trustCert;
            csb.ApplicationName = "TOTVSHub SSMS";
            if (useSqlAuth)
            {
                csb.IntegratedSecurity = false;
                csb.UserID = (user ?? "").Trim();
                csb.Password = pass ?? "";
            }
            else
            {
                csb.IntegratedSecurity = true;
            }
            return csb.ConnectionString;
        }

        // ====================================================================
        //  TELA PRINCIPAL DA ABA FERRAMENTAS
        // ====================================================================
        private void ShowFerramentasView()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            CarregarSsmsPreferenciasEHistorico();

            if (_ssmsViewMode == SsmsViewMode.ApiTester)
            {
                ShowApiTesterView();
                return;
            }
            if (_ssmsViewMode == SsmsViewMode.SsmsMenu && _ssmsConnected)
            {
                ShowSsmsHubView();
                return;
            }
            if (_ssmsViewMode == SsmsViewMode.SsmsQueries && _ssmsConnected)
            {
                ShowSsmsQueriesView();
                return;
            }
            if (_ssmsViewMode == SsmsViewMode.SsmsBackup && _ssmsConnected)
            {
                ShowSsmsBackupView();
                return;
            }
            if (_ssmsViewMode == SsmsViewMode.SsmsTransactions && _ssmsConnected)
            {
                ShowSsmsTransactionsView();
                return;
            }

            _ssmsViewMode = SsmsViewMode.ToolsHome;

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            CarregarFerramentasCustomizadas();

            Border subBar = new Border();
            subBar.Background = UiTheme.BgWindow;
            subBar.Padding = new Thickness(20, 16, 20, 10);

            DockPanel subBarDock = new DockPanel();

            StackPanel subBarRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button btnNewTool = UiTheme.CreateActionButton("+ Nova ferramenta", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnNewTool.Height = 34;
            btnNewTool.Padding = new Thickness(12, 0, 12, 0);
            btnNewTool.Margin = new Thickness(0, 0, 8, 0);
            btnNewTool.ToolTip = "Incluir um aplicativo do Windows (.exe, .bat, .lnk) ou link como card em Ferramentas";
            btnNewTool.Click += delegate { AbrirModalCriarOuEditarFerramenta(null); };
            subBarRight.Children.Add(btnNewTool);

            StackPanel restoreToolContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement rIcon = UiTheme.CreateRestartIcon(UiTheme.TextPrimary, 12);
            FrameworkElement feRIcon = rIcon as FrameworkElement;
            if (feRIcon != null) feRIcon.Margin = new Thickness(0, 0, 6, 0);
            restoreToolContent.Children.Add(rIcon);
            restoreToolContent.Children.Add(new TextBlock
            {
                Text = "Restaurar padrão",
                Foreground = UiTheme.TextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button btnRestoreTools = UiTheme.CreateActionButton(restoreToolContent, UiTheme.NeutralBtnHex, "#D97706");
            btnRestoreTools.Height = 34;
            btnRestoreTools.Padding = new Thickness(11, 0, 11, 0);
            btnRestoreTools.ToolTip = "Restaurar os cards padrão de Ferramentas e remover atalhos personalizados";
            btnRestoreTools.Click += delegate { RestaurarFerramentasPadrao(); };
            subBarRight.Children.Add(btnRestoreTools);

            DockPanel.SetDock(subBarRight, Dock.Right);
            subBarDock.Children.Add(subBarRight);

            StackPanel headerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            headerStack.Children.Add(new TextBlock
            {
                Text = "Ferramentas Integradas",
                Foreground = UiTheme.TextPrimary,
                FontSize = 16,
                FontWeight = FontWeights.Bold
            });
            headerStack.Children.Add(new TextBlock
            {
                Text = "Utilitários integrados e atalhos para executáveis do Windows para agilizar o dia a dia",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0)
            });
            subBarDock.Children.Add(headerStack);

            subBar.Child = subBarDock;
            Grid.SetRow(subBar, 1);
            rootGrid.Children.Add(subBar);

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(20, 6, 20, 24)
            };

            WrapPanel toolsWrap = new WrapPanel { Orientation = Orientation.Horizontal };

            // Card principal: SSMS (com icone moderno SSMS 21 Fluent azul/ciano)
            Border ssmsCard = new Border();
            ssmsCard.Width = 370;
            ssmsCard.MinHeight = 176;
            ssmsCard.Background = UiTheme.BgCard;
            ssmsCard.BorderBrush = UiTheme.BorderSubtle;
            ssmsCard.BorderThickness = new Thickness(1);
            ssmsCard.CornerRadius = new CornerRadius(12);
            ssmsCard.Padding = new Thickness(18, 16, 18, 16);
            ssmsCard.Margin = new Thickness(0, 0, 14, 14);
            ssmsCard.Cursor = Cursors.Hand;

            Brush ssmsAccent = UiTheme.BrushFromHex("#38BDF8");
            ssmsCard.MouseEnter += delegate
            {
                ssmsCard.BorderBrush = ssmsAccent;
                ssmsCard.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#131C2E" : "#F8FAFC");
            };
            ssmsCard.MouseLeave += delegate
            {
                ssmsCard.BorderBrush = UiTheme.BorderSubtle;
                ssmsCard.Background = UiTheme.BgCard;
            };

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel();

            Border iconBox = new Border();
            iconBox.Width = 52;
            iconBox.Height = 52;
            iconBox.CornerRadius = new CornerRadius(12);
            iconBox.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#0D1526" : "#EFF6FF");
            iconBox.BorderBrush = UiTheme.BrushFromHex("#2563EB");
            iconBox.BorderThickness = new Thickness(1.2);
            iconBox.Margin = new Thickness(0, 0, 14, 0);
            iconBox.Child = CriarIconeOficialSsms(34);
            DockPanel.SetDock(iconBox, Dock.Left);
            topRow.Children.Add(iconBox);

            StackPanel ssmsRightTop = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top
            };

            Border statusBadge = new Border();
            statusBadge.Background = _ssmsConnected ? UiTheme.BrushFromHex("#064E3B") : UiTheme.TagBg;
            statusBadge.BorderBrush = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.BorderSubtle;
            statusBadge.BorderThickness = new Thickness(1);
            statusBadge.CornerRadius = new CornerRadius(8);
            statusBadge.Padding = new Thickness(8, 2, 8, 2);
            statusBadge.VerticalAlignment = VerticalAlignment.Center;
            TextBlock statusBadgeTxt = new TextBlock
            {
                Text = _ssmsConnected ? "● Conectado" : (_ssmsHasSavedConn ? "● Reconexão automática" : "SQL Server"),
                Foreground = _ssmsConnected ? UiTheme.AccentGreen : UiTheme.AccentLightBlue,
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            statusBadge.Child = statusBadgeTxt;
            _ssmsToolCardStatusBadge = statusBadge;
            _ssmsToolCardStatusText = statusBadgeTxt;
            ssmsRightTop.Children.Add(statusBadge);

            Button btnSsmsDots = UiTheme.CreateFramelessIconButton(
                UiTheme.CreateThreeDotsIcon(UiTheme.TextSecondary, 15),
                "Mais opções do SQL Server (SSMS)");
            btnSsmsDots.Margin = new Thickness(6, 0, 0, 0);
            btnSsmsDots.Padding = new Thickness(4, 2, 4, 2);
            btnSsmsDots.VerticalAlignment = VerticalAlignment.Center;

            ContextMenu ssmsDotsMenu = UiTheme.CreateDarkContextMenu();
            ssmsDotsMenu.Items.Add(UiTheme.CreateDarkMenuItem(
                "Reiniciar banco de dados (SQL Server)",
                UiTheme.CreateRestartIcon(UiTheme.AccentAmber, 14),
                delegate { ReiniciarServicoSqlServerAsync(); }));
            ssmsDotsMenu.Items.Add(UiTheme.CreateDarkMenuItem(
                "Configurar conexão",
                UiTheme.CreatePencilIcon(UiTheme.TextSecondary, 14),
                delegate { AbrirFluxoSsms(true); }));
            btnSsmsDots.ContextMenu = ssmsDotsMenu;
            btnSsmsDots.Click += delegate(object s, RoutedEventArgs ev)
            {
                ev.Handled = true;
                ssmsDotsMenu.PlacementTarget = btnSsmsDots;
                ssmsDotsMenu.Placement = PlacementMode.Bottom;
                ssmsDotsMenu.IsOpen = true;
            };
            ssmsRightTop.Children.Add(btnSsmsDots);

            DockPanel.SetDock(ssmsRightTop, Dock.Right);
            topRow.Children.Add(ssmsRightTop);

            StackPanel titleCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleCol.Children.Add(new TextBlock
            {
                Text = "SQL Server (SSMS)",
                Foreground = UiTheme.TextPrimary,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold
            });
            TextBlock subTxt = new TextBlock
            {
                Text = _ssmsConnected
                    ? ("Conectado em " + _ssmsServer)
                    : (_ssmsHasSavedConn ? ("Servidor salvo: " + _ssmsServer) : "Queries • Backup (.bak) • Transações e locks"),
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            };
            _ssmsToolCardSubText = subTxt;
            titleCol.Children.Add(subTxt);
            topRow.Children.Add(titleCol);
            Grid.SetRow(topRow, 0);
            cardGrid.Children.Add(topRow);

            TextBlock desc = new TextBlock
            {
                Text = "Conecte ao SQL Server com a tela oficial de logon, faça backups (.bak) com histórico e tamanho em disco, execute queries SQL com histórico e monitore transações ao vivo.",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 12)
            };
            Grid.SetRow(desc, 1);
            cardGrid.Children.Add(desc);

            DockPanel footer = new DockPanel();
            TextBlock histSummary = new TextBlock
            {
                Text = string.Format("{0} {1} no histórico", _ssmsHistory.Count, _ssmsHistory.Count == 1 ? "query" : "queries"),
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(histSummary, Dock.Left);
            footer.Children.Add(histSummary);
            _ssmsToolCardOpenText = null;

            Grid.SetRow(footer, 2);
            cardGrid.Children.Add(footer);

            ssmsCard.Child = cardGrid;
            ssmsCard.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                if (OrigemDentroDeBotao(ev.OriginalSource as DependencyObject, ssmsCard))
                    return;
                AbrirFluxoSsms(false);
            };

            toolsWrap.Children.Add(ssmsCard);

            // Card 2: Visual Studio Code (ferramenta nativa — nao removivel)
            Border vsCodeCard = CriarCardFerramentaAtalho(
                "Visual Studio Code",
                "IDE • TDS-VSCode & ADVPL / TLPP",
                "Abra o Visual Studio Code diretamente pelo TOTVSHub para editar, compilar e depurar fontes Protheus.",
                "IDE",
                "#007ACC",
                UiTheme.IsDark ? "#0C1E33" : "#EFF6FF",
                "#007ACC",
                CriarIconeOficialVsCode(34),
                "Aplicativo local",
                "Abrir VS Code →",
                delegate { AbrirVsCodePorFerramentas(); },
                null,
                null,
                null);
            toolsWrap.Children.Add(vsCodeCard);

            // Card 3: Azure DevOps (Protheus Padrao — ferramenta nativa — nao removivel)
            Border azureCard = CriarCardFerramentaAtalho(
                "Azure DevOps",
                "Protheus Padrão • Repositórios & Boards",
                "Acesse o portal Azure DevOps do Protheus Padrão (totvstfs.visualstudio.com/Protheus_Padrao) no navegador.",
                "Cloud / Git",
                "#0078D4",
                UiTheme.IsDark ? "#0A1E36" : "#E0F2FE",
                "#0078D4",
                CriarIconeOficialAzure(34),
                "totvstfs.visualstudio.com",
                "Abrir Azure →",
                delegate
                {
                    RegistrarUsoFuncionalidade("abriu Azure DevOps por Ferramentas");
                    AbrirNavegadorPadraoDoSistema("https://totvstfs.visualstudio.com/Protheus_Padrao/");
                },
                null,
                null,
                null);
            toolsWrap.Children.Add(azureCard);

            // Card 4: TOTVS ContentMaker (ferramenta nativa — nao removivel)
            Border contentMakerCard = CriarCardFerramentaAtalho(
                "TOTVS ContentMaker",
                "Documentação • Conteúdo TOTVS",
                "Editor automático de How To e Webinar com disparo facilitado à governança e thumbnail.",
                "TOTVS",
                "#00C8EE",
                UiTheme.IsDark ? "#07212E" : "#ECFEFF",
                "#00C8EE",
                CriarIconeTotvsContentMaker(36),
                "contentmaker.totvs.io",
                "Abrir ContentMaker →",
                delegate
                {
                    RegistrarUsoFuncionalidade("abriu TOTVS ContentMaker por Ferramentas");
                    AbrirNavegadorPadraoDoSistema("http://contentmaker.totvs.io/");
                },
                null,
                null,
                null);
            toolsWrap.Children.Add(contentMakerCard);

            // Card 5: TOTVS Scope (ferramenta nativa — nao removivel)
            Border scopeCard = CriarCardFerramentaAtalho(
                "TOTVS Scope",
                "Logs • Leitor de Todos os Logs",
                "Leitor de todos os logs do Protheus (travas, MSRLOCK, erros e operações) diretamente no navegador.",
                "TOTVS",
                "#FF7A00",
                UiTheme.IsDark ? "#2A1608" : "#FFF7ED",
                "#FF7A00",
                CriarIconeTotvsScope(36),
                "scope.totvs.io",
                "Abrir Scope →",
                delegate
                {
                    RegistrarUsoFuncionalidade("abriu TOTVS Scope por Ferramentas");
                    AbrirNavegadorPadraoDoSistema("https://scope.totvs.io/home");
                },
                null,
                null,
                null);
            toolsWrap.Children.Add(scopeCard);

            // Card 6: TOTVSHub API Swagger (Testador de API integrado)
            Border apiTesterCard = CriarCardFerramentaAtalho(
                "TOTVSHub API Swagger",
                "HTTP • REST / Swagger / JSON",
                "Testador de API integrado",
                "API Integrada",
                "#10B981",
                UiTheme.IsDark ? "#06281E" : "#ECFDF5",
                "#10B981",
                CriarIconeApiTester(36),
                "Integrado • REST/Swagger",
                "Abrir Swagger →",
                delegate
                {
                    RegistrarUsoFuncionalidade("abriu TOTVSHub API Swagger");
                    ShowApiTesterView();
                },
                null,
                null,
                null);
            toolsWrap.Children.Add(apiTesterCard);

            // Card 7: Postman (local)
            Border postmanCard = CriarCardFerramentaAtalho(
                "Postman",
                "API • Aplicativo Local",
                "Abra o Postman instalado localmente para testar coleções, webhooks e APIs REST/SOAP do Protheus.",
                "API Local",
                "#FF6C37",
                UiTheme.IsDark ? "#2A150B" : "#FFF7ED",
                "#FF6C37",
                CriarIconeOficialPostman(36),
                "Aplicativo local",
                "Abrir Postman →",
                delegate { AbrirPostmanLocal(); },
                null,
                null,
                null);
            toolsWrap.Children.Add(postmanCard);

            // Card 8: Supportens (TOTVS)
            Border supportensCard = CriarCardFerramentaAtalho(
                "Supportens",
                "TOTVS • Hub de Suporte",
                "Acesse o portal Supportens (supportens.totvs.app/hub) diretamente no navegador.",
                "TOTVS",
                "#6366F1",
                UiTheme.IsDark ? "#171738" : "#EEF2FF",
                "#6366F1",
                CriarIconeSupportens(36),
                "supportens.totvs.app/hub",
                "Abrir Supportens →",
                delegate
                {
                    RegistrarUsoFuncionalidade("abriu Supportens por Ferramentas");
                    AbrirNavegadorPadraoDoSistema("https://supportens.totvs.app/hub");
                },
                null,
                null,
                null);
            toolsWrap.Children.Add(supportensCard);

            // Cards personalizados adicionados pelo usuario (executaveis do Windows / links)
            foreach (CustomToolEntry ct in _customTools)
            {
                CustomToolEntry capturedTool = ct;
                string accentHex = !string.IsNullOrWhiteSpace(capturedTool.AccentHex) ? capturedTool.AccentHex : "#0284C7";
                string cat = !string.IsNullOrWhiteSpace(capturedTool.Category) ? capturedTool.Category : "Aplicativo";
                bool isWeb = !string.IsNullOrWhiteSpace(capturedTool.TargetPath) &&
                    (capturedTool.TargetPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     capturedTool.TargetPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
                string fileNameOnly = isWeb
                    ? capturedTool.TargetPath
                    : (string.IsNullOrWhiteSpace(capturedTool.TargetPath) ? "" : Path.GetFileName(capturedTool.TargetPath));
                string descTxt = !string.IsNullOrWhiteSpace(capturedTool.Description)
                    ? capturedTool.Description
                    : (capturedTool.TargetPath ?? "");

                UIElement toolIcon = ExtrairIconeFerramentaWindows(capturedTool.TargetPath, UiTheme.BrushFromHex(accentHex), 34);

                Border customCard = CriarCardFerramentaAtalho(
                    capturedTool.Name,
                    string.IsNullOrWhiteSpace(fileNameOnly) ? cat : fileNameOnly,
                    descTxt,
                    cat,
                    accentHex,
                    UiTheme.IsDark ? "#0F172A" : "#F1F5F9",
                    accentHex,
                    toolIcon,
                    isWeb ? "Link web" : "Executável Windows",
                    isWeb ? "Abrir link →" : "Executar →",
                    delegate { ExecutarFerramentaCustomizada(capturedTool); },
                    delegate { AbrirModalCriarOuEditarFerramenta(capturedTool); },
                    delegate
                    {
                        if (StyledDialog.AskYesNo(this, "Remover Ferramenta",
                            string.Format("Deseja remover \"{0}\" de Ferramentas?", capturedTool.Name)))
                        {
                            _customTools.Remove(capturedTool);
                            SalvarFerramentasCustomizadas();
                            RegistrarUsoFuncionalidade("removeu ferramenta personalizada");
                            ShowFerramentasView();
                        }
                    },
                    (!isWeb && !string.IsNullOrWhiteSpace(capturedTool.TargetPath)) ? capturedTool.TargetPath : null);
                toolsWrap.Children.Add(customCard);
            }

            scroll.Content = toolsWrap;
            Grid.SetRow(scroll, 2);
            rootGrid.Children.Add(scroll);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);

            // Se ja possui conexao salva, pre-conecta em segundo plano para ja exibir conectado e abrir instantaneamente
            if (_ssmsHasSavedConn && !_ssmsConnected && !_ssmsAutoConnecting)
            {
                ConectarSsmsAutomaticoAsync(null, null);
            }
        }

        private string ObterRotuloUltimaFuncionalidadeSsms()
        {
            string f = (_ssmsLastFeature ?? "menu").Trim().ToLowerInvariant();
            if (f == "queries") return "Queries SQL";
            if (f == "backup") return "Backup (.bak)";
            if (f == "transactions") return "Transações e locks";
            return "SSMS";
        }

        private void AbrirUltimaFuncionalidadeSsms()
        {
            string f = (_ssmsLastFeature ?? "menu").Trim().ToLowerInvariant();
            if (f == "queries") ShowSsmsQueriesView();
            else if (f == "backup") ShowSsmsBackupView();
            else if (f == "transactions") ShowSsmsTransactionsView();
            else ShowSsmsHubView();
        }

        private void AtualizarBadgeCardSsmsHome(bool connecting)
        {
            if (_ssmsToolCardStatusBadge == null || _ssmsToolCardStatusText == null) return;
            if (connecting)
            {
                _ssmsToolCardStatusBadge.Background = UiTheme.TagBg;
                _ssmsToolCardStatusBadge.BorderBrush = UiTheme.AccentLightBlue;
                _ssmsToolCardStatusText.Foreground = UiTheme.AccentLightBlue;
                _ssmsToolCardStatusText.Text = "Conectando...";
                if (_ssmsToolCardOpenText != null) _ssmsToolCardOpenText.Text = "Conectando...";
            }
            else if (_ssmsConnected)
            {
                _ssmsToolCardStatusBadge.Background = UiTheme.BrushFromHex("#064E3B");
                _ssmsToolCardStatusBadge.BorderBrush = UiTheme.AccentGreen;
                _ssmsToolCardStatusText.Foreground = UiTheme.AccentGreen;
                _ssmsToolCardStatusText.Text = "● Conectado";
                if (_ssmsToolCardSubText != null) _ssmsToolCardSubText.Text = "Conectado em " + _ssmsServer;
                if (_ssmsToolCardOpenText != null) _ssmsToolCardOpenText.Text = "Abrir " + ObterRotuloUltimaFuncionalidadeSsms() + " →";
            }
            else
            {
                _ssmsToolCardStatusBadge.Background = UiTheme.TagBg;
                _ssmsToolCardStatusBadge.BorderBrush = UiTheme.BorderSubtle;
                _ssmsToolCardStatusText.Foreground = UiTheme.AccentLightBlue;
                _ssmsToolCardStatusText.Text = _ssmsHasSavedConn ? "● Reconexão automática" : "SQL Server";
                if (_ssmsToolCardSubText != null)
                    _ssmsToolCardSubText.Text = _ssmsHasSavedConn ? ("Servidor salvo: " + _ssmsServer) : "Queries • Backup (.bak) • Transações e locks";
                if (_ssmsToolCardOpenText != null)
                    _ssmsToolCardOpenText.Text = _ssmsHasSavedConn ? ("Abrir " + ObterRotuloUltimaFuncionalidadeSsms() + " →") : "Conectar ao Servidor →";
            }
        }

        private void ConectarSsmsAutomaticoAsync(Action onSuccess, Action<string> onError)
        {
            if (_ssmsAutoConnecting) return;
            if (string.IsNullOrWhiteSpace(_ssmsServer))
            {
                if (onError != null) onError("Servidor não configurado.");
                return;
            }
            if (_ssmsUseSqlAuth && string.IsNullOrEmpty(_ssmsPassword))
            {
                if (onError != null) onError("Senha não salva.");
                return;
            }

            _ssmsAutoConnecting = true;
            AtualizarBadgeCardSsmsHome(true);

            string srv = _ssmsServer;
            bool useSql = _ssmsUseSqlAuth;
            string usr = _ssmsUser;
            string pwd = _ssmsPassword;
            string encMode = _ssmsEncryptionMode;
            bool trust = _ssmsTrustServerCert;
            string connStr = ConstruirConnectionStringSsms(srv, useSql, usr, pwd, "master", encMode, trust);

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> dbs = new List<string>();
                string ver = "";
                string defaultBackupDir = null;
                string err = null;

                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        ver = conn.ServerVersion;
                        using (SqlCommand cmd = new SqlCommand("SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY name", conn))
                        {
                            cmd.CommandTimeout = 10;
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                while (rdr.Read())
                                {
                                    if (!rdr.IsDBNull(0)) dbs.Add(rdr.GetString(0));
                                }
                            }
                        }
                        try
                        {
                            using (SqlCommand cmdB = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(500))", conn))
                            {
                                cmdB.CommandTimeout = 5;
                                object bObj = cmdB.ExecuteScalar();
                                if (bObj != null && bObj != DBNull.Value && !string.IsNullOrWhiteSpace(bObj.ToString()))
                                    defaultBackupDir = bObj.ToString().Trim();
                            }
                        }
                        catch { }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsAutoConnecting = false;
                    if (!string.IsNullOrEmpty(err))
                    {
                        _ssmsConnected = false;
                        AtualizarBadgeCardSsmsHome(false);
                        if (onError != null) onError(err);
                        return;
                    }

                    _ssmsServerVersion = ver;
                    _ssmsOnlineDatabases = dbs;
                    _ssmsConnected = true;

                    if (!string.IsNullOrEmpty(defaultBackupDir) && string.Equals(_ssmsBackupFolder, DefaultSqlBackupFolder, StringComparison.OrdinalIgnoreCase))
                        _ssmsBackupFolder = defaultBackupDir;

                    if (string.IsNullOrEmpty(_ssmsDatabase) || !dbs.Any(x => string.Equals(x, _ssmsDatabase, StringComparison.OrdinalIgnoreCase)))
                    {
                        _ssmsDatabase = dbs.FirstOrDefault(x =>
                            !string.Equals(x, "master", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(x, "tempdb", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(x, "model", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(x, "msdb", StringComparison.OrdinalIgnoreCase))
                            ?? dbs.FirstOrDefault()
                            ?? "master";
                    }

                    AtualizarBadgeCardSsmsHome(false);
                    IniciarMonitorLocksBackgroundSsms();
                    if (onSuccess != null) onSuccess();
                }));
            });
        }

        private void AbrirFluxoSsms(bool forceLoginDialog)
        {
            CarregarSsmsPreferenciasEHistorico();
            if (_ssmsConnected && !forceLoginDialog)
            {
                AbrirUltimaFuncionalidadeSsms();
                return;
            }

            if (!forceLoginDialog && _ssmsHasSavedConn && (!_ssmsUseSqlAuth || !string.IsNullOrEmpty(_ssmsPassword)))
            {
                ConectarSsmsAutomaticoAsync(
                    delegate
                    {
                        AbrirUltimaFuncionalidadeSsms();
                    },
                    delegate
                    {
                        // Se falhar a reconexao automatica (ex: SQL parado ou senha alterada), abre o modal de conexao
                        if (AbrirModalConectarSqlServer())
                            AbrirUltimaFuncionalidadeSsms();
                    });
                return;
            }

            bool ok = AbrirModalConectarSqlServer();
            if (ok)
            {
                AbrirUltimaFuncionalidadeSsms();
            }
        }

        // ====================================================================
        //  MODAL "CONECTAR AO SERVIDOR" (ESTILO OFICIAL SSMS)
        // ====================================================================
        private bool AbrirModalConectarSqlServer()
        {
            CarregarSsmsPreferenciasEHistorico();

            Window dlg = new Window();
            dlg.Title = "Conectar ao Servidor";
            dlg.Owner = this;
            dlg.Width = 500;
            dlg.Height = 520;
            dlg.MinWidth = 460;
            dlg.MinHeight = 480;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border shell = new Border { Background = UiTheme.BgWindow };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Banner "SQL Server"
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Faixa laranja/azul
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Form
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Status
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // Banner "SQL Server" com icone SSMS 21
            Border banner = new Border
            {
                Background = UiTheme.BgCard,
                Padding = new Thickness(20, 16, 20, 14)
            };
            StackPanel bannerCenter = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            UIElement bannerIcon = CriarIconeOficialSsms(36);
            FrameworkElement feBi = bannerIcon as FrameworkElement;
            if (feBi != null) feBi.Margin = new Thickness(0, 0, 12, 0);
            bannerCenter.Children.Add(bannerIcon);
            bannerCenter.Children.Add(new TextBlock
            {
                Text = "SQL Server",
                Foreground = UiTheme.TextPrimary,
                FontSize = 24,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            banner.Child = bannerCenter;
            Grid.SetRow(banner, 0);
            root.Children.Add(banner);

            // Linha degradê caracteristica do SSMS (laranja -> azul)
            Border accentStripe = new Border
            {
                Height = 3,
                Background = new LinearGradientBrush(Color.FromRgb(249, 115, 22), Color.FromRgb(56, 189, 248), 0)
            };
            Grid.SetRow(accentStripe, 1);
            root.Children.Add(accentStripe);

            // Formulario Logon + Seguranca de Conexao
            ScrollViewer formScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(22, 16, 22, 10)
            };

            StackPanel formStack = new StackPanel();

            // Helper de titulo de secao com linha horizontal
            Func<string, UIElement> makeSectionLine = delegate(string secTitle)
            {
                Grid sg = new Grid { Margin = new Thickness(0, 4, 0, 10) };
                sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                TextBlock tb = new TextBlock
                {
                    Text = secTitle,
                    Foreground = UiTheme.AccentLightBlue,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Border line = new Border
                {
                    Height = 1,
                    Background = UiTheme.BorderSubtle,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tb, 0);
                Grid.SetColumn(line, 1);
                sg.Children.Add(tb);
                sg.Children.Add(line);
                return sg;
            };

            Func<string, UIElement, UIElement> makeFormRow = delegate(string labelText, UIElement ctrl)
            {
                Grid rg = new Grid { Margin = new Thickness(0, 0, 0, 9) };
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                TextBlock lbl = new TextBlock
                {
                    Text = labelText,
                    Foreground = UiTheme.TextSecondary,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Grid.SetColumn(lbl, 0);
                Grid.SetColumn(ctrl, 1);
                rg.Children.Add(lbl);
                rg.Children.Add(ctrl);
                return rg;
            };

            formStack.Children.Add(makeSectionLine("Servidor"));

            ComboBox cbServerType = new ComboBox { Height = 28, FontSize = 12, IsEnabled = false };
            cbServerType.Items.Add("Mecanismo de Banco de Dados");
            cbServerType.SelectedIndex = 0;
            formStack.Children.Add(makeFormRow("Tipo de servidor:", cbServerType));

            ComboBox cbServerName = new ComboBox { Height = 28, FontSize = 12, IsEditable = true };
            foreach (string s in ObterServidoresSqlSugeridos())
                cbServerName.Items.Add(s);
            cbServerName.Text = !string.IsNullOrWhiteSpace(_ssmsServer) ? _ssmsServer : Environment.MachineName;
            formStack.Children.Add(makeFormRow("Nome do servidor:", cbServerName));

            ComboBox cbAuth = new ComboBox { Height = 28, FontSize = 12 };
            cbAuth.Items.Add("Autenticação do Windows");
            cbAuth.Items.Add("Autenticação do SQL Server");
            cbAuth.SelectedIndex = _ssmsUseSqlAuth ? 1 : 0;
            formStack.Children.Add(makeFormRow("Autenticação:", cbAuth));

            TextBox txtLogon = new TextBox
            {
                Height = 28,
                FontSize = 12,
                Text = _ssmsUser ?? "",
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 4, 8, 4),
                IsEnabled = _ssmsUseSqlAuth
            };
            formStack.Children.Add(makeFormRow("   Logon:", txtLogon));

            PasswordBox txtSenha = new PasswordBox
            {
                Height = 28,
                FontSize = 12,
                Password = _ssmsPassword ?? "",
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 4, 8, 4),
                IsEnabled = _ssmsUseSqlAuth
            };
            formStack.Children.Add(makeFormRow("   Senha:", txtSenha));

            CheckBox chkRemember = new CheckBox
            {
                Content = "Lembrar senha",
                IsChecked = _ssmsRememberPassword,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                IsEnabled = _ssmsUseSqlAuth,
                Margin = new Thickness(155, 0, 0, 12)
            };
            formStack.Children.Add(chkRemember);

            cbAuth.SelectionChanged += delegate
            {
                bool isSql = (cbAuth.SelectedIndex == 1);
                txtLogon.IsEnabled = isSql;
                txtSenha.IsEnabled = isSql;
                chkRemember.IsEnabled = isSql;
            };

            formStack.Children.Add(makeSectionLine("Segurança de Conexão"));

            ComboBox cbEncrypt = new ComboBox { Height = 28, FontSize = 12 };
            cbEncrypt.Items.Add("Obrigatório");
            cbEncrypt.Items.Add("Opcional");
            cbEncrypt.SelectedIndex = string.Equals(_ssmsEncryptionMode, "Opcional", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            formStack.Children.Add(makeFormRow("Criptografia:", cbEncrypt));

            CheckBox chkTrustCert = new CheckBox
            {
                Content = "Certificado do Servidor Confiável",
                IsChecked = _ssmsTrustServerCert,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(155, 2, 0, 6)
            };
            formStack.Children.Add(chkTrustCert);

            formScroll.Content = formStack;
            Grid.SetRow(formScroll, 2);
            root.Children.Add(formScroll);

            // Status de conexao no modal
            TextBlock txtConnStatus = new TextBlock
            {
                Text = "",
                Foreground = UiTheme.AccentLightBlue,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(22, 2, 22, 8),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(txtConnStatus, 3);
            root.Children.Add(txtConnStatus);

            // Footer
            Border footerBar = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 12, 20, 12)
            };
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            bool connectedOk = false;
            bool isConnecting = false;

            Button btnConnect = UiTheme.CreateActionButton("Conectar", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnConnect.Height = 32;
            btnConnect.Padding = new Thickness(20, 0, 20, 0);
            btnConnect.Margin = new Thickness(0, 0, 8, 0);

            Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCancel.Height = 32;
            btnCancel.Padding = new Thickness(16, 0, 16, 0);
            btnCancel.Click += delegate { dlg.Close(); };

            Action doConnect = delegate
            {
                if (isConnecting) return;
                string srv = (cbServerName.Text ?? "").Trim();
                if (string.IsNullOrEmpty(srv)) srv = Environment.MachineName;
                bool useSql = (cbAuth.SelectedIndex == 1);
                string usr = (txtLogon.Text ?? "").Trim();
                string pwd = txtSenha.Password ?? "";
                bool remember = (chkRemember.IsChecked == true);
                string encMode = cbEncrypt.SelectedItem != null ? cbEncrypt.SelectedItem.ToString() : "Obrigatório";
                bool trust = (chkTrustCert.IsChecked == true);

                isConnecting = true;
                btnConnect.IsEnabled = false;
                btnConnect.Content = "Conectando...";
                txtConnStatus.Text = "Testando conexão com " + srv + "...";
                txtConnStatus.Foreground = UiTheme.AccentLightBlue;
                txtConnStatus.Visibility = Visibility.Visible;

                string connStr = ConstruirConnectionStringSsms(srv, useSql, usr, pwd, "master", encMode, trust);

                ThreadPool.QueueUserWorkItem(delegate
                {
                    List<string> dbs = new List<string>();
                    string ver = "";
                    string defaultBackupDir = null;
                    string err = null;

                    try
                    {
                        using (SqlConnection conn = new SqlConnection(connStr))
                        {
                            conn.Open();
                            ver = conn.ServerVersion;
                            using (SqlCommand cmd = new SqlCommand("SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' ORDER BY name", conn))
                            {
                                cmd.CommandTimeout = 10;
                                using (SqlDataReader rdr = cmd.ExecuteReader())
                                {
                                    while (rdr.Read())
                                    {
                                        if (!rdr.IsDBNull(0)) dbs.Add(rdr.GetString(0));
                                    }
                                }
                            }
                            try
                            {
                                using (SqlCommand cmdB = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(500))", conn))
                                {
                                    cmdB.CommandTimeout = 5;
                                    object bObj = cmdB.ExecuteScalar();
                                    if (bObj != null && bObj != DBNull.Value && !string.IsNullOrWhiteSpace(bObj.ToString()))
                                        defaultBackupDir = bObj.ToString().Trim();
                                }
                            }
                            catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        err = ex.Message;
                    }

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        isConnecting = false;
                        btnConnect.IsEnabled = true;
                        btnConnect.Content = "Conectar";

                        if (!string.IsNullOrEmpty(err))
                        {
                            txtConnStatus.Text = "Erro: " + err;
                            txtConnStatus.Foreground = UiTheme.AccentRed;
                            txtConnStatus.Visibility = Visibility.Visible;
                            return;
                        }

                        _ssmsServer = srv;
                        _ssmsUseSqlAuth = useSql;
                        _ssmsUser = usr;
                        _ssmsPassword = pwd;
                        _ssmsRememberPassword = remember;
                        _ssmsEncryptionMode = encMode;
                        _ssmsTrustServerCert = trust;
                        _ssmsServerVersion = ver;
                        _ssmsOnlineDatabases = dbs;
                        _ssmsConnected = true;
                        _ssmsHasSavedConn = (!useSql || remember);

                        if (!string.IsNullOrEmpty(defaultBackupDir) && string.Equals(_ssmsBackupFolder, DefaultSqlBackupFolder, StringComparison.OrdinalIgnoreCase))
                            _ssmsBackupFolder = defaultBackupDir;

                        if (string.IsNullOrEmpty(_ssmsDatabase) || !dbs.Any(x => string.Equals(x, _ssmsDatabase, StringComparison.OrdinalIgnoreCase)))
                        {
                            _ssmsDatabase = dbs.FirstOrDefault(x =>
                                !string.Equals(x, "master", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(x, "tempdb", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(x, "model", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(x, "msdb", StringComparison.OrdinalIgnoreCase))
                                ?? dbs.FirstOrDefault()
                                ?? "master";
                        }

                        SalvarSsmsConexaoPref();
                        IniciarMonitorLocksBackgroundSsms();
                        RegistrarUsoFuncionalidade("conectou no SSMS integrado");
                        connectedOk = true;
                        dlg.Close();
                    }));
                });
            };

            btnConnect.Click += delegate { doConnect(); };
            txtSenha.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) doConnect(); };
            cbServerName.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) doConnect(); };

            btnRow.Children.Add(btnConnect);
            btnRow.Children.Add(btnCancel);
            footerBar.Child = btnRow;
            Grid.SetRow(footerBar, 4);
            root.Children.Add(footerBar);

            shell.Child = root;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, shell);
            dlg.ShowDialog();
            return connectedOk;
        }

        // ====================================================================
        //  SUB-BARRA DE NAVEGACAO COMUM DO SSMS (MENU / QUERIES / BACKUP / TRANSACOES)
        // ====================================================================
        private Border CriarBarraNavegacaoSsms(SsmsViewMode activeMode, UIElement rightExtra)
        {
            Border bar = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 8, 16, 8)
            };

            DockPanel dock = new DockPanel();

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Button btnTools = UiTheme.CreateActionButton("← Ferramentas", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnTools.Height = 28;
            btnTools.Padding = new Thickness(10, 0, 10, 0);
            btnTools.FontSize = 11;
            btnTools.Margin = new Thickness(0, 0, 12, 0);
            btnTools.Click += delegate
            {
                PararTimerTransacoesSsms();
                _ssmsViewMode = SsmsViewMode.ToolsHome;
                ShowFerramentasView();
            };
            left.Children.Add(btnTools);

            UIElement icon = CriarIconeOficialSsms(22);
            FrameworkElement feIcon = icon as FrameworkElement;
            if (feIcon != null)
            {
                feIcon.Margin = new Thickness(0, 0, 7, 0);
                feIcon.VerticalAlignment = VerticalAlignment.Center;
            }
            left.Children.Add(icon);

            StackPanel srvTitle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            srvTitle.Children.Add(new TextBlock
            {
                Text = "SSMS — " + (_ssmsServer ?? "SQL Server"),
                Foreground = UiTheme.TextPrimary,
                FontSize = 13,
                FontWeight = FontWeights.Bold
            });
            srvTitle.Children.Add(new TextBlock
            {
                Text = string.Format("● Conectado • {0} {1}{2}",
                    _ssmsOnlineDatabases.Count,
                    _ssmsOnlineDatabases.Count == 1 ? "banco" : "bancos",
                    !string.IsNullOrEmpty(_ssmsServerVersion) ? (" • v" + _ssmsServerVersion) : ""),
                Foreground = UiTheme.AccentGreen,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(srvTitle);

            Action<string, SsmsViewMode, Action> addNavPill = delegate(string label, SsmsViewMode mode, Action onClick)
            {
                bool active = (activeMode == mode);
                Button b = UiTheme.CreateActionButton(
                    label,
                    active ? UiTheme.PrimaryBlueHex : UiTheme.NeutralBtnHex,
                    active ? UiTheme.PrimaryBlueHoverHex : UiTheme.NeutralBtnHoverHex);
                b.Height = 28;
                b.Padding = new Thickness(12, 0, 12, 0);
                b.FontSize = 11.5;
                b.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
                b.Margin = new Thickness(0, 0, 6, 0);
                b.Click += delegate { if (!active) onClick(); };
                left.Children.Add(b);
            };

            addNavPill("Início", SsmsViewMode.SsmsMenu, delegate { _ssmsLastFeature = "menu"; SalvarSsmsConexaoPref(); ShowSsmsHubView(); });
            addNavPill("Queries SQL", SsmsViewMode.SsmsQueries, delegate { ShowSsmsQueriesView(); });
            addNavPill("Backup (.bak)", SsmsViewMode.SsmsBackup, delegate { ShowSsmsBackupView(); });
            addNavPill("Transações e locks", SsmsViewMode.SsmsTransactions, delegate { ShowSsmsTransactionsView(); });

            DockPanel.SetDock(left, Dock.Left);
            dock.Children.Add(left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            if (rightExtra != null)
            {
                FrameworkElement feR = rightExtra as FrameworkElement;
                if (feR != null) feR.Margin = new Thickness(0, 0, 8, 0);
                right.Children.Add(rightExtra);
            }

            Button btnChangeConn = UiTheme.CreateActionButton("Alterar conexão", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnChangeConn.Height = 28;
            btnChangeConn.Padding = new Thickness(11, 0, 11, 0);
            btnChangeConn.FontSize = 11;
            btnChangeConn.ToolTip = "Abrir tela 'Conectar ao Servidor' para trocar servidor, usuário ou autenticação";
            btnChangeConn.Click += delegate
            {
                PararTimerTransacoesSsms();
                if (AbrirModalConectarSqlServer())
                {
                    if (activeMode == SsmsViewMode.SsmsQueries) ShowSsmsQueriesView();
                    else if (activeMode == SsmsViewMode.SsmsBackup) ShowSsmsBackupView();
                    else if (activeMode == SsmsViewMode.SsmsTransactions) ShowSsmsTransactionsView();
                    else ShowSsmsHubView();
                }
            };
            right.Children.Add(btnChangeConn);

            DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(right);

            bar.Child = dock;
            return bar;
        }

        // ====================================================================
        //  TELA INTERMEDIARIA DO SSMS (ESCOLHER: QUERIES, BACKUP OU TRANSACOES)
        // ====================================================================
        private void ShowSsmsHubView()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.SsmsMenu;

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border subNav = CriarBarraNavegacaoSsms(SsmsViewMode.SsmsMenu, null);
            Grid.SetRow(subNav, 1);
            rootGrid.Children.Add(subNav);

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(28, 30, 28, 28)
            };

            StackPanel center = new StackPanel
            {
                MaxWidth = 980,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            // Hero header
            StackPanel hero = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 26) };
            StackPanel heroRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            UIElement bigIcon = CriarIconeOficialSsms(44);
            FrameworkElement feBig = bigIcon as FrameworkElement;
            if (feBig != null) feBig.Margin = new Thickness(0, 0, 14, 0);
            heroRow.Children.Add(bigIcon);
            heroRow.Children.Add(new TextBlock
            {
                Text = "O que você deseja fazer no SQL Server?",
                Foreground = UiTheme.TextPrimary,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            hero.Children.Add(heroRow);

            hero.Children.Add(new TextBlock
            {
                Text = string.Format("Conectado em {0} ({1})  •  {2} {3}",
                    _ssmsServer,
                    _ssmsUseSqlAuth ? ("SQL Auth: " + _ssmsUser) : "Autenticação do Windows",
                    _ssmsOnlineDatabases.Count,
                    _ssmsOnlineDatabases.Count == 1 ? "banco de dados online disponível" : "bancos de dados online disponíveis"),
                Foreground = UiTheme.TextSecondary,
                FontSize = 12.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0)
            });
            center.Children.Add(hero);

            // 3 cards principais fluidos
            Grid cardsGrid = new Grid();
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border cardQuery = CriarCardOpcaoSsmsHub(
                "Realizar Queries SQL",
                "Editor SQL com histórico à esquerda",
                "Execute queries SQL (SELECT, UPDATE, INSERT, DELETE, EXEC, CTEs) com retorno em grade, mensagens e exportação CSV.",
                "Abrir Editor SQL →",
                "#0284C7",
                UiTheme.IsDark ? "#0C2239" : "#EFF6FF",
                CriarIconeQueryHub(UiTheme.BrushFromHex("#38BDF8"), 28),
                delegate { ShowSsmsQueriesView(); });
            Grid.SetColumn(cardQuery, 0);
            cardsGrid.Children.Add(cardQuery);

            Border cardBackup = CriarCardOpcaoSsmsHub(
                "Backup do Banco (.bak)",
                "Backup completo + histórico e tamanho",
                "Escolha o banco e a pasta de destino (.bak), acompanhe o progresso em tempo real e consulte o peso e histórico de todos os backups.",
                "Realizar Backup →",
                "#10B981",
                UiTheme.IsDark ? "#062C22" : "#ECFDF5",
                CriarIconeBackupHub(UiTheme.BrushFromHex("#34D399"), 28),
                delegate { ShowSsmsBackupView(); });
            Grid.SetColumn(cardBackup, 2);
            cardsGrid.Children.Add(cardBackup);

            Border cardTrans = CriarCardOpcaoSsmsHub(
                "Transações e locks",
                "Monitor de atividade e locks",
                "Acompanhe em tempo real o que o SQL Server está executando no momento: queries ativas, locks/bloqueios, CPU, leituras e transações abertas.",
                "Monitorar Transações e locks →",
                "#8B5CF6",
                UiTheme.IsDark ? "#1E1636" : "#F5F3FF",
                CriarIconeTransacoesHub(UiTheme.BrushFromHex("#A78BFA"), 28),
                delegate { ShowSsmsTransactionsView(); });
            Grid.SetColumn(cardTrans, 4);
            cardsGrid.Children.Add(cardTrans);

            center.Children.Add(cardsGrid);

            scroll.Content = center;
            Grid.SetRow(scroll, 2);
            rootGrid.Children.Add(scroll);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);
        }

        private Border CriarCardOpcaoSsmsHub(string title, string subtitle, string description, string ctaText, string accentHex, string iconBgHex, UIElement icon, Action onClick)
        {
            Brush accent = UiTheme.BrushFromHex(accentHex);

            Border card = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 20, 20, 18),
                MinHeight = 235,
                Cursor = Cursors.Hand
            };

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

            StackPanel head = new StackPanel();
            Border iconBox = new Border
            {
                Width = 54,
                Height = 54,
                CornerRadius = new CornerRadius(12),
                Background = UiTheme.BrushFromHex(iconBgHex),
                BorderBrush = accent,
                BorderThickness = new Thickness(1.2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 14),
                Child = icon
            };
            head.Children.Add(iconBox);

            head.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold
            });
            head.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = accent,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetRow(head, 0);
            g.Children.Add(head);

            TextBlock desc = new TextBlock
            {
                Text = description,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 16)
            };
            Grid.SetRow(desc, 1);
            g.Children.Add(desc);

            Border ctaPill = new Border
            {
                Background = accent,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 7, 14, 7),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            ctaPill.Child = new TextBlock
            {
                Text = ctaText,
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(ctaPill, 2);
            g.Children.Add(ctaPill);

            card.Child = g;
            card.MouseLeftButtonUp += delegate { if (onClick != null) onClick(); };
            return card;
        }

        // ====================================================================
        //  TELA 1: BACKUP DE BANCO (.BAK) + PESO E HISTORICO
        // ====================================================================
        private void ShowSsmsBackupView()
        {
            ShowSsmsBackupViewV2();
        }

        private void ShowSsmsBackupViewLegacyUnused()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.SsmsBackup;
            if (!string.Equals(_ssmsLastFeature, "backup", StringComparison.OrdinalIgnoreCase))
            {
                _ssmsLastFeature = "backup";
                SalvarSsmsConexaoPref();
            }

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border subNav = CriarBarraNavegacaoSsms(SsmsViewMode.SsmsBackup, null);
            Grid.SetRow(subNav, 1);
            rootGrid.Children.Add(subNav);

            // Layout 2 colunas: Esquerda (Formulario de Backup) | Direita (Historico + Peso de cada Backup)
            Grid body = new Grid { Margin = new Thickness(20, 16, 20, 20) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430), MinWidth = 360 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ESQUERDA: Card de configuracao e execucao do backup
            Border formCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 16, 18, 18),
                VerticalAlignment = VerticalAlignment.Top
            };

            StackPanel fStack = new StackPanel();
            fStack.Children.Add(new TextBlock
            {
                Text = "Novo Backup Completo (.bak)",
                Foreground = UiTheme.TextPrimary,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold
            });
            fStack.Children.Add(new TextBlock
            {
                Text = "Selecione o banco de dados e a pasta onde o arquivo .bak será gravado pelo SQL Server.",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 14)
            });

            // Banco de dados
            fStack.Children.Add(new TextBlock
            {
                Text = "Banco de Dados:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });
            _ssmsBackupDbCombo = new ComboBox { Height = 32, FontSize = 12, IsEditable = true, Margin = new Thickness(0, 0, 0, 12) };
            foreach (string db in _ssmsOnlineDatabases)
                _ssmsBackupDbCombo.Items.Add(db);
            _ssmsBackupDbCombo.Text = _ssmsDatabase;
            fStack.Children.Add(_ssmsBackupDbCombo);

            // Pasta de destino
            fStack.Children.Add(new TextBlock
            {
                Text = "Pasta onde salvar o backup:",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });
            DockPanel folderDock = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            Button btnPickBackupFolder = UiTheme.CreateActionButton("📁 Pasta", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnPickBackupFolder.Height = 32;
            btnPickBackupFolder.Padding = new Thickness(10, 0, 10, 0);
            btnPickBackupFolder.Margin = new Thickness(8, 0, 0, 0);
            btnPickBackupFolder.ToolTip = "Escolher pasta para salvar os backups (.bak)";
            DockPanel.SetDock(btnPickBackupFolder, Dock.Right);
            folderDock.Children.Add(btnPickBackupFolder);

            _ssmsBackupFolderBox = new TextBox
            {
                Height = 32,
                FontSize = 11.5,
                Text = _ssmsBackupFolder ?? DefaultSqlBackupFolder,
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 4)
            };
            folderDock.Children.Add(_ssmsBackupFolderBox);
            fStack.Children.Add(folderDock);

            fStack.Children.Add(new TextBlock
            {
                Text = @"Padrão comum: C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup\",
                Foreground = UiTheme.TextMuted,
                FontSize = 10.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            // Nome do arquivo
            fStack.Children.Add(new TextBlock
            {
                Text = "Nome do arquivo (.bak):",
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });
            _ssmsBackupFileNameBox = new TextBox
            {
                Height = 32,
                FontSize = 12,
                Text = GerarNomeSugeridoBackup(_ssmsDatabase),
                Background = UiTheme.BgInput,
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                BorderBrush = UiTheme.BorderSubtle,
                Padding = new Thickness(8, 6, 8, 4),
                Margin = new Thickness(0, 0, 0, 12)
            };
            fStack.Children.Add(_ssmsBackupFileNameBox);

            _ssmsBackupDbCombo.SelectionChanged += delegate
            {
                if (_ssmsBackupDbCombo.SelectedItem != null)
                {
                    string dbSel = _ssmsBackupDbCombo.SelectedItem.ToString();
                    _ssmsDatabase = dbSel;
                    _ssmsBackupFileNameBox.Text = GerarNomeSugeridoBackup(dbSel);
                }
            };

            btnPickBackupFolder.Click += delegate
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                string initial = Directory.Exists(_ssmsBackupFolderBox.Text) ? _ssmsBackupFolderBox.Text : DetectarPastaBackupPadraoLocal();
                string picked = NativeWin32.PickFolderModern(hwnd, "Selecionar pasta de backup do SQL Server", initial);
                if (!string.IsNullOrEmpty(picked))
                {
                    _ssmsBackupFolderBox.Text = picked;
                    _ssmsBackupFolder = picked;
                    SalvarSsmsConexaoPref();
                    CarregarHistoricoBackupsSsmsAsync();
                }
            };

            _ssmsBackupCompressionChk = new CheckBox
            {
                Content = "Usar compressão (WITH COMPRESSION — reduz bastante o peso do .bak)",
                IsChecked = true,
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 14)
            };
            fStack.Children.Add(_ssmsBackupCompressionChk);

            _ssmsBackupStartBtn = UiTheme.CreateActionButton("💾 Iniciar Backup (.bak)", "#059669", "#10B981");
            _ssmsBackupStartBtn.Height = 36;
            _ssmsBackupStartBtn.FontSize = 13;
            _ssmsBackupStartBtn.FontWeight = FontWeights.Bold;
            _ssmsBackupStartBtn.Click += delegate { ExecutarBackupBancoSsmsAsync(); };
            fStack.Children.Add(_ssmsBackupStartBtn);

            _ssmsBackupProgressBar = new ProgressBar
            {
                Height = 10,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Foreground = UiTheme.AccentGreen,
                Margin = new Thickness(0, 12, 0, 6),
                Visibility = Visibility.Collapsed
            };
            fStack.Children.Add(_ssmsBackupProgressBar);

            _ssmsBackupStatusText = new TextBlock
            {
                Text = "Pronto para iniciar o backup.",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            fStack.Children.Add(_ssmsBackupStatusText);

            formCard.Child = fStack;
            Grid.SetColumn(formCard, 0);
            body.Children.Add(formCard);

            // DIREITA: Historico de Backups + Peso de cada arquivo
            Border histCard = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 14, 16, 14)
            };

            Grid histGrid = new Grid();
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel histTop = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel histActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Button btnOpenBackupDir = UiTheme.CreateActionButton("Abrir pasta", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnOpenBackupDir.Height = 26;
            btnOpenBackupDir.FontSize = 11;
            btnOpenBackupDir.Padding = new Thickness(10, 0, 10, 0);
            btnOpenBackupDir.Margin = new Thickness(0, 0, 6, 0);
            btnOpenBackupDir.Click += delegate
            {
                string dir = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    AbrirNoExplorer(dir);
                else
                    StyledDialog.Info(this, "Pasta não encontrada", "A pasta informada ainda não existe nesta máquina.", dir);
            };
            histActions.Children.Add(btnOpenBackupDir);

            Button btnRefreshBackupHist = UiTheme.CreateActionButton("↻ Atualizar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnRefreshBackupHist.Height = 26;
            btnRefreshBackupHist.FontSize = 11;
            btnRefreshBackupHist.Padding = new Thickness(10, 0, 10, 0);
            btnRefreshBackupHist.Click += delegate { CarregarHistoricoBackupsSsmsAsync(); };
            histActions.Children.Add(btnRefreshBackupHist);

            DockPanel.SetDock(histActions, Dock.Right);
            histTop.Children.Add(histActions);

            StackPanel histTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            histTitles.Children.Add(new TextBlock
            {
                Text = "Histórico de Backups & Peso (.bak)",
                Foreground = UiTheme.TextPrimary,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold
            });
            _ssmsBackupHistoryCountText = new TextBlock
            {
                Text = "Carregando backups da pasta e do SQL Server (msdb)...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11
            };
            histTitles.Children.Add(_ssmsBackupHistoryCountText);
            histTop.Children.Add(histTitles);

            Grid.SetRow(histTop, 0);
            histGrid.Children.Add(histTop);

            ScrollViewer histScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _ssmsBackupHistoryListPanel = new StackPanel();
            histScroll.Content = _ssmsBackupHistoryListPanel;
            Grid.SetRow(histScroll, 1);
            histGrid.Children.Add(histScroll);

            histCard.Child = histGrid;
            Grid.SetColumn(histCard, 2);
            body.Children.Add(histCard);

            Grid.SetRow(body, 2);
            rootGrid.Children.Add(body);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);
            CarregarHistoricoBackupsSsmsAsync();
        }

        private static string GerarNomeSugeridoBackup(string dbName)
        {
            string safe = string.IsNullOrWhiteSpace(dbName) ? "banco" : dbName.Trim();
            foreach (char bad in Path.GetInvalidFileNameChars())
                safe = safe.Replace(bad, '_');
            return string.Format("{0}_{1:yyyyMMdd_HHmmss}.bak", safe, DateTime.Now);
        }

        private static string FormatarPesoBackup(long bytes)
        {
            if (bytes <= 0) return "0 B";
            if (bytes < 1024L * 1024L)
                return string.Format("{0:0.0} KB", bytes / 1024.0);
            if (bytes < 1024L * 1024L * 1024L)
                return string.Format("{0:0.0} MB", bytes / (1024.0 * 1024.0));
            return string.Format("{0:0.00} GB", bytes / (1024.0 * 1024.0 * 1024.0));
        }

        private void ExecutarBackupBancoSsmsAsync()
        {
            if (_ssmsBackupRunning) return;

            string dbName = (_ssmsBackupDbCombo != null ? _ssmsBackupDbCombo.Text : _ssmsDatabase) ?? "";
            dbName = dbName.Trim();
            string folder = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text : _ssmsBackupFolder) ?? "";
            folder = folder.Trim().TrimEnd('\\');
            string fileName = (_ssmsBackupFileNameBox != null ? _ssmsBackupFileNameBox.Text : "") ?? "";
            fileName = fileName.Trim();

            if (string.IsNullOrEmpty(dbName))
            {
                StyledDialog.Info(this, "Backup (.bak)", "Selecione o banco de dados para realizar o backup.");
                return;
            }
            if (string.IsNullOrEmpty(folder))
            {
                StyledDialog.Info(this, "Backup (.bak)", "Informe a pasta onde o arquivo .bak será salvo.");
                return;
            }
            if (string.IsNullOrEmpty(fileName))
                fileName = GerarNomeSugeridoBackup(dbName);
            if (!fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                fileName += ".bak";

            _ssmsDatabase = dbName;
            _ssmsBackupFolder = folder;
            SalvarSsmsConexaoPref();

            string fullBakPath = Path.Combine(folder, fileName);
            bool useCompression = (_ssmsBackupCompressionChk != null && _ssmsBackupCompressionChk.IsChecked == true);
            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);

            _ssmsBackupRunning = true;
            if (_ssmsBackupStartBtn != null)
            {
                _ssmsBackupStartBtn.IsEnabled = false;
                _ssmsBackupStartBtn.Content = "Gerando backup...";
            }
            if (_ssmsBackupProgressBar != null)
            {
                _ssmsBackupProgressBar.Visibility = Visibility.Visible;
                _ssmsBackupProgressBar.IsIndeterminate = true;
                _ssmsBackupProgressBar.Value = 0;
            }
            if (_ssmsBackupStatusText != null)
            {
                _ssmsBackupStatusText.Foreground = UiTheme.AccentLightBlue;
                _ssmsBackupStatusText.Text = string.Format("Iniciando backup de [{0}] em:\n{1}", dbName, fullBakPath);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                string err = null;
                bool compressionFallbackUsed = false;

                try
                {
                    try { if (!Directory.Exists(folder)) Directory.CreateDirectory(folder); } catch { }

                    string safeDb = dbName.Replace("]", "]]");
                    string safePath = fullBakPath.Replace("'", "''");
                    string sqlWithComp = string.Format(
                        "BACKUP DATABASE [{0}] TO DISK = N'{1}' WITH COPY_ONLY, INIT, COMPRESSION, STATS = 5;",
                        safeDb, safePath);
                    string sqlNoComp = string.Format(
                        "BACKUP DATABASE [{0}] TO DISK = N'{1}' WITH COPY_ONLY, INIT, STATS = 5;",
                        safeDb, safePath);

                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.InfoMessage += delegate(object s, SqlInfoMessageEventArgs args)
                        {
                            string m = args.Message ?? "";
                            Match pm = Regex.Match(m, @"(\d{1,3})\s+percent", RegexOptions.IgnoreCase);
                            if (pm.Success)
                            {
                                int pct;
                                if (int.TryParse(pm.Groups[1].Value, out pct))
                                {
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        if (_ssmsBackupProgressBar != null)
                                        {
                                            _ssmsBackupProgressBar.IsIndeterminate = false;
                                            _ssmsBackupProgressBar.Value = Math.Min(100, Math.Max(0, pct));
                                        }
                                        if (_ssmsBackupStatusText != null)
                                            _ssmsBackupStatusText.Text = string.Format("Backup de [{0}] em andamento: {1}%...", dbName, pct);
                                    }));
                                }
                            }
                        };

                        conn.Open();
                        try
                        {
                            using (SqlCommand cmd = new SqlCommand(useCompression ? sqlWithComp : sqlNoComp, conn))
                            {
                                cmd.CommandTimeout = 0;
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (SqlException sqlEx)
                        {
                            // Fallback automatico caso SQL Server Express nao suporte COMPRESSION
                            if (useCompression && sqlEx.Message.IndexOf("COMPRESSION", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                compressionFallbackUsed = true;
                                using (SqlCommand cmd2 = new SqlCommand(sqlNoComp, conn))
                                {
                                    cmd2.CommandTimeout = 0;
                                    cmd2.ExecuteNonQuery();
                                }
                            }
                            else
                            {
                                throw;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                sw.Stop();
                long finalSize = 0;
                try { if (File.Exists(fullBakPath)) finalSize = new FileInfo(fullBakPath).Length; } catch { }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsBackupRunning = false;
                    if (_ssmsBackupStartBtn != null)
                    {
                        _ssmsBackupStartBtn.IsEnabled = true;
                        _ssmsBackupStartBtn.Content = "💾 Iniciar Backup (.bak)";
                    }

                    if (!string.IsNullOrEmpty(err))
                    {
                        if (_ssmsBackupProgressBar != null) _ssmsBackupProgressBar.Visibility = Visibility.Collapsed;
                        if (_ssmsBackupStatusText != null)
                        {
                            _ssmsBackupStatusText.Foreground = UiTheme.AccentRed;
                            _ssmsBackupStatusText.Text = "Falha ao realizar backup: " + err;
                        }
                        StyledDialog.Info(this, "Erro no Backup (.bak)", "Não foi possível gerar o backup de [" + dbName + "].", err);
                        return;
                    }

                    if (_ssmsBackupProgressBar != null)
                    {
                        _ssmsBackupProgressBar.IsIndeterminate = false;
                        _ssmsBackupProgressBar.Value = 100;
                    }

                    string sizeTxt = finalSize > 0 ? (" • Peso: " + FormatarPesoBackup(finalSize)) : "";
                    if (_ssmsBackupStatusText != null)
                    {
                        _ssmsBackupStatusText.Foreground = UiTheme.AccentGreen;
                        _ssmsBackupStatusText.Text = string.Format(
                            "✓ Backup concluído em {0:0.0}s{1}!\nArquivo: {2}{3}",
                            sw.Elapsed.TotalSeconds,
                            sizeTxt,
                            fullBakPath,
                            compressionFallbackUsed ? "\n(Executado sem compressão por limitação da edição do SQL Server)" : "");
                    }

                    if (_ssmsBackupFileNameBox != null)
                        _ssmsBackupFileNameBox.Text = GerarNomeSugeridoBackup(dbName);

                    RegistrarUsoFuncionalidade("realizou backup no SSMS integrado");
                    NotificarWindows("Backup Concluído", string.Format("Backup de {0} concluído{1}.", dbName, sizeTxt));
                    CarregarHistoricoBackupsSsmsAsync();
                }));
            });
        }

        private void CarregarHistoricoBackupsSsmsAsync()
        {
            CarregarHistoricoBackupsSsmsV2Async();
        }

        private void CarregarHistoricoBackupsSsmsLegacyUnusedAsync()
        {
            string folder = (_ssmsBackupFolderBox != null ? _ssmsBackupFolderBox.Text.Trim() : _ssmsBackupFolder) ?? "";
            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);

            if (_ssmsBackupHistoryCountText != null)
                _ssmsBackupHistoryCountText.Text = "Carregando backups...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<SsmsBackupHistoryEntry> entries = new List<SsmsBackupHistoryEntry>();
                HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 1. Arquivos fisicos .bak na pasta selecionada
                try
                {
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    {
                        foreach (string file in Directory.GetFiles(folder, "*.bak", SearchOption.TopDirectoryOnly))
                        {
                            try
                            {
                                FileInfo fi = new FileInfo(file);
                                SsmsBackupHistoryEntry e = new SsmsBackupHistoryEntry();
                                e.FileName = fi.Name;
                                e.FullPath = fi.FullName;
                                e.SizeBytes = fi.Length;
                                e.SortDate = fi.LastWriteTime;
                                e.Timestamp = fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss");
                                e.BackupType = "Arquivo .bak";
                                e.Source = "Pasta local";
                                e.Database = Path.GetFileNameWithoutExtension(fi.Name);
                                entries.Add(e);
                                seenPaths.Add(NormalizePath(fi.FullName));
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                // 2. Historico oficial msdb.dbo.backupset no SQL Server
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        string sql = @"
                            SELECT TOP 40
                                bs.database_name,
                                bs.backup_finish_date,
                                CAST(ISNULL(bs.compressed_backup_size, bs.backup_size) AS BIGINT) AS size_bytes,
                                bs.type,
                                bmf.physical_device_name
                            FROM msdb.dbo.backupset bs
                            INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                            WHERE bs.backup_finish_date IS NOT NULL
                            ORDER BY bs.backup_finish_date DESC;";

                        using (SqlCommand cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 8;
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                while (rdr.Read())
                                {
                                    string db = rdr.IsDBNull(0) ? "-" : rdr.GetString(0);
                                    DateTime dt = rdr.IsDBNull(1) ? DateTime.MinValue : rdr.GetDateTime(1);
                                    long sz = rdr.IsDBNull(2) ? 0L : Convert.ToInt64(rdr.GetValue(2));
                                    string tCode = rdr.IsDBNull(3) ? "D" : rdr.GetString(3).Trim();
                                    string devPath = rdr.IsDBNull(4) ? "" : rdr.GetString(4).Trim();

                                    string typeLabel = tCode == "D" ? "Full" : (tCode == "I" ? "Diferencial" : (tCode == "L" ? "Log" : tCode));
                                    string normDev = !string.IsNullOrEmpty(devPath) ? NormalizePath(devPath) : "";

                                    if (!string.IsNullOrEmpty(normDev) && seenPaths.Contains(normDev))
                                    {
                                        // Enriquece item ja listado da pasta com o nome real do banco e tipo
                                        SsmsBackupHistoryEntry existing = entries.FirstOrDefault(x => string.Equals(NormalizePath(x.FullPath), normDev, StringComparison.OrdinalIgnoreCase));
                                        if (existing != null)
                                        {
                                            existing.Database = db;
                                            existing.BackupType = typeLabel;
                                            existing.Source = "Pasta + SQL";
                                        }
                                        continue;
                                    }

                                    SsmsBackupHistoryEntry e = new SsmsBackupHistoryEntry();
                                    e.Database = db;
                                    e.SortDate = dt;
                                    e.Timestamp = dt > DateTime.MinValue ? dt.ToString("dd/MM/yyyy HH:mm:ss") : "-";
                                    e.SizeBytes = sz;
                                    e.BackupType = typeLabel;
                                    e.FullPath = devPath;
                                    e.FileName = !string.IsNullOrEmpty(devPath) ? Path.GetFileName(devPath) : (db + ".bak");
                                    e.Source = "SQL (msdb)";
                                    entries.Add(e);
                                }
                            }
                        }
                    }
                }
                catch { }

                entries = entries.OrderByDescending(x => x.SortDate).Take(60).ToList();

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_ssmsBackupHistoryListPanel == null) return;
                    _ssmsBackupHistoryListPanel.Children.Clear();

                    long totalBytes = 0;
                    foreach (SsmsBackupHistoryEntry e in entries) totalBytes += e.SizeBytes;

                    if (_ssmsBackupHistoryCountText != null)
                    {
                        _ssmsBackupHistoryCountText.Text = string.Format(
                            "{0} {1}  •  Total somado: {2}",
                            entries.Count, entries.Count == 1 ? "backup listado" : "backups listados", FormatarPesoBackup(totalBytes));
                    }

                    if (entries.Count == 0)
                    {
                        _ssmsBackupHistoryListPanel.Children.Add(new TextBlock
                        {
                            Text = "Nenhum arquivo .bak encontrado na pasta selecionada ou no histórico do SQL Server.",
                            Foreground = UiTheme.TextMuted,
                            FontSize = 12,
                            Margin = new Thickness(4, 12, 4, 0),
                            TextWrapping = TextWrapping.Wrap
                        });
                        return;
                    }

                    foreach (SsmsBackupHistoryEntry e in entries)
                    {
                        SsmsBackupHistoryEntry captured = e;

                        Border row = new Border
                        {
                            Background = UiTheme.BgWindow,
                            BorderBrush = UiTheme.BorderSubtle,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(8),
                            Padding = new Thickness(12, 9, 12, 9),
                            Margin = new Thickness(0, 0, 0, 8)
                        };

                        DockPanel dp = new DockPanel();

                        // Peso em destaque a direita
                        StackPanel rightCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(10, 0, 0, 0) };
                        Border sizePill = new Border
                        {
                            Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#064E3B" : "#D1FAE5"),
                            BorderBrush = UiTheme.AccentGreen,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(8),
                            Padding = new Thickness(9, 3, 9, 3),
                            HorizontalAlignment = HorizontalAlignment.Right
                        };
                        sizePill.Child = new TextBlock
                        {
                            Text = FormatarPesoBackup(captured.SizeBytes),
                            Foreground = UiTheme.IsDark ? UiTheme.BrushFromHex("#6EE7B7") : UiTheme.BrushFromHex("#047857"),
                            FontSize = 11.5,
                            FontWeight = FontWeights.Bold
                        };
                        rightCol.Children.Add(sizePill);

                        rightCol.Children.Add(new TextBlock
                        {
                            Text = captured.Timestamp,
                            Foreground = UiTheme.TextMuted,
                            FontSize = 10,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Margin = new Thickness(0, 4, 0, 0)
                        });
                        DockPanel.SetDock(rightCol, Dock.Right);
                        dp.Children.Add(rightCol);

                        StackPanel leftCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                        StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };
                        titleLine.Children.Add(new TextBlock
                        {
                            Text = captured.Database,
                            Foreground = UiTheme.TextPrimary,
                            FontSize = 13,
                            FontWeight = FontWeights.Bold,
                            VerticalAlignment = VerticalAlignment.Center
                        });

                        Border typeBadge = new Border
                        {
                            Background = UiTheme.TagBg,
                            CornerRadius = new CornerRadius(6),
                            Padding = new Thickness(6, 1, 6, 1),
                            Margin = new Thickness(8, 0, 0, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        typeBadge.Child = new TextBlock
                        {
                            Text = captured.BackupType + " • " + captured.Source,
                            Foreground = UiTheme.AccentLightBlue,
                            FontSize = 9.5,
                            FontWeight = FontWeights.SemiBold
                        };
                        titleLine.Children.Add(typeBadge);
                        leftCol.Children.Add(titleLine);

                        leftCol.Children.Add(new TextBlock
                        {
                            Text = captured.FileName,
                            Foreground = UiTheme.TextSecondary,
                            FontSize = 11.5,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Margin = new Thickness(0, 3, 0, 0)
                        });

                        if (!string.IsNullOrEmpty(captured.FullPath))
                        {
                            leftCol.Children.Add(new TextBlock
                            {
                                Text = captured.FullPath,
                                Foreground = UiTheme.TextMuted,
                                FontSize = 10,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                                ToolTip = captured.FullPath,
                                Margin = new Thickness(0, 2, 0, 0)
                            });
                        }

                        dp.Children.Add(leftCol);
                        row.Child = dp;
                        _ssmsBackupHistoryListPanel.Children.Add(row);
                    }
                }));
            });
        }

        // ====================================================================
        //  TELA 2: TRANSACOES AO VIVO (MONITORAMENTO DO SQL SERVER)
        // ====================================================================
        private void ShowSsmsTransactionsView()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.SsmsTransactions;
            if (!string.Equals(_ssmsLastFeature, "transactions", StringComparison.OrdinalIgnoreCase))
            {
                _ssmsLastFeature = "transactions";
                SalvarSsmsConexaoPref();
            }

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // SubNav
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // KPIs + Controls
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Grid + SQL Detail

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            Border subNav = CriarBarraNavegacaoSsms(SsmsViewMode.SsmsTransactions, null);
            Grid.SetRow(subNav, 1);
            rootGrid.Children.Add(subNav);

            // Barra de KPIs + Filtros
            StackPanel topSection = new StackPanel { Margin = new Thickness(16, 12, 16, 8) };

            Grid kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 4; i++)
            {
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 3) kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            }

            _ssmsTransActiveCountTxt = new TextBlock { Text = "0", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiTheme.AccentLightBlue };
            _ssmsTransBlockedCountTxt = new TextBlock { Text = "0", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiTheme.AccentGreen };
            _ssmsTransOpenCountTxt = new TextBlock { Text = "0", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiTheme.AccentAmber };
            _ssmsTransLastUpdateTxt = new TextBlock { Text = "-", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = UiTheme.TextPrimary };

            Func<string, TextBlock, Border> makeKpi = delegate(string lbl, TextBlock val)
            {
                Border b = new Border
                {
                    Background = UiTheme.BgCard,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8)
                };
                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = lbl, Foreground = UiTheme.TextMuted, FontSize = 11 });
                val.Margin = new Thickness(0, 2, 0, 0);
                sp.Children.Add(val);
                b.Child = sp;
                return b;
            };

            Border k0 = makeKpi("Sessões em Execução", _ssmsTransActiveCountTxt); Grid.SetColumn(k0, 0); kpiGrid.Children.Add(k0);
            Border k1 = makeKpi("Bloqueios (Locks)", _ssmsTransBlockedCountTxt); Grid.SetColumn(k1, 2); kpiGrid.Children.Add(k1);
            Border k2 = makeKpi("Transações Abertas", _ssmsTransOpenCountTxt); Grid.SetColumn(k2, 4); kpiGrid.Children.Add(k2);
            Border k3 = makeKpi("Última Leitura", _ssmsTransLastUpdateTxt); Grid.SetColumn(k3, 6); kpiGrid.Children.Add(k3);
            topSection.Children.Add(kpiGrid);

            DockPanel ctrlDock = new DockPanel();
            StackPanel leftCtrl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Button btnRefresh = UiTheme.CreateActionButton("↻ Atualizar agora", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnRefresh.Height = 28;
            btnRefresh.Padding = new Thickness(12, 0, 12, 0);
            btnRefresh.FontSize = 11.5;
            btnRefresh.Margin = new Thickness(0, 0, 10, 0);
            btnRefresh.Click += delegate { AtualizarTransacoesSsmsAsync(); };
            leftCtrl.Children.Add(btnRefresh);

            CheckBox chkAuto = new CheckBox
            {
                Content = "Auto-atualizar (3s)",
                IsChecked = _ssmsTransAutoRefresh,
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            chkAuto.Checked += delegate { _ssmsTransAutoRefresh = true; IniciarTimerTransacoesSsms(); };
            chkAuto.Unchecked += delegate { _ssmsTransAutoRefresh = false; PararTimerTransacoesSsms(); };
            leftCtrl.Children.Add(chkAuto);

            CheckBox chkOnlyAct = new CheckBox
            {
                Content = "Somente ativas / com transação",
                IsChecked = _ssmsTransOnlyActive,
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            chkOnlyAct.Checked += delegate { _ssmsTransOnlyActive = true; AtualizarTransacoesSsmsAsync(); };
            chkOnlyAct.Unchecked += delegate { _ssmsTransOnlyActive = false; AtualizarTransacoesSsmsAsync(); };
            leftCtrl.Children.Add(chkOnlyAct);

            leftCtrl.Children.Add(new TextBlock
            {
                Text = "Banco:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            });
            ComboBox cbFilterDb = new ComboBox { Width = 175, Height = 26, FontSize = 11.5 };
            cbFilterDb.Items.Add("(Todos os bancos)");
            foreach (string db in _ssmsOnlineDatabases) cbFilterDb.Items.Add(db);
            cbFilterDb.SelectedItem = cbFilterDb.Items.Contains(_ssmsTransFilterDb) ? _ssmsTransFilterDb : "(Todos os bancos)";
            cbFilterDb.SelectionChanged += delegate
            {
                if (cbFilterDb.SelectedItem != null)
                {
                    _ssmsTransFilterDb = cbFilterDb.SelectedItem.ToString();
                    AtualizarTransacoesSsmsAsync();
                }
            };
            leftCtrl.Children.Add(cbFilterDb);

            DockPanel.SetDock(leftCtrl, Dock.Left);
            ctrlDock.Children.Add(leftCtrl);

            _ssmsTransKillBtn = UiTheme.CreateActionButton("Encerrar Sessão (KILL)", "#DC2626", "#EF4444");
            _ssmsTransKillBtn.Height = 28;
            _ssmsTransKillBtn.Padding = new Thickness(12, 0, 12, 0);
            _ssmsTransKillBtn.FontSize = 11;
            _ssmsTransKillBtn.IsEnabled = false;
            _ssmsTransKillBtn.Opacity = 0.45;
            _ssmsTransKillBtn.Click += delegate { EncerrarSessaoSqlSelecionada(); };
            DockPanel.SetDock(_ssmsTransKillBtn, Dock.Right);
            ctrlDock.Children.Add(_ssmsTransKillBtn);

            topSection.Children.Add(ctrlDock);
            Grid.SetRow(topSection, 2);
            rootGrid.Children.Add(topSection);

            // Grid principal + Detalhe da Query selecionada
            Grid mainSplit = new Grid { Margin = new Thickness(16, 0, 16, 16) };
            mainSplit.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.6, GridUnitType.Star), MinHeight = 160 });
            mainSplit.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
            mainSplit.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.9, GridUnitType.Star), MinHeight = 110 });

            _ssmsTransTabs = new TabControl
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1)
            };

            _ssmsTransGrid = CriarDataGridBaseSsms();
            _ssmsTransGrid.SelectionMode = DataGridSelectionMode.Single;
            _ssmsTransGrid.SelectionUnit = DataGridSelectionUnit.FullRow;
            _ssmsTransGrid.SelectionChanged += delegate
            {
                DataRowView drv = _ssmsTransGrid.SelectedItem as DataRowView;
                if (drv != null)
                {
                    int spid = 0;
                    try { int.TryParse(Convert.ToString(drv["SPID"]), out spid); } catch { }
                    _ssmsTransSelectedSpid = spid;
                    if (_ssmsTransKillBtn != null)
                    {
                        _ssmsTransKillBtn.IsEnabled = spid > 0;
                        _ssmsTransKillBtn.Opacity = spid > 0 ? 1.0 : 0.45;
                        _ssmsTransKillBtn.Content = spid > 0 ? ("Encerrar SPID " + spid) : "Encerrar Sessão (KILL)";
                    }
                    string qText = "";
                    try { qText = Convert.ToString(drv["QueryAtual"]); } catch { }
                    string blkSql = "";
                    try { if (drv.Row.Table.Columns.Contains("QueryBloqueador")) blkSql = Convert.ToString(drv["QueryBloqueador"]); } catch { }
                    if (_ssmsTransSqlDetailBox != null)
                    {
                        StringBuilder detailSb = new StringBuilder();
                        detailSb.AppendLine(!string.IsNullOrWhiteSpace(qText) ? qText : ("-- Sessão SPID " + spid + " sem SQL em execução no momento."));
                        if (!string.IsNullOrWhiteSpace(blkSql))
                        {
                            detailSb.AppendLine();
                            detailSb.AppendLine("-- === SQL DA SESSÃO BLOQUEADORA ===");
                            detailSb.AppendLine(blkSql);
                        }
                        _ssmsTransSqlDetailBox.Text = detailSb.ToString().TrimEnd();
                    }
                }
                else
                {
                    _ssmsTransSelectedSpid = 0;
                    if (_ssmsTransKillBtn != null)
                    {
                        _ssmsTransKillBtn.IsEnabled = false;
                        _ssmsTransKillBtn.Opacity = 0.45;
                        _ssmsTransKillBtn.Content = "Encerrar Sessão (KILL)";
                    }
                }
            };
            TabItem liveTab = CriarAbaResultadoSsms("Sessões e Transações ao Vivo", _ssmsTransGrid);
            _ssmsTransTabs.Items.Add(liveTab);

            // Aba 2: Historico de Locks
            Grid lockTabGrid = new Grid();
            lockTabGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lockTabGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border lockBar = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 6, 10, 6)
            };
            DockPanel lockBarDock = new DockPanel();
            StackPanel lockBtns = new StackPanel { Orientation = Orientation.Horizontal };

            Button btnExportLocks = UiTheme.CreateActionButton("Exportar CSV", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnExportLocks.Height = 24; btnExportLocks.FontSize = 10.5; btnExportLocks.Padding = new Thickness(9, 0, 9, 0); btnExportLocks.Margin = new Thickness(0, 0, 6, 0);
            btnExportLocks.Click += delegate { ExportarHistoricoLocksCsv(); };
            lockBtns.Children.Add(btnExportLocks);

            Button btnClearLocks = UiTheme.CreateActionButton("Limpar histórico", UiTheme.NeutralBtnHex, "#DC2626");
            btnClearLocks.Height = 24; btnClearLocks.FontSize = 10.5; btnClearLocks.Padding = new Thickness(9, 0, 9, 0);
            btnClearLocks.Click += delegate
            {
                if (_ssmsLockHistory.Count == 0) return;
                if (StyledDialog.AskYesNo(this, "Limpar Histórico de Locks", "Deseja limpar todos os registros do histórico de locks?"))
                {
                    _ssmsLockHistory.Clear();
                    SalvarSsmsLockHistoricoAsync();
                    AtualizarGridHistoricoLocksSsms();
                }
            };
            lockBtns.Children.Add(btnClearLocks);
            DockPanel.SetDock(lockBtns, Dock.Right);
            lockBarDock.Children.Add(lockBtns);

            lockBarDock.Children.Add(new TextBlock
            {
                Text = "Locks registrados automaticamente (também geram aviso na Central de Alertas e Notificação do Windows)",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            });
            lockBar.Child = lockBarDock;
            Grid.SetRow(lockBar, 0);
            lockTabGrid.Children.Add(lockBar);

            _ssmsLockHistGrid = CriarDataGridBaseSsms();
            _ssmsLockHistGrid.SelectionChanged += delegate
            {
                DataRowView drv = _ssmsLockHistGrid.SelectedItem as DataRowView;
                if (drv != null && _ssmsTransSqlDetailBox != null)
                {
                    string bSql = Convert.ToString(drv["SQL Bloqueado"]);
                    string blkSql = Convert.ToString(drv["SQL Bloqueador"]);
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine(string.Format("-- LOCK {0} | Banco: [{1}] | SPID {2} bloqueado por SPID {3} ({4} • {5} ms)",
                        drv["Data/Hora"], drv["Banco"], drv["SPID Bloqueado"], drv["Bloqueador"], drv["WaitType"], drv["Espera (ms)"]));
                    sb.AppendLine();
                    sb.AppendLine("-- === SQL BLOQUEADO ===");
                    sb.AppendLine(string.IsNullOrWhiteSpace(bSql) ? "(não capturado)" : bSql);
                    sb.AppendLine();
                    sb.AppendLine("-- === SQL BLOQUEADOR ===");
                    sb.AppendLine(string.IsNullOrWhiteSpace(blkSql) ? "(não capturado)" : blkSql);
                    _ssmsTransSqlDetailBox.Text = sb.ToString().TrimEnd();
                }
            };
            Grid.SetRow(_ssmsLockHistGrid, 1);
            lockTabGrid.Children.Add(_ssmsLockHistGrid);

            _ssmsLockHistTab = CriarAbaResultadoSsms(string.Format("Histórico de Locks ({0})", _ssmsLockHistory.Count), lockTabGrid);
            _ssmsTransTabs.Items.Add(_ssmsLockHistTab);
            _ssmsTransTabs.SelectedItem = liveTab;

            AtualizarGridHistoricoLocksSsms();

            Grid.SetRow(_ssmsTransTabs, 0);
            mainSplit.Children.Add(_ssmsTransTabs);

            GridSplitter transSplitter = new GridSplitter
            {
                Height = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = UiTheme.BorderSubtle,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetRow(transSplitter, 1);
            mainSplit.Children.Add(transSplitter);

            Border detailWrap = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 8, 10, 8)
            };
            Grid detailGrid = new Grid();
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel detailTop = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            StackPanel detailBtns = new StackPanel { Orientation = Orientation.Horizontal };

            Button btnCopySql = UiTheme.CreateActionButton("Copiar SQL", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnCopySql.Height = 24;
            btnCopySql.FontSize = 10.5;
            btnCopySql.Padding = new Thickness(9, 0, 9, 0);
            btnCopySql.Margin = new Thickness(0, 0, 6, 0);
            btnCopySql.Click += delegate
            {
                if (_ssmsTransSqlDetailBox != null && !string.IsNullOrEmpty(_ssmsTransSqlDetailBox.Text))
                {
                    try { Clipboard.SetText(_ssmsTransSqlDetailBox.Text); } catch { }
                }
            };
            detailBtns.Children.Add(btnCopySql);

            Button btnOpenEditor = UiTheme.CreateActionButton("Abrir no Editor SQL", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnOpenEditor.Height = 24;
            btnOpenEditor.FontSize = 10.5;
            btnOpenEditor.Padding = new Thickness(9, 0, 9, 0);
            btnOpenEditor.Click += delegate
            {
                if (_ssmsTransSqlDetailBox != null && !string.IsNullOrWhiteSpace(_ssmsTransSqlDetailBox.Text))
                {
                    string sql = _ssmsTransSqlDetailBox.Text.Trim();
                    if (!sql.EndsWith(";")) sql += ";";
                    _ssmsLastEditorText = sql;
                    ShowSsmsQueriesView();
                }
            };
            detailBtns.Children.Add(btnOpenEditor);

            DockPanel.SetDock(detailBtns, Dock.Right);
            detailTop.Children.Add(detailBtns);

            detailTop.Children.Add(new TextBlock
            {
                Text = "SQL da Sessão / Transação Selecionada",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetRow(detailTop, 0);
            detailGrid.Children.Add(detailTop);

            _ssmsTransSqlDetailBox = new TextBox
            {
                IsReadOnly = true,
                Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#060A10" : "#F8FAFC"),
                Foreground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#E2E8F0" : "#0F172A"),
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(8),
                Text = "Clique em uma linha acima para visualizar o comando SQL completo em execução."
            };
            Grid.SetRow(_ssmsTransSqlDetailBox, 1);
            detailGrid.Children.Add(_ssmsTransSqlDetailBox);

            detailWrap.Child = detailGrid;
            Grid.SetRow(detailWrap, 2);
            mainSplit.Children.Add(detailWrap);

            Grid.SetRow(mainSplit, 3);
            rootGrid.Children.Add(mainSplit);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);

            AtualizarTransacoesSsmsAsync();
            if (_ssmsTransAutoRefresh)
                IniciarTimerTransacoesSsms();
            RegistrarUsoFuncionalidade("abriu monitoramento de transacoes SSMS");
        }

        private void IniciarTimerTransacoesSsms()
        {
            PararTimerTransacoesSsms();
            _ssmsTransTimer = new DispatcherTimer();
            _ssmsTransTimer.Interval = TimeSpan.FromSeconds(3);
            _ssmsTransTimer.Tick += delegate
            {
                if (_currentTab == HubActiveTab.Ferramentas && _ssmsViewMode == SsmsViewMode.SsmsTransactions && _ssmsTransAutoRefresh)
                    AtualizarTransacoesSsmsAsync();
                else
                    PararTimerTransacoesSsms();
            };
            _ssmsTransTimer.Start();
        }

        private void AtualizarTransacoesSsmsAsync()
        {
            if (_ssmsTransLoading) return;
            _ssmsTransLoading = true;

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);
            bool onlyActive = _ssmsTransOnlyActive;
            string dbFilter = _ssmsTransFilterDb;

            ThreadPool.QueueUserWorkItem(delegate
            {
                DataTable dt = null;
                int activeCount = 0;
                int blockedCount = 0;
                int openTransCount = 0;
                string err = null;

                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        string filterClause = onlyActive
                            ? " AND (r.session_id IS NOT NULL OR ISNULL(s.open_transaction_count, 0) > 0 OR ISNULL(r.blocking_session_id, 0) > 0)"
                            : "";
                        string dbClause = (!string.IsNullOrEmpty(dbFilter) && dbFilter != "(Todos os bancos)")
                            ? " AND DB_NAME(ISNULL(r.database_id, s.database_id)) = @dbFilter"
                            : "";

                        string sql = @"
                            SELECT
                                s.session_id AS SPID,
                                ISNULL(r.status, s.status) AS Status,
                                ISNULL(DB_NAME(ISNULL(r.database_id, s.database_id)), '-') AS Banco,
                                s.login_name AS Login,
                                s.host_name AS Host,
                                s.program_name AS Programa,
                                ISNULL(r.command, 'IDLE') AS Comando,
                                ISNULL(r.blocking_session_id, 0) AS BloqueadoPor,
                                ISNULL(r.wait_type, '-') AS WaitType,
                                ISNULL(r.wait_time, 0) AS WaitMs,
                                ISNULL(r.total_elapsed_time, 0) AS TempoMs,
                                ISNULL(r.cpu_time, s.cpu_time) AS CpuMs,
                                ISNULL(r.logical_reads, s.logical_reads) AS Leituras,
                                ISNULL(r.open_transaction_count, s.open_transaction_count) AS TransAbertas,
                                ISNULL(SUBSTRING(t.text,
                                    (CASE WHEN r.statement_start_offset > 0 THEN r.statement_start_offset / 2 + 1 ELSE 1 END),
                                    (CASE WHEN r.statement_end_offset > 0 THEN (r.statement_end_offset - r.statement_start_offset) / 2 + 1 ELSE LEN(t.text) END)
                                ), '') AS QueryAtual,
                                ISNULL(bt.text, '') AS QueryBloqueador
                            FROM sys.dm_exec_sessions s
                            LEFT JOIN sys.dm_exec_requests r ON s.session_id = r.session_id
                            OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) t
                            LEFT JOIN sys.dm_exec_connections bc ON bc.session_id = r.blocking_session_id AND ISNULL(r.blocking_session_id, 0) > 0
                            OUTER APPLY sys.dm_exec_sql_text(bc.most_recent_sql_handle) bt
                            WHERE s.is_user_process = 1
                              AND s.session_id <> @@SPID" + filterClause + dbClause + @"
                            ORDER BY
                                CASE WHEN ISNULL(r.blocking_session_id, 0) > 0 THEN 0 ELSE 1 END,
                                CASE WHEN r.session_id IS NOT NULL THEN 0 ELSE 1 END,
                                ISNULL(r.open_transaction_count, s.open_transaction_count) DESC,
                                ISNULL(r.total_elapsed_time, 0) DESC;";

                        using (SqlCommand cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 8;
                            if (!string.IsNullOrEmpty(dbClause))
                                cmd.Parameters.AddWithValue("@dbFilter", dbFilter);
                            using (SqlDataReader rdr = cmd.ExecuteReader())
                            {
                                dt = LerResultSetParaDataTableSeguro(rdr, 500);
                            }
                        }
                    }

                    List<SsmsLockHistoryEntry> detectedLocks = new List<SsmsLockHistoryEntry>();
                    string tsNow = DateTime.Now.ToString("dd/MM HH:mm:ss");
                    string srvSnap = _ssmsServer ?? "";

                    if (dt != null)
                    {
                        foreach (DataRow row in dt.Rows)
                        {
                            string cmdStr = Convert.ToString(row["Comando"]);
                            int spidRow = 0; int.TryParse(Convert.ToString(row["SPID"]), out spidRow);
                            int blk = 0; int.TryParse(Convert.ToString(row["BloqueadoPor"]), out blk);
                            int tr = 0; int.TryParse(Convert.ToString(row["TransAbertas"]), out tr);
                            if (!string.Equals(cmdStr, "IDLE", StringComparison.OrdinalIgnoreCase)) activeCount++;
                            if (blk > 0)
                            {
                                blockedCount++;
                                long wMs = 0; long.TryParse(Convert.ToString(row["WaitMs"]), out wMs);
                                SsmsLockHistoryEntry le = new SsmsLockHistoryEntry();
                                le.Timestamp = tsNow;
                                le.Server = srvSnap;
                                le.Database = Convert.ToString(row["Banco"]);
                                le.BlockedSpid = spidRow;
                                le.BlockingSpid = blk;
                                le.Login = Convert.ToString(row["Login"]);
                                le.Host = Convert.ToString(row["Host"]);
                                le.ProgramName = Convert.ToString(row["Programa"]);
                                le.WaitType = Convert.ToString(row["WaitType"]);
                                le.WaitMs = wMs;
                                le.BlockedSql = Convert.ToString(row["QueryAtual"]).Trim();
                                le.BlockingSql = dt.Columns.Contains("QueryBloqueador") ? Convert.ToString(row["QueryBloqueador"]).Trim() : "";
                                detectedLocks.Add(le);
                            }
                            if (tr > 0) openTransCount++;
                        }
                    }

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _ssmsTransLoading = false;

                        if (_ssmsTransActiveCountTxt != null) _ssmsTransActiveCountTxt.Text = activeCount.ToString();
                        if (_ssmsTransBlockedCountTxt != null)
                        {
                            _ssmsTransBlockedCountTxt.Text = blockedCount.ToString();
                            _ssmsTransBlockedCountTxt.Foreground = blockedCount > 0 ? UiTheme.AccentRed : UiTheme.AccentGreen;
                        }
                        if (_ssmsTransOpenCountTxt != null) _ssmsTransOpenCountTxt.Text = openTransCount.ToString();
                        if (_ssmsTransLastUpdateTxt != null) _ssmsTransLastUpdateTxt.Text = DateTime.Now.ToString("HH:mm:ss");

                        if (_ssmsTransGrid != null && dt != null)
                        {
                            PreencherColunasDataGridSsms(_ssmsTransGrid, dt);
                        }

                        ProcessarLocksDetectadosSsms(detectedLocks);
                    }));
                    return;
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsTransLoading = false;
                    if (!string.IsNullOrEmpty(err) && _ssmsTransSqlDetailBox != null)
                        _ssmsTransSqlDetailBox.Text = "Erro ao consultar DMVs de transações (verifique permissão VIEW SERVER STATE):\r\n" + err;
                }));
            });
        }

        private void EncerrarSessaoSqlSelecionada()
        {
            int spid = _ssmsTransSelectedSpid;
            if (spid <= 0) return;

            if (!StyledDialog.AskYesNo(this, "Confirmar KILL SPID",
                string.Format("Deseja encerrar forçadamente a sessão SQL SPID {0}?", spid),
                "A transação em aberto nessa sessão sofrerá rollback pelo SQL Server."))
                return;

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, "master", _ssmsEncryptionMode, _ssmsTrustServerCert);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        using (SqlCommand cmd = new SqlCommand("KILL " + spid, conn))
                        {
                            cmd.CommandTimeout = 10;
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.IsNullOrEmpty(err))
                        StyledDialog.Info(this, "Erro ao encerrar sessão", "Não foi possível executar KILL " + spid, err);
                    else
                        AtualizarTransacoesSsmsAsync();
                }));
            });
        }

        // ====================================================================
        //  TELA 3: EDITOR DE QUERIES SQL (ATE 2 QUERIES POR VEZ COM ';')
        // ====================================================================
        private void ShowSsmsQueriesView()
        {
            PararTimerTransacoesSsms();
            _isInDashboardView = false;
            _currentTab = HubActiveTab.Ferramentas;
            _ssmsViewMode = SsmsViewMode.SsmsQueries;
            if (!string.Equals(_ssmsLastFeature, "queries", StringComparison.OrdinalIgnoreCase))
            {
                _ssmsLastFeature = "queries";
                SalvarSsmsConexaoPref();
            }

            Grid rootGrid = new Grid();
            rootGrid.Background = UiTheme.BgWindow;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TopBar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // SubNav + DB picker
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace

            StackPanel titleLeft = CreateBrandHeaderWithTabs(HubActiveTab.Ferramentas);
            Border topBar = BuildTopWindowBar(titleLeft, null);
            Grid.SetRow(topBar, 0);
            rootGrid.Children.Add(topBar);

            StackPanel dbRightExtra = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            dbRightExtra.Children.Add(new TextBlock
            {
                Text = "Banco:",
                Foreground = UiTheme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            _ssmsDbCombo = new ComboBox { Width = 190, Height = 28, FontSize = 11.5, IsEditable = true };
            string matchedDbItem = null;
            foreach (string db in _ssmsOnlineDatabases)
            {
                _ssmsDbCombo.Items.Add(db);
                if (string.Equals(db, _ssmsDatabase, StringComparison.OrdinalIgnoreCase))
                    matchedDbItem = db;
            }
            if (_ssmsDbCombo.Items.Count == 0 && !string.IsNullOrWhiteSpace(_ssmsDatabase))
            {
                _ssmsDbCombo.Items.Add(_ssmsDatabase);
                matchedDbItem = _ssmsDatabase;
            }
            if (matchedDbItem != null)
                _ssmsDbCombo.SelectedItem = matchedDbItem;
            else
                _ssmsDbCombo.Text = _ssmsDatabase;

            Action persistSelectedDbAsync = delegate
            {
                string chosen = _ssmsDbCombo.SelectedItem != null
                    ? _ssmsDbCombo.SelectedItem.ToString()
                    : (_ssmsDbCombo.Text ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(chosen) && !string.Equals(chosen, _ssmsDatabase, StringComparison.OrdinalIgnoreCase))
                {
                    _ssmsDatabase = chosen;
                    ThreadPool.QueueUserWorkItem(delegate { SalvarSsmsConexaoPref(); });
                }
            };
            _ssmsDbCombo.SelectionChanged += delegate { persistSelectedDbAsync(); };
            _ssmsDbCombo.LostFocus += delegate { persistSelectedDbAsync(); };
            dbRightExtra.Children.Add(_ssmsDbCombo);

            Border subNav = CriarBarraNavegacaoSsms(SsmsViewMode.SsmsQueries, dbRightExtra);
            Grid.SetRow(subNav, 1);
            rootGrid.Children.Add(subNav);

            // Workspace: Esquerda = Historico | Direita = Editor SQL + Resultados
            Grid workspace = new Grid();
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270), MinWidth = 200, MaxWidth = 420 });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // PAINEL ESQUERDO: Historico de Queries
            Border historyPane = new Border
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 1, 0)
            };

            Grid histGrid = new Grid();
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            histGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel histHeader = new DockPanel { Margin = new Thickness(12, 10, 10, 6) };
            Button btnClearHist = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClearHist.Height = 22;
            btnClearHist.FontSize = 10;
            btnClearHist.Padding = new Thickness(8, 0, 8, 0);
            btnClearHist.ToolTip = "Limpar histórico de queries";
            btnClearHist.Click += delegate
            {
                if (_ssmsHistory.Count == 0) return;
                if (StyledDialog.AskYesNo(this, "Limpar Histórico", "Deseja apagar todo o histórico de queries do SSMS?"))
                {
                    _ssmsHistory.Clear();
                    SalvarSsmsHistorico();
                    RenderizarHistoricoSsms();
                }
            };
            DockPanel.SetDock(btnClearHist, Dock.Right);
            histHeader.Children.Add(btnClearHist);

            StackPanel histTitleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            histTitleStack.Children.Add(new TextBlock
            {
                Text = "Histórico de Queries",
                Foreground = UiTheme.TextPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold
            });
            _ssmsHistoryCountText = new TextBlock
            {
                Text = "0 execuções",
                Foreground = UiTheme.TextMuted,
                FontSize = 10.5
            };
            histTitleStack.Children.Add(_ssmsHistoryCountText);
            histHeader.Children.Add(histTitleStack);

            Grid.SetRow(histHeader, 0);
            histGrid.Children.Add(histHeader);

            Border histSearchBorder = new Border
            {
                Background = UiTheme.BgInput,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(10, 0, 10, 8),
                Padding = new Thickness(8, 4, 8, 4)
            };
            Grid histSearchInner = new Grid();
            TextBlock histPh = new TextBlock
            {
                Text = "Buscar no histórico...",
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _ssmsHistorySearchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = UiTheme.TextPrimary,
                CaretBrush = UiTheme.AccentLightBlue,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            _ssmsHistorySearchBox.TextChanged += delegate
            {
                histPh.Visibility = string.IsNullOrEmpty(_ssmsHistorySearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                RenderizarHistoricoSsms();
            };
            histSearchInner.Children.Add(histPh);
            histSearchInner.Children.Add(_ssmsHistorySearchBox);
            histSearchBorder.Child = histSearchInner;
            Grid.SetRow(histSearchBorder, 1);
            histGrid.Children.Add(histSearchBorder);

            ScrollViewer histScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(8, 0, 8, 10)
            };
            _ssmsHistoryListPanel = new StackPanel();
            histScroll.Content = _ssmsHistoryListPanel;
            Grid.SetRow(histScroll, 2);
            histGrid.Children.Add(histScroll);

            historyPane.Child = histGrid;
            Grid.SetColumn(historyPane, 0);
            workspace.Children.Add(historyPane);

            GridSplitter vSplitter = new GridSplitter
            {
                Width = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = UiTheme.BorderSubtle,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetColumn(vSplitter, 1);
            workspace.Children.Add(vSplitter);

            // PAINEL DIREITO: Editor SQL + Barra Facilitadores + Resultados
            Grid rightPane = new Grid();
            rightPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            rightPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Facilitadores tags
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star), MinHeight = 120 }); // Editor
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) }); // Splitter
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.25, GridUnitType.Star), MinHeight = 140 }); // Resultados

            Border editorToolbar = new Border
            {
                Background = UiTheme.BgHeader,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 6, 12, 6)
            };

            DockPanel tbDock = new DockPanel();
            StackPanel tbLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _ssmsRunBtn = UiTheme.CreateActionButton("▶ Executar (F5)", "#059669", "#10B981");
            _ssmsRunBtn.Height = 28;
            _ssmsRunBtn.Padding = new Thickness(12, 0, 12, 0);
            _ssmsRunBtn.FontSize = 11.5;
            _ssmsRunBtn.FontWeight = FontWeights.Bold;
            _ssmsRunBtn.Margin = new Thickness(0, 0, 8, 0);
            _ssmsRunBtn.ToolTip = "Executar SQL (F5 ou Ctrl+Enter). Se houver seleção, executa apenas o trecho selecionado.";
            _ssmsRunBtn.Click += delegate { ExecutarQueriesSsmsAsync(); };
            tbLeft.Children.Add(_ssmsRunBtn);

            _ssmsCancelBtn = UiTheme.CreateActionButton("■ Cancelar", "#DC2626", "#EF4444");
            _ssmsCancelBtn.Height = 28;
            _ssmsCancelBtn.Padding = new Thickness(10, 0, 10, 0);
            _ssmsCancelBtn.FontSize = 11;
            _ssmsCancelBtn.Margin = new Thickness(0, 0, 8, 0);
            _ssmsCancelBtn.IsEnabled = false;
            _ssmsCancelBtn.Opacity = 0.45;
            _ssmsCancelBtn.Click += delegate { CancelarQuerySsms(); };
            tbLeft.Children.Add(_ssmsCancelBtn);

            Button btnClearEditor = UiTheme.CreateActionButton("Limpar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnClearEditor.Height = 28;
            btnClearEditor.Padding = new Thickness(10, 0, 10, 0);
            btnClearEditor.FontSize = 11;
            btnClearEditor.Margin = new Thickness(0, 0, 8, 0);
            btnClearEditor.Click += delegate
            {
                if (_ssmsEditorBox != null)
                {
                    _ssmsEditorBox.Text = "";
                    _ssmsEditorBox.Focus();
                }
            };
            tbLeft.Children.Add(btnClearEditor);

            _ssmsExportCsvBtn = UiTheme.CreateActionButton("Exportar CSV", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            _ssmsExportCsvBtn.Height = 28;
            _ssmsExportCsvBtn.Padding = new Thickness(10, 0, 10, 0);
            _ssmsExportCsvBtn.FontSize = 11;
            _ssmsExportCsvBtn.IsEnabled = (_ssmsLastResults != null && _ssmsLastResults.Count > 0);
            _ssmsExportCsvBtn.Opacity = _ssmsExportCsvBtn.IsEnabled ? 1.0 : 0.45;
            _ssmsExportCsvBtn.Click += delegate { ExportarResultadoSsmsCsv(); };
            tbLeft.Children.Add(_ssmsExportCsvBtn);

            Button btnFacilitadores = UiTheme.CreateActionButton("⚡ Adicionar facilitadores", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnFacilitadores.Height = 28;
            btnFacilitadores.Padding = new Thickness(10, 0, 10, 0);
            btnFacilitadores.FontSize = 11;
            btnFacilitadores.Margin = new Thickness(8, 0, 0, 0);
            btnFacilitadores.ToolTip = "Ativar pacotes de tags rápidas (ex: Protheus) para montar queries de estrutura e dicionário";
            btnFacilitadores.Click += delegate { AbrirModalAdicionarFacilitadoresSsms(); };
            tbLeft.Children.Add(btnFacilitadores);

            DockPanel.SetDock(tbLeft, Dock.Left);
            tbDock.Children.Add(tbLeft);

            _ssmsQueryCountBadge = new Border
            {
                Background = UiTheme.TagBg,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _ssmsQueryCountBadgeText = new TextBlock
            {
                Text = "",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            _ssmsQueryCountBadge.Child = _ssmsQueryCountBadgeText;
            DockPanel.SetDock(_ssmsQueryCountBadge, Dock.Right);
            tbDock.Children.Add(_ssmsQueryCountBadge);

            editorToolbar.Child = tbDock;
            Grid.SetRow(editorToolbar, 0);
            rightPane.Children.Add(editorToolbar);

            // Barra de tags de facilitadores (abaixo de Executar F5)
            _ssmsFacilitatorsBarHost = new Border
            {
                Background = UiTheme.BgWindow,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 6, 12, 2),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_ssmsFacilitatorsBarHost, 1);
            rightPane.Children.Add(_ssmsFacilitatorsBarHost);
            RenderizarBarraFacilitadoresSsms();

            Border editorBorder = new Border
            {
                Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#080D16" : "#FFFFFF"),
                Padding = new Thickness(10, 8, 10, 8)
            };
            _ssmsEditorBox = new TextBox
            {
                Text = _ssmsLastEditorText,
                Background = Brushes.Transparent,
                Foreground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#E2E8F0" : "#0F172A"),
                CaretBrush = UiTheme.AccentLightBlue,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 13,
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _ssmsEditorBox.TextChanged += delegate
            {
                _ssmsLastEditorText = _ssmsEditorBox.Text;
                AtualizarContadorQueriesSsms();
            };
            _ssmsEditorBox.SelectionChanged += delegate { AtualizarContadorQueriesSsms(); };
            _ssmsEditorBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.F5 || (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control))
                {
                    e.Handled = true;
                    ExecutarQueriesSsmsAsync();
                }
            };
            editorBorder.Child = _ssmsEditorBox;
            Grid.SetRow(editorBorder, 2);
            rightPane.Children.Add(editorBorder);

            GridSplitter hSplitter = new GridSplitter
            {
                Height = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = UiTheme.BorderSubtle,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetRow(hSplitter, 3);
            rightPane.Children.Add(hSplitter);

            Border resultsHost = new Border
            {
                Background = UiTheme.BgWindow,
                Padding = new Thickness(8, 6, 8, 8)
            };
            _ssmsResultsTabs = new TabControl
            {
                Background = UiTheme.BgCard,
                BorderBrush = UiTheme.BorderSubtle,
                BorderThickness = new Thickness(1)
            };
            _ssmsMessagesBox = new TextBox
            {
                IsReadOnly = true,
                Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#060A10" : "#F8FAFC"),
                Foreground = UiTheme.BrushFromHex(UiTheme.IsDark ? "#CBD5E1" : "#1E293B"),
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10),
                Text = string.Format("Conectado em '{0}' • Banco ativo: [{1}]. Digite sua query SQL e pressione F5.", _ssmsServer, _ssmsDatabase)
            };

            TabItem msgTab = CriarAbaResultadoSsms("Mensagens", _ssmsMessagesBox);
            _ssmsResultsTabs.Items.Add(msgTab);
            _ssmsResultsTabs.SelectedItem = msgTab;

            resultsHost.Child = _ssmsResultsTabs;
            Grid.SetRow(resultsHost, 4);
            rightPane.Children.Add(resultsHost);

            Grid.SetColumn(rightPane, 2);
            workspace.Children.Add(rightPane);

            Grid.SetRow(workspace, 2);
            rootGrid.Children.Add(workspace);

            _pageHost.Content = rootGrid;
            RegistrarAbaEmCache(HubActiveTab.Ferramentas, rootGrid);

            RenderizarHistoricoSsms();
            AtualizarContadorQueriesSsms();
            RegistrarUsoFuncionalidade("abriu editor SQL no SSMS integrado");
        }

        private TabItem CriarAbaResultadoSsms(string headerText, UIElement content)
        {
            TabItem tab = new TabItem();
            tab.Header = new TextBlock
            {
                Text = headerText,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(4, 1, 4, 1)
            };
            tab.Content = content;
            return tab;
        }

        private string ObterSqlAlvoEditorSsms()
        {
            if (_ssmsEditorBox == null) return "";
            if (!string.IsNullOrWhiteSpace(_ssmsEditorBox.SelectedText))
                return _ssmsEditorBox.SelectedText;
            return _ssmsEditorBox.Text ?? "";
        }

        private static SsmsParsedBatch ParseSqlStatementsTerminatedBySemicolon(string sql)
        {
            SsmsParsedBatch result = new SsmsParsedBatch();
            if (string.IsNullOrWhiteSpace(sql))
                return result;

            StringBuilder current = new StringBuilder();
            bool inSingleQuote = false;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool currentHasCode = false;

            int len = sql.Length;
            for (int i = 0; i < len; i++)
            {
                char c = sql[i];
                char next = (i + 1 < len) ? sql[i + 1] : '\0';

                if (inLineComment)
                {
                    current.Append(c);
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    current.Append(c);
                    if (c == '*' && next == '/') { current.Append(next); i++; inBlockComment = false; }
                    continue;
                }
                if (inSingleQuote)
                {
                    current.Append(c);
                    if (c == '\'')
                    {
                        if (next == '\'') { current.Append(next); i++; }
                        else inSingleQuote = false;
                    }
                    continue;
                }
                if (c == '-' && next == '-') { current.Append(c); current.Append(next); i++; inLineComment = true; continue; }
                if (c == '/' && next == '*') { current.Append(c); current.Append(next); i++; inBlockComment = true; continue; }
                if (c == '\'') { inSingleQuote = true; currentHasCode = true; current.Append(c); continue; }

                if (c == ';')
                {
                    string stmt = current.ToString().Trim();
                    if (currentHasCode && !string.IsNullOrWhiteSpace(stmt))
                        result.Statements.Add(stmt + ";");
                    current.Length = 0;
                    currentHasCode = false;
                    continue;
                }

                if (!char.IsWhiteSpace(c)) currentHasCode = true;
                current.Append(c);
            }

            string trailing = current.ToString().Trim();
            if (currentHasCode && !string.IsNullOrWhiteSpace(trailing))
            {
                result.HasUnterminatedTrailingSql = true;
                // Se for apenas 1 query isolada (sem ';' e sem outra instrucao), permite executar sem exigir ';'
                if (result.Statements.Count == 0 && !PareceTerMultiplasQueriesSemPontoVirgula(trailing))
                {
                    result.Statements.Add(trailing);
                    result.HasUnterminatedTrailingSql = false;
                }
            }

            return result;
        }

        private static bool PareceTerMultiplasQueriesSemPontoVirgula(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql)) return false;

            // Remove comentarios e strings antes de inspecionar inicios de instrucao no nivel raiz
            StringBuilder cleaned = new StringBuilder();
            bool inStr = false, inLine = false, inBlock = false;
            int parenDepth = 0;
            int len = sql.Length;
            for (int i = 0; i < len; i++)
            {
                char c = sql[i];
                char next = (i + 1 < len) ? sql[i + 1] : '\0';
                if (inLine) { if (c == '\n') { inLine = false; cleaned.Append('\n'); } continue; }
                if (inBlock) { if (c == '*' && next == '/') { i++; inBlock = false; } continue; }
                if (inStr) { if (c == '\'') { if (next == '\'') i++; else inStr = false; } continue; }
                if (c == '-' && next == '-') { i++; inLine = true; continue; }
                if (c == '/' && next == '*') { i++; inBlock = true; continue; }
                if (c == '\'') { inStr = true; cleaned.Append(' '); continue; }
                if (c == '(') { parenDepth++; continue; }
                if (c == ')') { if (parenDepth > 0) parenDepth--; continue; }
                if (parenDepth == 0) cleaned.Append(c);
            }

            // Conta quantas linhas comecam com comando SQL top-level (ignorando UNION/INTERSECT/EXCEPT + SELECT)
            string[] lines = cleaned.ToString().Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int topLevelStmts = 0;
            bool prevWasSetOpOrCte = false;
            Regex rxStart = new Regex(@"^\s*(SELECT|INSERT|UPDATE|DELETE|EXEC|EXECUTE|CREATE|ALTER|DROP|TRUNCATE|MERGE)\b", RegexOptions.IgnoreCase);
            Regex rxSetOp = new Regex(@"\b(UNION(\s+ALL)?|INTERSECT|EXCEPT)\s*$", RegexOptions.IgnoreCase);

            for (int i = 0; i < lines.Length; i++)
            {
                string ln = lines[i].Trim();
                if (string.IsNullOrEmpty(ln)) continue;

                if (rxStart.IsMatch(ln))
                {
                    if (!prevWasSetOpOrCte)
                        topLevelStmts++;
                    prevWasSetOpOrCte = false;
                }
                else if (rxSetOp.IsMatch(ln))
                {
                    prevWasSetOpOrCte = true;
                }
                else if (ln.StartsWith("WITH ", StringComparison.OrdinalIgnoreCase) || ln.EndsWith(","))
                {
                    prevWasSetOpOrCte = true;
                }
                else if (ln.IndexOf("VALUES", StringComparison.OrdinalIgnoreCase) < 0 &&
                         ln.IndexOf("AS", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    prevWasSetOpOrCte = false;
                }
            }

            return topLevelStmts > 1;
        }

        private void AtualizarContadorQueriesSsms()
        {
            if (_ssmsQueryCountBadge == null || _ssmsQueryCountBadgeText == null) return;

            string raw = ObterSqlAlvoEditorSsms();
            bool isSelection = (_ssmsEditorBox != null && !string.IsNullOrWhiteSpace(_ssmsEditorBox.SelectedText));
            SsmsParsedBatch parsed = ParseSqlStatementsTerminatedBySemicolon(raw);
            int count = parsed.Statements.Count;
            string prefix = isSelection ? "[Seleção] " : "";

            // Nao mostra badge de bloqueio normalmente; exibe somente se houver mais de 1 query sem ';' ou se passar de 5 queries
            if (parsed.HasUnterminatedTrailingSql)
            {
                _ssmsQueryCountBadge.Visibility = Visibility.Visible;
                _ssmsQueryCountBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#451A03" : "#FEF3C7");
                _ssmsQueryCountBadge.BorderBrush = UiTheme.AccentAmber;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.AccentAmber;
                _ssmsQueryCountBadgeText.Text = prefix + "Feche cada query com ';' quando houver mais de uma";
            }
            else if (count > 5)
            {
                _ssmsQueryCountBadge.Visibility = Visibility.Visible;
                _ssmsQueryCountBadge.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#450A0A" : "#FEE2E2");
                _ssmsQueryCountBadge.BorderBrush = UiTheme.AccentRed;
                _ssmsQueryCountBadgeText.Foreground = UiTheme.AccentRed;
                _ssmsQueryCountBadgeText.Text = string.Format("{0}Limite excedido: {1} queries (máx. 5 por execução)", prefix, count);
            }
            else
            {
                _ssmsQueryCountBadge.Visibility = Visibility.Collapsed;
                _ssmsQueryCountBadgeText.Text = "";
            }
        }

        private void CancelarQuerySsms()
        {
            lock (_ssmsCmdLock)
            {
                if (_ssmsActiveCommand != null)
                {
                    try { _ssmsActiveCommand.Cancel(); } catch { }
                }
            }
        }

        private void ExecutarQueriesSsmsAsync()
        {
            if (_ssmsExecuting) return;

            string rawSql = ObterSqlAlvoEditorSsms();
            SsmsParsedBatch parsed = ParseSqlStatementsTerminatedBySemicolon(rawSql);

            if (parsed.HasUnterminatedTrailingSql)
            {
                StyledDialog.Info(this, "SSMS — Feche cada query com ';'",
                    "Quando houver mais de uma query, finalize cada instrução com ';' (ponto e vírgula).",
                    "Adicione ';' ao final de cada query no editor e execute novamente.");
                return;
            }
            if (parsed.Statements.Count == 0)
            {
                StyledDialog.Info(this, "SSMS", "Digite ao menos 1 query SQL para executar.");
                return;
            }
            if (parsed.Statements.Count > 5)
            {
                StyledDialog.Info(this, "SSMS — Limite de Queries",
                    string.Format("O limite máximo é de 5 queries por execução (foram detectadas {0}).", parsed.Statements.Count),
                    "Selecione até 5 queries no editor ou remova as excedentes e execute novamente.");
                return;
            }

            string selectedDb = (_ssmsDbCombo != null && _ssmsDbCombo.SelectedItem != null)
                ? _ssmsDbCombo.SelectedItem.ToString().Trim()
                : ((_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(_ssmsDbCombo.Text)) ? _ssmsDbCombo.Text.Trim() : _ssmsDatabase);
            _ssmsDatabase = string.IsNullOrWhiteSpace(selectedDb) ? "master" : selectedDb;

            string connStr = ConstruirConnectionStringSsms(_ssmsServer, _ssmsUseSqlAuth, _ssmsUser, _ssmsPassword, _ssmsDatabase, _ssmsEncryptionMode, _ssmsTrustServerCert);
            List<string> statementsToRun = new List<string>(parsed.Statements);
            string executedSqlSnapshot = string.Join("\r\n\r\n", statementsToRun.ToArray());
            string capturedServer = _ssmsServer;
            string capturedDb = _ssmsDatabase;

            _ssmsExecuting = true;
            if (_ssmsRunBtn != null) { _ssmsRunBtn.IsEnabled = false; _ssmsRunBtn.Content = "Executando..."; }
            if (_ssmsCancelBtn != null) { _ssmsCancelBtn.IsEnabled = true; _ssmsCancelBtn.Opacity = 1.0; }
            if (_ssmsMessagesBox != null)
                _ssmsMessagesBox.Text = string.Format("Executando {0} {1} em [{2}]...", statementsToRun.Count, statementsToRun.Count == 1 ? "query" : "queries", capturedDb);

            // Salva o ultimo banco usado em background sem travar a UI
            ThreadPool.QueueUserWorkItem(delegate { SalvarSsmsConexaoPref(); });

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<SsmsResultSetInfo> resultSets = new List<SsmsResultSetInfo>();
                StringBuilder msgLog = new StringBuilder();
                bool overallSuccess = true;
                int totalRowsReturned = 0;
                int totalRowsAffected = 0;
                Stopwatch totalSw = Stopwatch.StartNew();

                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.InfoMessage += delegate(object sender, SqlInfoMessageEventArgs args)
                        {
                            if (!string.IsNullOrEmpty(args.Message))
                                msgLog.AppendLine(args.Message);
                        };

                        conn.Open();

                        for (int qIdx = 0; qIdx < statementsToRun.Count; qIdx++)
                        {
                            string stmt = statementsToRun[qIdx];
                            Stopwatch qSw = Stopwatch.StartNew();
                            msgLog.AppendLine(string.Format("-- Query {0} iniciada às {1:HH:mm:ss} em [{2}]", qIdx + 1, DateTime.Now, conn.Database));

                            using (SqlCommand cmd = new SqlCommand(stmt, conn))
                            {
                                cmd.CommandTimeout = 120;
                                lock (_ssmsCmdLock) { _ssmsActiveCommand = cmd; }

                                try
                                {
                                    using (SqlDataReader rdr = cmd.ExecuteReader())
                                    {
                                        int rsSubIdx = 0;
                                        do
                                        {
                                            if (rdr.FieldCount > 0)
                                            {
                                                rsSubIdx++;
                                                DataTable dt = LerResultSetParaDataTableSeguro(rdr, 5000);
                                                totalRowsReturned += dt.Rows.Count;

                                                string tabName = statementsToRun.Count > 1
                                                    ? (rsSubIdx > 1
                                                        ? string.Format("Resultado Q{0}.{1} ({2})", qIdx + 1, rsSubIdx, dt.Rows.Count)
                                                        : string.Format("Resultado {0} ({1})", qIdx + 1, dt.Rows.Count))
                                                    : (rsSubIdx > 1
                                                        ? string.Format("Resultado {0} ({1})", rsSubIdx, dt.Rows.Count)
                                                        : string.Format("Resultado ({0})", dt.Rows.Count));

                                                SsmsResultSetInfo rsi = new SsmsResultSetInfo();
                                                rsi.TabTitle = tabName;
                                                rsi.Table = dt;
                                                rsi.QueryIndex = qIdx + 1;
                                                resultSets.Add(rsi);

                                                msgLog.AppendLine(string.Format("({0} {1})", dt.Rows.Count, dt.Rows.Count == 1 ? "linha retornada" : "linhas retornadas"));
                                            }
                                            else if (rdr.RecordsAffected >= 0)
                                            {
                                                totalRowsAffected += rdr.RecordsAffected;
                                                msgLog.AppendLine(string.Format("({0} {1})", rdr.RecordsAffected, rdr.RecordsAffected == 1 ? "linha afetada" : "linhas afetadas"));
                                            }
                                        }
                                        while (rdr.NextResult());
                                    }

                                    qSw.Stop();
                                    msgLog.AppendLine(string.Format("Query {0} concluída com sucesso em {1} ms.", qIdx + 1, qSw.ElapsedMilliseconds));
                                    msgLog.AppendLine();
                                }
                                catch (SqlException sqlEx)
                                {
                                    overallSuccess = false;
                                    qSw.Stop();
                                    foreach (SqlError err in sqlEx.Errors)
                                    {
                                        msgLog.AppendLine(string.Format("Msg {0}, Nível {1}, Estado {2}, Linha {3}",
                                            err.Number, err.Class, err.State, err.LineNumber));
                                        msgLog.AppendLine(err.Message);
                                    }
                                    msgLog.AppendLine(string.Format("Query {0} interrompida com erro ({1} ms).", qIdx + 1, qSw.ElapsedMilliseconds));
                                    msgLog.AppendLine();
                                    break;
                                }
                                finally
                                {
                                    lock (_ssmsCmdLock) { _ssmsActiveCommand = null; }
                                }
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(conn.Database))
                            capturedDb = conn.Database;
                    }
                }
                catch (Exception ex)
                {
                    overallSuccess = false;
                    msgLog.AppendLine("Erro de execução/conexão: " + ex.Message);
                }

                totalSw.Stop();
                msgLog.AppendLine(string.Format("Tempo total: {0} ms  •  Servidor: {1}  •  Banco: {2}", totalSw.ElapsedMilliseconds, capturedServer, capturedDb));

                string summary = !overallSuccess
                    ? string.Format("Erro • {0}ms", totalSw.ElapsedMilliseconds)
                    : (resultSets.Count > 0
                        ? string.Format("{0} {1} • {2}ms", totalRowsReturned, totalRowsReturned == 1 ? "linha" : "linhas", totalSw.ElapsedMilliseconds)
                        : string.Format("{0} {1} • {2}ms", totalRowsAffected, totalRowsAffected == 1 ? "afetada" : "afetadas", totalSw.ElapsedMilliseconds));

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ssmsExecuting = false;
                    if (_ssmsRunBtn != null) { _ssmsRunBtn.IsEnabled = true; _ssmsRunBtn.Content = "▶ Executar (F5)"; }
                    if (_ssmsCancelBtn != null) { _ssmsCancelBtn.IsEnabled = false; _ssmsCancelBtn.Opacity = 0.45; }

                    if (overallSuccess && !string.IsNullOrWhiteSpace(capturedDb))
                    {
                        bool dbChanged = !string.Equals(_ssmsDatabase, capturedDb, StringComparison.OrdinalIgnoreCase);
                        _ssmsDatabase = capturedDb;
                        if (_ssmsDbCombo != null && !string.Equals(_ssmsDbCombo.Text, capturedDb, StringComparison.OrdinalIgnoreCase))
                            _ssmsDbCombo.Text = capturedDb;
                        if (dbChanged)
                            ThreadPool.QueueUserWorkItem(delegate { SalvarSsmsConexaoPref(); });
                    }

                    _ssmsLastResults = resultSets;
                    if (_ssmsExportCsvBtn != null)
                    {
                        bool canExport = resultSets.Count > 0;
                        _ssmsExportCsvBtn.IsEnabled = canExport;
                        _ssmsExportCsvBtn.Opacity = canExport ? 1.0 : 0.45;
                    }

                    if (_ssmsResultsTabs != null)
                    {
                        _ssmsResultsTabs.Items.Clear();
                        foreach (SsmsResultSetInfo rsi in resultSets)
                        {
                            DataGrid grid = CriarDataGridBaseSsms();
                            PreencherColunasDataGridSsms(grid, rsi.Table, true);
                            TabItem resTab = CriarAbaResultadoSsms(rsi.TabTitle, grid);
                            resTab.Tag = rsi;
                            _ssmsResultsTabs.Items.Add(resTab);
                        }

                        if (_ssmsMessagesBox != null)
                            _ssmsMessagesBox.Text = msgLog.ToString();

                        TabItem msgTab = CriarAbaResultadoSsms(overallSuccess ? "Mensagens" : "Mensagens (Erro)", _ssmsMessagesBox);
                        _ssmsResultsTabs.Items.Add(msgTab);
                        _ssmsResultsTabs.SelectedIndex = (resultSets.Count > 0 && overallSuccess) ? 0 : (_ssmsResultsTabs.Items.Count - 1);
                    }

                    SsmsHistoryEntry entry = new SsmsHistoryEntry();
                    entry.Timestamp = DateTime.Now.ToString("dd/MM HH:mm:ss");
                    entry.Server = capturedServer;
                    entry.Database = capturedDb;
                    entry.Sql = executedSqlSnapshot;
                    entry.Success = overallSuccess;
                    entry.Summary = summary;
                    _ssmsHistory.Insert(0, entry);
                    if (_ssmsHistory.Count > 100) _ssmsHistory.RemoveRange(100, _ssmsHistory.Count - 100);
                    RenderizarHistoricoSsms();
                    ThreadPool.QueueUserWorkItem(delegate { SalvarSsmsHistorico(); });

                    if (overallSuccess)
                        RegistrarUsoFuncionalidade("executou query no SSMS integrado");
                }));
            });
        }

        private static DataTable LerResultSetParaDataTableSeguro(SqlDataReader rdr, int maxRows)
        {
            DataTable dt = new DataTable();
            Dictionary<string, int> nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rdr.FieldCount; i++)
            {
                string rawName = rdr.GetName(i);
                if (string.IsNullOrWhiteSpace(rawName))
                    rawName = "(Sem nome " + (i + 1) + ")";

                string finalName = rawName;
                int count;
                if (nameCounts.TryGetValue(rawName, out count))
                {
                    count++;
                    nameCounts[rawName] = count;
                    finalName = string.Format("{0} ({1})", rawName, count);
                }
                else
                {
                    nameCounts[rawName] = 1;
                }

                dt.Columns.Add(finalName, typeof(string));
            }

            int rowCount = 0;
            while (rdr.Read())
            {
                if (rowCount >= maxRows) break;

                object[] vals = new object[rdr.FieldCount];
                for (int i = 0; i < rdr.FieldCount; i++)
                {
                    if (rdr.IsDBNull(i))
                    {
                        vals[i] = "NULL";
                    }
                    else
                    {
                        object v = rdr.GetValue(i);
                        byte[] bytes = v as byte[];
                        if (bytes != null)
                        {
                            int show = Math.Min(bytes.Length, 32);
                            StringBuilder hex = new StringBuilder("0x", show * 2 + 6);
                            for (int b = 0; b < show; b++)
                                hex.Append(bytes[b].ToString("X2"));
                            if (bytes.Length > show) hex.Append("...");
                            vals[i] = hex.ToString();
                        }
                        else if (v is DateTime)
                        {
                            vals[i] = ((DateTime)v).ToString("yyyy-MM-dd HH:mm:ss");
                        }
                        else
                        {
                            vals[i] = Convert.ToString(v);
                        }
                    }
                }
                dt.Rows.Add(vals);
                rowCount++;
            }

            return dt;
        }

        private void AtualizarGridHistoricoLocksSsms()
        {
            if (_ssmsLockHistTab != null)
            {
                TextBlock hdr = _ssmsLockHistTab.Header as TextBlock;
                if (hdr != null)
                    hdr.Text = string.Format("Histórico de Locks ({0})", _ssmsLockHistory.Count);
            }
            if (_ssmsLockHistGrid == null) return;

            DataTable dt = new DataTable();
            dt.Columns.Add("Data/Hora", typeof(string));
            dt.Columns.Add("Banco", typeof(string));
            dt.Columns.Add("SPID Bloqueado", typeof(string));
            dt.Columns.Add("Bloqueador", typeof(string));
            dt.Columns.Add("WaitType", typeof(string));
            dt.Columns.Add("Espera (ms)", typeof(string));
            dt.Columns.Add("Login", typeof(string));
            dt.Columns.Add("Programa", typeof(string));
            dt.Columns.Add("SQL Bloqueado", typeof(string));
            dt.Columns.Add("SQL Bloqueador", typeof(string));

            foreach (SsmsLockHistoryEntry e in _ssmsLockHistory)
            {
                dt.Rows.Add(
                    e.Timestamp ?? "",
                    e.Database ?? "-",
                    e.BlockedSpid.ToString(),
                    e.BlockingSpid.ToString(),
                    e.WaitType ?? "-",
                    e.WaitMs.ToString(),
                    e.Login ?? "-",
                    e.ProgramName ?? "-",
                    e.BlockedSql ?? "",
                    e.BlockingSql ?? "");
            }
            PreencherColunasDataGridSsms(_ssmsLockHistGrid, dt);
        }

        private void ExportarHistoricoLocksCsv()
        {
            if (_ssmsLockHistory == null || _ssmsLockHistory.Count == 0)
            {
                StyledDialog.Info(this, "Exportar Histórico de Locks", "Nenhum lock registrado no histórico ainda.");
                return;
            }
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.FileName = string.Format("ssms_historico_locks_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
            sfd.Filter = "CSV (*.csv)|*.csv";
            if (sfd.ShowDialog(this) != true) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("DataHora;Servidor;Banco;SPID_Bloqueado;SPID_Bloqueador;WaitType;EsperaMs;Login;Host;Programa;SQL_Bloqueado;SQL_Bloqueador");
                foreach (SsmsLockHistoryEntry e in _ssmsLockHistory)
                {
                    sb.AppendLine(string.Join(";", new string[]
                    {
                        EscaparCelulaCsvSsms(e.Timestamp),
                        EscaparCelulaCsvSsms(e.Server),
                        EscaparCelulaCsvSsms(e.Database),
                        e.BlockedSpid.ToString(),
                        e.BlockingSpid.ToString(),
                        EscaparCelulaCsvSsms(e.WaitType),
                        e.WaitMs.ToString(),
                        EscaparCelulaCsvSsms(e.Login),
                        EscaparCelulaCsvSsms(e.Host),
                        EscaparCelulaCsvSsms(e.ProgramName),
                        EscaparCelulaCsvSsms(e.BlockedSql),
                        EscaparCelulaCsvSsms(e.BlockingSql)
                    }));
                }
                File.WriteAllText(sfd.FileName, "\uFEFF" + sb.ToString(), Encoding.UTF8);
                StyledDialog.Info(this, "CSV Exportado", "Histórico de locks exportado com sucesso!", sfd.FileName);
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Exportar", ex.Message);
            }
        }

        private class SsmsGridRow
        {
            public readonly string[] Values;

            public SsmsGridRow(string[] values)
            {
                Values = values;
            }

            public string this[int index]
            {
                get { return (Values != null && index >= 0 && index < Values.Length) ? Values[index] : ""; }
            }
        }

        private static string ObterValorCelulaSsms(object item, int colIdx)
        {
            SsmsGridRow fastRow = item as SsmsGridRow;
            if (fastRow != null)
                return fastRow[colIdx] ?? "";

            DataRowView drv = item as DataRowView;
            if (drv != null && colIdx >= 0 && colIdx < drv.Row.ItemArray.Length)
                return Convert.ToString(drv.Row[colIdx]) ?? "";

            return "";
        }

        private static void CopiarSelecaoDataGridSsms(DataGrid dg, bool includeHeaders, bool trimValues, bool fullRows)
        {
            if (dg == null) return;
            try
            {
                Dictionary<object, SortedDictionary<int, string>> rowMap = new Dictionary<object, SortedDictionary<int, string>>();
                List<object> orderedRows = new List<object>();
                SortedSet<int> usedColIndices = new SortedSet<int>();

                if (fullRows)
                {
                    HashSet<object> seen = new HashSet<object>();
                    if (dg.SelectedItems != null && dg.SelectedItems.Count > 0)
                    {
                        foreach (object obj in dg.SelectedItems)
                        {
                            if ((obj is SsmsGridRow || obj is DataRowView) && seen.Add(obj)) orderedRows.Add(obj);
                        }
                    }
                    if (dg.SelectedCells != null)
                    {
                        foreach (DataGridCellInfo ci in dg.SelectedCells)
                        {
                            if ((ci.Item is SsmsGridRow || ci.Item is DataRowView) && seen.Add(ci.Item)) orderedRows.Add(ci.Item);
                        }
                    }
                    for (int c = 0; c < dg.Columns.Count; c++) usedColIndices.Add(c);
                    foreach (object rowObj in orderedRows)
                    {
                        SortedDictionary<int, string> cols = new SortedDictionary<int, string>();
                        for (int c = 0; c < dg.Columns.Count; c++)
                        {
                            string v = ObterValorCelulaSsms(rowObj, c);
                            if (trimValues) v = v.Trim();
                            cols[c] = v;
                        }
                        rowMap[rowObj] = cols;
                    }
                }
                else if (dg.SelectedCells != null && dg.SelectedCells.Count > 0)
                {
                    foreach (DataGridCellInfo ci in dg.SelectedCells)
                    {
                        if ((!(ci.Item is SsmsGridRow) && !(ci.Item is DataRowView)) || ci.Column == null) continue;
                        int colIdx = dg.Columns.IndexOf(ci.Column);
                        if (colIdx < 0) continue;

                        if (!rowMap.ContainsKey(ci.Item))
                        {
                            rowMap[ci.Item] = new SortedDictionary<int, string>();
                            orderedRows.Add(ci.Item);
                        }
                        string v = ObterValorCelulaSsms(ci.Item, colIdx);
                        if (trimValues) v = v.Trim();
                        rowMap[ci.Item][colIdx] = v;
                        usedColIndices.Add(colIdx);
                    }
                }

                if (orderedRows.Count == 0 || usedColIndices.Count == 0)
                    return;

                StringBuilder sb = new StringBuilder();
                if (includeHeaders)
                {
                    bool firstH = true;
                    foreach (int c in usedColIndices)
                    {
                        if (!firstH) sb.Append('\t');
                        firstH = false;
                        sb.Append(c < dg.Columns.Count ? Convert.ToString(dg.Columns[c].Header) : "");
                    }
                    sb.AppendLine();
                }

                for (int r = 0; r < orderedRows.Count; r++)
                {
                    SortedDictionary<int, string> cols = rowMap[orderedRows[r]];
                    bool firstC = true;
                    foreach (int c in usedColIndices)
                    {
                        if (!firstC) sb.Append('\t');
                        firstC = false;
                        string v;
                        if (cols.TryGetValue(c, out v))
                            sb.Append(v);
                    }
                    if (r < orderedRows.Count - 1)
                        sb.AppendLine();
                }

                Clipboard.SetText(sb.ToString());
            }
            catch { }
        }

        private static SolidColorBrush FreezeBrush(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)UiTheme.BrushFromHex(hex);
            if (b.CanFreeze && !b.IsFrozen) b.Freeze();
            return b;
        }

        private DataGrid CriarDataGridBaseSsms()
        {
            DataGrid dg = new DataGrid();
            dg.AutoGenerateColumns = false;
            dg.IsReadOnly = true;
            dg.CanUserAddRows = false;
            dg.CanUserDeleteRows = false;
            dg.CanUserResizeColumns = true;
            dg.CanUserSortColumns = true;
            dg.CanUserReorderColumns = false;
            dg.SelectionMode = DataGridSelectionMode.Extended;
            dg.SelectionUnit = DataGridSelectionUnit.CellOrRowHeader;
            dg.ClipboardCopyMode = DataGridClipboardCopyMode.ExcludeHeader;
            dg.HeadersVisibility = DataGridHeadersVisibility.All;
            dg.GridLinesVisibility = DataGridGridLinesVisibility.All;

            // Virtualizacao estrita e modo de texto otimizado para selecao fluida sem travamento
            dg.EnableRowVirtualization = true;
            dg.EnableColumnVirtualization = true;
            dg.RowHeight = 24;
            VirtualizingStackPanel.SetIsVirtualizing(dg, true);
            VirtualizingStackPanel.SetVirtualizationMode(dg, VirtualizationMode.Recycling);
            VirtualizingStackPanel.SetCacheLengthUnit(dg, VirtualizationCacheLengthUnit.Item);
            VirtualizingStackPanel.SetCacheLength(dg, new VirtualizationCacheLength(12, 12));
            ScrollViewer.SetCanContentScroll(dg, true);
            ScrollViewer.SetIsDeferredScrollingEnabled(dg, false);
            TextOptions.SetTextFormattingMode(dg, TextFormattingMode.Display);

            Brush bgBrush = FreezeBrush(UiTheme.IsDark ? "#080D16" : "#FFFFFF");
            Brush rowBgBrush = FreezeBrush(UiTheme.IsDark ? "#0B1220" : "#FFFFFF");
            Brush altRowBgBrush = FreezeBrush(UiTheme.IsDark ? "#0F172A" : "#F8FAFC");
            Brush lineBrush = FreezeBrush(UiTheme.IsDark ? "#243044" : "#CBD5E1");
            Brush selCellBg = FreezeBrush(UiTheme.IsDark ? "#1D4ED8" : "#BFDBFE");
            Brush selCellFg = FreezeBrush(UiTheme.IsDark ? "#FFFFFF" : "#0F172A");

            dg.Background = bgBrush;
            dg.RowBackground = rowBgBrush;
            dg.AlternatingRowBackground = altRowBgBrush;
            dg.Foreground = UiTheme.TextPrimary;
            dg.BorderThickness = new Thickness(0);
            dg.HorizontalGridLinesBrush = lineBrush;
            dg.VerticalGridLinesBrush = lineBrush;
            dg.FontFamily = new FontFamily("Consolas, Courier New, monospace");
            dg.FontSize = 11.5;

            // Template de cabecalho usando TextBlock puro: impede que WPF consuma '_' como AccessKey (ex: A1_COD nao vira A1COD)
            DataTemplate headerTemplate = new DataTemplate();
            FrameworkElementFactory headerTxt = new FrameworkElementFactory(typeof(TextBlock));
            headerTxt.SetBinding(TextBlock.TextProperty, new Binding());
            headerTxt.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            headerTxt.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            headerTemplate.VisualTree = headerTxt;

            Style colHeaderStyle = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
            colHeaderStyle.Setters.Add(new Setter(Control.BackgroundProperty, UiTheme.BgHeader));
            colHeaderStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.TextPrimary));
            colHeaderStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            colHeaderStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
            colHeaderStyle.Setters.Add(new Setter(Control.BorderBrushProperty, lineBrush));
            colHeaderStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 1, 1)));
            colHeaderStyle.Setters.Add(new Setter(ContentControl.ContentTemplateProperty, headerTemplate));
            dg.ColumnHeaderStyle = colHeaderStyle;

            // ControlTemplate minimalista para DataGridCell: elimina sobrecarga de focus/visual states durante selecao por arraste
            ControlTemplate fastCellTemplate = new ControlTemplate(typeof(DataGridCell));
            FrameworkElementFactory cellBd = new FrameworkElementFactory(typeof(Border));
            cellBd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            cellBd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cellBd.AppendChild(cp);
            fastCellTemplate.VisualTree = cellBd;

            Style cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 2, 6, 2)));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            cellStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            cellStyle.Setters.Add(new Setter(Control.TemplateProperty, fastCellTemplate));
            Trigger selTrig = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            selTrig.Setters.Add(new Setter(Control.BackgroundProperty, selCellBg));
            selTrig.Setters.Add(new Setter(Control.ForegroundProperty, selCellFg));
            cellStyle.Triggers.Add(selTrig);
            dg.CellStyle = cellStyle;

            // Atalhos de copia: Ctrl+C copia SOMENTE os valores das celulas (sem nome da coluna); Ctrl+Shift+C copia com cabecalhos
            dg.PreviewKeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.Key == Key.C && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    bool withHeaders = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                    CopiarSelecaoDataGridSsms(dg, withHeaders, false, false);
                    ev.Handled = true;
                }
            };

            // Menu de contexto rico nas celulas de resultado
            ContextMenu cm = UiTheme.CreateDarkContextMenu();
            cm.Items.Add(UiTheme.CreateDarkMenuItem("Copiar célula(s) — só valores (Ctrl+C)", UiTheme.CreateCopyIcon(UiTheme.AccentLightBlue, 13), delegate
            {
                CopiarSelecaoDataGridSsms(dg, false, false, false);
            }));
            cm.Items.Add(UiTheme.CreateDarkMenuItem("Copiar só valores sem espaços (Trim)", UiTheme.CreateCopyIcon(UiTheme.AccentGreen, 13), delegate
            {
                CopiarSelecaoDataGridSsms(dg, false, true, false);
            }));
            cm.Items.Add(UiTheme.CreateDarkMenuItem("Copiar com nome das colunas (Ctrl+Shift+C)", UiTheme.CreateCopyIcon(UiTheme.TextSecondary, 13), delegate
            {
                CopiarSelecaoDataGridSsms(dg, true, false, false);
            }));
            cm.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });
            cm.Items.Add(UiTheme.CreateDarkMenuItem("Copiar linha inteira (só valores)", UiTheme.CreateSourcesListIcon(UiTheme.TextSecondary, 13), delegate
            {
                CopiarSelecaoDataGridSsms(dg, false, false, true);
            }));
            dg.ContextMenu = cm;

            return dg;
        }

        private static void PreencherColunasDataGridSsms(DataGrid dg, DataTable dt, bool useFastRows = false)
        {
            dg.ItemsSource = null;
            dg.Columns.Clear();

            Style cellTextStyle = new Style(typeof(TextBlock));
            cellTextStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            cellTextStyle.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));

            int colCount = dt.Columns.Count;
            int sampleRows = Math.Min(dt.Rows.Count, 25);
            for (int i = 0; i < colCount; i++)
            {
                string colName = dt.Columns[i].ColumnName ?? "";
                int maxLen = colName.Length;
                for (int r = 0; r < sampleRows; r++)
                {
                    string val = Convert.ToString(dt.Rows[r][i]) ?? "";
                    if (val.Length > maxLen) maxLen = val.Length;
                }
                double calcWidth = Math.Max(76.0, Math.Min(300.0, maxLen * 7.4 + 24.0));

                DataGridTextColumn col = new DataGridTextColumn();
                col.Header = colName;
                Binding b = new Binding(string.Format("[{0}]", i));
                b.Mode = BindingMode.OneTime;
                col.Binding = b;
                col.ElementStyle = cellTextStyle;
                col.Width = new DataGridLength(calcWidth);
                col.MinWidth = 60;
                col.MaxWidth = 460;
                dg.Columns.Add(col);
            }

            if (useFastRows)
            {
                List<SsmsGridRow> fastRows = new List<SsmsGridRow>(dt.Rows.Count);
                for (int r = 0; r < dt.Rows.Count; r++)
                {
                    DataRow dr = dt.Rows[r];
                    string[] vals = new string[colCount];
                    for (int c = 0; c < colCount; c++)
                        vals[c] = Convert.ToString(dr[c]) ?? "";
                    fastRows.Add(new SsmsGridRow(vals));
                }
                dg.ItemsSource = fastRows;
            }
            else
            {
                dg.ItemsSource = dt.DefaultView;
            }
        }

        private void ExportarResultadoSsmsCsv()
        {
            if (_ssmsResultsTabs == null) return;
            TabItem selectedTab = _ssmsResultsTabs.SelectedItem as TabItem;
            SsmsResultSetInfo rsi = selectedTab != null ? (selectedTab.Tag as SsmsResultSetInfo) : null;
            if (rsi == null && _ssmsLastResults != null && _ssmsLastResults.Count > 0)
                rsi = _ssmsLastResults[0];

            if (rsi == null || rsi.Table == null)
            {
                StyledDialog.Info(this, "Exportar CSV", "Nenhum resultado em grade disponível para exportar.");
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.FileName = string.Format("ssms_resultado_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
            sfd.Filter = "CSV (*.csv)|*.csv";
            if (sfd.ShowDialog(this) != true) return;

            try
            {
                StringBuilder sb = new StringBuilder();
                DataTable dt = rsi.Table;
                for (int c = 0; c < dt.Columns.Count; c++)
                {
                    if (c > 0) sb.Append(';');
                    sb.Append(EscaparCelulaCsvSsms(dt.Columns[c].ColumnName));
                }
                sb.AppendLine();

                foreach (DataRow row in dt.Rows)
                {
                    for (int c = 0; c < dt.Columns.Count; c++)
                    {
                        if (c > 0) sb.Append(';');
                        sb.Append(EscaparCelulaCsvSsms(Convert.ToString(row[c])));
                    }
                    sb.AppendLine();
                }

                File.WriteAllText(sfd.FileName, "\uFEFF" + sb.ToString(), Encoding.UTF8);
                StyledDialog.Info(this, "CSV Exportado", "Resultado exportado com sucesso!", sfd.FileName);
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Exportar CSV", ex.Message);
            }
        }

        private static string EscaparCelulaCsvSsms(string val)
        {
            string s = (val ?? "").Replace("\r", " ").Replace("\n", " ");
            if (s.Contains(";") || s.Contains("\""))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private void RenderizarHistoricoSsms()
        {
            if (_ssmsHistoryListPanel == null) return;
            _ssmsHistoryListPanel.Children.Clear();

            string filter = (_ssmsHistorySearchBox != null && _ssmsHistorySearchBox.Text != null)
                ? _ssmsHistorySearchBox.Text.Trim().ToLowerInvariant()
                : "";

            List<SsmsHistoryEntry> visible = new List<SsmsHistoryEntry>();
            foreach (SsmsHistoryEntry h in _ssmsHistory)
            {
                if (h == null) continue;
                if (!string.IsNullOrEmpty(filter))
                {
                    bool ok =
                        (h.Sql != null && h.Sql.ToLowerInvariant().Contains(filter)) ||
                        (h.Database != null && h.Database.ToLowerInvariant().Contains(filter)) ||
                        (h.Timestamp != null && h.Timestamp.ToLowerInvariant().Contains(filter));
                    if (!ok) continue;
                }
                visible.Add(h);
            }

            if (_ssmsHistoryCountText != null)
                _ssmsHistoryCountText.Text = string.Format("{0} {1}", visible.Count, visible.Count == 1 ? "execução" : "execuções");

            if (visible.Count == 0)
            {
                _ssmsHistoryListPanel.Children.Add(new TextBlock
                {
                    Text = "Nenhuma query no histórico ainda.",
                    Foreground = UiTheme.TextMuted,
                    FontSize = 11.5,
                    Margin = new Thickness(6, 12, 6, 0),
                    TextWrapping = TextWrapping.Wrap
                });
                return;
            }

            foreach (SsmsHistoryEntry entry in visible)
            {
                SsmsHistoryEntry captured = entry;

                Border item = new Border
                {
                    Background = UiTheme.BgWindow,
                    BorderBrush = UiTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 7, 9, 7),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand,
                    ToolTip = captured.Sql
                };

                item.MouseEnter += delegate
                {
                    item.BorderBrush = UiTheme.AccentLightBlue;
                    item.Background = UiTheme.BrushFromHex(UiTheme.IsDark ? "#131D30" : "#F1F5F9");
                };
                item.MouseLeave += delegate
                {
                    item.BorderBrush = UiTheme.BorderSubtle;
                    item.Background = UiTheme.BgWindow;
                };

                StackPanel sp = new StackPanel();
                DockPanel top = new DockPanel();
                TextBlock lblTime = new TextBlock { Text = captured.Timestamp ?? "", Foreground = UiTheme.TextMuted, FontSize = 10 };
                DockPanel.SetDock(lblTime, Dock.Left);
                top.Children.Add(lblTime);

                TextBlock lblStatus = new TextBlock
                {
                    Text = (captured.Success ? "✓ " : "✕ ") + (captured.Summary ?? ""),
                    Foreground = captured.Success ? UiTheme.AccentGreen : UiTheme.AccentRed,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                DockPanel.SetDock(lblStatus, Dock.Right);
                top.Children.Add(lblStatus);
                sp.Children.Add(top);

                if (!string.IsNullOrEmpty(captured.Database))
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "[" + captured.Database + "]",
                        Foreground = UiTheme.AccentAmber,
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, 2, 0, 3)
                    });
                }

                string preview = (captured.Sql ?? "").Replace("\r\n", " ").Replace("\n", " ").Trim();
                while (preview.Contains("  ")) preview = preview.Replace("  ", " ");
                if (preview.Length > 92) preview = preview.Substring(0, 92) + "...";

                sp.Children.Add(new TextBlock
                {
                    Text = preview,
                    Foreground = UiTheme.TextSecondary,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 10.5,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 32
                });

                item.Child = sp;
                item.MouseLeftButtonUp += delegate
                {
                    if (_ssmsEditorBox != null)
                    {
                        _ssmsEditorBox.Text = captured.Sql ?? "";
                        _ssmsEditorBox.Focus();
                        _ssmsEditorBox.CaretIndex = _ssmsEditorBox.Text.Length;
                    }
                    if (_ssmsDbCombo != null && !string.IsNullOrWhiteSpace(captured.Database))
                    {
                        _ssmsDbCombo.Text = captured.Database;
                        _ssmsDatabase = captured.Database;
                    }
                };

                _ssmsHistoryListPanel.Children.Add(item);
            }
        }

        // ====================================================================
        //  ICONES VETORIAIS (SSMS 21 FLUENT AZUL/CIANO + HUB CARDS)
        // ====================================================================
        private string ObterCaminhoFerramentasCustomJson()
        {
            return !string.IsNullOrEmpty(_appDataDir) ? Path.Combine(_appDataDir, "ferramentas_custom.json") : null;
        }

        private void CarregarFerramentasCustomizadas()
        {
            if (_customToolsLoaded) return;
            _customToolsLoaded = true;
            _customTools.Clear();
            _hiddenBuiltInTools.Clear();

            try
            {
                string jsonPath = ObterCaminhoFerramentasCustomJson();
                if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath)) return;

                JavaScriptSerializer jss = new JavaScriptSerializer();
                Dictionary<string, object> root = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (root == null) return;

                if (root.ContainsKey("hiddenBuiltIns") && root["hiddenBuiltIns"] is System.Collections.ArrayList)
                {
                    foreach (object o in (System.Collections.ArrayList)root["hiddenBuiltIns"])
                    {
                        if (o != null && !string.IsNullOrWhiteSpace(o.ToString()))
                            _hiddenBuiltInTools.Add(o.ToString().Trim());
                    }
                }

                if (root.ContainsKey("tools") && root["tools"] is System.Collections.ArrayList)
                {
                    foreach (object o in (System.Collections.ArrayList)root["tools"])
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        CustomToolEntry item = new CustomToolEntry();
                        item.Id = d.ContainsKey("id") && d["id"] != null ? d["id"].ToString() : ("tool_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                        item.Name = d.ContainsKey("name") && d["name"] != null ? d["name"].ToString() : "";
                        item.Description = d.ContainsKey("description") && d["description"] != null ? d["description"].ToString() : "";
                        item.Category = d.ContainsKey("category") && d["category"] != null ? d["category"].ToString() : "Aplicativo";
                        item.TargetPath = d.ContainsKey("targetPath") && d["targetPath"] != null ? d["targetPath"].ToString() : "";
                        item.Arguments = d.ContainsKey("arguments") && d["arguments"] != null ? d["arguments"].ToString() : "";
                        item.AccentHex = d.ContainsKey("accentHex") && d["accentHex"] != null ? d["accentHex"].ToString() : "#0284C7";
                        if (!string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.TargetPath))
                            _customTools.Add(item);
                    }
                }
            }
            catch { }
        }

        private void SalvarFerramentasCustomizadas()
        {
            try
            {
                string jsonPath = ObterCaminhoFerramentasCustomJson();
                if (string.IsNullOrEmpty(jsonPath)) return;

                Dictionary<string, object> root = new Dictionary<string, object>();
                root["hiddenBuiltIns"] = _hiddenBuiltInTools.ToArray();

                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
                foreach (CustomToolEntry t in _customTools)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = t.Id ?? "";
                    d["name"] = t.Name ?? "";
                    d["description"] = t.Description ?? "";
                    d["category"] = t.Category ?? "Aplicativo";
                    d["targetPath"] = t.TargetPath ?? "";
                    d["arguments"] = t.Arguments ?? "";
                    d["accentHex"] = t.AccentHex ?? "#0284C7";
                    list.Add(d);
                }
                root["tools"] = list;

                JavaScriptSerializer jss = new JavaScriptSerializer();
                File.WriteAllText(jsonPath, jss.Serialize(root), Encoding.UTF8);
            }
            catch { }
        }

        private void RestaurarFerramentasPadrao()
        {
            bool ok = StyledDialog.AskYesNo(this,
                "Restaurar Ferramentas",
                "Deseja restaurar a aba Ferramentas para o padrão original?",
                "As ferramentas nativas (SSMS, Visual Studio Code, Azure DevOps, TOTVS ContentMaker e TOTVS Scope) serão mantidas e todas as ferramentas personalizadas serão removidas.");
            if (!ok) return;

            try
            {
                string jsonPath = ObterCaminhoFerramentasCustomJson();
                if (!string.IsNullOrEmpty(jsonPath) && File.Exists(jsonPath))
                    File.Delete(jsonPath);
            }
            catch { }

            _customTools.Clear();
            _hiddenBuiltInTools.Clear();
            _customToolsLoaded = true;
            RegistrarUsoFuncionalidade("restaurou Ferramentas para o padrão");
            NotificarWindows("Ferramentas Restauradas", "A aba Ferramentas voltou ao padrão original.");
            ShowFerramentasView();
        }

        private static UIElement ExtrairIconeFerramentaWindows(string targetPath, Brush fallbackBrush, double size)
        {
            if (!string.IsNullOrWhiteSpace(targetPath) &&
                !targetPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !targetPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if (File.Exists(targetPath))
                    {
                        using (System.Drawing.Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(targetPath))
                        {
                            if (ico != null)
                            {
                                System.Windows.Media.Imaging.BitmapSource src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                                    ico.Handle,
                                    Int32Rect.Empty,
                                    System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight((int)size, (int)size));
                                src.Freeze();
                                Image img = new Image();
                                img.Source = src;
                                img.Width = size;
                                img.Height = size;
                                img.Stretch = Stretch.Uniform;
                                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                                return img;
                            }
                        }
                    }
                }
                catch { }
            }

            return UiTheme.CreateTerminalPlayIcon(fallbackBrush, size * 0.72);
        }

        private void ExecutarFerramentaCustomizada(CustomToolEntry tool)
        {
            if (tool == null || string.IsNullOrWhiteSpace(tool.TargetPath)) return;
            string target = tool.TargetPath.Trim();
            string args = (tool.Arguments ?? "").Trim();

            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                RegistrarUsoFuncionalidade("abriu ferramenta: " + tool.Name);
                AbrirNavegadorPadraoDoSistema(target);
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errMsg = null;
                bool missing = false;
                try
                {
                    bool exists = File.Exists(target) || Directory.Exists(target);
                    if (!exists)
                    {
                        missing = true;
                    }
                    else
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = target;
                        if (!string.IsNullOrEmpty(args))
                            psi.Arguments = args;
                        string workDir = Directory.Exists(target) ? target : Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir))
                            psi.WorkingDirectory = workDir;

                        bool isDirectExe = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                        psi.UseShellExecute = !isDirectExe;
                        Process.Start(psi);
                    }
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (missing)
                    {
                        StyledDialog.Info(this, "Caminho não encontrado",
                            string.Format("O arquivo/executável da ferramenta \"{0}\" não foi encontrado.", tool.Name),
                            target);
                    }
                    else if (!string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Erro ao Executar Ferramenta",
                            string.Format("Não foi possível executar \"{0}\".", tool.Name),
                            errMsg);
                    }
                    else
                    {
                        RegistrarUsoFuncionalidade("executou ferramenta: " + tool.Name);
                        NotificarWindows("Ferramenta Iniciada", string.Format("{0} foi aberto.", tool.Name));
                    }
                }));
            });
        }

        private void AbrirModalCriarOuEditarFerramenta(CustomToolEntry existing)
        {
            bool isEdit = (existing != null);
            string selectedHex = (isEdit && !string.IsNullOrWhiteSpace(existing.AccentHex))
                ? existing.AccentHex
                : _centralAccentPalette[0];

            Window dlg = new Window();
            dlg.Title = isEdit ? ("Editar ferramenta — " + existing.Name) : "Nova ferramenta — Windows";
            dlg.Owner = this;
            dlg.Width = 540;
            dlg.SizeToContent = SizeToContent.Height;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

            Border body = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(20) };
            StackPanel stack = new StackPanel();

            stack.Children.Add(new TextBlock
            {
                Text = "Nome da ferramenta *",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            TextBox txtName = CriarInputModalCentral(isEdit ? existing.Name : "");
            stack.Children.Add(txtName);

            stack.Children.Add(new TextBlock
            {
                Text = "Caminho do Windows (.exe, .lnk, .bat, .cmd) ou URL *",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });

            Grid pathGrid = new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox txtPath = CriarInputModalCentral(isEdit ? existing.TargetPath : "");
            Grid.SetColumn(txtPath, 0);
            pathGrid.Children.Add(txtPath);

            Button btnBrowse = UiTheme.CreateActionButton("Procurar...", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
            btnBrowse.Height = 32;
            btnBrowse.Padding = new Thickness(12, 0, 12, 0);
            btnBrowse.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Selecione o executável ou atalho da ferramenta";
                ofd.Filter = "Executáveis e Atalhos (*.exe;*.lnk;*.bat;*.cmd;*.msc)|*.exe;*.lnk;*.bat;*.cmd;*.msc|Todos os arquivos (*.*)|*.*";
                ofd.DereferenceLinks = false;
                if (!string.IsNullOrWhiteSpace(txtPath.Text))
                {
                    try
                    {
                        string d = Path.GetDirectoryName(txtPath.Text.Trim());
                        if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) ofd.InitialDirectory = d;
                    }
                    catch { }
                }
                if (ofd.ShowDialog(dlg) == true)
                {
                    txtPath.Text = ofd.FileName;
                    if (string.IsNullOrWhiteSpace(txtName.Text))
                        txtName.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
                }
            };
            Grid.SetColumn(btnBrowse, 2);
            pathGrid.Children.Add(btnBrowse);
            stack.Children.Add(pathGrid);

            stack.Children.Add(new TextBlock
            {
                Text = "Argumentos de linha de comando (opcional)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtArgs = CriarInputModalCentral(isEdit ? existing.Arguments : "");
            stack.Children.Add(txtArgs);

            stack.Children.Add(new TextBlock
            {
                Text = "Categoria / Etiqueta (ex: Aplicativo, Banco, IDE, Utilitário)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtCat = CriarInputModalCentral(isEdit ? existing.Category : "Aplicativo");
            stack.Children.Add(txtCat);

            stack.Children.Add(new TextBlock
            {
                Text = "Descrição (opcional)",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            TextBox txtDesc = CriarInputModalCentral(isEdit ? existing.Description : "");
            stack.Children.Add(txtDesc);

            stack.Children.Add(new TextBlock
            {
                Text = "Cor de destaque",
                Foreground = UiTheme.TextSecondary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 12, 0, 6)
            });

            WrapPanel colorRow = new WrapPanel { Orientation = Orientation.Horizontal };
            List<Border> swatches = new List<Border>();
            Action refreshSwatches = delegate
            {
                for (int i = 0; i < swatches.Count; i++)
                {
                    string h = swatches[i].Tag as string;
                    bool sel = string.Equals(h, selectedHex, StringComparison.OrdinalIgnoreCase);
                    swatches[i].BorderBrush = sel ? Brushes.White : Brushes.Transparent;
                    swatches[i].BorderThickness = new Thickness(sel ? 2.5 : 1);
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
                sw.MouseLeftButtonUp += delegate { selectedHex = hex; refreshSwatches(); };
                swatches.Add(sw);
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

            Button btnSave = UiTheme.CreateActionButton(isEdit ? "Salvar alterações" : "Adicionar ferramenta", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
            btnSave.Height = 32;
            btnSave.Padding = new Thickness(16, 0, 16, 0);
            btnSave.Click += delegate
            {
                string name = (txtName.Text ?? "").Trim();
                string target = (txtPath.Text ?? "").Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(name))
                {
                    StyledDialog.Info(dlg, "Campo obrigatório", "Informe o nome da ferramenta.");
                    txtName.Focus();
                    return;
                }
                if (string.IsNullOrWhiteSpace(target))
                {
                    StyledDialog.Info(dlg, "Campo obrigatório", "Informe o caminho do Windows ou a URL da ferramenta.");
                    txtPath.Focus();
                    return;
                }

                string cat = (txtCat.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(cat)) cat = "Aplicativo";

                if (isEdit)
                {
                    existing.Name = name;
                    existing.TargetPath = target;
                    existing.Arguments = (txtArgs.Text ?? "").Trim();
                    existing.Category = cat;
                    existing.Description = (txtDesc.Text ?? "").Trim();
                    existing.AccentHex = selectedHex;
                    RegistrarUsoFuncionalidade("editou ferramenta personalizada");
                }
                else
                {
                    CustomToolEntry item = new CustomToolEntry();
                    item.Id = "tool_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    item.Name = name;
                    item.TargetPath = target;
                    item.Arguments = (txtArgs.Text ?? "").Trim();
                    item.Category = cat;
                    item.Description = (txtDesc.Text ?? "").Trim();
                    item.AccentHex = selectedHex;
                    _customTools.Add(item);
                    RegistrarUsoFuncionalidade("incluiu ferramenta personalizada");
                }

                SalvarFerramentasCustomizadas();
                dlg.Close();
                ShowFerramentasView();
            };

            btns.Children.Add(btnCancel);
            btns.Children.Add(btnSave);
            stack.Children.Add(btns);

            body.Child = stack;
            dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body);
            dlg.Loaded += delegate { txtName.Focus(); };
            dlg.ShowDialog();
        }

        private Border CriarCardFerramentaAtalho(
            string title,
            string subtitle,
            string description,
            string badgeText,
            string accentHex,
            string iconBgHex,
            string iconBorderHex,
            UIElement iconEl,
            string footerLeftText,
            string footerActionText,
            Action onClick,
            Action onEdit,
            Action onRemove,
            string localPathForExplorer)
        {
            Brush accent = UiTheme.BrushFromHex(accentHex);

            Border card = new Border();
            card.Width = 370;
            card.MinHeight = 176;
            card.Background = UiTheme.BgCard;
            card.BorderBrush = UiTheme.BorderSubtle;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(18, 16, 18, 16);
            card.Margin = new Thickness(0, 0, 14, 14);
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

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel();

            Border iconBox = new Border();
            iconBox.Width = 52;
            iconBox.Height = 52;
            iconBox.CornerRadius = new CornerRadius(12);
            iconBox.Background = UiTheme.BrushFromHex(iconBgHex);
            iconBox.BorderBrush = UiTheme.BrushFromHex(iconBorderHex);
            iconBox.BorderThickness = new Thickness(1.2);
            iconBox.Margin = new Thickness(0, 0, 14, 0);
            iconBox.Child = iconEl;
            DockPanel.SetDock(iconBox, Dock.Left);
            topRow.Children.Add(iconBox);

            StackPanel topRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 0, 0, 0)
            };

            Border badge = new Border();
            badge.Background = UiTheme.TagBg;
            badge.BorderBrush = UiTheme.BorderSubtle;
            badge.BorderThickness = new Thickness(1);
            badge.CornerRadius = new CornerRadius(8);
            badge.Padding = new Thickness(8, 2, 8, 2);
            badge.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = new TextBlock
            {
                Text = badgeText,
                Foreground = accent,
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            topRight.Children.Add(badge);

            if (onEdit != null || onRemove != null || !string.IsNullOrWhiteSpace(localPathForExplorer))
            {
                Button btnDots = UiTheme.CreateFramelessIconButton(
                    UiTheme.CreateThreeDotsIcon(UiTheme.TextSecondary, 14),
                    "Opções da ferramenta");
                btnDots.Padding = new Thickness(4, 2, 2, 2);
                btnDots.Margin = new Thickness(4, 0, 0, 0);
                btnDots.VerticalAlignment = VerticalAlignment.Center;

                ContextMenu cm = UiTheme.CreateDarkContextMenu();
                if (onEdit != null)
                {
                    cm.Items.Add(UiTheme.CreateDarkMenuItem("Editar ferramenta", UiTheme.CreatePencilIcon(UiTheme.TextSecondary, 14), delegate { onEdit(); }));
                }
                if (!string.IsNullOrWhiteSpace(localPathForExplorer))
                {
                    string capturedPath = localPathForExplorer;
                    cm.Items.Add(UiTheme.CreateDarkMenuItem("Abrir pasta do executável", UiTheme.CreateOpenExplorerIcon(UiTheme.TextSecondary, 14), delegate
                    {
                        string dir = Directory.Exists(capturedPath) ? capturedPath : Path.GetDirectoryName(capturedPath);
                        if (!string.IsNullOrEmpty(dir)) AbrirNoExplorer(dir);
                    }));
                }
                if (onRemove != null)
                {
                    if (cm.Items.Count > 0)
                        cm.Items.Add(new Separator { Background = UiTheme.BorderSubtle, Margin = new Thickness(4, 2, 4, 2) });
                    cm.Items.Add(UiTheme.CreateDarkMenuItem("Remover", UiTheme.CreateStopXIcon(UiTheme.AccentRed, 13), delegate { onRemove(); }));
                }

                btnDots.ContextMenu = cm;
                btnDots.Click += delegate(object s, RoutedEventArgs ev)
                {
                    ev.Handled = true;
                    cm.PlacementTarget = btnDots;
                    cm.Placement = PlacementMode.Bottom;
                    cm.IsOpen = true;
                };
                topRight.Children.Add(btnDots);
            }

            DockPanel.SetDock(topRight, Dock.Right);
            topRow.Children.Add(topRight);

            StackPanel titleCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleCol.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = UiTheme.TextPrimary,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            titleCol.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = accent,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            });
            topRow.Children.Add(titleCol);
            Grid.SetRow(topRow, 0);
            cardGrid.Children.Add(topRow);

            TextBlock desc = new TextBlock
            {
                Text = description,
                Foreground = UiTheme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 52,
                Margin = new Thickness(0, 12, 0, 12)
            };
            Grid.SetRow(desc, 1);
            cardGrid.Children.Add(desc);

            DockPanel footer = new DockPanel();
            TextBlock leftLbl = new TextBlock
            {
                Text = footerLeftText,
                Foreground = UiTheme.TextMuted,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(leftLbl, Dock.Left);
            footer.Children.Add(leftLbl);

            Grid.SetRow(footer, 2);
            cardGrid.Children.Add(footer);

            card.Child = cardGrid;
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                if (OrigemDentroDeBotao(ev.OriginalSource as DependencyObject, card))
                    return;
                if (onClick != null) onClick();
            };
            return card;
        }

        private void AbrirVsCodePorFerramentas()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string errMsg = null;
                bool notFound = false;
                try
                {
                    string vscodeExe = LocalizarExecutavelVsCode();
                    if (string.IsNullOrEmpty(vscodeExe))
                    {
                        notFound = true;
                    }
                    else
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        if (vscodeExe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
                        {
                            psi.FileName = "cmd.exe";
                            psi.Arguments = string.Format("/c \"{0}\"", vscodeExe);
                            psi.UseShellExecute = false;
                            psi.CreateNoWindow = true;
                            psi.WindowStyle = ProcessWindowStyle.Hidden;
                        }
                        else
                        {
                            psi.FileName = vscodeExe;
                            psi.UseShellExecute = true;
                            psi.WorkingDirectory = Path.GetDirectoryName(vscodeExe);
                        }
                        Process.Start(psi);
                    }
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Erro ao Abrir VS Code", "Não foi possível iniciar o Visual Studio Code.", errMsg);
                    }
                    else if (notFound)
                    {
                        StyledDialog.Info(this, "VS Code não encontrado",
                            "Não encontramos o executável Code.exe instalado nesta máquina.",
                            "Verifique se o Visual Studio Code está instalado em %LocalAppData%\\Programs\\Microsoft VS Code ou no PATH.");
                    }
                    else
                    {
                        RegistrarUsoFuncionalidade("abriu VS Code por Ferramentas");
                        NotificarWindows("VS Code Aberto", "Visual Studio Code iniciado pelo TOTVSHub.");
                    }
                }));
            });
        }

        private void ReiniciarServicoSqlServerAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string serviceName = null;
                string displayName = null;
                string currentStatus = "";

                try
                {
                    System.ServiceProcess.ServiceController[] services = System.ServiceProcess.ServiceController.GetServices();
                    // Prioridade 1: DisplayName contendo exatamente "SQL Server (MSSQLSERVER)"
                    System.ServiceProcess.ServiceController found = services.FirstOrDefault(sv =>
                        !string.IsNullOrEmpty(sv.DisplayName) &&
                        sv.DisplayName.IndexOf("SQL Server (MSSQLSERVER)", StringComparison.OrdinalIgnoreCase) >= 0);

                    // Prioridade 2: ServiceName == MSSQLSERVER
                    if (found == null)
                    {
                        found = services.FirstOrDefault(sv =>
                            string.Equals(sv.ServiceName, "MSSQLSERVER", StringComparison.OrdinalIgnoreCase));
                    }

                    // Prioridade 3: Qualquer servico "SQL Server (" que nao seja Agent/Browser/Writer/CEIP/VSS
                    if (found == null)
                    {
                        found = services.FirstOrDefault(sv =>
                            !string.IsNullOrEmpty(sv.DisplayName) &&
                            sv.DisplayName.IndexOf("SQL Server (", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            sv.DisplayName.IndexOf("Agent", StringComparison.OrdinalIgnoreCase) < 0 &&
                            sv.DisplayName.IndexOf("Browser", StringComparison.OrdinalIgnoreCase) < 0 &&
                            sv.DisplayName.IndexOf("Writer", StringComparison.OrdinalIgnoreCase) < 0 &&
                            sv.DisplayName.IndexOf("CEIP", StringComparison.OrdinalIgnoreCase) < 0);
                    }

                    if (found != null)
                    {
                        serviceName = found.ServiceName;
                        displayName = found.DisplayName;
                        currentStatus = found.Status.ToString();
                    }
                }
                catch { }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (string.IsNullOrEmpty(serviceName))
                    {
                        StyledDialog.Info(this,
                            "Serviço SQL Server não encontrado",
                            "Não foi localizado nenhum serviço Windows contendo \"SQL Server (MSSQLSERVER)\" nesta máquina.",
                            "Verifique em services.msc se o SQL Server está instalado localmente.");
                        return;
                    }

                    bool confirm = StyledDialog.AskYesNo(
                        this,
                        "Reiniciar Banco de Dados (SQL Server)",
                        string.Format("Deseja reiniciar o serviço \"{0}\"?", displayName),
                        string.Format("• Serviço: {0}\n• Estado atual: {1}\n\nConexões ativas (SSMS / DBAccess / AppServer) serão temporariamente interrompidas durante o reinício.", serviceName, currentStatus),
                        "Reiniciar serviço",
                        "Cancelar");

                    if (!confirm) return;

                    NotificarWindows("Reiniciando SQL Server", string.Format("Reiniciando serviço {0}...", displayName));
                    RegistrarEventoHistoricoMonitoramento("Serviço", "SQL Server", string.Format("Solicitado reinício do serviço '{0}' ({1}).", displayName, serviceName));

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string errMsg = null;
                        bool usedElevation = false;
                        try
                        {
                            using (System.ServiceProcess.ServiceController sc = new System.ServiceProcess.ServiceController(serviceName))
                            {
                                sc.Refresh();
                                if (sc.Status != System.ServiceProcess.ServiceControllerStatus.Stopped &&
                                    sc.Status != System.ServiceProcess.ServiceControllerStatus.StopPending)
                                {
                                    sc.Stop();
                                    sc.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(45));
                                }
                                sc.Start();
                                sc.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Running, TimeSpan.FromSeconds(45));
                            }
                        }
                        catch (Exception exDirect)
                        {
                            // Tenta fallback elevado (UAC) via PowerShell Restart-Service
                            try
                            {
                                usedElevation = true;
                                ProcessStartInfo psi = new ProcessStartInfo();
                                psi.FileName = "powershell.exe";
                                psi.Arguments = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Restart-Service -Name '{0}' -Force\"", serviceName.Replace("'", "''"));
                                psi.Verb = "runas";
                                psi.UseShellExecute = true;
                                psi.WindowStyle = ProcessWindowStyle.Hidden;
                                using (Process p = Process.Start(psi))
                                {
                                    if (p != null)
                                    {
                                        p.WaitForExit(60000);
                                        if (p.ExitCode != 0)
                                            errMsg = string.Format("Restart-Service retornou código {0}. Erro direto anterior: {1}", p.ExitCode, exDirect.Message);
                                    }
                                }
                            }
                            catch (Exception exElev)
                            {
                                errMsg = exElev.Message;
                            }
                        }

                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!string.IsNullOrEmpty(errMsg))
                            {
                                StyledDialog.Info(this,
                                    "Erro ao Reiniciar SQL Server",
                                    string.Format("Não foi possível reiniciar o serviço \"{0}\".", displayName),
                                    errMsg);
                            }
                            else
                            {
                                RegistrarUsoFuncionalidade("reiniciou servico SQL Server");
                                RegistrarEventoHistoricoMonitoramento("Serviço", "SQL Server", string.Format("Serviço '{0}' reiniciado com sucesso{1}.", displayName, usedElevation ? " (via UAC)" : ""));
                                NotificarWindows("SQL Server Reiniciado", string.Format("Serviço {0} está em execução novamente.", displayName));
                                StyledDialog.Info(this,
                                    "SQL Server Reiniciado",
                                    string.Format("Serviço \"{0}\" reiniciado com sucesso!", displayName),
                                    string.Format("O banco de dados ({0}) foi parado e iniciado novamente.", serviceName));
                            }
                        }));
                    });
                }));
            });
        }

        // Icone oficial Fluent do Visual Studio Code (fita azul com degradês)
        private static UIElement CriarIconeOficialVsCode(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };

            // Diagonal inferior (azul profundo)
            LinearGradientBrush bottomGrad = new LinearGradientBrush();
            bottomGrad.StartPoint = new Point(0, 0);
            bottomGrad.EndPoint = new Point(1, 1);
            bottomGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 101, 169), 0.0));
            bottomGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 122, 204), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 1.9,8.4 C 1.4,8.0 1.4,7.3 1.9,6.9 L 3.4,5.6 C 3.8,5.2 4.5,5.2 4.9,5.5 L 18.2,16.5 L 18.2,21.5 C 18.2,22.0 17.6,22.3 17.2,22.0 L 1.9,8.4 Z"),
                Fill = bottomGrad
            });

            // Diagonal superior (azul vibrante)
            LinearGradientBrush topGrad = new LinearGradientBrush();
            topGrad.StartPoint = new Point(0, 1);
            topGrad.EndPoint = new Point(1, 0);
            topGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 122, 204), 0.0));
            topGrad.GradientStops.Add(new GradientStop(Color.FromRgb(31, 156, 240), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 1.9,15.6 C 1.4,16.0 1.4,16.7 1.9,17.1 L 3.4,18.4 C 3.8,18.8 4.5,18.8 4.9,18.5 L 18.2,7.5 L 18.2,2.5 C 18.2,2.0 17.6,1.7 17.2,2.0 L 1.9,15.6 Z"),
                Fill = topGrad
            });

            // Coluna direita luminosa
            LinearGradientBrush spineGrad = new LinearGradientBrush();
            spineGrad.StartPoint = new Point(0.5, 0);
            spineGrad.EndPoint = new Point(0.5, 1);
            spineGrad.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 0.0));
            spineGrad.GradientStops.Add(new GradientStop(Color.FromRgb(31, 156, 240), 0.55));
            spineGrad.GradientStops.Add(new GradientStop(Color.FromRgb(2, 132, 199), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 17.2,2.0 C 17.6,1.7 18.1,1.7 18.6,1.9 L 21.8,3.5 C 22.3,3.8 22.6,4.3 22.6,4.9 L 22.6,19.1 C 22.6,19.7 22.3,20.2 21.8,20.5 L 18.6,22.1 C 18.1,22.3 17.6,22.3 17.2,22.0 L 17.2,2.0 Z"),
                Fill = spineGrad
            });

            vb.Child = cv;
            return vb;
        }

        // Icone oficial Fluent do Microsoft Azure ("A" estilizado com degradês azul/ciano)
        private static UIElement CriarIconeOficialAzure(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };

            // Perna esquerda do "A" Azure
            LinearGradientBrush leftGrad = new LinearGradientBrush();
            leftGrad.StartPoint = new Point(0.6, 0.0);
            leftGrad.EndPoint = new Point(0.2, 1.0);
            leftGrad.GradientStops.Add(new GradientStop(Color.FromRgb(17, 74, 139), 0.0));
            leftGrad.GradientStops.Add(new GradientStop(Color.FromRgb(6, 105, 188), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 8.6,2.4 L 14.5,2.4 L 8.3,20.6 C 8.1,21.2 7.6,21.6 7.0,21.6 L 2.2,21.6 C 1.4,21.6 0.9,20.8 1.2,20.0 L 7.3,3.3 C 7.5,2.8 8.0,2.4 8.6,2.4 Z"),
                Fill = leftGrad
            });

            // Faixa direita principal + base luminosa
            LinearGradientBrush rightGrad = new LinearGradientBrush();
            rightGrad.StartPoint = new Point(0.3, 0.0);
            rightGrad.EndPoint = new Point(0.8, 1.0);
            rightGrad.GradientStops.Add(new GradientStop(Color.FromRgb(60, 203, 244), 0.0));
            rightGrad.GradientStops.Add(new GradientStop(Color.FromRgb(40, 146, 223), 0.55));
            rightGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 120, 212), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 13.7,2.4 C 14.3,2.4 14.8,2.8 15.0,3.3 L 22.8,20.0 C 23.1,20.8 22.6,21.6 21.8,21.6 L 8.2,21.6 C 7.8,21.6 7.6,21.1 7.9,20.8 L 11.8,16.5 L 15.8,16.5 L 12.1,7.8 L 13.7,2.4 Z"),
                Fill = rightGrad
            });

            // Sombra sutil na dobra inferior
            LinearGradientBrush foldGrad = new LinearGradientBrush();
            foldGrad.StartPoint = new Point(0, 0.5);
            foldGrad.EndPoint = new Point(1, 0.5);
            foldGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 91, 161), 0.0));
            foldGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0, 120, 212), 1.0));
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 8.2,21.6 L 17.6,18.2 L 15.8,16.5 L 11.8,16.5 Z"),
                Fill = foldGrad,
                Opacity = 0.72
            });

            vb.Child = cv;
            return vb;
        }

        // Icone oficial TOTVS ContentMaker (quadrado ciano arredondado com simbolo TOTVS preto)
        private UIElement CriarIconeTotvsContentMaker(double size)
        {
            Border bg = new Border();
            bg.Width = size;
            bg.Height = size;
            bg.CornerRadius = new CornerRadius(size * 0.26);
            bg.Background = new LinearGradientBrush(
                Color.FromRgb(12, 212, 245),
                Color.FromRgb(0, 185, 224),
                45);
            bg.HorizontalAlignment = HorizontalAlignment.Center;
            bg.VerticalAlignment = VerticalAlignment.Center;

            UIElement totvsSym = TotvsLogo.CreateTotvsWhiteSvgLogo(_cachedSvgPath, size * 0.68);
            System.Windows.Shapes.Path symPath = totvsSym as System.Windows.Shapes.Path;
            if (symPath != null)
            {
                symPath.Fill = Brushes.Black;
            }
            bg.Child = totvsSym;
            return bg;
        }

        // Icone oficial TOTVS Scope (quadrado laranja arredondado com simbolo TOTVS preto)
        private UIElement CriarIconeTotvsScope(double size)
        {
            Border bg = new Border();
            bg.Width = size;
            bg.Height = size;
            bg.CornerRadius = new CornerRadius(size * 0.26);
            bg.Background = new LinearGradientBrush(
                Color.FromRgb(255, 140, 26),
                Color.FromRgb(249, 115, 22),
                45);
            bg.HorizontalAlignment = HorizontalAlignment.Center;
            bg.VerticalAlignment = VerticalAlignment.Center;

            UIElement totvsSym = TotvsLogo.CreateTotvsWhiteSvgLogo(_cachedSvgPath, size * 0.68);
            System.Windows.Shapes.Path symPath = totvsSym as System.Windows.Shapes.Path;
            if (symPath != null)
            {
                symPath.Fill = Brushes.Black;
            }
            bg.Child = totvsSym;
            return bg;
        }

        private static UIElement CriarIconeOficialSsms(double size)
        {
            Viewbox vb = new Viewbox
            {
                Width = size,
                Height = size,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Canvas cv = new Canvas { Width = 32, Height = 32 };

            // Base eliptica inferior (roxo-azul profundo)
            Ellipse botRing = new Ellipse
            {
                Width = 22,
                Height = 8.5,
                Fill = new LinearGradientBrush(Color.FromRgb(79, 70, 229), Color.FromRgb(14, 165, 233), 0)
            };
            Canvas.SetLeft(botRing, 5);
            Canvas.SetTop(botRing, 21.5);
            cv.Children.Add(botRing);

            // Faixa traseira diagonal (de cima-esquerda para baixo-direita, azul royal)
            LinearGradientBrush backRibbon = new LinearGradientBrush();
            backRibbon.StartPoint = new Point(0, 0);
            backRibbon.EndPoint = new Point(1, 1);
            backRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(2, 132, 199), 0.0));
            backRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(37, 99, 235), 0.55));
            backRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(99, 102, 241), 1.0));

            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 5,7.2 L 5,13.5 C 5,16.5 27,21.5 27,25.5 L 27,19.2 C 27,15.5 5,10.8 5,7.2 Z"),
                Fill = backRibbon
            });

            // Elipse superior (azul vibrante -> ciano luminoso)
            LinearGradientBrush topGrad = new LinearGradientBrush();
            topGrad.StartPoint = new Point(0, 0.2);
            topGrad.EndPoint = new Point(1, 0.8);
            topGrad.GradientStops.Add(new GradientStop(Color.FromRgb(67, 56, 202), 0.0));
            topGrad.GradientStops.Add(new GradientStop(Color.FromRgb(14, 165, 233), 0.55));
            topGrad.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 1.0));

            Ellipse topRing = new Ellipse
            {
                Width = 22,
                Height = 8.5,
                Fill = topGrad
            };
            Canvas.SetLeft(topRing, 5);
            Canvas.SetTop(topRing, 3);
            cv.Children.Add(topRing);

            // Faixa frontal luminosa cruzada (baixo-esquerda para cima-direita, ciano -> branco-lavanda)
            LinearGradientBrush frontRibbon = new LinearGradientBrush();
            frontRibbon.StartPoint = new Point(0, 1);
            frontRibbon.EndPoint = new Point(1, 0);
            frontRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(2, 132, 199), 0.0));
            frontRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 0.45));
            frontRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(199, 210, 254), 0.85));
            frontRibbon.GradientStops.Add(new GradientStop(Color.FromRgb(224, 231, 255), 1.0));

            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 5,25.5 L 5,19.2 C 5,15.2 27,11.0 27,7.2 L 27,13.5 C 27,17.2 5,21.5 5,25.5 Z"),
                Fill = frontRibbon
            });

            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconeQueryHub(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4,5 L20,5 L20,19 L4,19 Z M4,9 L20,9 M8,13 L11,15 L8,17 M13,16 L17,16"),
                Stroke = strokeBrush,
                StrokeThickness = 1.9,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconeBackupHub(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M5,4 L16,4 L20,8 L20,20 L5,20 Z M8,4 L8,9 L15,9 L15,4 M8,20 L8,14 L17,14 L17,20"),
                Stroke = strokeBrush,
                StrokeThickness = 1.9,
                StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = cv;
            return vb;
        }

        private static UIElement CriarIconeTransacoesHub(Brush strokeBrush, double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas cv = new Canvas { Width = 24, Height = 24 };
            cv.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M2,12 L6,12 L9,5 L14,19 L17,12 L22,12"),
                Stroke = strokeBrush,
                StrokeThickness = 2.0,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = cv;
            return vb;
        }
    }
}
