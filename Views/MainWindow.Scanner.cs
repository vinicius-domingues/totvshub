using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        // =====================================================================
        // DESCOBERTA ASSINCRONA DE AMBIENTES E DETECCAO DE PID/SERVICOS/USUARIO
        // =====================================================================
        private void SelecionarPastaBase()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Selecione qualquer arquivo dentro da pasta raiz (ex: C:\\bases)";
            dlg.Filter = "Pastas|*.none";
            dlg.FileName = "Selecionar esta pasta";
            dlg.CheckFileExists = false;
            dlg.CheckPathExists = true;
            if (Directory.Exists(_rootPath))
                dlg.InitialDirectory = _rootPath;

            if (dlg.ShowDialog() == true)
            {
                string chosen = Path.GetDirectoryName(dlg.FileName);
                if (!string.IsNullOrEmpty(chosen) && Directory.Exists(chosen))
                {
                    _rootPath = chosen;
                    _needsOnboarding = false;
                    if (_rootPathLabel != null)
                        _rootPathLabel.Text = "Diretório: " + _rootPath;
                    if (_baseEnvsRootPathLabel != null)
                        _baseEnvsRootPathLabel.Text = "Diretório: " + _rootPath;
                    File.WriteAllText(_configPath, _rootPath, Encoding.UTF8);
                    CarregarAmbientesAsync(true);
                }
            }
        }

        private void CarregarAmbientesAsync(bool animateBeam)
        {
            if (_isLoadingBases) return;
            _isLoadingBases = true;

            if (animateBeam)
                DispararAnimacaoLoadingHorizontal();

            string currentRoot = _rootPath;
            bool skipOld = _ignoreOldFolders;
            bool fetchUser = _showProcessUser;
            bool isFirstScan = !_isInitialScanCompleted;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<AmbienteInfo> novosAmbientes = new List<AmbienteInfo>();
                try
                {
                    if (isFirstScan)
                    {
                        Thread.Sleep(550);
                    }

                    if (Directory.Exists(currentRoot))
                    {
                        List<string> exesEncontrados = new List<string>();
                        BuscarExecutaveis(currentRoot, 0, 4, skipOld, exesEncontrados);

                        foreach (string exePath in exesEncontrados)
                        {
                            string appDir = Path.GetDirectoryName(exePath);
                            string iniPath = Path.Combine(appDir, "appserver.ini");
                            if (!File.Exists(iniPath))
                                continue;

                            AmbienteInfo amb = new AmbienteInfo();
                            amb.ExePath = NormalizePath(exePath);
                            amb.AppDir = NormalizePath(appDir);
                            amb.IniPath = iniPath;
                            AtualizarDadosIniAmbiente(amb);
                            PreencherMetadadosBinarioERpo(amb);
                            novosAmbientes.Add(amb);
                        }
                    }

                    novosAmbientes = novosAmbientes.OrderBy(a => a.NomeIni).ToList();
                    SincronizarEstadoProcessosEServicos(novosAmbientes, fetchUser);

                    try
                    {
                        ParseDbAccessIni();
                        PreencherVersaoBinarioDbAccess();
                        ParseDbMonitorIni();
                        TestarStatusDbAccess();
                        AtualizarStatusEPidSmartViewSync();
                    }
                    catch { }
                }
                catch { }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        _ambientes = novosAmbientes;
                        _isInitialScanCompleted = true;
                        _lastUpdatedTime = DateTime.Now;
                        if (_lastUpdateLabel != null)
                            _lastUpdateLabel.Text = string.Format("Atualizado em {0:dd/MM/yyyy HH:mm:ss}  •", _lastUpdatedTime);

                        RecalcularAlertas();
                        RenderizarCards();
                        RecarregarListaAmbientesCompletos();
                        if (_currentTab == HubActiveTab.BasesAmbientes)
                            RenderizarCardsAmbientesCompletos();
                        AtualizarEstadoLicenseAsync();
                        if (isFirstScan)
                        {
                            if (!_needsOnboarding && _currentTab == HubActiveTab.HomeOverview)
                            {
                                ShowHomeOverviewView();
                            }
                        }
                        else if (_currentTab == HubActiveTab.HomeOverview)
                        {
                            AtualizarListaOverview();
                        }
                    }
                    finally
                    {
                        _isLoadingBases = false;
                    }
                }));
            });
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                return Path.GetFullPath(path.Trim().Trim('"')).TrimEnd('\\');
            }
            catch
            {
                return path.Trim().Trim('"').TrimEnd('\\');
            }
        }

        private static string ExtractExeFromServicePathName(string pathName)
        {
            if (string.IsNullOrWhiteSpace(pathName)) return "";
            string p = pathName.Trim();
            if (p.StartsWith("\""))
            {
                int endQuote = p.IndexOf('"', 1);
                if (endQuote > 1)
                    return NormalizePath(p.Substring(1, endQuote - 1));
            }
            int exeIdx = p.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
            {
                return NormalizePath(p.Substring(0, exeIdx + 4));
            }
            return NormalizePath(p);
        }

        private void BuscarExecutaveis(string dir, int nivel, int maxNivel, bool ignoreOld, List<string> resultados)
        {
            if (nivel > maxNivel) return;

            try
            {
                string folderName = Path.GetFileName(dir.TrimEnd('\\'));
                if (ignoreOld && !string.IsNullOrEmpty(folderName) &&
                    folderName.IndexOf(".old", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return;
                }

                string candidato = Path.Combine(dir, "appserver.exe");
                if (File.Exists(candidato))
                {
                    resultados.Add(candidato);
                    return;
                }

                string[] subDirs = Directory.GetDirectories(dir);
                foreach (string sub in subDirs)
                {
                    BuscarExecutaveis(sub, nivel + 1, maxNivel, ignoreOld, resultados);
                }
            }
            catch { }
        }

        private string ObterValorSecaoExata(AmbienteInfo info, string sectionName, string keyName)
        {
            Dictionary<string, string> secDict;
            string val;
            if (!string.IsNullOrEmpty(sectionName) &&
                info.IniSectionsMap.TryGetValue(sectionName, out secDict) &&
                secDict.TryGetValue(keyName, out val) &&
                !string.IsNullOrWhiteSpace(val))
            {
                return val;
            }
            return null;
        }

        private string ObterValorChaveIni(AmbienteInfo info, string preferredSection, string keyName)
        {
            string exact = ObterValorSecaoExata(info, preferredSection, keyName);
            if (!string.IsNullOrWhiteSpace(exact))
                return exact;

            string val;
            foreach (KeyValuePair<string, Dictionary<string, string>> kv in info.IniSectionsMap)
            {
                if (kv.Value.TryGetValue(keyName, out val) && !string.IsNullOrWhiteSpace(val))
                    return val;
            }
            return null;
        }

        private void AtualizarDadosIniAmbiente(AmbienteInfo info)
        {
            string subBase = ObterCaminhoSubpastaBase(info);
            if (!string.IsNullOrEmpty(subBase))
            {
                info.PastaBase = Path.GetFileName(subBase.TrimEnd('\\', '/'));
            }
            else
            {
                DirectoryInfo di = new DirectoryInfo(info.AppDir);
                if (di.Parent != null && di.Parent.Parent != null)
                    info.PastaBase = di.Parent.Parent.Name;
                else
                    info.PastaBase = di.Name;
            }

            info.WebAppPort = null;
            info.TcpPort = null;
            info.RestPort = null;
            info.WebServicesPort = null;
            info.SpecialKey = null;
            info.DBAlias = null;
            info.DBPort = null;
            info.IniSectionsMap.Clear();

            string primeiroBloco = null;
            string secaoAtual = "";

            string[] linhas = File.ReadAllLines(info.IniPath, Encoding.Default);
            foreach (string rawLine in linhas)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith(";"))
                    continue;

                if (line.StartsWith("[") && line.Contains("]"))
                {
                    int endIdx = line.IndexOf(']');
                    string secName = line.Substring(1, endIdx - 1).Trim();
                    secaoAtual = secName;

                    if (!string.IsNullOrEmpty(secName))
                    {
                        if (primeiroBloco == null)
                            primeiroBloco = secName;

                        if (!info.IniSectionsMap.ContainsKey(secName))
                        {
                            info.IniSectionsMap[secName] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        }
                    }
                }
                else
                {
                    int eqIdx = line.IndexOf('=');
                    if (eqIdx > 0 && !string.IsNullOrEmpty(secaoAtual))
                    {
                        string key = line.Substring(0, eqIdx).Trim();
                        string val = line.Substring(eqIdx + 1);
                        int commentIdx = val.IndexOf(';');
                        if (commentIdx >= 0)
                            val = val.Substring(0, commentIdx);
                        val = val.Trim();

                        Dictionary<string, string> secDict;
                        if (info.IniSectionsMap.TryGetValue(secaoAtual, out secDict))
                        {
                            secDict[key] = val;
                        }

                        if (string.Equals(key, "PORT", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(val))
                        {
                            if (string.Equals(secaoAtual, "WEBAPP", StringComparison.OrdinalIgnoreCase))
                                info.WebAppPort = val;
                            else if (string.Equals(secaoAtual, "TCP", StringComparison.OrdinalIgnoreCase))
                                info.TcpPort = val;
                            else if (string.Equals(secaoAtual, "HTTPREST", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(secaoAtual, "REST", StringComparison.OrdinalIgnoreCase))
                            {
                                info.RestPort = val;
                            }
                            else if (string.Equals(secaoAtual, "WEBSERVICES", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(secaoAtual, "WEBSERVICE", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(secaoAtual, "WS", StringComparison.OrdinalIgnoreCase))
                            {
                                info.WebServicesPort = val;
                            }
                        }
                    }
                }
            }

            if (string.IsNullOrEmpty(info.WebServicesPort))
            {
                if (info.IniSectionsMap.ContainsKey("WEBSERVICES") ||
                    info.IniSectionsMap.ContainsKey("WEBSERVICE") ||
                    info.IniSectionsMap.ContainsKey("WS"))
                {
                    info.WebServicesPort = ObterValorSecaoExata(info, "WEBSERVICES", "Port")
                                        ?? ObterValorSecaoExata(info, "WS", "Port")
                                        ?? ObterValorSecaoExata(info, "HTTP", "Port");
                }
                else if (!string.IsNullOrEmpty(info.RestPort))
                {
                    info.WebServicesPort = ObterValorSecaoExata(info, "HTTP", "Port");
                }
            }

            if (string.IsNullOrEmpty(info.RestPort))
            {
                string httpPort = ObterValorSecaoExata(info, "HTTP", "Port");
                if (!string.IsNullOrEmpty(httpPort) && string.IsNullOrEmpty(info.WebServicesPort))
                {
                    info.RestPort = httpPort;
                }
            }

            info.NomeIni = !string.IsNullOrEmpty(primeiroBloco) ? primeiroBloco : info.PastaBase;
            info.SpecialKey = ObterValorChaveIni(info, info.NomeIni, "SpecialKey");

            info.DBAlias = ObterValorSecaoExata(info, info.NomeIni, "DBAlias")
                        ?? ObterValorSecaoExata(info, "ENVIRONMENT", "DBAlias")
                        ?? ObterValorSecaoExata(info, "DBACCESS", "alias")
                        ?? ObterValorSecaoExata(info, "DBACCESS", "DBAlias")
                        ?? ObterValorSecaoExata(info, "TOPCONNECT", "alias")
                        ?? ObterValorSecaoExata(info, "TOPCONNECT", "DBAlias")
                        ?? ObterValorChaveIni(info, info.NomeIni, "DBAlias")
                        ?? ObterValorChaveIni(info, "DBACCESS", "alias");

            info.DBPort = ObterValorSecaoExata(info, "DBACCESS", "port")
                       ?? ObterValorSecaoExata(info, "DBACCESS", "DBPort")
                       ?? ObterValorSecaoExata(info, "TOPCONNECT", "port")
                       ?? ObterValorSecaoExata(info, "TOPCONNECT", "DBPort")
                       ?? ObterValorSecaoExata(info, info.NomeIni, "DBPort")
                       ?? ObterValorSecaoExata(info, "ENVIRONMENT", "DBPort")
                       ?? ObterValorChaveIni(info, "DBACCESS", "DBPort")
                       ?? ObterValorChaveIni(info, "TOPCONNECT", "DBPort");
        }

        private class ServiceMatchInfo
        {
            public string ServiceName;
            public string DisplayName;
            public string State;
            public int ProcessId;
        }

        private static List<int> ObterPortasConfiguradasAmbiente(AmbienteInfo amb)
        {
            List<int> ports = new List<int>();
            if (amb == null) return ports;
            string[] raw = new string[] { amb.TcpPort, amb.WebAppPort, amb.RestPort, amb.WebServicesPort };
            foreach (string s in raw)
            {
                int p;
                if (int.TryParse(s, out p) && p > 0 && !ports.Contains(p))
                    ports.Add(p);
            }
            return ports;
        }

        private void SincronizarEstadoProcessosEServicos(List<AmbienteInfo> lista, bool fetchUser, bool forceUpdateTransitioning = false)
        {
            Dictionary<string, ServiceMatchInfo> serviceMap = new Dictionary<string, ServiceMatchInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> processMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, string> pidToExeMap = new Dictionary<int, string>();
            Dictionary<int, string> pidToNameMap = new Dictionary<int, string>();
            HashSet<int> appServerPids = new HashSet<int>();

            try
            {
                using (ManagementObjectSearcher svcSearcher = new ManagementObjectSearcher(
                    "SELECT Name, DisplayName, PathName, State, ProcessId FROM Win32_Service WHERE PathName LIKE '%appserver%'"))
                {
                    foreach (ManagementObject obj in svcSearcher.Get())
                    {
                        string rawPath = obj["PathName"] != null ? obj["PathName"].ToString() : "";
                        string exeNorm = ExtractExeFromServicePathName(rawPath);
                        if (!string.IsNullOrEmpty(exeNorm) && !serviceMap.ContainsKey(exeNorm))
                        {
                            ServiceMatchInfo sm = new ServiceMatchInfo();
                            sm.ServiceName = obj["Name"] != null ? obj["Name"].ToString() : "";
                            sm.DisplayName = obj["DisplayName"] != null ? obj["DisplayName"].ToString() : sm.ServiceName;
                            sm.State = obj["State"] != null ? obj["State"].ToString() : "";
                            sm.ProcessId = obj["ProcessId"] != null ? Convert.ToInt32(obj["ProcessId"]) : 0;
                            serviceMap[exeNorm] = sm;
                            if (sm.ProcessId > 0)
                            {
                                pidToExeMap[sm.ProcessId] = exeNorm;
                                appServerPids.Add(sm.ProcessId);
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                foreach (Process p in Process.GetProcesses())
                {
                    try
                    {
                        string procName = p.ProcessName ?? "";
                        pidToNameMap[p.Id] = procName;
                        if (procName.IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            appServerPids.Add(p.Id);
                            string fullPath = NativeWin32.GetProcessImagePathSafe(p.Id);
                            if (string.IsNullOrEmpty(fullPath))
                            {
                                try { fullPath = p.MainModule.FileName; } catch { }
                            }

                            if (!string.IsNullOrEmpty(fullPath))
                            {
                                string exeNorm = NormalizePath(fullPath);
                                if (!string.IsNullOrEmpty(exeNorm))
                                {
                                    pidToExeMap[p.Id] = exeNorm;
                                    if (!processMap.ContainsKey(exeNorm))
                                        processMap[exeNorm] = p.Id;
                                }
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher procSearcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, ExecutablePath FROM Win32_Process WHERE Name LIKE 'appserver%.exe'"))
                {
                    foreach (ManagementObject obj in procSearcher.Get())
                    {
                        object pathObj = obj["ExecutablePath"];
                        object pidObj = obj["ProcessId"];
                        if (pidObj != null)
                        {
                            int pid = Convert.ToInt32(pidObj);
                            if (pid > 0) appServerPids.Add(pid);
                            if (pathObj != null && pid > 0)
                            {
                                string exeNorm = NormalizePath(pathObj.ToString());
                                if (!string.IsNullOrEmpty(exeNorm))
                                {
                                    pidToExeMap[pid] = exeNorm;
                                    if (!processMap.ContainsKey(exeNorm))
                                        processMap[exeNorm] = pid;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            // PASSO 1: Casamento exato (servico rodando ou caminho exato do appserver.exe)
            // Garante que cada PID ja identificado por caminho exato seja reservado e nunca misturado com outra pasta.
            HashSet<int> claimedPids = new HashSet<int>();
            List<AmbienteInfo> unmatchedForPortCheck = new List<AmbienteInfo>();
            Dictionary<AmbienteInfo, ServiceMatchInfo> ambServiceLookup = new Dictionary<AmbienteInfo, ServiceMatchInfo>();

            foreach (AmbienteInfo amb in lista)
            {
                string key = NormalizePath(amb.ExePath);

                ServiceMatchInfo svc;
                if (serviceMap.TryGetValue(key, out svc))
                {
                    amb.IsServiceRegistered = true;
                    amb.ServiceName = svc.ServiceName;
                    amb.ServiceDisplayName = svc.DisplayName;
                }
                else
                {
                    amb.IsServiceRegistered = false;
                    amb.ServiceName = null;
                    amb.ServiceDisplayName = null;
                }
                ambServiceLookup[amb] = svc;

                if (!forceUpdateTransitioning && (amb.State == EnvRunState.Initializing || amb.State == EnvRunState.Stopping))
                {
                    if (amb.Pid > 0) claimedPids.Add(amb.Pid);
                    continue;
                }

                if (svc != null && string.Equals(svc.State, "Running", StringComparison.OrdinalIgnoreCase))
                {
                    amb.State = EnvRunState.Active;
                    amb.RunningAsService = true;
                    int pId;
                    amb.Pid = svc.ProcessId > 0 ? svc.ProcessId : (processMap.TryGetValue(key, out pId) ? pId : 0);
                    if (amb.Pid > 0) claimedPids.Add(amb.Pid);
                    amb.ProcessUser = (fetchUser && amb.Pid > 0) ? NativeWin32.GetProcessOwnerUser(amb.Pid) : null;
                }
                else
                {
                    int pid;
                    if (processMap.TryGetValue(key, out pid) && pid > 0)
                    {
                        amb.State = EnvRunState.Active;
                        amb.RunningAsService = (svc != null && svc.ProcessId == pid);
                        amb.Pid = pid;
                        claimedPids.Add(pid);
                        amb.ProcessUser = (fetchUser && pid > 0) ? NativeWin32.GetProcessOwnerUser(pid) : null;
                    }
                    else
                    {
                        unmatchedForPortCheck.Add(amb);
                    }
                }
            }

            // Tambem marca como reservados quaisquer PIDs que ja pertencem a outros ambientes conhecidos fora do subconjunto 'lista'
            if (_ambientes != null)
            {
                foreach (AmbienteInfo known in _ambientes)
                {
                    if (known == null || lista.Contains(known)) continue;
                    string kExe = NormalizePath(known.ExePath);
                    int kPid;
                    if (!string.IsNullOrEmpty(kExe) && processMap.TryGetValue(kExe, out kPid) && kPid > 0)
                        claimedPids.Add(kPid);
                    ServiceMatchInfo kSvc;
                    if (!string.IsNullOrEmpty(kExe) && serviceMap.TryGetValue(kExe, out kSvc) && kSvc != null && kSvc.ProcessId > 0)
                        claimedPids.Add(kSvc.ProcessId);
                }
            }

            // PASSO 2: Fallback inteligente por portas SOMENTE para PIDs de appserver ainda nao reclamados
            // e cujo caminho real nao pertence a outra pasta (evita falsos positivos quando varios ambientes dividem a mesma porta TCP).
            if (unmatchedForPortCheck.Count > 0)
            {
                Dictionary<int, int> listeningMap = NativeWin32.GetListeningTcpPortsMap();
                Dictionary<int, HashSet<int>> pidToPortsMap = new Dictionary<int, HashSet<int>>();
                foreach (KeyValuePair<int, int> kv in listeningMap)
                {
                    if (kv.Value <= 0) continue;
                    HashSet<int> pSet;
                    if (!pidToPortsMap.TryGetValue(kv.Value, out pSet))
                    {
                        pSet = new HashSet<int>();
                        pidToPortsMap[kv.Value] = pSet;
                    }
                    pSet.Add(kv.Key);
                }

                // Coleta PIDs candidatos elegiveis (apenas appserver, nao reclamados, e sem caminho conflitante)
                HashSet<int> candidatePids = new HashSet<int>();
                foreach (AmbienteInfo amb in unmatchedForPortCheck)
                {
                    foreach (int port in ObterPortasConfiguradasAmbiente(amb))
                    {
                        int pPid;
                        if (!listeningMap.TryGetValue(port, out pPid) || pPid <= 0) continue;
                        if (claimedPids.Contains(pPid)) continue;

                        // Garante que o processo escutando a porta eh realmente um AppServer (nao IIS/Node/Java/etc.)
                        bool isAppServer = appServerPids.Contains(pPid);
                        if (!isAppServer)
                        {
                            string pName;
                            if (pidToNameMap.TryGetValue(pPid, out pName))
                                isAppServer = pName.IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0;
                        }
                        if (!isAppServer) continue;

                        // Se conseguimos ler o caminho real do executavel desse PID, ele so pode casar com o ambiente daquela pasta
                        string knownExe;
                        if (!pidToExeMap.TryGetValue(pPid, out knownExe))
                        {
                            string safePath = NativeWin32.GetProcessImagePathSafe(pPid);
                            if (!string.IsNullOrEmpty(safePath))
                            {
                                knownExe = NormalizePath(safePath);
                                pidToExeMap[pPid] = knownExe;
                            }
                        }

                        if (!string.IsNullOrEmpty(knownExe))
                        {
                            // Se o caminho real ja existe mas nao bate com nenhum ambiente nao-casado, descarta (evita falso positivo)
                            bool matchesAnyUnmatched = unmatchedForPortCheck.Any(u =>
                                string.Equals(NormalizePath(u.ExePath), knownExe, StringComparison.OrdinalIgnoreCase));
                            if (!matchesAnyUnmatched) continue;
                        }

                        candidatePids.Add(pPid);
                    }
                }

                // Atribui cada PID candidato a NO MAXIMO UM ambiente (o de maior pontuacao multi-porta)
                Dictionary<AmbienteInfo, int> assignedPortPid = new Dictionary<AmbienteInfo, int>();
                foreach (int candPid in candidatePids)
                {
                    if (claimedPids.Contains(candPid)) continue;
                    HashSet<int> pidPorts;
                    if (!pidToPortsMap.TryGetValue(candPid, out pidPorts) || pidPorts.Count == 0) continue;

                    string knownExe = null;
                    pidToExeMap.TryGetValue(candPid, out knownExe);

                    AmbienteInfo bestAmb = null;
                    int bestScore = int.MinValue;
                    bool tied = false;

                    foreach (AmbienteInfo amb in unmatchedForPortCheck)
                    {
                        if (assignedPortPid.ContainsKey(amb)) continue;

                        string ambExe = NormalizePath(amb.ExePath);
                        if (!string.IsNullOrEmpty(knownExe) && !string.Equals(ambExe, knownExe, StringComparison.OrdinalIgnoreCase))
                            continue;

                        List<int> ambPorts = ObterPortasConfiguradasAmbiente(amb);
                        int matchedCount = 0;
                        int missingCount = 0;
                        foreach (int ap in ambPorts)
                        {
                            if (pidPorts.Contains(ap)) matchedCount++;
                            else missingCount++;
                        }

                        if (matchedCount == 0) continue;

                        // Pontuacao: prioriza quem bate mais portas (ex: TCP + WebApp + REST) e penaliza portas configuradas que o PID nao abriu
                        int score = (matchedCount * 100) - (missingCount * 25);
                        if (!string.IsNullOrEmpty(knownExe) && string.Equals(ambExe, knownExe, StringComparison.OrdinalIgnoreCase))
                            score += 10000;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestAmb = amb;
                            tied = false;
                        }
                        else if (score == bestScore)
                        {
                            tied = true;
                        }
                    }

                    // So atribui se houve vencedor claro (ou caminho exato)
                    if (bestAmb != null && (!tied || !string.IsNullOrEmpty(knownExe)))
                    {
                        assignedPortPid[bestAmb] = candPid;
                        claimedPids.Add(candPid);
                    }
                }

                foreach (AmbienteInfo amb in unmatchedForPortCheck)
                {
                    ServiceMatchInfo svc = null;
                    ambServiceLookup.TryGetValue(amb, out svc);

                    int portPid;
                    if (assignedPortPid.TryGetValue(amb, out portPid) && portPid > 0)
                    {
                        amb.State = EnvRunState.Active;
                        amb.RunningAsService = (svc != null && svc.ProcessId == portPid);
                        amb.Pid = portPid;
                        amb.ProcessUser = (fetchUser && portPid > 0) ? NativeWin32.GetProcessOwnerUser(portPid) : null;
                    }
                    else
                    {
                        amb.State = EnvRunState.Stopped;
                        amb.RunningAsService = amb.IsServiceRegistered;
                        amb.Pid = 0;
                        amb.ProcessUser = null;
                    }
                }
            }

            // PASSO 3: Atualiza CPU e RAM somente dos ambientes realmente ativos
            foreach (AmbienteInfo amb in lista)
            {
                if (!forceUpdateTransitioning && (amb.State == EnvRunState.Initializing || amb.State == EnvRunState.Stopping))
                    continue;

                if (amb.State == EnvRunState.Active && amb.Pid > 0)
                {
                    TimeSpan lastCpu = amb.LastCpuTime;
                    DateTime lastSample = amb.LastCpuSampleTime;
                    double cpu;
                    long ram;
                    NativeWin32.GetProcessCpuAndRam(amb.Pid, ref lastCpu, ref lastSample, out cpu, out ram);
                    amb.CpuPercent = cpu;
                    amb.RamMb = ram;
                    amb.LastCpuTime = lastCpu;
                    amb.LastCpuSampleTime = lastSample;
                }
                else
                {
                    amb.CpuPercent = 0;
                    amb.RamMb = 0;
                }
            }
        }

        private void AtualizarRpoCustomTodosAsync()
        {
            List<AmbienteInfo> snapshot = _ambientes != null ? _ambientes.ToList() : new List<AmbienteInfo>();
            if (snapshot.Count == 0) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Tuple<AmbienteInfo, bool, string>> updates = new List<Tuple<AmbienteInfo, bool, string>>();
                foreach (AmbienteInfo amb in snapshot)
                {
                    if (amb == null) continue;
                    bool active = VerificarRpoCustomAtivo(amb);
                    string sizeText = ObterTamanhoCustomRpoFormatado(amb);
                    if (active != amb.IsRpoCustomActive || !string.Equals(sizeText, amb.RpoCustomSizeText, StringComparison.Ordinal))
                    {
                        updates.Add(Tuple.Create(amb, active, sizeText));
                    }
                }

                if (updates.Count == 0) return;

                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                {
                    foreach (Tuple<AmbienteInfo, bool, string> u in updates)
                    {
                        u.Item1.IsRpoCustomActive = u.Item2;
                        u.Item1.RpoCustomSizeText = u.Item3;
                        if (u.Item1.BtnRpoCustom != null)
                        {
                            UiTheme.ApplyRpoButtonStyle(u.Item1.BtnRpoCustom, u.Item2);
                            u.Item1.BtnRpoCustom.Content = UiTheme.CreateCubeIcon(
                                u.Item2 ? System.Windows.Media.Brushes.White : UiTheme.BrushFromHex("#94A3B8"), 13);
                            u.Item1.BtnRpoCustom.ToolTip = string.Format("RPOCustom ({0}) - {1}",
                                u.Item3,
                                u.Item2 ? "Ativo (Clique para desativar)" : "Inativo (Clique para reativar)");
                        }
                    }
                }));
            });
        }

        private void DispararAtualizacaoProcessosAsync()
        {
            if (_isPollingProcesses) return;
            _isPollingProcesses = true;

            List<AmbienteInfo> snapshot = _ambientes.ToList();
            bool fetchUser = _showProcessUser;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    SincronizarEstadoProcessosEServicos(snapshot, fetchUser);
                    foreach (AmbienteInfo amb in snapshot)
                    {
                        if (amb == null) continue;
                        amb.IsRpoCustomActive = VerificarRpoCustomAtivo(amb);
                        amb.RpoCustomSizeText = ObterTamanhoCustomRpoFormatado(amb);
                    }
                    VerificarThreadErrorsEmExecucao(snapshot);
                    TestarStatusDbAccess();
                    try { VerificarPicosRecursosEParadasParaHistorico(ObterServicosAtivos()); } catch { }
                }
                finally
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            AtualizarResumoEVisualCards();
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
                            if (_currentTab == HubActiveTab.HomeOverview)
                            {
                                AtualizarListaOverview();
                            }
                        }
                        finally
                        {
                            _isPollingProcesses = false;
                        }
                    }));
                }
            });
        }

        private void RegistrarAlertaQuedaAmbiente(AmbienteInfo amb)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                AlertaConflito al = new AlertaConflito();
                al.Titulo = "Queda de Serviço: " + amb.NomeIni;
                al.Descricao = string.Format("O ambiente '{0}' parou inesperadamente ou caiu.", amb.NomeIni);
                al.Envolvidos.Add(amb);

                bool alreadyHas = _alertasAtivos.Any(a => a.Titulo == al.Titulo);
                if (!alreadyHas)
                {
                    _alertasAtivos.Add(al);
                    if (_alertBadge != null && _alertCountText != null)
                    {
                        _alertCountText.Text = _alertasAtivos.Count.ToString();
                SincronizarAlertBadgesEmCache();
                        _alertBadge.Background = UiTheme.AccentRed;
                    }
                    if (_trayIcon != null)
                    {
                        try
                        {
                        _trayIcon.ToString(); // Balloon tip desativado
                        }
                        catch { }
                    }
                }
            }));
        }

        // =====================================================================
        // MOTOR DINAMICO DE ALERTAS (TITULO CURTO: "Duplicidade em <chave>")
        // =====================================================================
        private void RecalcularAlertas()
        {
            _alertasAtivos.Clear();

            List<AmbienteInfo> ativos = _ambientes
                .Where(a => !_hiddenDirs.Contains(a.AppDir))
                .ToList();

            foreach (ConflictRule rule in _conflictRules)
            {
                if (string.IsNullOrWhiteSpace(rule.SectionPattern))
                    continue;

                bool isEnvPlaceholder = string.Equals(rule.SectionPattern, "<ambiente>", StringComparison.OrdinalIgnoreCase);

                if (rule.IsSelfSection)
                {
                    if (isEnvPlaceholder)
                    {
                        foreach (var grp in ativos.Where(a => !string.IsNullOrEmpty(a.NomeIni))
                                                  .GroupBy(a => a.NomeIni, StringComparer.OrdinalIgnoreCase)
                                                  .Where(g => g.Count() > 1))
                        {
                            if (_ignoreSameSubfolderConflicts)
                            {
                                var envGroups = grp.GroupBy(a => ObterCaminhoSubpastaBase(a), StringComparer.OrdinalIgnoreCase).ToList();
                                if (envGroups.Count <= 1) continue;

                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em [{0}]", grp.Key);
                                al.Descricao = string.Format("{0} com pastas diferentes possuem a mesma primeira seção [{1}].",
                                    UiTheme.Pluralize(envGroups.Count, "ambiente", "ambientes"), grp.Key);
                                al.Envolvidos = envGroups.Select(g => g.First()).ToList();
                                _alertasAtivos.Add(al);
                            }
                            else
                            {
                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em [{0}]", grp.Key);
                                al.Descricao = string.Format("{0} possuem a mesma primeira seção [{1}].",
                                    UiTheme.Pluralize(grp.Count(), "base", "bases"), grp.Key);
                                al.Envolvidos = grp.ToList();
                                _alertasAtivos.Add(al);
                            }
                        }
                    }
                    else
                    {
                        List<AmbienteInfo> comSecao = ativos
                            .Where(a => a.IniSectionsMap.ContainsKey(rule.SectionPattern))
                            .ToList();
                        if (comSecao.Count > 1)
                        {
                            if (_ignoreSameSubfolderConflicts)
                            {
                                var envGroups = comSecao.GroupBy(a => ObterCaminhoSubpastaBase(a), StringComparer.OrdinalIgnoreCase).ToList();
                                if (envGroups.Count <= 1) continue;

                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em [{0}]", rule.SectionPattern);
                                al.Descricao = string.Format("{0} com pastas diferentes possuem a seção [{1}].",
                                    UiTheme.Pluralize(envGroups.Count, "ambiente", "ambientes"), rule.SectionPattern);
                                al.Envolvidos = envGroups.Select(g => g.First()).ToList();
                                _alertasAtivos.Add(al);
                            }
                            else
                            {
                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em [{0}]", rule.SectionPattern);
                                al.Descricao = string.Format("{0} possuem a seção [{1}].",
                                    UiTheme.Pluralize(comSecao.Count, "base", "bases"), rule.SectionPattern);
                                al.Envolvidos = comSecao;
                                _alertasAtivos.Add(al);
                            }
                        }
                    }
                }
                else
                {
                    Dictionary<string, List<AmbienteInfo>> valueGroups = new Dictionary<string, List<AmbienteInfo>>(StringComparer.OrdinalIgnoreCase);

                    foreach (AmbienteInfo amb in ativos)
                    {
                        string targetSection = isEnvPlaceholder ? amb.NomeIni : rule.SectionPattern;
                        if (string.IsNullOrEmpty(targetSection))
                            continue;

                        string foundVal = null;
                        Dictionary<string, string> secDict;
                        if (amb.IniSectionsMap.TryGetValue(targetSection, out secDict))
                        {
                            secDict.TryGetValue(rule.KeyName, out foundVal);
                        }
                        if (string.IsNullOrWhiteSpace(foundVal) && isEnvPlaceholder &&
                            string.Equals(rule.KeyName, "DBAlias", StringComparison.OrdinalIgnoreCase))
                        {
                            foundVal = amb.DBAlias;
                        }
                        if (string.IsNullOrWhiteSpace(foundVal) &&
                            string.Equals(rule.SectionPattern, "TCP", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(rule.KeyName, "Port", StringComparison.OrdinalIgnoreCase))
                        {
                            foundVal = amb.TcpPort;
                        }
                        if (!string.IsNullOrWhiteSpace(foundVal))
                        {
                            if (!valueGroups.ContainsKey(foundVal))
                                valueGroups[foundVal] = new List<AmbienteInfo>();
                            if (!valueGroups[foundVal].Contains(amb))
                                valueGroups[foundVal].Add(amb);
                        }
                    }

                    foreach (KeyValuePair<string, List<AmbienteInfo>> kv in valueGroups)
                    {
                        if (kv.Value.Count > 1)
                        {
                            if (_ignoreSameSubfolderConflicts)
                            {
                                var envGroups = kv.Value.GroupBy(a => ObterCaminhoSubpastaBase(a), StringComparer.OrdinalIgnoreCase).ToList();
                                if (envGroups.Count <= 1) continue;

                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em {0}", rule.KeyName);
                                al.Descricao = string.Format("{0} com pastas diferentes possuem o mesmo valor \"{1}\" na tag [{2}] > {3}.",
                                    UiTheme.Pluralize(envGroups.Count, "ambiente", "ambientes"),
                                    kv.Key,
                                    rule.SectionPattern,
                                    rule.KeyName);
                                al.Envolvidos = envGroups.Select(g => g.First()).ToList();
                                PreencherMetadadosRealocacaoPorta(al, rule.SectionPattern, rule.KeyName, kv.Key);
                                _alertasAtivos.Add(al);
                            }
                            else
                            {
                                AlertaConflito al = new AlertaConflito();
                                al.Titulo = string.Format("Duplicidade em {0}", rule.KeyName);
                                al.Descricao = string.Format("{0} possuem o mesmo valor \"{1}\" na tag [{2}] > {3}.",
                                    UiTheme.Pluralize(kv.Value.Count, "base", "bases"),
                                    kv.Key,
                                    rule.SectionPattern,
                                    rule.KeyName);
                                al.Envolvidos = kv.Value;
                                PreencherMetadadosRealocacaoPorta(al, rule.SectionPattern, rule.KeyName, kv.Key);
                                _alertasAtivos.Add(al);
                            }
                        }
                    }
                }
            }

            AdicionarAlertasValidacaoCruzadaECaminhos(ativos);
            AdicionarAlertasLocksSqlAtivos();

            if (_alertBadge != null && _alertCountText != null)
            {
                _alertCountText.Text = _alertasAtivos.Count.ToString();
                SincronizarAlertBadgesEmCache();
                _alertBadge.Background = _alertasAtivos.Count > 0
                    ? UiTheme.AccentRed
                    : UiTheme.BrushFromHex("#475569");
            }
        }

        private static void PreencherMetadadosRealocacaoPorta(AlertaConflito al, string section, string key, string portVal)
        {
            if (al == null) return;
            al.Categoria = "Conflito";
            if (!string.Equals(key, "Port", StringComparison.OrdinalIgnoreCase)) return;

            string secUp = (section ?? "").Trim().ToUpperInvariant();
            if (secUp == "TCP" || secUp == "WEBAPP" || secUp == "HTTPREST" || secUp == "REST" || secUp == "WEBSERVICES" || secUp == "HTTP")
            {
                int parsed;
                if (int.TryParse((portVal ?? "").Trim(), out parsed) && parsed > 0)
                {
                    al.PortSection = section.Trim();
                    al.PortKey = key.Trim();
                    al.ConflictingPortValue = portVal.Trim();
                    al.CanAutoReallocatePort = true;
                }
            }
        }

        private void AdicionarAlertasValidacaoCruzadaECaminhos(List<AmbienteInfo> ativos)
        {
            if (ativos == null || ativos.Count == 0) return;

            // 1. Validacao cruzada AppServer <-> DBAccess
            bool hasDbConfig = _dbAccessConfig != null &&
                               !string.IsNullOrEmpty(_dbAccessConfig.IniPath) &&
                               File.Exists(_dbAccessConfig.IniPath) &&
                               _dbAccessConfig.Environments != null;

            if (hasDbConfig)
            {
                foreach (AmbienteInfo amb in ativos)
                {
                    if (!string.IsNullOrWhiteSpace(amb.DBAlias))
                    {
                        DbAccessEnvironment match = _dbAccessConfig.Environments.FirstOrDefault(e =>
                            string.Equals(e.Alias, amb.DBAlias.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(e.Name, amb.DBAlias.Trim(), StringComparison.OrdinalIgnoreCase));

                        if (match == null)
                        {
                            AlertaConflito al = new AlertaConflito();
                            al.Categoria = "DBAccess";
                            al.Titulo = string.Format("DBAlias \"{0}\" ausente no DBAccess", amb.DBAlias.Trim());
                            al.Descricao = string.Format("O ambiente '{0}' aponta para DBAlias \"{1}\", mas essa seção não existe no dbaccess.ini.",
                                amb.NomeIni, amb.DBAlias.Trim());
                            al.Envolvidos.Add(amb);
                            _alertasAtivos.Add(al);
                        }
                        else if (match.IsDisabled)
                        {
                            AlertaConflito al = new AlertaConflito();
                            al.Categoria = "DBAccess";
                            al.Titulo = string.Format("DBAlias \"{0}\" comentado no DBAccess", amb.DBAlias.Trim());
                            al.Descricao = string.Format("O ambiente '{0}' usa DBAlias \"{1}\", que está comentado/desativado no dbaccess.ini.",
                                amb.NomeIni, amb.DBAlias.Trim());
                            al.Envolvidos.Add(amb);
                            _alertasAtivos.Add(al);
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(amb.DBPort) && _dbAccessConfig.MonitorPort > 0)
                    {
                        int dbPortNum;
                        if (int.TryParse(amb.DBPort.Trim(), out dbPortNum) && dbPortNum > 0 && dbPortNum != _dbAccessConfig.MonitorPort)
                        {
                            AlertaConflito al = new AlertaConflito();
                            al.Categoria = "DBAccess";
                            al.Titulo = string.Format("DBPort divergente ({0} ≠ {1})", dbPortNum, _dbAccessConfig.MonitorPort);
                            al.Descricao = string.Format("O ambiente '{0}' configura DBPort={1}, mas o DBAccess local escuta na porta {2}.",
                                amb.NomeIni, dbPortNum, _dbAccessConfig.MonitorPort);
                            al.Envolvidos.Add(amb);
                            _alertasAtivos.Add(al);
                        }
                    }
                }
            }

            // 2. Validacao de caminhos (RootPath, StartPath, SourcePath, RPOCustom)
            foreach (AmbienteInfo amb in ativos)
            {
                string rootPathVal = ObterValorChaveIni(amb, amb.NomeIni, "RootPath");
                string resolvedRoot = !string.IsNullOrWhiteSpace(rootPathVal) ? rootPathVal.Trim().Trim('"') : null;

                if (!string.IsNullOrWhiteSpace(resolvedRoot) && !Directory.Exists(resolvedRoot))
                {
                    AlertaConflito al = new AlertaConflito();
                    al.Categoria = "Caminho";
                    al.Titulo = string.Format("RootPath inexistente em {0}", amb.NomeIni);
                    al.Descricao = string.Format("A pasta RootPath configurada não existe: {0}", resolvedRoot);
                    al.Envolvidos.Add(amb);
                    _alertasAtivos.Add(al);
                }

                string sourcePathVal = ObterValorChaveIni(amb, amb.NomeIni, "SourcePath");
                if (!string.IsNullOrWhiteSpace(sourcePathVal))
                {
                    string sp = ResolverCaminhoProtheusParaValidacao(sourcePathVal, resolvedRoot, amb.AppDir);
                    if (!string.IsNullOrEmpty(sp) && !Directory.Exists(sp))
                    {
                        AlertaConflito al = new AlertaConflito();
                        al.Categoria = "Caminho";
                        al.Titulo = string.Format("SourcePath inexistente em {0}", amb.NomeIni);
                        al.Descricao = string.Format("A pasta SourcePath configurada não existe: {0}", sp);
                        al.Envolvidos.Add(amb);
                        _alertasAtivos.Add(al);
                    }
                }

                string startPathVal = ObterValorChaveIni(amb, amb.NomeIni, "StartPath");
                if (!string.IsNullOrWhiteSpace(startPathVal) && !string.IsNullOrWhiteSpace(resolvedRoot) && Directory.Exists(resolvedRoot))
                {
                    string stp = ResolverCaminhoProtheusParaValidacao(startPathVal, resolvedRoot, amb.AppDir);
                    if (!string.IsNullOrEmpty(stp) && !Directory.Exists(stp))
                    {
                        AlertaConflito al = new AlertaConflito();
                        al.Categoria = "Caminho";
                        al.Titulo = string.Format("StartPath inexistente em {0}", amb.NomeIni);
                        al.Descricao = string.Format("A pasta StartPath configurada não existe: {0}", stp);
                        al.Envolvidos.Add(amb);
                        _alertasAtivos.Add(al);
                    }
                }

                string rpoCustomVal = ObterValorChaveIni(amb, amb.NomeIni, "RPOCustom");
                if (!string.IsNullOrWhiteSpace(rpoCustomVal))
                {
                    string rc = ResolverCaminhoProtheusParaValidacao(rpoCustomVal, resolvedRoot, amb.AppDir);
                    if (!string.IsNullOrEmpty(rc) && !File.Exists(rc))
                    {
                        AlertaConflito al = new AlertaConflito();
                        al.Categoria = "Caminho";
                        al.Titulo = string.Format("RPOCustom inexistente em {0}", amb.NomeIni);
                        al.Descricao = string.Format("O arquivo RPOCustom configurado não foi encontrado: {0}", rc);
                        al.Envolvidos.Add(amb);
                        _alertasAtivos.Add(al);
                    }
                }
            }

            // 3. Validacao de portas ocupadas por processos externos do Windows
            try
            {
                Dictionary<int, int> listeningMap = NativeWin32.GetListeningTcpPortsMap();
                if (listeningMap != null && listeningMap.Count > 0)
                {
                    HashSet<int> knownHubPids = new HashSet<int>();
                    foreach (AmbienteInfo a in _ambientes)
                    {
                        if (a.State == EnvRunState.Active && a.Pid > 0) knownHubPids.Add(a.Pid);
                    }

                    foreach (AmbienteInfo amb in ativos)
                    {
                        if (amb.State == EnvRunState.Active) continue;

                        string[][] portChecks = new string[][]
                        {
                            new string[] { "TCP", amb.TcpPort },
                            new string[] { "WEBAPP", amb.WebAppPort },
                            new string[] { "HTTPREST", amb.RestPort },
                            new string[] { "WEBSERVICES", amb.WebServicesPort }
                        };

                        foreach (string[] pc in portChecks)
                        {
                            int portNum;
                            if (string.IsNullOrWhiteSpace(pc[1]) || !int.TryParse(pc[1].Trim(), out portNum) || portNum <= 0)
                                continue;

                            int ownerPid;
                            if (listeningMap.TryGetValue(portNum, out ownerPid) && ownerPid > 0 && !knownHubPids.Contains(ownerPid))
                            {
                                string procName = NativeWin32.GetProcessNameSafe(ownerPid);
                                AlertaConflito al = new AlertaConflito();
                                al.Categoria = "PortaExterna";
                                al.Titulo = string.Format("Porta {0} ({1}) ocupada por {2}", portNum, pc[0], procName);
                                al.Descricao = string.Format("O ambiente '{0}' (parado) usa a porta {1} em [{2}], mas ela está em uso pelo processo externo '{3}' (PID {4}).",
                                    amb.NomeIni, portNum, pc[0], procName, ownerPid);
                                al.Envolvidos.Add(amb);
                                al.PortSection = pc[0];
                                al.PortKey = "Port";
                                al.ConflictingPortValue = portNum.ToString();
                                al.CanAutoReallocatePort = true;
                                _alertasAtivos.Add(al);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static string ResolverCaminhoProtheusParaValidacao(string rawVal, string rootPath, string appDir)
        {
            if (string.IsNullOrWhiteSpace(rawVal)) return null;
            string clean = rawVal.Trim().Trim('"');
            if (string.IsNullOrEmpty(clean)) return null;

            if ((clean.Length >= 2 && clean[1] == ':') || clean.StartsWith("\\\\"))
                return clean;

            string trimmed = clean.TrimStart('\\', '/').Replace('/', '\\');
            if (!string.IsNullOrWhiteSpace(rootPath))
                return Path.Combine(rootPath, trimmed);
            if (!string.IsNullOrWhiteSpace(appDir))
                return Path.Combine(appDir, trimmed);
            return clean;
        }

        private void VerificarThreadErrorsEmExecucao(List<AmbienteInfo> ambientes)
        {
            if (ambientes == null) return;
            foreach (AmbienteInfo amb in ambientes)
            {
                if (amb.State != EnvRunState.Active)
                {
                    amb.LastLogOffset = 0;
                    amb.LastLogFilePath = null;
                    continue;
                }

                try
                {
                    string logPath = ObterCaminhoConsoleLogAmbiente(amb);
                    if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath))
                        continue;

                    FileInfo fi = new FileInfo(logPath);
                    long len = fi.Length;

                    if (!string.Equals(amb.LastLogFilePath, logPath, StringComparison.OrdinalIgnoreCase) || amb.LastLogOffset <= 0 || len < amb.LastLogOffset)
                    {
                        amb.LastLogFilePath = logPath;
                        amb.LastLogOffset = len;
                        continue;
                    }

                    if (len == amb.LastLogOffset)
                        continue;

                    long bytesToRead = Math.Min(len - amb.LastLogOffset, 512 * 1024);
                    long startPos = len - bytesToRead;
                    string chunk = "";
                    using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        fs.Seek(startPos, SeekOrigin.Begin);
                        byte[] buf = new byte[bytesToRead];
                        int read = fs.Read(buf, 0, buf.Length);
                        chunk = Encoding.Default.GetString(buf, 0, read);
                    }
                    amb.LastLogOffset = len;

                    int newErrors = 0;
                    string firstMatchedTag = null;
                    string firstMatchedLine = null;
                    List<string> tagsToWatch = (_configuredLogTags != null && _configuredLogTags.Count > 0)
                        ? _configuredLogTags.ToList()
                        : ObterLogTagsPadrao();

                    string[] lines = chunk.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string line in lines)
                    {
                        foreach (string tag in tagsToWatch)
                        {
                            if (!string.IsNullOrWhiteSpace(tag) && line.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                newErrors++;
                                if (firstMatchedTag == null)
                                {
                                    firstMatchedTag = tag;
                                    firstMatchedLine = line.Trim();
                                }
                                break;
                            }
                        }
                    }

                    if (newErrors > 0)
                    {
                        amb.ThreadErrorCount += newErrors;
                        string tagTitle = firstMatchedTag ?? "ERROR";
                        string snippet = !string.IsNullOrEmpty(firstMatchedLine)
                            ? (firstMatchedLine.Length > 140 ? firstMatchedLine.Substring(0, 140) + "..." : firstMatchedLine)
                            : "";
                        RegistrarEventoHistoricoMonitoramento("Log", amb.NomeIni,
                            string.Format("Tag '{0}' detectada ({1} ocorrência(s)): {2}", tagTitle, newErrors, snippet));
                        NotificarWindows(
                            tagTitle + " Detectado",
                            string.Format("O ambiente '{0}' registrou {1} ocorrência(s) da tag '{2}' no log.", amb.NomeIni, newErrors, tagTitle),
                            System.Windows.Forms.ToolTipIcon.Error);
                    }
                }
                catch { }
            }
        }

        private string ObterCaminhoConsoleLogAmbiente(AmbienteInfo amb)
        {
            if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return null;
            string consoleFile = ObterValorChaveIni(amb, "GENERAL", "ConsoleFile");
            if (!string.IsNullOrWhiteSpace(consoleFile))
            {
                string clean = consoleFile.Trim().Trim('"');
                if (File.Exists(clean)) return clean;
                string rel = Path.Combine(amb.AppDir, clean.TrimStart('\\', '/'));
                if (File.Exists(rel)) return rel;
            }
            string def1 = Path.Combine(amb.AppDir, "console.log");
            if (File.Exists(def1)) return def1;
            string def2 = Path.Combine(amb.AppDir, "appserver.log");
            if (File.Exists(def2)) return def2;
            return null;
        }

        private void AbrirCentralAlertas()
        {
            AlertCenterWindow win = new AlertCenterWindow(_alertasAtivos);
            win.Owner = this;
            win.OnOpenIniRequested = delegate(AmbienteInfo amb)
            {
                ShowIniEditorView(amb);
            };
            win.OnReallocatePortRequested = delegate(AmbienteInfo amb, AlertaConflito alerta)
            {
                return RealocarPortaLivreParaAmbiente(amb, alerta);
            };
            win.ShowDialog();
        }
    }
}
