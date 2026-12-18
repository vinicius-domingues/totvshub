using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private SmartViewPortStatus _smartViewPort7017 = new SmartViewPortStatus(7017, "SmartView Home", "Serviço central de execução e processamento de relatórios SmartView");
        private SmartViewPortStatus _smartViewPort7019 = new SmartViewPortStatus(7019, "SmartView Diagnostic", "Interface web do SmartView e APIs REST de diagnóstico");

        private ScrollViewer _svScrollViewer;
        private Panel _svCardsContainer;
        private Border _svCard7017;
        private Border _svCard7019;
        private TextBlock _svCard7017StatusText;
        private TextBlock _svCard7019StatusText;
        private Border _svCard7017Badge;
        private Border _svCard7019Badge;
        private TextBlock _svCard7017LatencyText;
        private TextBlock _svCard7019LatencyText;
        private TextBlock _svFolderLabel;
        private TextBlock _svLastUpdateLabel;
        private TextBlock _svStatsLabel;
        private DateTime _svLastUpdatedTime = DateTime.Now;
        private string _smartViewDetectedFolder;
        private int _smartViewPid = 0;
        private double _smartViewCpuPercent = 0;
        private long _smartViewRamMb = 0;
        private TimeSpan _smartViewLastCpuTime = TimeSpan.Zero;
        private DateTime _smartViewLastCpuSampleTime = DateTime.MinValue;
        private string _smartViewSavedFolderPrefPath;
        private string _smartViewNotesPrefPath;
        private Dictionary<int, string> _smartViewNotes = new Dictionary<int, string>();
        private string _svFilterText = "";

        private bool _isCheckingSmartView = false;

        private void CarregarNotasSmartViewAppData()
        {
            if (string.IsNullOrEmpty(_smartViewNotesPrefPath))
                _smartViewNotesPrefPath = Path.Combine(_appDataDir, "smartview_notas.txt");

            _smartViewNotes.Clear();
            if (File.Exists(_smartViewNotesPrefPath))
            {
                try
                {
                    string[] lines = File.ReadAllLines(_smartViewNotesPrefPath, Encoding.UTF8);
                    foreach (string line in lines)
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                        {
                            int port;
                            if (int.TryParse(line.Substring(0, eq).Trim(), out port))
                            {
                                _smartViewNotes[port] = line.Substring(eq + 1).Trim();
                            }
                        }
                    }
                }
                catch { }
            }
        }

        private void SalvarNotasSmartViewAppData()
        {
            if (string.IsNullOrEmpty(_smartViewNotesPrefPath))
                _smartViewNotesPrefPath = Path.Combine(_appDataDir, "smartview_notas.txt");

            try
            {
                List<string> lines = new List<string>();
                foreach (KeyValuePair<int, string> kvp in _smartViewNotes)
                {
                    if (!string.IsNullOrWhiteSpace(kvp.Value))
                        lines.Add(string.Format("{0}={1}", kvp.Key, kvp.Value.Trim()));
                }
                File.WriteAllLines(_smartViewNotesPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void CarregarSmartViewPrefFolder()
        {
            if (string.IsNullOrEmpty(_smartViewSavedFolderPrefPath))
                _smartViewSavedFolderPrefPath = Path.Combine(_appDataDir, "smartview_path.txt");

            if (File.Exists(_smartViewSavedFolderPrefPath))
            {
                try
                {
                    string txt = File.ReadAllText(_smartViewSavedFolderPrefPath).Trim();
                    if (!string.IsNullOrEmpty(txt) && Directory.Exists(txt))
                        _smartViewDetectedFolder = txt;
                }
                catch { }
            }
        }

        private void SalvarSmartViewPrefFolder(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(_smartViewSavedFolderPrefPath))
                    _smartViewSavedFolderPrefPath = Path.Combine(_appDataDir, "smartview_path.txt");
                File.WriteAllText(_smartViewSavedFolderPrefPath, path ?? "");
            }
            catch { }
        }

        private string ObterDiretorioLogsSmartView()
        {
            List<string> rootsToCheck = new List<string>();
            if (!string.IsNullOrEmpty(_smartViewDetectedFolder) && Directory.Exists(_smartViewDetectedFolder))
            {
                string norm = NormalizePath(_smartViewDetectedFolder);
                rootsToCheck.Add(norm);
                try
                {
                    DirectoryInfo di = new DirectoryInfo(norm);
                    if (di.Parent != null && di.Parent.Exists)
                    {
                        rootsToCheck.Add(di.Parent.FullName);
                        if (di.Parent.Parent != null && di.Parent.Parent.Exists)
                            rootsToCheck.Add(di.Parent.Parent.FullName);
                    }
                }
                catch { }
            }

            string[] defaultRoots = new string[]
            {
                @"C:\TOTVS\smart-view",
                @"C:\TOTVS\SmartView",
                @"C:\TOTVS\smartview",
                @"D:\TOTVS\smart-view",
                @"D:\TOTVS\SmartView"
            };
            foreach (string dr in defaultRoots)
            {
                if (Directory.Exists(dr))
                    rootsToCheck.Add(dr);
            }

            // 1. Prioriza qualquer pasta "logs" existente que contenha arquivos (ou a primeira pasta "logs" existente)
            string firstExistingLogsDir = null;
            foreach (string r in rootsToCheck)
            {
                if (string.IsNullOrEmpty(r) || !Directory.Exists(r)) continue;
                try
                {
                    string folderName = Path.GetFileName(r.TrimEnd('\\'));
                    if (string.Equals(folderName, "logs", StringComparison.OrdinalIgnoreCase))
                    {
                        if (Directory.GetFiles(r).Length > 0) return r;
                        if (firstExistingLogsDir == null) firstExistingLogsDir = r;
                    }

                    string directLogs = Path.Combine(r, "logs");
                    if (Directory.Exists(directLogs))
                    {
                        if (Directory.GetFiles(directLogs).Length > 0) return directLogs;
                        if (firstExistingLogsDir == null) firstExistingLogsDir = directLogs;
                    }

                    string deploysDir = Path.Combine(r, "deployments");
                    if (Directory.Exists(deploysDir))
                    {
                        foreach (string sub in Directory.GetDirectories(deploysDir))
                        {
                            string logSub = Path.Combine(sub, "logs");
                            if (Directory.Exists(logSub))
                            {
                                if (Directory.GetFiles(logSub).Length > 0) return logSub;
                                if (firstExistingLogsDir == null) firstExistingLogsDir = logSub;
                            }
                        }
                    }
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(firstExistingLogsDir))
                return firstExistingLogsDir;

            if (!string.IsNullOrEmpty(_smartViewDetectedFolder) && Directory.Exists(_smartViewDetectedFolder))
                return _smartViewDetectedFolder;

            return rootsToCheck.Count > 0 ? rootsToCheck[0] : _smartViewDetectedFolder;
        }

        private int ResolverPidSmartViewFallbackWmi()
        {
            // 1. Tenta localizar servico Windows do SmartView / TReports com ProcessId > 0
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, DisplayName, PathName, ProcessId, State FROM Win32_Service WHERE ProcessId > 0"))
                {
                    foreach (ManagementObject obj in s.Get())
                    {
                        string combined = string.Format("{0} {1} {2}",
                            obj["Name"] != null ? obj["Name"].ToString() : "",
                            obj["DisplayName"] != null ? obj["DisplayName"].ToString() : "",
                            obj["PathName"] != null ? obj["PathName"].ToString() : "").ToLowerInvariant();

                        if (combined.Contains("smartview") || combined.Contains("smart-view") ||
                            combined.Contains("smart view") || combined.Contains("treports"))
                        {
                            int svcPid = Convert.ToInt32(obj["ProcessId"]);
                            if (svcPid > 0) return svcPid;
                        }
                    }
                }
            }
            catch { }

            // 2. Fallback por linha de comando ou nome de processo
            try
            {
                using (ManagementObjectSearcher ps = new ManagementObjectSearcher(
                    "SELECT ProcessId, Name, ExecutablePath, CommandLine FROM Win32_Process"))
                {
                    foreach (ManagementObject obj in ps.Get())
                    {
                        string combined = string.Format("{0} {1} {2}",
                            obj["Name"] != null ? obj["Name"].ToString() : "",
                            obj["ExecutablePath"] != null ? obj["ExecutablePath"].ToString() : "",
                            obj["CommandLine"] != null ? obj["CommandLine"].ToString() : "").ToLowerInvariant();

                        if (combined.Contains("smartview") || combined.Contains("smart-view") || combined.Contains("treports"))
                        {
                            int procPid = Convert.ToInt32(obj["ProcessId"]);
                            if (procPid > 0) return procPid;
                        }
                    }
                }
            }
            catch { }

            return 0;
        }

        private void AtualizarStatusEPidSmartViewSync()
        {
            if (_smartViewPort7017 != null) TestarPortaTcp(_smartViewPort7017);
            if (_smartViewPort7019 != null) TestarPortaTcp(_smartViewPort7019);

            bool anyOpen = (_smartViewPort7017 != null && _smartViewPort7017.IsOpen) ||
                           (_smartViewPort7019 != null && _smartViewPort7019.IsOpen);

            if (!anyOpen)
            {
                _smartViewPid = 0;
                _smartViewCpuPercent = 0;
                _smartViewRamMb = 0;
                return;
            }

            int pid = NativeWin32.GetProcessIdByTcpPort(7017);
            if (pid <= 0) pid = NativeWin32.GetProcessIdByTcpPort(7019);

            // Se nao achou pela porta ou se a porta esta sob HTTP.sys (PID 4), tenta achar o processo real do SmartView
            if (pid <= 0 || pid == 4)
            {
                int wmiPid = ResolverPidSmartViewFallbackWmi();
                if (wmiPid > 0) pid = wmiPid;
            }

            _smartViewPid = pid;

            if (pid > 0)
            {
                if (string.IsNullOrEmpty(_smartViewDetectedFolder))
                {
                    string exePath = NativeWin32.GetProcessImagePathSafe(pid);
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        _smartViewDetectedFolder = Path.GetDirectoryName(exePath);
                        SalvarSmartViewPrefFolder(_smartViewDetectedFolder);
                    }
                }

                double svCpu;
                long svRam;
                NativeWin32.GetProcessCpuAndRam(pid, ref _smartViewLastCpuTime, ref _smartViewLastCpuSampleTime, out svCpu, out svRam);
                _smartViewCpuPercent = svCpu;
                _smartViewRamMb = svRam;
            }
            else
            {
                _smartViewCpuPercent = 0;
                _smartViewRamMb = 0;
            }
        }

        private void AtualizarEstadoSmartViewLeveAsync()
        {
            if (_isCheckingSmartView) return;
            _isCheckingSmartView = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    AtualizarStatusEPidSmartViewSync();

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_currentTab != HubActiveTab.SmartView) return;
                        AtualizarVisualPortasPadrao();
                        _svLastUpdatedTime = DateTime.Now;
                        if (_svLastUpdateLabel != null)
                            _svLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _svLastUpdatedTime);
                        if (_svStatsLabel != null)
                        {
                            int svAtivos = (_smartViewPort7017 != null && _smartViewPort7017.IsOpen ? 1 : 0) +
                                           (_smartViewPort7019 != null && _smartViewPort7019.IsOpen ? 1 : 0);
                            string ativoTxt = (svAtivos == 1) ? "ativo" : "ativos";
                            _svStatsLabel.Text = string.Format("{0} de 2 {1}", svAtivos, ativoTxt);
                        }
                    }));
                }
                finally
                {
                    _isCheckingSmartView = false;
                }
            });
        }

        private void VerificarPortasSmartViewAsync()
        {
            if (_isCheckingSmartView) return;
            _isCheckingSmartView = true;
            int token = _tabSwitchToken;

            ThreadPool.QueueUserWorkItem(delegate
            {
                AtualizarStatusEPidSmartViewSync();



                _isCheckingSmartView = false;

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (token != _tabSwitchToken || _currentTab != HubActiveTab.SmartView) return;
                    RenderizarCardsSmartView();
                    AtualizarVisualPortasPadrao();
                    if (_svFolderLabel != null)
                    {
                        if (string.IsNullOrEmpty(_smartViewDetectedFolder))
                        {
                            _svFolderLabel.Text = "Pasta: Não foi possível localizar pelas portas. Selecione a pasta acima";
                            _svFolderLabel.ToolTip = "Clique para selecionar a pasta de instalação do SmartView";
                        }
                        else
                        {
                            _svFolderLabel.Text = "Pasta: " + _smartViewDetectedFolder;
                            _svFolderLabel.ToolTip = "Clique para abrir no Windows Explorer";
                        }
                    }
                    _svLastUpdatedTime = DateTime.Now;
                    if (_svLastUpdateLabel != null)
                    {
                        _svLastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _svLastUpdatedTime);
                    }
                    if (_svStatsLabel != null)
                    {
                        int svAtivos = (_smartViewPort7017 != null && _smartViewPort7017.IsOpen ? 1 : 0) +
                                       (_smartViewPort7019 != null && _smartViewPort7019.IsOpen ? 1 : 0);
                        int svTotal = 2;
                        string ativoTxt = (svAtivos == 1) ? "ativo" : "ativos";
                        _svStatsLabel.Text = string.Format("{0} de {1} {2}", svAtivos, svTotal, ativoTxt);
                    }
                }));
            });
        }

        private void SelecionarPastaSmartViewDialog()
        {
            using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
            {
                fbd.Description = "Selecione a pasta de instalação do SmartView";
                if (!string.IsNullOrEmpty(_smartViewDetectedFolder) && Directory.Exists(_smartViewDetectedFolder))
                    fbd.SelectedPath = _smartViewDetectedFolder;

                if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                {
                    _smartViewDetectedFolder = fbd.SelectedPath;
                    SalvarSmartViewPrefFolder(_smartViewDetectedFolder);
                    if (_svFolderLabel != null)
                    {
                        _svFolderLabel.Text = "Pasta: " + _smartViewDetectedFolder;
                        _svFolderLabel.ToolTip = "Clique para abrir no Windows Explorer";
                    }
                    VerificarPortasSmartViewAsync();
                }
            }
        }

        private void TestarPortaTcp(SmartViewPortStatus port)
        {
            string host = string.IsNullOrEmpty(port.Host) ? "127.0.0.1" : port.Host;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
                host = "127.0.0.1";

            Stopwatch sw = Stopwatch.StartNew();
            bool connected = false;
            string err = "";

            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(host, port.Port, null, null);
                    bool success = ar.AsyncWaitHandle.WaitOne(800, false);
                    if (success && client.Connected)
                    {
                        client.EndConnect(ar);
                        connected = true;
                    }
                    else
                    {
                        connected = false;
                        err = "Timeout (800ms)";
                    }
                }
            }
            catch (Exception ex)
            {
                connected = false;
                err = ex.Message;
            }
            finally
            {
                sw.Stop();
            }

            port.IsOpen = connected;
            port.LatencyMs = connected ? sw.ElapsedMilliseconds : -1;
            port.ErrorMessage = err;
            port.LastChecked = DateTime.Now;
        }
    }
}
