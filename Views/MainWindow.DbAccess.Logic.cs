using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private DbAccessConfig _dbAccessConfig = new DbAccessConfig();

        private string _dbAccessPathPrefPath;

        private string _dbAccessHiddenPrefPath;

        private DateTime _dbAccessLastUpdatedTime = DateTime.Now;

        private HashSet<string> _hiddenDbAccessEnvs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private string _dbAccessNote = "";

        private string _dbAccessNotePrefPath;

        private string _dbAccessFilterText = "";

        private bool _dbAccessShowingHidden = false;

        private void CarregarNotaDbAccessAppData()
                {
                    if (string.IsNullOrEmpty(_dbAccessNotePrefPath))
                        _dbAccessNotePrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_nota.txt");
        
                    try
                    {
                        if (File.Exists(_dbAccessNotePrefPath))
                            _dbAccessNote = File.ReadAllText(_dbAccessNotePrefPath, Encoding.UTF8).Trim();
                        else
                            _dbAccessNote = "";
                    }
                    catch { _dbAccessNote = ""; }
                }

        private void SalvarNotaDbAccessAppData()
                {
                    if (string.IsNullOrEmpty(_dbAccessNotePrefPath))
                        _dbAccessNotePrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_nota.txt");
        
                    try
                    {
                        File.WriteAllText(_dbAccessNotePrefPath, _dbAccessNote ?? "", Encoding.UTF8);
                    }
                    catch { }
                }

        private void CarregarOcultosDbAccessAppData()
                {
                    if (string.IsNullOrEmpty(_dbAccessHiddenPrefPath))
                        _dbAccessHiddenPrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_ocultos.txt");
        
                    _hiddenDbAccessEnvs.Clear();
                    if (File.Exists(_dbAccessHiddenPrefPath))
                    {
                        try
                        {
                            string[] lines = File.ReadAllLines(_dbAccessHiddenPrefPath, Encoding.UTF8);
                            foreach (string l in lines)
                            {
                                string trimmed = l.Trim();
                                if (!string.IsNullOrEmpty(trimmed))
                                    _hiddenDbAccessEnvs.Add(trimmed);
                            }
                        }
                        catch { }
                    }
                }

        private void SalvarOcultosDbAccessAppData()
                {
                    if (string.IsNullOrEmpty(_dbAccessHiddenPrefPath))
                        _dbAccessHiddenPrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_ocultos.txt");
        
                    try
                    {
                        List<string> list = new List<string>(_hiddenDbAccessEnvs);
                        File.WriteAllLines(_dbAccessHiddenPrefPath, list.ToArray(), Encoding.UTF8);
                    }
                    catch { }
                }

        private void InicializarDbAccessConfig()
                {
                    CarregarOcultosDbAccessAppData();
        
                    if (string.IsNullOrEmpty(_dbAccessPathPrefPath))
                    {
                        _dbAccessPathPrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_path.txt");
                    }
        
                    if (File.Exists(_dbAccessPathPrefPath))
                    {
                        string savedPath = File.ReadAllText(_dbAccessPathPrefPath, Encoding.UTF8).Trim();
                        if (!string.IsNullOrEmpty(savedPath))
                        {
                            if (File.Exists(savedPath))
                            {
                                _dbAccessConfig.IniPath = savedPath;
                                _dbAccessConfig.FolderPath = System.IO.Path.GetDirectoryName(savedPath);
                            }
                            else if (Directory.Exists(savedPath))
                            {
                                _dbAccessConfig.FolderPath = savedPath;
                                string iniCandidate = System.IO.Path.Combine(savedPath, "dbaccess.ini");
                                if (File.Exists(iniCandidate))
                                {
                                    _dbAccessConfig.IniPath = iniCandidate;
                                }
                            }
                        }
                    }
        
                    
                    if (string.IsNullOrEmpty(_dbAccessConfig.FolderPath) || !Directory.Exists(_dbAccessConfig.FolderPath))
                    {
                        string[] commonPaths = new string[]
                        {
                            @"C:\totvs\dbaccess",
                            @"C:\dbaccess",
                            @"C:\totvs\dbaccess64",
                            @"D:\totvs\dbaccess",
                            @"D:\dbaccess"
                        };
        
                        foreach (string path in commonPaths)
                        {
                            if (Directory.Exists(path) && File.Exists(System.IO.Path.Combine(path, "dbaccess.ini")))
                            {
                                _dbAccessConfig.FolderPath = path;
                                _dbAccessConfig.IniPath = System.IO.Path.Combine(path, "dbaccess.ini");
                                SalvarDbAccessPathAppData(path);
                                break;
                            }
                        }
                    }
                }

        private void SalvarDbAccessPathAppData(string path)
                {
                    try
                    {
                        if (string.IsNullOrEmpty(_dbAccessPathPrefPath))
                        {
                            _dbAccessPathPrefPath = System.IO.Path.Combine(_appDataDir, "dbaccess_path.txt");
                        }
                        File.WriteAllText(_dbAccessPathPrefPath, path ?? "", Encoding.UTF8);
                    }
                    catch { }
                }

        private bool _isRefreshingDbAccessLight = false;

        private void AtualizarEstadoDbAccessLeveAsync()
        {
            if (_isRefreshingDbAccessLight) return;
            _isRefreshingDbAccessLight = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    TestarStatusDbAccess();
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_currentTab != HubActiveTab.DbAccess) return;
                        AtualizarBannerDbAccess();
                        if (_dbAccessConfig.CpuText != null)
                        {
                            _dbAccessConfig.CpuText.Text = _dbAccessConfig.IsRunning ? string.Format("CPU: {0:0.0}%", _dbAccessConfig.CpuPercent) : "CPU: -";
                            _dbAccessConfig.CpuText.Foreground = _dbAccessConfig.IsRunning ? UiTheme.AccentLightBlue : UiTheme.TextMuted;
                        }
                        if (_dbAccessConfig.RamText != null)
                        {
                            _dbAccessConfig.RamText.Text = _dbAccessConfig.IsRunning ? string.Format("RAM: {0} MB", _dbAccessConfig.RamMb) : "RAM: -";
                            _dbAccessConfig.RamText.Foreground = _dbAccessConfig.IsRunning ? UiTheme.AccentGreen : UiTheme.TextMuted;
                        }
                    }));
                }
                finally
                {
                    _isRefreshingDbAccessLight = false;
                }
            });
        }

        private void CarregarDadosDbAccessAsync()
        {
            int token = _tabSwitchToken;
            ThreadPool.QueueUserWorkItem(delegate
            {
                ParseDbAccessIni();
                PreencherVersaoBinarioDbAccess();
                ParseDbMonitorIni();
                TestarStatusDbAccess();

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (token != _tabSwitchToken || _currentTab != HubActiveTab.DbAccess) return;
                    AtualizarBannerDbAccess();
                    RenderizarCardsDbAccess();
                }));
            });
        }

        private void ParseDbAccessIni()
                {
                    if (string.IsNullOrEmpty(_dbAccessConfig.IniPath) || !File.Exists(_dbAccessConfig.IniPath))
                        return;
        
                    try
                    {
                        List<IniSection> sections = ParseIniFile(_dbAccessConfig.IniPath);
                        _dbAccessConfig.RawSections = sections;
                        _dbAccessConfig.Environments.Clear();
        
                        
                        _dbAccessConfig.LicenseServer = "";
                        _dbAccessConfig.LicensePort = "";

                        IniSection licClientSec = sections.FirstOrDefault(s => !s.IsCommented &&
                            (string.Equals(s.Name, "LICENSECLIENT", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(s.Name, "License", StringComparison.OrdinalIgnoreCase)));
                        if (licClientSec != null)
                        {
                            IniEntry sEntry = licClientSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                                (string.Equals(e.Key, "Server", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(e.Key, "LicenseServer", StringComparison.OrdinalIgnoreCase)));
                            if (sEntry != null && !string.IsNullOrWhiteSpace(sEntry.Value))
                                _dbAccessConfig.LicenseServer = sEntry.Value.Trim();

                            IniEntry pEntry = licClientSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                                (string.Equals(e.Key, "Port", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(e.Key, "LicensePort", StringComparison.OrdinalIgnoreCase)));
                            if (pEntry != null && !string.IsNullOrWhiteSpace(pEntry.Value))
                                _dbAccessConfig.LicensePort = pEntry.Value.Trim();
                        }

                        IniSection generalSec = sections.FirstOrDefault(s => !s.IsCommented && string.Equals(s.Name, "General", StringComparison.OrdinalIgnoreCase));
                        if (generalSec != null)
                        {
                            if (string.IsNullOrWhiteSpace(_dbAccessConfig.LicenseServer))
                            {
                                IniEntry licServerEntry = generalSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                                    string.Equals(e.Key, "LicenseServer", StringComparison.OrdinalIgnoreCase));
                                if (licServerEntry != null && !string.IsNullOrWhiteSpace(licServerEntry.Value))
                                    _dbAccessConfig.LicenseServer = licServerEntry.Value.Trim();
                            }

                            if (string.IsNullOrWhiteSpace(_dbAccessConfig.LicensePort))
                            {
                                IniEntry licPortEntry = generalSec.Entries.FirstOrDefault(e => !e.IsPureComment && !e.IsCommented &&
                                    string.Equals(e.Key, "LicensePort", StringComparison.OrdinalIgnoreCase));
                                if (licPortEntry != null && !string.IsNullOrWhiteSpace(licPortEntry.Value))
                                    _dbAccessConfig.LicensePort = licPortEntry.Value.Trim();
                            }
                        }
        
                        
                        string[] knownDbms = new string[] { "MSSQL", "ORACLE", "POSTGRES", "POSTGRESQL", "MYSQL", "INFORMIX", "DB2", "PROGRESS" };
                        HashSet<string> processedSections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
                        foreach (IniSection sec in sections)
                        {
                            if (sec.IsCommented) continue;
        
                            string secName = sec.Name.Trim();
                            bool isKnownDbms = knownDbms.Any(k => string.Equals(k, secName, StringComparison.OrdinalIgnoreCase));
        
                            IniEntry envsEntry = sec.Entries.FirstOrDefault(e => string.Equals(e.Key, "environments", StringComparison.OrdinalIgnoreCase));
                            if (envsEntry != null && !string.IsNullOrEmpty(envsEntry.Value))
                            {
                                string dbmsName = secName.ToUpperInvariant();
                                string[] envNames = envsEntry.Value.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        
                                foreach (string rawEnv in envNames)
                                {
                                    string envName = rawEnv.Trim();
                                    if (string.IsNullOrEmpty(envName)) continue;
        
                                    string targetSecName = dbmsName + "/" + envName;
                                    IniSection envSec = sections.FirstOrDefault(s => string.Equals(s.Name, targetSecName, StringComparison.OrdinalIgnoreCase));
                                    if (envSec == null)
                                    {
                                        envSec = sections.FirstOrDefault(s => string.Equals(s.Name, envName, StringComparison.OrdinalIgnoreCase));
                                    }
        
                                    DbAccessEnvironment env = CriarAmbienteAPartirDaSecao(dbmsName, envName, targetSecName, envSec);
                                    _dbAccessConfig.Environments.Add(env);
                                    if (envSec != null)
                                        processedSections.Add(envSec.Name);
                                }
                            }
                        }
        
                        
                        foreach (IniSection sec in sections)
                        {
                            if (sec.IsCommented || processedSections.Contains(sec.Name))
                                continue;
        
                            int slashIdx = sec.Name.IndexOf('/');
                            if (slashIdx > 0)
                            {
                                string dbms = sec.Name.Substring(0, slashIdx).Trim().ToUpperInvariant();
                                string envName = sec.Name.Substring(slashIdx + 1).Trim();
        
                                if (!string.IsNullOrEmpty(envName))
                                {
                                    DbAccessEnvironment env = CriarAmbienteAPartirDaSecao(dbms, envName, sec.Name, sec);
                                    _dbAccessConfig.Environments.Add(env);
                                    processedSections.Add(sec.Name);
                                }
                            }
                        }
                    }
                    catch { }
                }

        private DbAccessEnvironment CriarAmbienteAPartirDaSecao(string dbms, string envName, string sectionName, IniSection sec)
                {
                    DbAccessEnvironment env = new DbAccessEnvironment();
                    env.Dbms = dbms;
                    env.Name = envName;
                    env.SectionName = sectionName;
        
                    if (sec != null)
                    {
                        foreach (IniEntry e in sec.Entries)
                        {
                            if (e.IsPureComment || string.IsNullOrEmpty(e.Key)) continue;
        
                            string key = e.Key.Trim();
                            string val = e.Value != null ? e.Value.Trim() : "";
        
                            if (string.Equals(key, "user", StringComparison.OrdinalIgnoreCase))
                                env.User = val;
                            else if (string.Equals(key, "password", StringComparison.OrdinalIgnoreCase))
                                env.Password = val;
                            else if (string.Equals(key, "TableSpace", StringComparison.OrdinalIgnoreCase))
                                env.TableSpace = val;
                            else if (string.Equals(key, "IndexSpace", StringComparison.OrdinalIgnoreCase))
                                env.IndexSpace = val;
                            else if (string.Equals(key, "Disable", StringComparison.OrdinalIgnoreCase))
                            {
                                env.IsDisabled = string.Equals(val, "1", StringComparison.OrdinalIgnoreCase) ||
                                                 string.Equals(val, "true", StringComparison.OrdinalIgnoreCase) ||
                                                 string.Equals(val, "yes", StringComparison.OrdinalIgnoreCase);
                            }
                            else if (string.Equals(key, "Server", StringComparison.OrdinalIgnoreCase))
                                env.Server = val;
                            else if (string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase))
                                env.Port = val;
                            else if (string.Equals(key, "Database", StringComparison.OrdinalIgnoreCase))
                                env.Database = val;
                            else if (string.Equals(key, "Alias", StringComparison.OrdinalIgnoreCase))
                                env.Alias = val;
                            else
                                env.AdditionalKeys[key] = val;
                        }
                    }
        
                    return env;
                }

        private void ParseDbMonitorIni()
                {
                    if (string.IsNullOrEmpty(_dbAccessConfig.FolderPath)) return;
        
                    string monIni = System.IO.Path.Combine(_dbAccessConfig.FolderPath, "dbmonitor.ini");
                    _dbAccessConfig.MonitorIniPath = monIni;
        
                    if (File.Exists(monIni))
                    {
                        try
                        {
                            List<IniSection> sections = ParseIniFile(monIni);
                            IniSection monSec = sections.FirstOrDefault(s => string.Equals(s.Name, "Monitor", StringComparison.OrdinalIgnoreCase));
                            if (monSec != null)
                            {
                                IniEntry srv = monSec.Entries.FirstOrDefault(e => string.Equals(e.Key, "Server", StringComparison.OrdinalIgnoreCase));
                                if (srv != null && !string.IsNullOrEmpty(srv.Value))
                                    _dbAccessConfig.MonitorServer = srv.Value.Trim();
        
                                IniEntry prt = monSec.Entries.FirstOrDefault(e => string.Equals(e.Key, "Port", StringComparison.OrdinalIgnoreCase));
                                int portVal;
                                if (prt != null && int.TryParse(prt.Value.Trim(), out portVal) && portVal > 0)
                                    _dbAccessConfig.MonitorPort = portVal;
                            }
                        }
                        catch { }
                    }
                }

        private void DetectarServicoDbAccess()
                {
                    try
                    {
                        string folderNorm = !string.IsNullOrEmpty(_dbAccessConfig.FolderPath)
                            ? NormalizePath(_dbAccessConfig.FolderPath)
                            : "";

                        string foundName = null;
                        using (ManagementObjectSearcher svcSearcher = new ManagementObjectSearcher(
                            "SELECT Name, PathName, State, ProcessId FROM Win32_Service WHERE PathName LIKE '%dbaccess%'"))
                        {
                            foreach (ManagementObject obj in svcSearcher.Get())
                            {
                                string rawPath = obj["PathName"] != null ? obj["PathName"].ToString() : "";
                                string svcName = obj["Name"] != null ? obj["Name"].ToString() : "";
                                if (string.IsNullOrEmpty(svcName)) continue;

                                string exeNorm = ExtractExeFromServicePathName(rawPath);
                                if (!string.IsNullOrEmpty(folderNorm) && !string.IsNullOrEmpty(exeNorm))
                                {
                                    string svcDir = Path.GetDirectoryName(exeNorm);
                                    if (!string.IsNullOrEmpty(svcDir) &&
                                        string.Equals(NormalizePath(svcDir), folderNorm, StringComparison.OrdinalIgnoreCase))
                                    {
                                        foundName = svcName;
                                        break;
                                    }
                                }

                                if (string.IsNullOrEmpty(foundName))
                                    foundName = svcName;
                            }
                        }

                        if (!string.IsNullOrEmpty(foundName))
                        {
                            _dbAccessConfig.IsService = true;
                            _dbAccessConfig.ServiceName = foundName;
                        }
                        else
                        {
                            _dbAccessConfig.IsService = false;
                            _dbAccessConfig.ServiceName = null;
                        }
                    }
                    catch { }
                }

        private void TestarStatusDbAccess()
                {
                    DetectarServicoDbAccess();

                    try
                    {
                        Process[] procs = Process.GetProcessesByName("dbaccess");
                        if (procs.Length == 0)
                            procs = Process.GetProcessesByName("dbaccess64");

                        int dbPid = 0;
                        if (procs.Length > 0)
                        {
                            dbPid = procs[0].Id;
                            _dbAccessConfig.ProcessName = procs[0].ProcessName;
                        }
                        else
                        {
                            int mPort = _dbAccessConfig.MonitorPort > 0 ? _dbAccessConfig.MonitorPort : 7890;
                            dbPid = NativeWin32.GetProcessIdByTcpPort(mPort);
                            if (dbPid > 0) _dbAccessConfig.ProcessName = "dbaccess";
                        }

                        if (dbPid > 0)
                        {
                            _dbAccessConfig.IsRunning = true;
                            _dbAccessConfig.ProcessId = dbPid;
                            string owner = NativeWin32.GetProcessOwnerUser(dbPid);
                            if (string.IsNullOrWhiteSpace(owner) || string.Equals(owner, "N/A", StringComparison.OrdinalIgnoreCase) || owner.IndexOf("SYSTEM", StringComparison.OrdinalIgnoreCase) >= 0)
                                owner = "system";
                            _dbAccessConfig.ProcessUser = owner;

                            TimeSpan lastCpu = _dbAccessConfig.LastCpuTime;
                            DateTime lastSample = _dbAccessConfig.LastCpuSampleTime;
                            double cpu;
                            long ram;
                            NativeWin32.GetProcessCpuAndRam(_dbAccessConfig.ProcessId, ref lastCpu, ref lastSample, out cpu, out ram);
                            _dbAccessConfig.CpuPercent = cpu;
                            _dbAccessConfig.RamMb = ram;
                            _dbAccessConfig.LastCpuTime = lastCpu;
                            _dbAccessConfig.LastCpuSampleTime = lastSample;
                        }
                        else
                        {
                            _dbAccessConfig.IsRunning = false;
                            _dbAccessConfig.ProcessId = 0;
                            _dbAccessConfig.ProcessName = "";
                            _dbAccessConfig.ProcessUser = null;
                            _dbAccessConfig.CpuPercent = 0;
                            _dbAccessConfig.RamMb = 0;
                        }
                    }
                    catch
                    {
                        _dbAccessConfig.IsRunning = false;
                        _dbAccessConfig.CpuPercent = 0;
                        _dbAccessConfig.RamMb = 0;
                    }

                    int targetPort = _dbAccessConfig.MonitorPort > 0 ? _dbAccessConfig.MonitorPort : 7890;
                    string targetHost = !string.IsNullOrEmpty(_dbAccessConfig.MonitorServer) ? _dbAccessConfig.MonitorServer : "127.0.0.1";
                    if (string.Equals(targetHost, "localhost", StringComparison.OrdinalIgnoreCase))
                        targetHost = "127.0.0.1";

                    Stopwatch sw = Stopwatch.StartNew();
                    bool portOpen = false;
                    try
                    {
                        using (TcpClient client = new TcpClient())
                        {
                            IAsyncResult ar = client.BeginConnect(targetHost, targetPort, null, null);
                            bool connected = ar.AsyncWaitHandle.WaitOne(750, true);
                            if (connected && client.Connected)
                            {
                                client.EndConnect(ar);
                                portOpen = true;
                            }
                        }
                    }
                    catch
                    {
                        portOpen = false;
                    }
                    sw.Stop();

                    bool svcRunning = false;
                    if (_dbAccessConfig.IsService && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                    {
                        try
                        {
                            using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                            {
                                svcRunning = (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending);
                            }
                        }
                        catch { }

                        if (svcRunning && _dbAccessConfig.ProcessId <= 0)
                        {
                            try
                            {
                                string safeSvc = _dbAccessConfig.ServiceName.Replace("\\", "\\\\").Replace("'", "\\'");
                                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                                    string.Format("SELECT ProcessId FROM Win32_Service WHERE Name = '{0}'", safeSvc)))
                                {
                                    foreach (ManagementObject o in s.Get())
                                    {
                                        if (o["ProcessId"] != null)
                                        {
                                            int svcPid = Convert.ToInt32(o["ProcessId"]);
                                            if (svcPid > 0)
                                            {
                                                _dbAccessConfig.ProcessId = svcPid;
                                                _dbAccessConfig.IsRunning = true;
                                                if (string.IsNullOrEmpty(_dbAccessConfig.ProcessName))
                                                    _dbAccessConfig.ProcessName = "dbaccess";
                                            }
                                        }
                                    }
                                }
                            }
                            catch { }
                        }
                    }

                    _dbAccessConfig.RunningAsService = (_dbAccessConfig.IsRunning && svcRunning);
                    _dbAccessConfig.IsPortOpen = portOpen;
                    _dbAccessConfig.LatencyMs = portOpen ? sw.ElapsedMilliseconds : -1;

                    string modoStr = _dbAccessConfig.RunningAsService ? "Serviço" : "Console";
                    if (_dbAccessConfig.IsPortOpen && _dbAccessConfig.IsRunning)
                    {
                        _dbAccessConfig.StatusSummary = string.Format("Ativo em {0} (PID {1}, Porta {2} respondendo em {3}ms)",
                            modoStr, _dbAccessConfig.ProcessId, targetPort, _dbAccessConfig.LatencyMs);
                    }
                    else if (_dbAccessConfig.IsPortOpen)
                    {
                        _dbAccessConfig.StatusSummary = string.Format("Ativo (Porta {0} respondendo em {1}ms)",
                            targetPort, _dbAccessConfig.LatencyMs);
                    }
                    else if (_dbAccessConfig.IsRunning)
                    {
                        _dbAccessConfig.StatusSummary = string.Format("Ativo em {0} (PID {1}), porta {2} fechada",
                            modoStr, _dbAccessConfig.ProcessId, targetPort);
                    }
                    else
                    {
                        _dbAccessConfig.StatusSummary = string.Format("Inativo (Porta {0} inacessível)", targetPort);
                    }
                }

        private string LocalizarExecutavelDbAccess()
                {
                    if (_dbAccessConfig == null || string.IsNullOrEmpty(_dbAccessConfig.FolderPath))
                        return null;
                    string exe64 = Path.Combine(_dbAccessConfig.FolderPath, "dbaccess64.exe");
                    if (File.Exists(exe64)) return exe64;
                    string exe32 = Path.Combine(_dbAccessConfig.FolderPath, "dbaccess.exe");
                    if (File.Exists(exe32)) return exe32;
                    return null;
                }

        private bool IniciarDbAccessComoConsoleSync(out string errorDetail)
                {
                    errorDetail = null;
                    // Modo exclusivo: se o DBAccess estiver rodando como Servico ou processo anterior, para primeiro
                    PararDbAccessSync();
                    Thread.Sleep(500);

                    string exe = LocalizarExecutavelDbAccess();
                    if (string.IsNullOrEmpty(exe))
                    {
                        errorDetail = "Executável dbaccess64.exe / dbaccess.exe não encontrado na pasta configurada do DBAccess.";
                        return false;
                    }

                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = exe;
                        psi.Arguments = "-console";
                        psi.WorkingDirectory = _dbAccessConfig.FolderPath;
                        psi.UseShellExecute = true;
                        psi.WindowStyle = ProcessWindowStyle.Normal;
                        Process.Start(psi);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        errorDetail = "Não foi possível abrir o DBAccess em modo Console: " + ex.Message;
                        return false;
                    }
                }

        private bool IniciarDbAccessComoServicoSync(out string errorDetail)
                {
                    errorDetail = null;
                    // Modo exclusivo: encerra qualquer instancia em Console antes de subir o Servico
                    PararDbAccessSync();
                    Thread.Sleep(500);

                    DetectarServicoDbAccess();

                    if (!_dbAccessConfig.IsService || string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                    {
                        string exe = LocalizarExecutavelDbAccess();
                        if (!string.IsNullOrEmpty(exe))
                        {
                            string installCmd = string.Format("/c cd /d \"{0}\" && \"{1}\" -install", _dbAccessConfig.FolderPath, exe);
                            if (NativeWin32.IsCurrentProcessElevated())
                                ExecutarComandoSilencioso("cmd.exe", installCmd, 12000);
                            else
                                ExecutarComandoElevado("cmd.exe", installCmd, 15000);

                            Thread.Sleep(1000);
                            DetectarServicoDbAccess();
                        }
                    }

                    if (!_dbAccessConfig.IsService || string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                    {
                        errorDetail = "Nenhum serviço do Windows encontrado para o DBAccess (e não foi possível registrar automaticamente com -install). Execute como Administrador ou registre o serviço primeiro.";
                        return false;
                    }

                    bool startedService = false;
                    try
                    {
                        using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                        {
                            if (sc.Status != ServiceControllerStatus.Running && sc.Status != ServiceControllerStatus.StartPending)
                            {
                                sc.Start();
                                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                                startedService = true;
                            }
                            else
                            {
                                startedService = true;
                            }
                        }
                    }
                    catch { }

                    if (!startedService)
                    {
                        string safeSvc = _dbAccessConfig.ServiceName.Replace("\"", "");
                        string startCmd = string.Format("/c net.exe start \"{0}\" || sc.exe start \"{0}\"", safeSvc);
                        if (!NativeWin32.IsCurrentProcessElevated())
                            ExecutarComandoElevado("cmd.exe", startCmd, 15000);
                        else
                            ExecutarComandoSilencioso("cmd.exe", startCmd, 10000);

                        Thread.Sleep(800);
                        try
                        {
                            using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                            {
                                startedService = (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending);
                            }
                        }
                        catch { }
                    }

                    if (!startedService)
                    {
                        errorDetail = string.Format("Não foi possível iniciar o serviço \"{0}\" do DBAccess. Verifique privilégios de Administrador e o log do Windows.", _dbAccessConfig.ServiceName);
                    }
                    return startedService;
                }

        private void IniciarDbAccessSync()
                {
                    string err;
                    DetectarServicoDbAccess();
                    if (_dbAccessConfig.IsService && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                        IniciarDbAccessComoServicoSync(out err);
                    else
                        IniciarDbAccessComoConsoleSync(out err);
                }

        private void PararDbAccessSync()
                {
                    DetectarServicoDbAccess();

                    if (_dbAccessConfig.IsService && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                    {
                        bool serviceStopped = false;
                        try
                        {
                            using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                            {
                                if (sc.Status == ServiceControllerStatus.Stopped)
                                {
                                    serviceStopped = true;
                                }
                                else
                                {
                                    if (sc.Status != ServiceControllerStatus.StopPending)
                                    {
                                        sc.Stop();
                                    }
                                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(6));
                                    serviceStopped = true;
                                }
                            }
                        }
                        catch { }

                        if (!serviceStopped)
                        {
                            ExecutarComandoSilencioso("net.exe", string.Format("stop \"{0}\" /y", _dbAccessConfig.ServiceName), 5000);
                            ExecutarComandoSilencioso("sc.exe", string.Format("stop \"{0}\"", _dbAccessConfig.ServiceName), 4000);
                        }
                    }

                    HashSet<int> pids = new HashSet<int>();
                    if (_dbAccessConfig.ProcessId > 0)
                        pids.Add(_dbAccessConfig.ProcessId);

                    try
                    {
                        foreach (Process p in Process.GetProcessesByName("dbaccess"))
                        {
                            pids.Add(p.Id);
                            p.Dispose();
                        }
                        foreach (Process p in Process.GetProcessesByName("dbaccess64"))
                        {
                            pids.Add(p.Id);
                            p.Dispose();
                        }
                    }
                    catch { }

                    int mPort = _dbAccessConfig.MonitorPort > 0 ? _dbAccessConfig.MonitorPort : 7890;
                    int portPid = NativeWin32.GetProcessIdByTcpPort(mPort);
                    if (portPid > 0) pids.Add(portPid);

                    foreach (int pid in pids)
                    {
                        EncerrarPidComForca(pid);
                    }

                    Thread.Sleep(350);

                    List<int> stillAlivePids = new List<int>();
                    foreach (int pid in pids)
                    {
                        if (NativeWin32.IsProcessAlive(pid))
                            stillAlivePids.Add(pid);
                    }

                    bool serviceStillRunning = false;
                    if (_dbAccessConfig.IsService && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                    {
                        try
                        {
                            using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                            {
                                if (sc.Status != ServiceControllerStatus.Stopped)
                                    serviceStillRunning = true;
                            }
                        }
                        catch { }
                    }

                    if (stillAlivePids.Count > 0 || serviceStillRunning)
                    {
                        List<string> cmds = new List<string>();
                        if (serviceStillRunning && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                        {
                            string safeSvc = _dbAccessConfig.ServiceName.Replace("\"", "");
                            cmds.Add(string.Format("sc.exe stop \"{0}\"", safeSvc));
                            cmds.Add(string.Format("net.exe stop \"{0}\" /y", safeSvc));
                        }
                        if (stillAlivePids.Count > 0)
                        {
                            StringBuilder tk = new StringBuilder("taskkill.exe /F /T");
                            foreach (int pid in stillAlivePids)
                            {
                                tk.Append(" /PID ");
                                tk.Append(pid);
                            }
                            cmds.Add(tk.ToString());
                        }
                        string fullCmd = string.Join(" & ", cmds.ToArray());
                        if (!NativeWin32.IsCurrentProcessElevated())
                            ExecutarComandoElevado("cmd.exe", "/c " + fullCmd, 12000);
                        else
                            ExecutarComandoSilencioso("cmd.exe", "/c " + fullCmd, 8000);
                    }

                    int waited = 0;
                    while (waited < 5000)
                    {
                        bool anyAlive = false;
                        foreach (int pid in pids)
                        {
                            if (NativeWin32.IsProcessAlive(pid)) { anyAlive = true; break; }
                        }
                        if (!anyAlive && _dbAccessConfig.IsService && !string.IsNullOrEmpty(_dbAccessConfig.ServiceName))
                        {
                            try
                            {
                                using (ServiceController sc = new ServiceController(_dbAccessConfig.ServiceName))
                                {
                                    if (sc.Status != ServiceControllerStatus.Stopped) anyAlive = true;
                                }
                            }
                            catch { }
                        }
                        if (!anyAlive) break;
                        Thread.Sleep(250);
                        waited += 250;
                    }
                }

        private void IniciarDbAccessComModoAsync(bool asService)
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string errorDetail = null;
                        try
                        {
                            if (asService)
                                IniciarDbAccessComoServicoSync(out errorDetail);
                            else
                                IniciarDbAccessComoConsoleSync(out errorDetail);

                            int waited = 0;
                            while (waited < 8000)
                            {
                                Thread.Sleep(500);
                                waited += 500;
                                TestarStatusDbAccess();
                                if (_dbAccessConfig.IsRunning && (_dbAccessConfig.RunningAsService == asService || !asService))
                                    break;
                            }

                            string modoLabel = asService ? "Serviço" : "Console";
                            if (_dbAccessConfig.IsRunning)
                            {
                                RegistrarUsoFuncionalidade(asService ? "iniciou DBAccess como serviço" : "iniciou DBAccess como console");
                                NotificarWindows("DBAccess Iniciado (" + modoLabel + ")",
                                    string.Format("DBAccess está em execução em modo {0}.", modoLabel));
                            }
                            else
                            {
                                NotificarWindows("Falha ao Iniciar DBAccess (" + modoLabel + ")",
                                    !string.IsNullOrEmpty(errorDetail) ? errorDetail : "Não foi possível confirmar a inicialização do DBAccess.",
                                    System.Windows.Forms.ToolTipIcon.Warning);

                                if (!string.IsNullOrEmpty(errorDetail))
                                {
                                    string capturedErr = errorDetail;
                                    Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        if (IsVisible)
                                            StyledDialog.Info(this, "Falha ao Iniciar DBAccess (" + modoLabel + ")", capturedErr);
                                    }));
                                }
                            }
                        }
                        finally
                        {
                            CarregarDadosDbAccessAsync();
                        }
                    });
                }

        private void IniciarDbAccessAsync()
                {
                    DetectarServicoDbAccess();
                    IniciarDbAccessComModoAsync(_dbAccessConfig != null && _dbAccessConfig.IsService);
                }

        private void PararDbAccessAsync()
                {
                    bool wasRunning = _dbAccessConfig != null && _dbAccessConfig.IsRunning;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            PararDbAccessSync();
                            Thread.Sleep(600);
                            if (wasRunning)
                            {
                                RegistrarUsoFuncionalidade("parou DBAccess");
                                RegistrarEventoHistoricoMonitoramento("Serviço", "DBAccess", "Serviço/processo do DBAccess parado.");
                                NotificarWindows("DBAccess Parado", "Serviço/processo do DBAccess foi encerrado.");
                            }
                        }
                        finally
                        {
                            CarregarDadosDbAccessAsync();
                        }
                    });
                }

        private void ReiniciarDbAccessAsync()
                {
                    bool wasService = _dbAccessConfig != null && _dbAccessConfig.RunningAsService;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string errorDetail = null;
                        try
                        {
                            PararDbAccessSync();
                            Thread.Sleep(800);
                            if (wasService)
                                IniciarDbAccessComoServicoSync(out errorDetail);
                            else
                                IniciarDbAccessComoConsoleSync(out errorDetail);

                            int waited = 0;
                            while (waited < 8000)
                            {
                                Thread.Sleep(500);
                                waited += 500;
                                TestarStatusDbAccess();
                                if (_dbAccessConfig.IsRunning) break;
                            }

                            string modoLabel = wasService ? "Serviço" : "Console";
                            if (_dbAccessConfig.IsRunning)
                                { RegistrarUsoFuncionalidade("reiniciou DBAccess"); NotificarWindows("DBAccess Reiniciado", string.Format("DBAccess reiniciado em modo {0} com sucesso.", modoLabel)); }
                            else
                                NotificarWindows("Falha ao Reiniciar DBAccess", !string.IsNullOrEmpty(errorDetail) ? errorDetail : "DBAccess não voltou a rodar após o reinício.", System.Windows.Forms.ToolTipIcon.Warning);
                        }
                        finally
                        {
                            CarregarDadosDbAccessAsync();
                        }
                    });
                }

        private void CopiarDadosAmbienteDbAccessParaClipboard(DbAccessEnvironment env)
                {
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("[" + (env.SectionName ?? (env.Dbms + "/" + env.Name)) + "]");
                        if (!string.IsNullOrEmpty(env.User)) sb.AppendLine("user=" + env.User);
                        if (!string.IsNullOrEmpty(env.TableSpace)) sb.AppendLine("TableSpace=" + env.TableSpace);
                        if (!string.IsNullOrEmpty(env.IndexSpace)) sb.AppendLine("IndexSpace=" + env.IndexSpace);
                        sb.AppendLine("Disable=" + (env.IsDisabled ? "1" : "0"));
                        if (!string.IsNullOrEmpty(env.Server)) sb.AppendLine("Server=" + env.Server);
                        if (!string.IsNullOrEmpty(env.Port)) sb.AppendLine("Port=" + env.Port);
                        if (!string.IsNullOrEmpty(env.Database)) sb.AppendLine("Database=" + env.Database);
                        if (!string.IsNullOrEmpty(env.Alias)) sb.AppendLine("Alias=" + env.Alias);
                        foreach (KeyValuePair<string, string> kv in env.AdditionalKeys)
                            sb.AppendLine(kv.Key + "=" + kv.Value);
        
                        Clipboard.SetText(sb.ToString());
                    }
                    catch { }
                }

        private void AlternarEstadoAmbienteDbAccess(DbAccessEnvironment env)
                {
                    if (string.IsNullOrEmpty(_dbAccessConfig.IniPath) || !File.Exists(_dbAccessConfig.IniPath))
                        return;
        
                    try
                    {
                        bool novoEstadoDisabled = !env.IsDisabled;
                        string secTarget = env.SectionName ?? (env.Dbms + "/" + env.Name);
        
                        List<IniSection> sections = ParseIniFile(_dbAccessConfig.IniPath);
                        IniSection sec = sections.FirstOrDefault(s => string.Equals(s.Name, secTarget, StringComparison.OrdinalIgnoreCase));
                        if (sec == null)
                            sec = sections.FirstOrDefault(s => string.Equals(s.Name, env.Name, StringComparison.OrdinalIgnoreCase));
        
                        if (sec != null)
                        {
                            IniEntry disEntry = sec.Entries.FirstOrDefault(e => string.Equals(e.Key, "Disable", StringComparison.OrdinalIgnoreCase));
                            if (disEntry != null)
                            {
                                disEntry.Value = novoEstadoDisabled ? "1" : "0";
                                disEntry.IsCommented = false;
                            }
                            else
                            {
                                IniEntry newEntry = new IniEntry();
                                newEntry.Key = "Disable";
                                newEntry.Value = novoEstadoDisabled ? "1" : "0";
                                sec.Entries.Add(newEntry);
                            }
        
                            SalvarArquivoIni(_dbAccessConfig.IniPath, sections);
                            env.IsDisabled = novoEstadoDisabled;
        
                            
                            if (env.StatusBadge != null && env.StatusText != null)
                            {
                                env.StatusBadge.Background = env.IsDisabled ? UiTheme.BrushFromHex("#475569") : UiTheme.AccentGreen;
                                env.StatusText.Text = env.IsDisabled ? "Desabilitado" : "Habilitado";
                            }
        
                            AtualizarBannerDbAccess();
                            RenderizarCardsDbAccess();
                        }
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "Erro", "Falha ao atualizar dbaccess.ini: " + ex.Message);
                    }
                }

        private static void AtualizarOuAdicionarChave(IniSection sec, string key, string value)
                {
                    IniEntry e = sec.Entries.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase));
                    if (e != null)
                    {
                        e.Value = value ?? "";
                        e.IsCommented = false;
                    }
                    else
                    {
                        IniEntry newEntry = new IniEntry();
                        newEntry.Key = key;
                        newEntry.Value = value ?? "";
                        sec.Entries.Add(newEntry);
                    }
                }

        private void SalvarArquivoIni(string path, List<IniSection> sections)
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (IniSection sec in sections)
                    {
                        if (string.IsNullOrEmpty(sec.Name)) continue;
        
                        if (sec.IsCommented)
                            sb.AppendLine(";" + "[" + sec.Name + "]");
                        else
                            sb.AppendLine("[" + sec.Name + "]");
        
                        foreach (IniEntry e in sec.Entries)
                        {
                            if (e.IsPureComment)
                            {
                                sb.AppendLine(";" + (e.Value ?? ""));
                            }
                            else
                            {
                                string line = string.Format("{0}={1}", e.Key, e.Value ?? "");
                                if (e.IsCommented)
                                    sb.AppendLine(";" + line);
                                else
                                    sb.AppendLine(line);
                            }
                        }
                        sb.AppendLine();
                    }
        
                    File.WriteAllText(path, sb.ToString(), Encoding.Default);
                }

        private string ObterUltimaPastaBinarioDbAccessSalva()
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(_lastDbAccessBinaryDirPrefPath) && File.Exists(_lastDbAccessBinaryDirPrefPath))
                        {
                            string saved = File.ReadAllText(_lastDbAccessBinaryDirPrefPath, Encoding.UTF8).Trim();
                            if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved))
                                return saved;
                        }
                    }
                    catch { }
                    return null;
                }

        private void SalvarUltimaPastaBinarioDbAccess(string folderPath)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(_lastDbAccessBinaryDirPrefPath) && !string.IsNullOrEmpty(folderPath))
                            File.WriteAllText(_lastDbAccessBinaryDirPrefPath, folderPath.Trim(), Encoding.UTF8);
                    }
                    catch { }
                }

        private void TrocarAtualizarBinarioDbAccess()
                {
                    if (_dbAccessConfig == null || string.IsNullOrEmpty(_dbAccessConfig.FolderPath) || !Directory.Exists(_dbAccessConfig.FolderPath))
                    {
                        StyledDialog.Info(this, "Trocar / Atualizar Binário (DBAccess)", "Diretório do DBAccess não encontrado.");
                        return;
                    }

                    // Confirmacao inicial avisando que o servico do DBAccess sera parado
                    bool confirmStepA = StyledDialog.AskYesNo(
                        this,
                        "Trocar / Atualizar Binário — DBAccess",
                        "ATENÇÃO: O serviço/processo do DBAccess será parado para realizar a troca do binário.",
                        "A pasta atual será renomeada para backup (.old / .old1...) e substituída pela pasta do novo binário, preservando o arquivo dbaccess.ini.\n\nDeseja continuar?",
                        "Continuar",
                        "Cancelar");
                    if (!confirmStepA) return;

                    // 1 - Pedir o novo binario (pasta) e guardar
                    string lastBinDir = ObterUltimaPastaBinarioDbAccessSalva();
                    string selectedBinFolder = SelecionarPastaModerna("Selecione a pasta contendo o novo binário do DBAccess", lastBinDir);
                    if (string.IsNullOrWhiteSpace(selectedBinFolder))
                        return;
                    string sourceBinDir = NormalizePath(selectedBinFolder);

                    if (string.IsNullOrEmpty(sourceBinDir) || !Directory.Exists(sourceBinDir))
                    {
                        StyledDialog.Info(this, "Pasta Inválida", "A pasta selecionada para o novo binário do DBAccess não existe.");
                        return;
                    }

                    string originalDir = NormalizePath(_dbAccessConfig.FolderPath);
                    string parentDir = Path.GetDirectoryName(originalDir);
                    string dirBaseName = Path.GetFileName(originalDir);

                    if (string.IsNullOrEmpty(parentDir) || string.IsNullOrEmpty(dirBaseName))
                    {
                        StyledDialog.Info(this, "Diretório Inválido", "Não foi possível identificar o diretório pai do DBAccess.");
                        return;
                    }

                    if (string.Equals(sourceBinDir, originalDir, StringComparison.OrdinalIgnoreCase) ||
                        sourceBinDir.StartsWith(originalDir + "\\", StringComparison.OrdinalIgnoreCase) ||
                        originalDir.StartsWith(sourceBinDir + "\\", StringComparison.OrdinalIgnoreCase))
                    {
                        StyledDialog.Info(this, "Pasta Inválida", "A pasta do novo binário não pode ser a mesma pasta (nem subpasta/pasta pai) do DBAccess atual.");
                        return;
                    }

                    // Guarda a pasta do novo binario para proximas atualizacoes
                    SalvarUltimaPastaBinarioDbAccess(sourceBinDir);

                    bool hasDbAccessExe = File.Exists(Path.Combine(sourceBinDir, "dbaccess64.exe")) ||
                                          File.Exists(Path.Combine(sourceBinDir, "dbaccess.exe"));
                    if (!hasDbAccessExe)
                    {
                        bool confirmNoExe = StyledDialog.AskYesNo(
                            this,
                            "Verificar Pasta do Binário",
                            "Os arquivos 'dbaccess64.exe' ou 'dbaccess.exe' não foram encontrados diretamente na raiz da pasta selecionada.",
                            "Pasta selecionada: " + sourceBinDir + "\n\nTem certeza de que esta é a pasta correta do novo binário do DBAccess?",
                            "Sim, continuar",
                            "Cancelar");
                        if (!confirmNoExe) return;
                    }

                    // Calcula o proximo nome disponivel de backup (.old, .old1, .old2, ...)
                    string previewBackupName = dirBaseName + ".old";
                    if (Directory.Exists(Path.Combine(parentDir, previewBackupName)))
                    {
                        int n = 1;
                        while (Directory.Exists(Path.Combine(parentDir, dirBaseName + ".old" + n)))
                            n++;
                        previewBackupName = dirBaseName + ".old" + n;
                    }

                    bool confirmFinal = StyledDialog.AskYesNo(
                        this,
                        "Confirmar Troca de Binário (DBAccess)",
                        "Confirma parar o serviço do DBAccess e aplicar o novo binário agora?",
                        string.Format(
                            "• Novo binário: {0}\n• Destino: {1}\n• Backup anterior: {2}\n• Preservado da pasta anterior: dbaccess.ini",
                            sourceBinDir, originalDir, Path.Combine(parentDir, previewBackupName)),
                        "Parar e Atualizar",
                        "Cancelar");
                    if (!confirmFinal) return;

                    Window progDlg = new Window();
                    progDlg.Title = "Atualizando Binário — DBAccess";
                    progDlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
                    progDlg.Owner = this;
                    progDlg.Width = 480;
                    progDlg.SizeToContent = SizeToContent.Height;
                    progDlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    progDlg.WindowStyle = WindowStyle.None;
                    progDlg.ResizeMode = ResizeMode.NoResize;
                    progDlg.Background = UiTheme.BgHeader;
                    progDlg.FontFamily = new FontFamily("Segoe UI");
                    UiTheme.ApplyWindowChromeState(progDlg, false);

                    Border progOuter = new Border();
                    progOuter.Background = UiTheme.BgHeader;
                    progOuter.BorderBrush = UiTheme.BorderSubtle;
                    progOuter.BorderThickness = new Thickness(1);
                    progOuter.CornerRadius = new CornerRadius(12);
                    progOuter.Padding = new Thickness(22, 18, 22, 20);

                    StackPanel progStack = new StackPanel();
                    TextBlock progTitle = new TextBlock();
                    progTitle.Text = "Trocando binário do DBAccess";
                    progTitle.Foreground = UiTheme.TextPrimary;
                    progTitle.FontSize = 15;
                    progTitle.FontWeight = FontWeights.Bold;
                    progTitle.Margin = new Thickness(0, 0, 0, 10);
                    progStack.Children.Add(progTitle);

                    TextBlock progStep = new TextBlock();
                    progStep.Text = "Etapa 1/6: Parando serviço do DBAccess...";
                    progStep.Foreground = UiTheme.AccentLightBlue;
                    progStep.FontSize = 12.5;
                    progStep.TextWrapping = TextWrapping.Wrap;
                    progStep.Margin = new Thickness(0, 0, 0, 10);
                    progStack.Children.Add(progStep);

                    ProgressBar progBar = new ProgressBar();
                    progBar.Height = 8;
                    progBar.IsIndeterminate = true;
                    progBar.Foreground = UiTheme.AccentLightBlue;
                    progStack.Children.Add(progBar);

                    progOuter.Child = progStack;
                    progDlg.Content = progOuter;

                    Action<string> setStep = delegate(string msg)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate { progStep.Text = msg; }));
                    };

                    bool opSuccess = false;
                    string opError = null;
                    string finalBackupDir = null;
                    bool restoredIni = false;

                    progDlg.Loaded += delegate
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            string movedOldDir = null;
                            try
                            {
                                // 2 - Parar o servico/processo do DBAccess atual
                                setStep("Etapa 1/6: Parando serviço/processo do DBAccess...");
                                PararDbAccessSync();
                                Thread.Sleep(1200);

                                // 3 - Ir na pasta dele e renomear para .old (incrementando se ja existir)
                                setStep("Etapa 2/6: Renomeando pasta atual para backup (.old)...");
                                string backupDir = Path.Combine(parentDir, dirBaseName + ".old");
                                if (Directory.Exists(backupDir))
                                {
                                    int idx = 1;
                                    while (Directory.Exists(Path.Combine(parentDir, dirBaseName + ".old" + idx)))
                                        idx++;
                                    backupDir = Path.Combine(parentDir, dirBaseName + ".old" + idx);
                                }

                                Exception moveEx = null;
                                bool moved = false;
                                for (int attempt = 0; attempt < 6; attempt++)
                                {
                                    try
                                    {
                                        Directory.Move(originalDir, backupDir);
                                        moved = true;
                                        break;
                                    }
                                    catch (Exception exMove)
                                    {
                                        moveEx = exMove;
                                        Thread.Sleep(700);
                                    }
                                }

                                if (!moved)
                                    throw new IOException("Não foi possível renomear a pasta atual do DBAccess (" + originalDir + "). Verifique se algum arquivo/terminal ainda está aberto na pasta.", moveEx);

                                movedOldDir = backupDir;
                                finalBackupDir = backupDir;

                                // 4 - Pegar o novo e colocar no lugar do atual com mesmo nome sem .old
                                setStep("Etapa 3/6: Copiando novo binário para " + originalDir + "...");
                                CopiarDiretorioRecursivo(sourceBinDir, originalDir, true);

                                // 5 - Pegar dbaccess.ini do .old e jogar no novo
                                setStep("Etapa 4/6: Restaurando dbaccess.ini da pasta anterior...");
                                string oldIni = Path.Combine(movedOldDir, "dbaccess.ini");
                                if (File.Exists(oldIni))
                                {
                                    File.Copy(oldIni, Path.Combine(originalDir, "dbaccess.ini"), true);
                                    restoredIni = true;
                                }

                                // Criar registro binario_atualizado_por_totvshub.txt dentro da nova pasta
                                setStep("Etapa 5/6: Gravando binario_atualizado_por_totvshub.txt...");
                                string markerPath = Path.Combine(originalDir, "binario_atualizado_por_totvshub.txt");
                                StringBuilder markerSb = new StringBuilder();
                                markerSb.AppendLine("Binário do DBAccess atualizado automaticamente pelo TOTVSHub");
                                markerSb.AppendLine("Data/Hora: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                                markerSb.AppendLine("Origem do novo binário: " + sourceBinDir);
                                markerSb.AppendLine("Backup da pasta anterior: " + movedOldDir);
                                markerSb.AppendLine("dbaccess.ini restaurado: " + (restoredIni ? "Sim" : "Não encontrado na pasta anterior"));
                                File.WriteAllText(markerPath, markerSb.ToString(), Encoding.UTF8);

                                opSuccess = true;

                                // 6 - Subir o novo DBAccess imediatamente apos a troca
                                setStep("Etapa 6/6: Iniciando o novo DBAccess...");
                                try
                                {
                                    IniciarDbAccessSync();
                                    Thread.Sleep(1200);
                                }
                                catch { }
                            }
                            catch (Exception ex)
                            {
                                opError = ex.Message;

                                // Rollback seguro se a pasta original ja foi movida mas falhou durante a copia
                                if (!string.IsNullOrEmpty(movedOldDir) && Directory.Exists(movedOldDir))
                                {
                                    try
                                    {
                                        if (Directory.Exists(originalDir))
                                            Directory.Delete(originalDir, true);
                                        Directory.Move(movedOldDir, originalDir);
                                        opError += "\n\nRollback automático realizado: a pasta anterior foi restaurada intacta.";
                                    }
                                    catch { }
                                }
                            }
                            finally
                            {
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    try { progDlg.Close(); } catch { }
                                }));
                            }
                        });
                    };

                    progDlg.ShowDialog();

                    CarregarDadosDbAccessAsync();

                    if (opSuccess)
                    {
                        RegistrarUsoFuncionalidade("trocou binario DBAccess"); NotificarWindows("Binário DBAccess Atualizado", "Binário do DBAccess atualizado e iniciado com sucesso.");
                        StyledDialog.Info(
                            this,
                            "Binário do DBAccess Atualizado",
                            "O binário do DBAccess foi atualizado e iniciado com sucesso!",
                            string.Format(
                                "• Backup anterior: {0}\n• Nova pasta ativa: {1}\n• Preservado: {2}\n• Registro criado: binario_atualizado_por_totvshub.txt\n• Serviço/processo do DBAccess iniciado automaticamente.",
                                finalBackupDir,
                                originalDir,
                                restoredIni ? "dbaccess.ini" : "dbaccess.ini não encontrado na pasta anterior"));
                    }
                    else
                    {
                        NotificarWindows("Erro ao Trocar DBAccess", "Falha ao atualizar o binário do DBAccess.", System.Windows.Forms.ToolTipIcon.Error);
                        StyledDialog.Info(
                            this,
                            "Falha ao Trocar Binário do DBAccess",
                            "Não foi possível concluir a atualização do binário do DBAccess.",
                            opError ?? "Erro desconhecido.");
                    }
                }
    }
}