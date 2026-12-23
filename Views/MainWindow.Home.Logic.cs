using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private string ResolverFormulaLink(AmbienteInfo amb, string formula)
                {
                    if (amb == null || string.IsNullOrWhiteSpace(formula))
                        return null;
        
                    bool missingKey = false;
                    string result = Regex.Replace(formula.Trim(), @"(\{([^}]+)\}|<([^>]+)>)", delegate(Match m)
                    {
                        string inner = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                        inner = (inner ?? "").Trim();
                        if (string.IsNullOrEmpty(inner))
                        {
                            missingKey = true;
                            return "";
                        }
        
                        string secName = null;
                        string keyName = null;
        
                        char[] seps = new char[] { ':', '>', '/', '.' };
                        int sepIdx = inner.IndexOfAny(seps);
                        if (sepIdx > 0)
                        {
                            secName = inner.Substring(0, sepIdx).Trim().Trim('[', ']');
                            keyName = inner.Substring(sepIdx + 1).Trim();
                        }
                        else
                        {
                            keyName = inner.Trim();
                        }
        
                        if (string.Equals(secName, "ambiente", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(secName, "<ambiente>", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(secName, "environment", StringComparison.OrdinalIgnoreCase))
                        {
                            secName = amb.NomeIni;
                        }
        
                        string val = null;
                        if (!string.IsNullOrEmpty(secName) && !string.IsNullOrEmpty(keyName))
                        {
                            Dictionary<string, string> secDict;
                            if (amb.IniSectionsMap.TryGetValue(secName, out secDict))
                            {
                                secDict.TryGetValue(keyName, out val);
                            }
                            if (string.IsNullOrWhiteSpace(val) && string.Equals(keyName, "Port", StringComparison.OrdinalIgnoreCase))
                            {
                                if (string.Equals(secName, "HTTPREST", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(secName, "REST", StringComparison.OrdinalIgnoreCase))
                                {
                                    val = amb.RestPort;
                                }
                                else if (string.Equals(secName, "WEBSERVICES", StringComparison.OrdinalIgnoreCase) ||
                                         string.Equals(secName, "WS", StringComparison.OrdinalIgnoreCase))
                                {
                                    val = amb.WebServicesPort;
                                }
                                else if (string.Equals(secName, "WEBAPP", StringComparison.OrdinalIgnoreCase))
                                {
                                    val = amb.WebAppPort;
                                }
                                else if (string.Equals(secName, "TCP", StringComparison.OrdinalIgnoreCase))
                                {
                                    val = amb.TcpPort;
                                }
                            }
                        }
                        else if (!string.IsNullOrEmpty(keyName))
                        {
                            if (string.Equals(keyName, "WebAppPort", StringComparison.OrdinalIgnoreCase))
                                val = amb.WebAppPort;
                            else if (string.Equals(keyName, "RestPort", StringComparison.OrdinalIgnoreCase))
                                val = amb.RestPort;
                            else if (string.Equals(keyName, "WebServicesPort", StringComparison.OrdinalIgnoreCase))
                                val = amb.WebServicesPort;
                            else if (string.Equals(keyName, "TcpPort", StringComparison.OrdinalIgnoreCase))
                                val = amb.TcpPort;
                            else if (string.Equals(keyName, "SpecialKey", StringComparison.OrdinalIgnoreCase))
                                val = amb.SpecialKey;
                            else if (string.Equals(keyName, "DBAlias", StringComparison.OrdinalIgnoreCase))
                                val = amb.DBAlias;
                            else if (string.Equals(keyName, "DBPort", StringComparison.OrdinalIgnoreCase))
                                val = amb.DBPort;
                            else if (string.Equals(keyName, "ambiente", StringComparison.OrdinalIgnoreCase))
                                val = amb.NomeIni;
                            else
                                val = ObterValorChaveIni(amb, amb.NomeIni, keyName);
                        }
        
                        if (string.IsNullOrWhiteSpace(val))
                        {
                            missingKey = true;
                            return "";
                        }
                        return val.Trim();
                    });
        
                    if (missingKey || string.IsNullOrWhiteSpace(result))
                        return null;
        
                    if (!result.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                        !result.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        result = "http://" + result;
                    }
                    return result;
                }

        private static bool PortaLocalhostAberta(int port, int timeoutMs = 400)
                {
                    if (port <= 0) return false;
                    try
                    {
                        using (System.Net.Sockets.TcpClient tcp = new System.Net.Sockets.TcpClient())
                        {
                            IAsyncResult ar = tcp.BeginConnect("127.0.0.1", port, null, null);
                            if (ar.AsyncWaitHandle.WaitOne(timeoutMs, false))
                            {
                                tcp.EndConnect(ar);
                                return true;
                            }
                        }
                    }
                    catch { }
                    return false;
                }

        private void AbrirUrlNoNavegador(string url, int delaySeconds)
                {
                    if (string.IsNullOrWhiteSpace(url)) return;

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        if (delaySeconds > 0)
                            Thread.Sleep(delaySeconds * 1000);

                        // Se for localhost:<porta> apos inicializacao, aguarda brevemente a porta aceitar conexao
                        if (delaySeconds > 0)
                        {
                            try
                            {
                                Uri uri = new Uri(url);
                                if ((string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "127.0.0.1") && uri.Port > 0)
                                {
                                    int waitedMs = 0;
                                    while (waitedMs < 6000 && !PortaLocalhostAberta(uri.Port, 350))
                                    {
                                        Thread.Sleep(350);
                                        waitedMs += 700;
                                    }
                                }
                            }
                            catch { }
                        }

                        AbrirNavegadorPadraoDoSistema(url);
                    });
                }

        private static void AbrirNavegadorPadraoDoSistema(string targetUrl)
                {
                    if (string.IsNullOrWhiteSpace(targetUrl)) return;

                    // 1. Prioriza explorer.exe: delega ao shell nao-elevado do usuario (Medium IL),
                    // evitando falha de handoff IPC quando TOTVSHub roda como Administrador e o navegador (Brave/Chrome/Edge) ja esta aberto.
                    try
                    {
                        ProcessStartInfo psiExplorer = new ProcessStartInfo();
                        psiExplorer.FileName = "explorer.exe";
                        psiExplorer.Arguments = string.Format("\"{0}\"", targetUrl);
                        psiExplorer.UseShellExecute = true;
                        Process.Start(psiExplorer);
                        return;
                    }
                    catch { }

                    // 2. Fallback via associacao padrao do Shell
                    try
                    {
                        ProcessStartInfo psiShell = new ProcessStartInfo();
                        psiShell.FileName = targetUrl;
                        psiShell.UseShellExecute = true;
                        Process.Start(psiShell);
                        return;
                    }
                    catch { }

                    // 3. Fallback direto pelo registro de UserChoice
                    string browserExe = null;
                    string browserArgs = null;
                    try
                    {
                        using (var userChoiceKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                            @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice"))
                        {
                            if (userChoiceKey != null)
                            {
                                object progIdObj = userChoiceKey.GetValue("ProgId");
                                if (progIdObj != null)
                                {
                                    string progId = progIdObj.ToString();
                                    if (!string.IsNullOrEmpty(progId))
                                    {
                                        using (var cmdKey = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(
                                            string.Format(@"{0}\shell\open\command", progId)))
                                        {
                                            if (cmdKey != null)
                                            {
                                                object rawCmd = cmdKey.GetValue(null);
                                                if (rawCmd != null)
                                                {
                                                    ExtrairExecutavelEArgumentos(rawCmd.ToString(), targetUrl, out browserExe, out browserArgs);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch { }

                    if (!string.IsNullOrEmpty(browserExe) && File.Exists(browserExe))
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = browserExe;
                            psi.Arguments = browserArgs;
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch { }
                    }
                }

        private static void ExtrairExecutavelEArgumentos(string rawCommand, string url, out string exePath, out string args)
                {
                    exePath = null;
                    args = string.Format("\"{0}\"", url);

                    if (string.IsNullOrWhiteSpace(rawCommand)) return;
                    string trimmed = rawCommand.Trim();

                    if (trimmed.StartsWith("\""))
                    {
                        int endQuote = trimmed.IndexOf('"', 1);
                        if (endQuote > 1)
                        {
                            exePath = trimmed.Substring(1, endQuote - 1);
                            string rawArgs = trimmed.Substring(endQuote + 1).Trim();
                            if (!string.IsNullOrEmpty(rawArgs))
                            {
                                if (rawArgs.Contains("%1"))
                                    args = rawArgs.Replace("%1", url);
                                else
                                    args = string.Format("{0} \"{1}\"", rawArgs, url);
                            }
                        }
                    }
                    else
                    {
                        int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                        if (exeIdx > 0)
                        {
                            exePath = trimmed.Substring(0, exeIdx + 4).Trim('"', ' ');
                            string rawArgs = trimmed.Substring(exeIdx + 4).Trim();
                            if (!string.IsNullOrEmpty(rawArgs))
                            {
                                if (rawArgs.Contains("%1"))
                                    args = rawArgs.Replace("%1", url);
                                else
                                    args = string.Format("{0} \"{1}\"", rawArgs, url);
                            }
                        }
                        else
                        {
                            int spaceIdx = trimmed.IndexOf(' ');
                            if (spaceIdx > 0)
                                exePath = trimmed.Substring(0, spaceIdx).Trim('"', ' ');
                            else
                                exePath = trimmed.Trim('"', ' ');
                        }
                    }
                }

        private void AbrirNavegador(AmbienteInfo amb)
                {
                    if (string.IsNullOrEmpty(amb.WebAppPort))
                    {
                        StyledDialog.Info(this, "Porta WebApp Ausente", "Este ambiente não possui porta configurada na seção [WEBAPP].", amb.IniPath);
                        return;
                    }

                    SalvarPreferenciaModoProtheus(amb, "webapp");
                    string url = string.Format("http://localhost:{0}", amb.WebAppPort);
                    if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(url, _browserDelaySeconds);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        int delay = _browserDelaySeconds;
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(url, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(url, 0);
                    }
                }

        private void AbrirTcpNavegador(AmbienteInfo amb)
                {
                    if (string.IsNullOrEmpty(amb.TcpPort))
                    {
                        StyledDialog.Info(this, "Porta TCP Ausente", "Este ambiente não possui porta configurada na seção [TCP].", amb.IniPath);
                        return;
                    }

                    SalvarPreferenciaModoProtheus(amb, "tcp");
                    string url = string.Format("http://localhost:{0}/webapp", amb.TcpPort);
                    if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(url, _browserDelaySeconds);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        int delay = _browserDelaySeconds;
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(url, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(url, 0);
                    }
                }

        private void AbrirRestNavegador(AmbienteInfo amb)
                {
                    if (string.IsNullOrEmpty(amb.RestPort))
                    {
                        StyledDialog.Info(this, "Porta REST Ausente", "Este ambiente não possui porta configurada na seção [HTTPREST].", amb.IniPath);
                        return;
                    }
        
                    string url = string.Format("http://localhost:{0}/rest", amb.RestPort);
                    if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(url, _browserDelaySeconds);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        int delay = _browserDelaySeconds;
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(url, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(url, 0);
                    }
                }

        private void AbrirWebServicesNavegador(AmbienteInfo amb)
                {
                    if (string.IsNullOrEmpty(amb.WebServicesPort))
                    {
                        StyledDialog.Info(this, "Porta WebServices Ausente", "Este ambiente não possui porta configurada para WebServices.", amb.IniPath);
                        return;
                    }
        
                    string url = string.Format("http://localhost:{0}/ws", amb.WebServicesPort);
                    if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(url, _browserDelaySeconds);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        int delay = _browserDelaySeconds;
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(url, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(url, 0);
                    }
                }

        private void AbrirLinkCustomizado(AmbienteInfo amb, CustomLinkButton linkDef)
                {
                    string url = ResolverFormulaLink(amb, linkDef.Formula);
                    if (string.IsNullOrEmpty(url))
                    {
                        StyledDialog.Info(
                            this,
                            "Chave Não Encontrada",
                            string.Format("Não foi possível montar o link \"{0}\" para o ambiente {1}.", linkDef.Label, amb.NomeIni),
                            string.Format("Verifique se as seções/chaves da fórmula ({0}) existem no appserver.ini.", linkDef.Formula));
                        return;
                    }
        
                    if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(url, _browserDelaySeconds);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        int delay = _browserDelaySeconds;
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(url, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(url, 0);
                    }
                }

        private static void ExecutarComandoSilencioso(string fileName, string args, int timeoutMs = 4000)
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = fileName;
                        psi.Arguments = args;
                        psi.CreateNoWindow = true;
                        psi.UseShellExecute = false;
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        using (Process p = Process.Start(psi))
                        {
                            if (p != null)
                                p.WaitForExit(timeoutMs);
                        }
                    }
                    catch { }
                }

        private static bool LnkExigeElevacao(string lnkPath)
                {
                    try
                    {
                        using (FileStream fs = new FileStream(lnkPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            byte[] header = new byte[24];
                            if (fs.Read(header, 0, 24) == 24)
                            {
                                uint headerSize = BitConverter.ToUInt32(header, 0);
                                uint linkFlags = BitConverter.ToUInt32(header, 20);
                                if (headerSize == 0x4C && (linkFlags & 0x2000) != 0)
                                    return true;
                            }
                        }
                    }
                    catch { }
                    return false;
                }

        private static bool ExecutarComandoElevado(string fileName, string args, int timeoutMs = 12000)
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = fileName;
                        psi.Arguments = args;
                        psi.UseShellExecute = true;
                        psi.Verb = "runas";
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        using (Process p = Process.Start(psi))
                        {
                            if (p != null)
                            {
                                p.WaitForExit(timeoutMs);
                                return true;
                            }
                        }
                    }
                    catch { }
                    return false;
                }

        private static void EncerrarPidComForca(int pid)
                {
                    if (pid <= 0) return;

                    NativeWin32.EnableSeDebugPrivilege();

                    if (!NativeWin32.IsProcessAlive(pid))
                        return;

                    try
                    {
                        using (Process p = Process.GetProcessById(pid))
                        {
                            p.Kill();
                            p.WaitForExit(2000);
                        }
                    }
                    catch { }

                    if (NativeWin32.IsProcessAlive(pid))
                    {
                        NativeWin32.TryTerminateProcessNative(pid);
                        Thread.Sleep(250);
                    }

                    if (NativeWin32.IsProcessAlive(pid))
                    {
                        ExecutarComandoSilencioso("taskkill.exe", string.Format("/F /T /PID {0}", pid), 4000);
                    }
                }

        private HashSet<int> ColetarPidsAmbiente(AmbienteInfo amb)
                {
                    HashSet<int> pids = new HashSet<int>();
                    if (amb == null) return pids;

                    if (amb.Pid > 0)
                        pids.Add(amb.Pid);

                    string targetExeNorm = !string.IsNullOrEmpty(amb.ExePath) ? NormalizePath(amb.ExePath) : "";

                    if (!string.IsNullOrEmpty(amb.ServiceName))
                    {
                        try
                        {
                            string safeSvc = amb.ServiceName.Replace("\\", "\\\\").Replace("'", "\\'");
                            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                                string.Format("SELECT ProcessId FROM Win32_Service WHERE Name = '{0}'", safeSvc)))
                            {
                                foreach (ManagementObject o in s.Get())
                                {
                                    if (o["ProcessId"] != null)
                                    {
                                        int svcPid = Convert.ToInt32(o["ProcessId"]);
                                        if (svcPid > 0) pids.Add(svcPid);
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    if (!string.IsNullOrEmpty(targetExeNorm))
                    {
                        try
                        {
                            foreach (Process p in Process.GetProcesses())
                            {
                                try
                                {
                                    if (p.ProcessName.IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        string pPath = NativeWin32.GetProcessImagePathSafe(p.Id);
                                        if (string.IsNullOrEmpty(pPath))
                                        {
                                            try { pPath = p.MainModule.FileName; } catch { }
                                        }
                                        if (!string.IsNullOrEmpty(pPath) &&
                                            string.Equals(NormalizePath(pPath), targetExeNorm, StringComparison.OrdinalIgnoreCase))
                                        {
                                            pids.Add(p.Id);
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
                                    if (pathObj != null && pidObj != null)
                                    {
                                        string exeNorm = NormalizePath(pathObj.ToString());
                                        if (string.Equals(exeNorm, targetExeNorm, StringComparison.OrdinalIgnoreCase))
                                        {
                                            int wmiPid = Convert.ToInt32(pidObj);
                                            if (wmiPid > 0) pids.Add(wmiPid);
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    string[] portsToCheck = new string[] { amb.TcpPort, amb.WebAppPort, amb.RestPort, amb.WebServicesPort };
                    foreach (string portStr in portsToCheck)
                    {
                        int portNum;
                        if (int.TryParse(portStr, out portNum) && portNum > 0)
                        {
                            int portPid = NativeWin32.GetProcessIdByTcpPort(portNum);
                            if (portPid > 0 && !pids.Contains(portPid))
                            {
                                try
                                {
                                    using (Process pp = Process.GetProcessById(portPid))
                                    {
                                        if (pp.ProcessName.IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0)
                                        {
                                            string pPath = NativeWin32.GetProcessImagePathSafe(portPid);
                                            bool ownedByOther = (_ambientes != null && _ambientes.Any(other =>
                                                other != null && other != amb && other.Pid == portPid));
                                            if (!ownedByOther &&
                                                ((!string.IsNullOrEmpty(pPath) && !string.IsNullOrEmpty(targetExeNorm) &&
                                                  string.Equals(NormalizePath(pPath), targetExeNorm, StringComparison.OrdinalIgnoreCase)) ||
                                                 (string.IsNullOrEmpty(pPath) && portPid == amb.Pid)))
                                            {
                                                pids.Add(portPid);
                                            }
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
                    }

                    return pids;
                }

        private static bool ServicoWindowsExiste(string serviceName)
                {
                    if (string.IsNullOrWhiteSpace(serviceName)) return false;
                    try
                    {
                        ServiceController[] svcs = ServiceController.GetServices();
                        for (int i = 0; i < svcs.Length; i++)
                        {
                            bool match = string.Equals(svcs[i].ServiceName, serviceName, StringComparison.OrdinalIgnoreCase);
                            svcs[i].Dispose();
                            if (match) return true;
                        }
                    }
                    catch { }
                    return false;
                }

        private string EncontrarServicoPorExePath(string exePath)
                {
                    if (string.IsNullOrWhiteSpace(exePath)) return null;
                    string targetNorm = NormalizePath(exePath);
                    try
                    {
                        using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                            "SELECT Name, PathName FROM Win32_Service WHERE PathName LIKE '%appserver%'"))
                        {
                            foreach (ManagementObject o in s.Get())
                            {
                                string rawPath = o["PathName"] != null ? o["PathName"].ToString() : "";
                                string svcName = o["Name"] != null ? o["Name"].ToString() : "";
                                string exeNorm = ExtractExeFromServicePathName(rawPath);
                                if (!string.IsNullOrEmpty(svcName) && !string.IsNullOrEmpty(exeNorm) &&
                                    string.Equals(exeNorm, targetNorm, StringComparison.OrdinalIgnoreCase))
                                {
                                    return svcName;
                                }
                            }
                        }
                    }
                    catch { }
                    return null;
                }

        private string GarantirSecaoServiceNoIni(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrWhiteSpace(amb.IniPath) || !File.Exists(amb.IniPath))
                        return amb != null ? amb.ServiceName : null;

                    string existingServiceForExe = EncontrarServicoPorExePath(amb.ExePath);
                    if (!string.IsNullOrEmpty(existingServiceForExe))
                    {
                        amb.IsServiceRegistered = true;
                        amb.ServiceName = existingServiceForExe;
                        return existingServiceForExe;
                    }

                    Encoding enc = Encoding.Default;
                    string[] lines = File.ReadAllLines(amb.IniPath, enc);
                    List<string> lineList = new List<string>(lines);

                    int serviceSecStart = -1;
                    int serviceSecEnd = lineList.Count;
                    string existingName = null;
                    string existingDisplay = null;

                    for (int i = 0; i < lineList.Count; i++)
                    {
                        string tr = (lineList[i] ?? "").Trim();
                        if (tr.StartsWith("[") && tr.EndsWith("]"))
                        {
                            string secName = tr.Substring(1, tr.Length - 2).Trim();
                            if (serviceSecStart >= 0)
                            {
                                serviceSecEnd = i;
                                break;
                            }
                            if (string.Equals(secName, "SERVICE", StringComparison.OrdinalIgnoreCase))
                            {
                                serviceSecStart = i;
                            }
                        }
                        else if (serviceSecStart >= 0 && !tr.StartsWith(";") && !tr.StartsWith("#"))
                        {
                            int eq = tr.IndexOf('=');
                            if (eq > 0)
                            {
                                string k = tr.Substring(0, eq).Trim();
                                string v = tr.Substring(eq + 1).Trim();
                                if (string.Equals(k, "Name", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                                    existingName = v;
                                else if (string.Equals(k, "DisplayName", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                                    existingDisplay = v;
                            }
                        }
                    }

                    string rawBase = !string.IsNullOrWhiteSpace(amb.NomeIni) ? amb.NomeIni.Trim() : (amb.PastaBase ?? "Protheus");
                    string safeSuffix = Regex.Replace(rawBase, @"[^A-Za-z0-9_\-\.]", "_");
                    if (string.IsNullOrWhiteSpace(safeSuffix)) safeSuffix = "Protheus";

                    string finalName = existingName;
                    if (string.IsNullOrWhiteSpace(finalName))
                    {
                        string candidate = "TOTVS_AppServer_" + safeSuffix;
                        int idx = 2;
                        while (ServicoWindowsExiste(candidate))
                        {
                            candidate = "TOTVS_AppServer_" + safeSuffix + "_" + idx;
                            idx++;
                        }
                        finalName = candidate;
                    }

                    string finalDisplay = !string.IsNullOrWhiteSpace(existingDisplay)
                        ? existingDisplay
                        : ("TOTVS AppServer - " + rawBase);

                    bool modified = false;
                    if (serviceSecStart < 0)
                    {
                        if (lineList.Count > 0 && !string.IsNullOrWhiteSpace(lineList[lineList.Count - 1]))
                            lineList.Add("");
                        lineList.Add("[SERVICE]");
                        lineList.Add("Name=" + finalName);
                        lineList.Add("DisplayName=" + finalDisplay);
                        modified = true;
                    }
                    else
                    {
                        int insertPos = serviceSecEnd;
                        while (insertPos > serviceSecStart + 1 && string.IsNullOrWhiteSpace(lineList[insertPos - 1]))
                            insertPos--;

                        if (string.IsNullOrWhiteSpace(existingName))
                        {
                            lineList.Insert(insertPos, "Name=" + finalName);
                            insertPos++;
                            modified = true;
                        }
                        if (string.IsNullOrWhiteSpace(existingDisplay))
                        {
                            lineList.Insert(insertPos, "DisplayName=" + finalDisplay);
                            modified = true;
                        }
                    }

                    if (modified)
                    {
                        try
                        {
                            File.WriteAllLines(amb.IniPath, lineList.ToArray(), enc);
                            Dictionary<string, string> secDict;
                            if (!amb.IniSectionsMap.TryGetValue("SERVICE", out secDict))
                            {
                                secDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                                amb.IniSectionsMap["SERVICE"] = secDict;
                            }
                            secDict["Name"] = finalName;
                            secDict["DisplayName"] = finalDisplay;
                        }
                        catch { }
                    }

                    return finalName;
                }

        private bool IniciarComoConsoleSync(AmbienteInfo amb, out string errorDetail)
                {
                    errorDetail = null;
                    string shortcutPath = null;
                    if (Directory.Exists(amb.AppDir))
                    {
                        try
                        {
                            string[] lnkFiles = Directory.GetFiles(amb.AppDir, "*.lnk", SearchOption.TopDirectoryOnly);
                            shortcutPath = lnkFiles.FirstOrDefault(f => Path.GetFileName(f).IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0)
                                        ?? lnkFiles.FirstOrDefault();
                            if (!string.IsNullOrEmpty(shortcutPath) && LnkExigeElevacao(shortcutPath))
                                shortcutPath = null;
                        }
                        catch { }
                    }

                    if (!string.IsNullOrEmpty(shortcutPath) && File.Exists(shortcutPath))
                    {
                        try
                        {
                            ProcessStartInfo psiLnk = new ProcessStartInfo();
                            psiLnk.FileName = shortcutPath;
                            psiLnk.WorkingDirectory = amb.AppDir;
                            psiLnk.UseShellExecute = true;
                            psiLnk.WindowStyle = ProcessWindowStyle.Normal;
                            Process startedLnk = Process.Start(psiLnk);
                            if (startedLnk != null)
                            {
                                try { amb.Pid = startedLnk.Id; } catch { }
                            }
                            return true;
                        }
                        catch { }
                    }

                    if (File.Exists(amb.ExePath))
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = amb.ExePath;
                            psi.Arguments = "-console";
                            psi.WorkingDirectory = amb.AppDir;
                            psi.UseShellExecute = true;
                            psi.WindowStyle = ProcessWindowStyle.Normal;
                            Process started = Process.Start(psi);
                            if (started != null)
                            {
                                try { amb.Pid = started.Id; } catch { }
                            }
                            return true;
                        }
                        catch (Exception ex)
                        {
                            errorDetail = "Erro ao iniciar AppServer em Console: " + ex.Message;
                            return false;
                        }
                    }

                    errorDetail = "Executável do AppServer não encontrado em " + (amb.AppDir ?? "");
                    return false;
                }

        private bool IniciarComoServicoSync(AmbienteInfo amb, out string errorDetail)
                {
                    errorDetail = null;
                    if (amb == null || !File.Exists(amb.ExePath))
                    {
                        errorDetail = "Executável do AppServer não encontrado.";
                        return false;
                    }

                    string svcName = GarantirSecaoServiceNoIni(amb);
                    if (string.IsNullOrWhiteSpace(svcName))
                    {
                        errorDetail = "Não foi possível determinar ou configurar a seção [SERVICE] no appserver.ini.";
                        return false;
                    }

                    // Se ainda nao estiver registrado como servico no Windows, registra com appserver.exe -install
                    if (!ServicoWindowsExiste(svcName))
                    {
                        string installCmd = string.Format("/c cd /d \"{0}\" && \"{1}\" -install", amb.AppDir, amb.ExePath);
                        if (NativeWin32.IsCurrentProcessElevated())
                            ExecutarComandoSilencioso("cmd.exe", installCmd, 15000);
                        else
                            ExecutarComandoElevado("cmd.exe", installCmd, 15000);

                        Thread.Sleep(1000);

                        string detectedByPath = EncontrarServicoPorExePath(amb.ExePath);
                        if (!string.IsNullOrEmpty(detectedByPath))
                            svcName = detectedByPath;
                    }

                    if (!ServicoWindowsExiste(svcName))
                    {
                        errorDetail = string.Format("Não foi possível registrar o serviço \"{0}\" (verifique permissões de Administrador / UAC e a seção [SERVICE] no appserver.ini).", svcName);
                        return false;
                    }

                    amb.IsServiceRegistered = true;
                    amb.ServiceName = svcName;

                    bool startedService = false;
                    try
                    {
                        using (ServiceController sc = new ServiceController(svcName))
                        {
                            if (sc.Status == ServiceControllerStatus.Stopped || sc.Status == ServiceControllerStatus.Paused)
                            {
                                sc.Start();
                                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                                startedService = true;
                            }
                            else if (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending)
                            {
                                startedService = true;
                            }
                        }
                    }
                    catch { }

                    if (!startedService)
                    {
                        string safeSvc = svcName.Replace("\"", "");
                        string startCmd = string.Format("/c net.exe start \"{0}\" || sc.exe start \"{0}\"", safeSvc);
                        if (!NativeWin32.IsCurrentProcessElevated())
                            ExecutarComandoElevado("cmd.exe", startCmd, 15000);
                        else
                            ExecutarComandoSilencioso("cmd.exe", startCmd, 10000);

                        Thread.Sleep(800);
                        try
                        {
                            using (ServiceController sc = new ServiceController(svcName))
                            {
                                startedService = (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending);
                            }
                        }
                        catch { }
                    }

                    if (!startedService)
                    {
                        errorDetail = string.Format("O serviço \"{0}\" foi configurado, mas não iniciou. Verifique conflito de portas ou permissões de Administrador.", svcName);
                    }
                    return startedService;
                }

        private void IniciarPorLinhaDeComandoOuServico(AmbienteInfo amb, bool preferService = true)
                {
                    string err;
                    if (preferService)
                    {
                        if (!IniciarComoServicoSync(amb, out err))
                            IniciarComoConsoleSync(amb, out err);
                    }
                    else
                    {
                        IniciarComoConsoleSync(amb, out err);
                    }
                }

        private void PararPorPidOuServico(AmbienteInfo amb)
                {
                    HashSet<int> pidsToKill = ColetarPidsAmbiente(amb);

                    if (!string.IsNullOrEmpty(amb.ServiceName))
                    {
                        bool serviceStopped = false;
                        try
                        {
                            using (ServiceController sc = new ServiceController(amb.ServiceName))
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
                            ExecutarComandoSilencioso("net.exe", string.Format("stop \"{0}\" /y", amb.ServiceName), 5000);
                            ExecutarComandoSilencioso("sc.exe", string.Format("stop \"{0}\"", amb.ServiceName), 4000);
                        }
                    }

                    foreach (int pid in ColetarPidsAmbiente(amb))
                        pidsToKill.Add(pid);

                    foreach (int pid in pidsToKill)
                    {
                        EncerrarPidComForca(pid);
                    }

                    Thread.Sleep(400);

                    // Revalida usando IsProcessAlive (funciona mesmo para processos de outro usuario no servidor)
                    List<int> stillAlivePids = new List<int>();
                    foreach (int pid in pidsToKill)
                    {
                        if (NativeWin32.IsProcessAlive(pid))
                            stillAlivePids.Add(pid);
                    }

                    bool serviceStillRunning = false;
                    if (!string.IsNullOrEmpty(amb.ServiceName))
                    {
                        try
                        {
                            using (ServiceController sc = new ServiceController(amb.ServiceName))
                            {
                                if (sc.Status != ServiceControllerStatus.Stopped)
                                    serviceStillRunning = true;
                            }
                        }
                        catch { }
                    }

                    // Se ainda estiver ativo no servidor (ex: outro usuario RDP, servico SYSTEM ou processo elevado),
                    // tenta encerrar via comando elevado (UAC) ou WMI/taskkill forcado.
                    if (stillAlivePids.Count > 0 || serviceStillRunning)
                    {
                        List<string> cmds = new List<string>();
                        if (serviceStillRunning && !string.IsNullOrEmpty(amb.ServiceName))
                        {
                            string safeSvc = amb.ServiceName.Replace("\"", "");
                            cmds.Add(string.Format("sc.exe stop \"{0}\"", safeSvc));
                            cmds.Add(string.Format("net.exe stop \"{0}\" /y", safeSvc));
                        }
                        if (stillAlivePids.Count > 0)
                        {
                            StringBuilder tkArgs = new StringBuilder("taskkill.exe /F /T");
                            foreach (int pid in stillAlivePids)
                            {
                                tkArgs.Append(" /PID ");
                                tkArgs.Append(pid);
                            }
                            cmds.Add(tkArgs.ToString());
                        }

                        string fullCmd = string.Join(" & ", cmds.ToArray());
                        if (!NativeWin32.IsCurrentProcessElevated())
                        {
                            ExecutarComandoElevado("cmd.exe", "/c " + fullCmd, 12000);
                        }
                        else
                        {
                            ExecutarComandoSilencioso("cmd.exe", "/c " + fullCmd, 8000);
                            foreach (int pid in stillAlivePids)
                            {
                                if (NativeWin32.IsProcessAlive(pid))
                                {
                                    NativeWin32.TryTerminateProcessNative(pid);
                                    ExecutarComandoSilencioso("wmic.exe", string.Format("process where ProcessId={0} call terminate", pid), 4000);
                                }
                            }
                        }
                    }

                    int waited = 0;
                    while (waited < 5000)
                    {
                        bool anyAlive = false;
                        foreach (int pid in pidsToKill)
                        {
                            if (NativeWin32.IsProcessAlive(pid))
                            {
                                anyAlive = true;
                                break;
                            }
                        }

                        if (!anyAlive && !string.IsNullOrEmpty(amb.ServiceName))
                        {
                            try
                            {
                                using (ServiceController sc = new ServiceController(amb.ServiceName))
                                {
                                    if (sc.Status != ServiceControllerStatus.Stopped)
                                        anyAlive = true;
                                }
                            }
                            catch { }
                        }

                        if (!anyAlive)
                            break;

                        Thread.Sleep(250);
                        waited += 250;
                    }
                }

        private void IniciarAmbienteAsync(AmbienteInfo amb, Action onStartedCallback)
                {
                    IniciarAmbienteComModoAsync(amb, amb != null && amb.IsServiceRegistered, onStartedCallback);
                }

        private void IniciarAmbienteComModoAsync(AmbienteInfo amb, bool asService, Action onStartedCallback)
                {
                    if (amb == null) return;
                    if (amb.State == EnvRunState.Initializing || amb.State == EnvRunState.Stopping)
                        return;

                    RegistrarAmbienteRecente(amb);

                    bool needSwitchMode = false;
                    if (amb.State == EnvRunState.Active)
                    {
                        if (amb.RunningAsService == asService)
                        {
                            if (onStartedCallback != null)
                                onStartedCallback();
                            return;
                        }
                        // Modo exclusivo: esta rodando no modo oposto -> encerra o atual antes de subir o novo
                        needSwitchMode = true;
                    }

                    bool clearedWarn = _envsNeedingRestart.Remove(amb.AppDir);
                    amb.State = EnvRunState.Initializing;
                    if (clearedWarn) RenderizarCards(); else AtualizarResumoEVisualCards();
                    bool fetchUser = _showProcessUser;

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string errorDetail = null;
                        try
                        {
                            if (needSwitchMode)
                            {
                                PararPorPidOuServico(amb);
                                Thread.Sleep(700);
                            }

                            if (asService)
                                IniciarComoServicoSync(amb, out errorDetail);
                            else
                                IniciarComoConsoleSync(amb, out errorDetail);

                            Thread.Sleep(1000);

                            // Aguarda ate 12s o AppServer ficar ativo (em background, sem travar UI/bandeja)
                            int waitedMs = 0;
                            while (waitedMs < 12000)
                            {
                                SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser, true);
                                if (amb.State == EnvRunState.Active) break;
                                amb.State = EnvRunState.Initializing;
                                Thread.Sleep(500);
                                waitedMs += 500;
                            }
                            if (amb.State == EnvRunState.Initializing)
                                amb.State = EnvRunState.Stopped;
                        }
                        catch (Exception ex)
                        {
                            errorDetail = ex.Message;
                            if (amb.State == EnvRunState.Initializing)
                                amb.State = EnvRunState.Stopped;
                        }
                        finally
                        {
                            string capturedErr = errorDetail;
                            string modoLabel = asService ? "Serviço" : "Console";
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                AtualizarResumoEVisualCards();
                                if (amb.State == EnvRunState.Active)
                                {
                                    RegistrarUsoFuncionalidade(asService ? "iniciou ambiente como serviço" : "iniciou ambiente como console");
                                    NotificarWindows("Ambiente Iniciado (" + modoLabel + ")", string.Format("{0} está em execução em modo {1}.", amb.NomeIni, modoLabel));
                                    if (onStartedCallback != null)
                                        onStartedCallback();
                                }
                                else
                                {
                                    NotificarWindows("Falha ao Iniciar (" + modoLabel + ")",
                                        !string.IsNullOrEmpty(capturedErr) ? capturedErr : string.Format("Não foi possível confirmar a inicialização de {0}.", amb.NomeIni),
                                        System.Windows.Forms.ToolTipIcon.Warning);

                                    if (!string.IsNullOrEmpty(capturedErr) && IsVisible)
                                    {
                                        StyledDialog.Info(this,
                                            string.Format("Falha ao Iniciar {0} como {1}", amb.NomeIni, modoLabel),
                                            capturedErr);
                                    }
                                }
                            }));
                        }
                    });
                }

        private void EncerrarAmbienteAsync(AmbienteInfo amb)
                {
                    if (amb.State == EnvRunState.Stopped || amb.State == EnvRunState.Stopping)
                        return;

                    RegistrarAmbienteRecente(amb);
                    bool clearedWarnStop = _envsNeedingRestart.Remove(amb.AppDir);
                    amb.State = EnvRunState.Stopping;
                    if (clearedWarnStop) RenderizarCards(); else AtualizarResumoEVisualCards();
                    bool fetchUser = _showProcessUser;

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            PararPorPidOuServico(amb);
                            RegistrarEventoHistoricoMonitoramento("Serviço", amb.NomeIni, "Instância AppServer parada.");
                            Thread.Sleep(400);
                            amb.State = EnvRunState.Stopped;
                            amb.Pid = 0;
                            amb.ProcessUser = null;
                            SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser, true);
                        }
                        catch
                        {
                            amb.State = EnvRunState.Stopped;
                            amb.Pid = 0;
                            amb.ProcessUser = null;
                        }
                        finally
                        {
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                AtualizarResumoEVisualCards();
                                if (amb.State == EnvRunState.Active)
                                {
                                    string ownerInfo = !string.IsNullOrEmpty(amb.ProcessUser) ? (" — usuário: " + amb.ProcessUser) : "";
                                    string pidInfo = amb.Pid > 0 ? ("PID " + amb.Pid) : "processo ativo";
                                    NotificarWindows("Não foi possível parar", string.Format("{0} continuou em execução ({1}{2}).", amb.NomeIni, pidInfo, ownerInfo), System.Windows.Forms.ToolTipIcon.Warning);
                                    if (IsVisible)
                                    {
                                        StyledDialog.Info(this, "Não foi possível encerrar o AppServer",
                                            string.Format("O ambiente {0} continuou em execução ({1}{2}).", amb.NomeIni, pidInfo, ownerInfo),
                                            "Em servidores multiusuário, encerrar um Protheus iniciado por outro usuário ou como serviço do Windows exige privilégio de Administrador (confirme o UAC ou execute o TOTVSHub como Administrador).");
                                    }
                                }
                                else
                                {
                                    RegistrarUsoFuncionalidade("parou ambiente");
                                    NotificarWindows("Ambiente Parado", string.Format("{0} foi encerrado.", amb.NomeIni));
                                }
                            }));
                        }
                    });
                }

        private void ReiniciarAmbienteAsync(AmbienteInfo amb)
                {
                    if (amb.State == EnvRunState.Initializing || amb.State == EnvRunState.Stopping)
                        return;

                    RegistrarAmbienteRecente(amb);
                    bool wasService = amb.RunningAsService && !string.IsNullOrEmpty(amb.ServiceName);
                    bool clearedWarn = _envsNeedingRestart.Remove(amb.AppDir);
                    amb.State = EnvRunState.Initializing;
                    if (clearedWarn) RenderizarCards(); else AtualizarResumoEVisualCards();
                    bool fetchUser = _showProcessUser;

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            PararPorPidOuServico(amb);
                            Thread.Sleep(800);
                            string restartErr;
                            if (wasService)
                                IniciarComoServicoSync(amb, out restartErr);
                            else
                                IniciarComoConsoleSync(amb, out restartErr);
                            Thread.Sleep(1000);

                            int waitedMs = 0;
                            while (waitedMs < 10000)
                            {
                                SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser, true);
                                if (amb.State == EnvRunState.Active) break;
                                amb.State = EnvRunState.Initializing;
                                Thread.Sleep(500);
                                waitedMs += 500;
                            }
                            if (amb.State == EnvRunState.Initializing)
                                amb.State = EnvRunState.Stopped;
                        }
                        catch
                        {
                            if (amb.State == EnvRunState.Initializing)
                                amb.State = EnvRunState.Stopped;
                        }
                        finally
                        {
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                AtualizarResumoEVisualCards();
                                if (amb.State == EnvRunState.Active)
                                    { RegistrarUsoFuncionalidade("reiniciou ambiente"); NotificarWindows("Ambiente Reiniciado", string.Format("{0} foi reiniciado com sucesso.", amb.NomeIni)); }
                                else
                                    NotificarWindows("Falha ao Reiniciar", string.Format("{0} não voltou a rodar após o reinício.", amb.NomeIni), System.Windows.Forms.ToolTipIcon.Warning);
                            }));
                        }
                    });
                }

        private readonly string _d1StateFilePath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TOTVSHub",
                    "d1_state.txt");

        private HashSet<string> _d1ActiveEnvs;

        private HashSet<string> ObterD1Ativos()
                {
                    if (_d1ActiveEnvs != null)
                        return _d1ActiveEnvs;
        
                    _d1ActiveEnvs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        if (File.Exists(_d1StateFilePath))
                        {
                            string[] lines = File.ReadAllLines(_d1StateFilePath, Encoding.UTF8);
                            for (int i = 0; i < lines.Length; i++)
                            {
                                string tr = (lines[i] ?? "").Trim();
                                if (!string.IsNullOrEmpty(tr))
                                    _d1ActiveEnvs.Add(tr);
                            }
                        }
                    }
                    catch { }
                    return _d1ActiveEnvs;
                }

        private void SalvarD1Ativos()
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(_d1StateFilePath);
                        if (!Directory.Exists(dir))
                            Directory.CreateDirectory(dir);
                        File.WriteAllLines(_d1StateFilePath, ObterD1Ativos().ToArray(), Encoding.UTF8);
                    }
                    catch { }
                }

        private string ObterChaveIniQualquerSecao(AmbienteInfo amb, string chaveProcurada)
                {
                    if (amb == null || amb.IniSectionsMap == null) return null;
        
                    Dictionary<string, string> secDict;
                    if (!string.IsNullOrEmpty(amb.NomeIni) && amb.IniSectionsMap.TryGetValue(amb.NomeIni, out secDict))
                    {
                        string val;
                        if (secDict.TryGetValue(chaveProcurada, out val) && !string.IsNullOrWhiteSpace(val))
                            return val.Trim();
                    }
        
                    if (amb.IniSectionsMap.TryGetValue("ENVIRONMENT", out secDict))
                    {
                        string val;
                        if (secDict.TryGetValue(chaveProcurada, out val) && !string.IsNullOrWhiteSpace(val))
                            return val.Trim();
                    }
        
                    if (amb.IniSectionsMap.TryGetValue("GENERAL", out secDict))
                    {
                        string val;
                        if (secDict.TryGetValue(chaveProcurada, out val) && !string.IsNullOrWhiteSpace(val))
                            return val.Trim();
                    }
        
                    foreach (KeyValuePair<string, Dictionary<string, string>> pair in amb.IniSectionsMap)
                    {
                        string val;
                        if (pair.Value.TryGetValue(chaveProcurada, out val) && !string.IsNullOrWhiteSpace(val))
                            return val.Trim();
                    }
        
                    return null;
                }

        private string LocalizarPastaSystemLoad(AmbienteInfo amb)
                {
                    if (amb == null) return null;

                    string rootPathVal = ObterChaveIniQualquerSecao(amb, "ROOTPATH");
                    if (!string.IsNullOrWhiteSpace(rootPathVal))
                    {
                        string rpClean = rootPathVal.Trim().Trim('"').Trim();
                        if (Directory.Exists(rpClean))
                            return Path.Combine(NormalizePath(rpClean), "systemload");

                        if (!string.IsNullOrEmpty(amb.AppDir))
                        {
                            string combined = Path.Combine(amb.AppDir, rpClean.TrimStart('\\', '/'));
                            if (Directory.Exists(combined))
                                return Path.Combine(NormalizePath(combined), "systemload");
                        }
                    }

                    if (!string.IsNullOrEmpty(amb.AppDir))
                    {
                        DirectoryInfo cur = new DirectoryInfo(amb.AppDir);
                        for (int i = 0; i < 4 && cur != null; i++)
                        {
                            string candData = Path.Combine(cur.FullName, "protheus", "protheus_data");
                            if (Directory.Exists(candData))
                                return Path.Combine(NormalizePath(candData), "systemload");

                            string candDataDirect = Path.Combine(cur.FullName, "protheus_data");
                            if (Directory.Exists(candDataDirect))
                                return Path.Combine(NormalizePath(candDataDirect), "systemload");

                            cur = cur.Parent;
                        }
                    }

                    return null;
                }

        private static string LocalizarPastaBraExpedicao(string selectedDir)
                {
                    if (string.IsNullOrWhiteSpace(selectedDir) || !Directory.Exists(selectedDir))
                        return null;

                    string norm = selectedDir.TrimEnd('\\', '/');
                    if (string.Equals(Path.GetFileName(norm), "bra", StringComparison.OrdinalIgnoreCase))
                        return norm;

                    string directBra = Path.Combine(norm, "bra");
                    if (Directory.Exists(directBra))
                        return directBra;

                    // Busca em largura ate profundidade 3 por uma subpasta exatamente chamada "bra"
                    Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
                    queue.Enqueue(new KeyValuePair<string, int>(norm, 0));

                    while (queue.Count > 0)
                    {
                        KeyValuePair<string, int> item = queue.Dequeue();
                        if (item.Value >= 3) continue;
                        try
                        {
                            string[] subDirs = Directory.GetDirectories(item.Key);
                            for (int i = 0; i < subDirs.Length; i++)
                            {
                                string name = Path.GetFileName(subDirs[i]);
                                if (string.Equals(name, "bra", StringComparison.OrdinalIgnoreCase))
                                    return subDirs[i];
                                queue.Enqueue(new KeyValuePair<string, int>(subDirs[i], item.Value + 1));
                            }
                        }
                        catch { }
                    }

                    return null;
                }

        private bool _abrirUpddistrAposDicionario = false;

        private string ResolverUrlProtheusParaUpddistr(AmbienteInfo amb, out string modoUsado)
                {
                    modoUsado = "Protheus (webapp)";
                    if (amb == null) return null;

                    // Usa o botao de acessar Protheus mais recente usado; se nunca foi usado, usa o primeiro (Protheus webapp)
                    string savedMode = null;
                    if (!string.IsNullOrEmpty(amb.AppDir))
                        _protheusModePrefs.TryGetValue(amb.AppDir, out savedMode);

                    string port = null;
                    if (string.Equals(savedMode, "tcp", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(amb.TcpPort))
                    {
                        port = amb.TcpPort.Trim();
                        modoUsado = "Protheus (tcp)";
                    }
                    else if (string.Equals(savedMode, "webapp", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(amb.WebAppPort))
                    {
                        port = amb.WebAppPort.Trim();
                        modoUsado = "Protheus (webapp)";
                    }
                    else
                    {
                        // Nunca foi usado: prioriza o primeiro botao do card (Protheus webapp), com fallback para TCP
                        if (!string.IsNullOrWhiteSpace(amb.WebAppPort))
                        {
                            port = amb.WebAppPort.Trim();
                            modoUsado = "Protheus (webapp)";
                        }
                        else if (!string.IsNullOrWhiteSpace(amb.TcpPort))
                        {
                            port = amb.TcpPort.Trim();
                            modoUsado = "Protheus (tcp)";
                        }
                    }

                    if (string.IsNullOrWhiteSpace(port))
                        return null;

                    bool isTcpMode = string.Equals(modoUsado, "Protheus (tcp)", StringComparison.OrdinalIgnoreCase);
                    string basePath = isTcpMode ? string.Format("http://localhost:{0}/webapp", port) : string.Format("http://localhost:{0}", port);
                    string envParam = !string.IsNullOrWhiteSpace(amb.NomeIni) ? Uri.EscapeDataString(amb.NomeIni.Trim()) : "";
                    if (!string.IsNullOrEmpty(envParam))
                        return string.Format("{0}/?StartProg=UPDDISTR&Env={1}&P=UPDDISTR&E={1}", basePath, envParam);

                    return string.Format("{0}/?StartProg=UPDDISTR&P=UPDDISTR", basePath);
                }

        private bool InativarRestEWebServicesNoIni(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrWhiteSpace(amb.IniPath) || !File.Exists(amb.IniPath))
                        return false;

                    try
                    {
                        Encoding enc = Encoding.Default;
                        string[] lines = File.ReadAllLines(amb.IniPath, enc);
                        bool modified = false;
                        string currentSec = "";

                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i] ?? "";
                            string tr = line.Trim();
                            if (string.IsNullOrEmpty(tr) || tr.StartsWith(";") || tr.StartsWith("#"))
                                continue;

                            if (tr.StartsWith("[") && tr.EndsWith("]"))
                            {
                                currentSec = tr.Substring(1, tr.Length - 2).Trim();
                                continue;
                            }

                            int eq = tr.IndexOf('=');
                            if (eq <= 0) continue;

                            string k = tr.Substring(0, eq).Trim();
                            string v = tr.Substring(eq + 1).Trim();
                            int semiIdx = v.IndexOf(';');
                            string vClean = (semiIdx >= 0 ? v.Substring(0, semiIdx) : v).Trim();

                            bool isRestOrWsSec =
                                string.Equals(currentSec, "HTTPV11", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSec, "HTTP", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSec, "HTTPREST", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSec, "WEBSERVICES", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSec, "WS", StringComparison.OrdinalIgnoreCase);

                            if (isRestOrWsSec &&
                                string.Equals(k, "Enable", StringComparison.OrdinalIgnoreCase) &&
                                (string.Equals(vClean, "1", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(vClean, "true", StringComparison.OrdinalIgnoreCase)))
                            {
                                lines[i] = "Enable=0";
                                modified = true;
                            }
                            else if (string.Equals(currentSec, "ONSTART", StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(k, "jobs", StringComparison.OrdinalIgnoreCase) &&
                                     !string.IsNullOrWhiteSpace(vClean))
                            {
                                lines[i] = ";" + tr;
                                modified = true;
                            }
                        }

                        if (modified)
                        {
                            SalvarSnapshotIni(amb);
                            File.WriteAllLines(amb.IniPath, lines, enc);

                            string[] disableSecs = new string[] { "HTTPV11", "HTTP", "HTTPREST", "WEBSERVICES", "WS" };
                            foreach (string sName in disableSecs)
                            {
                                Dictionary<string, string> secDict;
                                if (amb.IniSectionsMap != null && amb.IniSectionsMap.TryGetValue(sName, out secDict))
                                {
                                    if (secDict.ContainsKey("Enable"))
                                        secDict["Enable"] = "0";
                                }
                            }
                        }

                        return modified;
                    }
                    catch
                    {
                        return false;
                    }
                }

        private void AbrirProtheusNoUpddistr(AmbienteInfo amb, bool restartIfActive)
                {
                    if (amb == null) return;
                    string modoUsado;
                    string upddistrUrl = ResolverUrlProtheusParaUpddistr(amb, out modoUsado);
                    if (string.IsNullOrEmpty(upddistrUrl))
                    {
                        StyledDialog.Info(this,
                            "Porta Protheus não configurada",
                            string.Format("O ambiente {0} não possui porta WebApp nem porta TCP configurada no appserver.ini.", amb.NomeIni),
                            "Configure [WEBAPP] ou [TCP] para abrir o UPDDISTR automaticamente.");
                        return;
                    }

                    int delay = _browserDelaySeconds;
                    if (amb.State == EnvRunState.Active && restartIfActive)
                    {
                        // Reinicia o AppServer para aplicar a inativacao de REST/WebServices antes de abrir o UPDDISTR
                        bool wasService = amb.RunningAsService && !string.IsNullOrEmpty(amb.ServiceName);
                        bool fetchUser = _showProcessUser;
                        amb.State = EnvRunState.Initializing;
                        AtualizarResumoEVisualCards();
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                PararPorPidOuServico(amb);
                                Thread.Sleep(700);
                                string rErr;
                                if (wasService) IniciarComoServicoSync(amb, out rErr);
                                else IniciarComoConsoleSync(amb, out rErr);
                                Thread.Sleep(1000);
                                int waitedMs = 0;
                                while (waitedMs < 12000)
                                {
                                    SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser, true);
                                    if (amb.State == EnvRunState.Active) break;
                                    amb.State = EnvRunState.Initializing;
                                    Thread.Sleep(500);
                                    waitedMs += 500;
                                }
                                if (amb.State == EnvRunState.Initializing)
                                    amb.State = EnvRunState.Stopped;
                            }
                            catch
                            {
                                if (amb.State == EnvRunState.Initializing)
                                    amb.State = EnvRunState.Stopped;
                            }
                            finally
                            {
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    AtualizarResumoEVisualCards();
                                    if (amb.State == EnvRunState.Active)
                                        AbrirUrlNoNavegador(upddistrUrl, delay);
                                }));
                            }
                        });
                    }
                    else if (amb.State == EnvRunState.Initializing)
                    {
                        AbrirUrlNoNavegador(upddistrUrl, delay);
                    }
                    else if (amb.State != EnvRunState.Active)
                    {
                        IniciarAmbienteAsync(amb, delegate { AbrirUrlNoNavegador(upddistrUrl, delay); });
                    }
                    else
                    {
                        AbrirUrlNoNavegador(upddistrUrl, 0);
                    }
                }

        private bool ConfirmarAtualizarDicionarioComFlag(AmbienteInfo amb, string systemLoadDir, out bool openUpddistr)
                {
                    openUpddistr = _abrirUpddistrAposDicionario;
                    bool confirmed = false;

                    string modoPreview;
                    string urlPreview = ResolverUrlProtheusParaUpddistr(amb, out modoPreview);

                    Window dlg = new Window();
                    dlg.Title = "Atualizar Dicionário — Expedição Contínua";
                    dlg.Owner = this;
                    dlg.Width = 540;
                    dlg.SizeToContent = SizeToContent.Height;
                    dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);

                    Border body = new Border { Background = UiTheme.BgWindow, Padding = new Thickness(20) };
                    StackPanel stack = new StackPanel();

                    stack.Children.Add(new TextBlock
                    {
                        Text = string.Format("Selecione a pasta da Expedição Contínua para atualizar o dicionário de {0}.", amb.NomeIni),
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 13.5,
                        FontWeight = FontWeights.Bold,
                        TextWrapping = TextWrapping.Wrap
                    });

                    Border infoBox = new Border
                    {
                        Background = UiTheme.BgCard,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12, 10, 12, 10),
                        Margin = new Thickness(0, 12, 0, 12)
                    };
                    infoBox.Child = new TextBlock
                    {
                        Text = string.Format("• O TOTVSHub localizará automaticamente a pasta \"bra\" dentro da pasta selecionada.\n• Todo o conteúdo de \"bra\" será copiado (sobrescrevendo arquivos existentes) para:\n  {0}", systemLoadDir),
                        Foreground = UiTheme.TextSecondary,
                        FontSize = 11.5,
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 18
                    };
                    stack.Children.Add(infoBox);

                    // Flag 1: Copiar SDF/bra direto para systemload
                    Border sdfFlagCard = new Border
                    {
                        Background = UiTheme.BgHeader,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12, 10, 12, 10),
                        Margin = new Thickness(0, 0, 0, 10)
                    };
                    CheckBox chkSdfDireto = new CheckBox
                    {
                        IsChecked = true,
                        Foreground = UiTheme.TextPrimary,
                        VerticalContentAlignment = VerticalAlignment.Top,
                        Cursor = Cursors.Hand
                    };
                    StackPanel sdfChkContent = new StackPanel { Margin = new Thickness(4, -1, 0, 0) };
                    sdfChkContent.Children.Add(new TextBlock
                    {
                        Text = "Enviar SDF / bra da Expedição direto para systemload",
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12.5,
                        FontWeight = FontWeights.SemiBold
                    });
                    sdfChkContent.Children.Add(new TextBlock
                    {
                        Text = "Quando marcado, aceita pasta descompactada (bra / arquivos SDF) ou pacote .ZIP da Expedição contendo SDF dentro e copia direto para systemload.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                    chkSdfDireto.Content = sdfChkContent;
                    sdfFlagCard.Child = chkSdfDireto;
                    stack.Children.Add(sdfFlagCard);

                    // Flag 2: Abrir Protheus UPDDISTR
                    Border flagCard = new Border
                    {
                        Background = UiTheme.BgHeader,
                        BorderBrush = UiTheme.BorderSubtle,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12, 10, 12, 10),
                        Margin = new Thickness(0, 0, 0, 16)
                    };
                    CheckBox chkUpddistr = new CheckBox
                    {
                        IsChecked = _abrirUpddistrAposDicionario,
                        Foreground = UiTheme.TextPrimary,
                        VerticalContentAlignment = VerticalAlignment.Top,
                        Cursor = Cursors.Hand
                    };
                    StackPanel chkContent = new StackPanel { Margin = new Thickness(4, -1, 0, 0) };
                    chkContent.Children.Add(new TextBlock
                    {
                        Text = "Abrir Protheus UPDDISTR",
                        Foreground = UiTheme.TextPrimary,
                        FontSize = 12.5,
                        FontWeight = FontWeights.SemiBold
                    });
                    chkContent.Children.Add(new TextBlock
                    {
                        Text = !string.IsNullOrEmpty(urlPreview)
                            ? string.Format("Ao concluir, também inativa WebServices e REST no appserver.ini para não dar erro (backup salvo), inicia/reinicia o AppServer e abre via {0} no programa inicial UPDDISTR.", modoPreview)
                            : "Ao concluir, também inativa WebServices e REST no appserver.ini para não dar erro (backup salvo), inicia/reinicia o AppServer e abre o Protheus no programa inicial UPDDISTR.",
                        Foreground = UiTheme.TextMuted,
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                    chkUpddistr.Content = chkContent;
                    flagCard.Child = chkUpddistr;
                    stack.Children.Add(flagCard);

                    int pickMode = 0; // 1 = pasta, 2 = zip
                    StackPanel footer = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right
                    };

                    Button btnCancel = UiTheme.CreateActionButton("Cancelar", UiTheme.NeutralBtnHex, UiTheme.NeutralBtnHoverHex);
                    btnCancel.Height = 32;
                    btnCancel.Padding = new Thickness(14, 0, 14, 0);
                    btnCancel.Margin = new Thickness(0, 0, 8, 0);
                    btnCancel.Click += delegate { dlg.Close(); };

                    Button btnPickZip = UiTheme.CreateActionButton("Selecionar .ZIP (SDF)", "#059669", "#10B981");
                    btnPickZip.Height = 32;
                    btnPickZip.Padding = new Thickness(14, 0, 14, 0);
                    btnPickZip.Margin = new Thickness(0, 0, 8, 0);
                    btnPickZip.Click += delegate
                    {
                        _abrirUpddistrAposDicionario = (chkUpddistr.IsChecked == true);
                        _copiarSdfDiretoSystemload = (chkSdfDireto.IsChecked == true);
                        pickMode = 2;
                        confirmed = true;
                        dlg.Close();
                    };

                    Button btnProceed = UiTheme.CreateActionButton("Selecionar pasta", UiTheme.PrimaryBlueHex, UiTheme.PrimaryBlueHoverHex);
                    btnProceed.Height = 32;
                    btnProceed.Padding = new Thickness(16, 0, 16, 0);
                    btnProceed.Click += delegate
                    {
                        _abrirUpddistrAposDicionario = (chkUpddistr.IsChecked == true);
                        _copiarSdfDiretoSystemload = (chkSdfDireto.IsChecked == true);
                        pickMode = 1;
                        confirmed = true;
                        dlg.Close();
                    };

                    footer.Children.Add(btnCancel);
                    footer.Children.Add(btnPickZip);
                    footer.Children.Add(btnProceed);
                    stack.Children.Add(footer);

                    body.Child = stack;
                    dlg.Content = UiTheme.WrapWithStandardModalChrome(dlg, dlg.Title, body);
                    dlg.ShowDialog();

                    openUpddistr = _abrirUpddistrAposDicionario;
                    _ultimoModoSelecaoDicionario = pickMode;
                    return confirmed;
                }

        private bool _copiarSdfDiretoSystemload = true;
        private int _ultimoModoSelecaoDicionario = 1;

        private bool ExtrairOuCopiarSdfParaSystemLoad(string sourceZipOrDir, string systemLoadDir, bool allowSdfDirect, out int copiedCount, out long totalBytes, out string originDesc, out string errMsg)
        {
            copiedCount = 0;
            totalBytes = 0;
            originDesc = sourceZipOrDir ?? "";
            errMsg = null;

            try
            {
                if (!Directory.Exists(systemLoadDir))
                    Directory.CreateDirectory(systemLoadDir);

                if (File.Exists(sourceZipOrDir) && sourceZipOrDir.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using (System.IO.Compression.ZipArchive archive = System.IO.Compression.ZipFile.OpenRead(sourceZipOrDir))
                    {
                        // Primeiro verifica entradas dentro de pasta "bra/" ou arquivos SDF (sdfbra.txt, *.sdf, sdf*.txt, etc.)
                        List<System.IO.Compression.ZipArchiveEntry> braEntries = new List<System.IO.Compression.ZipArchiveEntry>();
                        List<System.IO.Compression.ZipArchiveEntry> sdfEntries = new List<System.IO.Compression.ZipArchiveEntry>();

                        foreach (System.IO.Compression.ZipArchiveEntry entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue; // diretorio
                            string fullNorm = entry.FullName.Replace('\\', '/');
                            string lower = fullNorm.ToLowerInvariant();
                            string nameLower = entry.Name.ToLowerInvariant();

                            if (lower.StartsWith("bra/") || lower.Contains("/bra/"))
                            {
                                braEntries.Add(entry);
                            }
                            else if (allowSdfDirect && (
                                nameLower.EndsWith(".sdf") ||
                                nameLower.StartsWith("sdf") ||
                                lower.Contains("/sdf/") ||
                                lower.StartsWith("sdf/") ||
                                nameLower.EndsWith(".txt") && nameLower.Contains("sdf")))
                            {
                                sdfEntries.Add(entry);
                            }
                        }

                        List<System.IO.Compression.ZipArchiveEntry> targets = braEntries.Count > 0 ? braEntries : sdfEntries;
                        if (braEntries.Count > 0 && allowSdfDirect && sdfEntries.Count > 0)
                        {
                            foreach (var se in sdfEntries)
                                if (!targets.Contains(se)) targets.Add(se);
                        }

                        if (targets.Count == 0)
                        {
                            errMsg = "O arquivo .ZIP selecionado não contém pasta \"bra\" nem arquivos SDF reconhecidos.";
                            return false;
                        }

                        foreach (System.IO.Compression.ZipArchiveEntry entry in targets)
                        {
                            string fullNorm = entry.FullName.Replace('\\', '/');
                            string relPath = entry.Name;
                            int braIdx = fullNorm.IndexOf("/bra/", StringComparison.OrdinalIgnoreCase);
                            if (braIdx >= 0)
                                relPath = fullNorm.Substring(braIdx + 5);
                            else if (fullNorm.StartsWith("bra/", StringComparison.OrdinalIgnoreCase))
                                relPath = fullNorm.Substring(4);
                            else if (fullNorm.StartsWith("sdf/", StringComparison.OrdinalIgnoreCase))
                                relPath = fullNorm.Substring(4);
                            else
                            {
                                int sdfIdx = fullNorm.IndexOf("/sdf/", StringComparison.OrdinalIgnoreCase);
                                if (sdfIdx >= 0) relPath = fullNorm.Substring(sdfIdx + 5);
                            }

                            relPath = relPath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
                            if (string.IsNullOrWhiteSpace(relPath)) continue;

                            string dstFile = Path.Combine(systemLoadDir, relPath);
                            string dstSub = Path.GetDirectoryName(dstFile);
                            if (!string.IsNullOrEmpty(dstSub) && !Directory.Exists(dstSub))
                                Directory.CreateDirectory(dstSub);

                            using (Stream src = entry.Open())
                            using (FileStream dst = new FileStream(dstFile, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                src.CopyTo(dst);
                            }
                            copiedCount++;
                            totalBytes += entry.Length;
                        }
                        originDesc = Path.GetFileName(sourceZipOrDir) + " (ZIP)";
                        return copiedCount > 0;
                    }
                }

                // Diretorio
                string braDir = LocalizarPastaBraExpedicao(sourceZipOrDir);
                if (!string.IsNullOrEmpty(braDir))
                {
                    originDesc = braDir;
                    string[] allFiles = Directory.GetFiles(braDir, "*", SearchOption.AllDirectories);
                    for (int i = 0; i < allFiles.Length; i++)
                    {
                        string srcFile = allFiles[i];
                        string relPath = srcFile.Substring(braDir.Length).TrimStart('\\', '/');
                        string dstFile = Path.Combine(systemLoadDir, relPath);
                        string dstSubDir = Path.GetDirectoryName(dstFile);
                        if (!string.IsNullOrEmpty(dstSubDir) && !Directory.Exists(dstSubDir))
                            Directory.CreateDirectory(dstSubDir);

                        File.Copy(srcFile, dstFile, true);
                        copiedCount++;
                        try { totalBytes += new FileInfo(srcFile).Length; } catch { }
                    }
                    return true;
                }

                if (allowSdfDirect && Directory.Exists(sourceZipOrDir))
                {
                    string[] allFiles = Directory.GetFiles(sourceZipOrDir, "*", SearchOption.AllDirectories);
                    List<string> sdfFiles = allFiles.Where(f =>
                    {
                        string n = Path.GetFileName(f).ToLowerInvariant();
                        return n.EndsWith(".sdf") || n.StartsWith("sdf") || (n.EndsWith(".txt") && n.Contains("sdf"));
                    }).ToList();

                    if (sdfFiles.Count > 0)
                    {
                        originDesc = sourceZipOrDir + " (SDF)";
                        foreach (string sf in sdfFiles)
                        {
                            string dstFile = Path.Combine(systemLoadDir, Path.GetFileName(sf));
                            File.Copy(sf, dstFile, true);
                            copiedCount++;
                            try { totalBytes += new FileInfo(sf).Length; } catch { }
                        }
                        return true;
                    }

                    // Se houver um .zip de expedicao dentro da pasta selecionada, extrai dele!
                    string nestedZip = Directory.GetFiles(sourceZipOrDir, "*.zip", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (!string.IsNullOrEmpty(nestedZip))
                    {
                        return ExtrairOuCopiarSdfParaSystemLoad(nestedZip, systemLoadDir, true, out copiedCount, out totalBytes, out originDesc, out errMsg);
                    }
                }

                errMsg = "Não foi localizada nenhuma pasta \"bra\" nem arquivos SDF dentro do diretório selecionado.";
                return false;
            }
            catch (Exception ex)
            {
                errMsg = ex.Message;
                return false;
            }
        }

        private void AtualizarDicionarioExpedicaoContinua(AmbienteInfo amb)
                {
                    if (amb == null) return;

                    string systemLoadDir = LocalizarPastaSystemLoad(amb);
                    if (string.IsNullOrWhiteSpace(systemLoadDir))
                    {
                        StyledDialog.Info(this,
                            "Pasta systemload não localizada",
                            string.Format("Não foi possível identificar o ROOTPATH do ambiente {0}.", amb.NomeIni),
                            "Verifique se a chave ROOTPATH está configurada corretamente no appserver.ini.");
                        return;
                    }

                    bool openUpddistr;
                    if (!ConfirmarAtualizarDicionarioComFlag(amb, systemLoadDir, out openUpddistr))
                        return;

                    bool allowSdfDirect = _copiarSdfDiretoSystemload;
                    int pickMode = _ultimoModoSelecaoDicionario;

                    string initialDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    string downloadsDir = Path.Combine(initialDir, "Downloads");
                    if (Directory.Exists(downloadsDir)) initialDir = downloadsDir;

                    string selectedSource = null;
                    if (pickMode == 2)
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Title = "Selecione o arquivo .ZIP da Expedição Contínua (com SDF ou bra)";
                        ofd.Filter = "Pacote Expedição (*.zip)|*.zip|Todos os arquivos (*.*)|*.*";
                        ofd.InitialDirectory = initialDir;
                        if (ofd.ShowDialog(this) != true || string.IsNullOrWhiteSpace(ofd.FileName))
                            return;
                        selectedSource = ofd.FileName;
                    }
                    else
                    {
                        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                        selectedSource = NativeWin32.PickFolderModern(hwnd, "Selecione a pasta da Expedição Contínua (contendo 'bra' ou arquivos SDF)", initialDir);
                        if (string.IsNullOrWhiteSpace(selectedSource)) return;
                    }

                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        int copiedCount;
                        long totalBytes;
                        string originDesc;
                        string errMsg;

                        bool ok = ExtrairOuCopiarSdfParaSystemLoad(selectedSource, systemLoadDir, allowSdfDirect, out copiedCount, out totalBytes, out originDesc, out errMsg);

                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!ok || !string.IsNullOrEmpty(errMsg))
                            {
                                StyledDialog.Info(this,
                                    "Erro ao Atualizar Dicionário",
                                    string.Format("Falha durante a cópia para systemload ({0} {1} antes do erro).", copiedCount, copiedCount == 1 ? "arquivo copiado" : "arquivos copiados"),
                                    errMsg ?? "Verifique o pacote selecionado.");
                            }
                            else
                            {
                                double mb = totalBytes / (1024.0 * 1024.0);
                                RegistrarUsoFuncionalidade("atualizou dicionário");
                                RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni,
                                    string.Format("Atualizou dicionário/SDF ({0} arquivo(s), {1:0.0} MB) em systemload.", copiedCount, mb));
                                NotificarWindows("Dicionário Atualizado",
                                    string.Format("{0}: {1} {2} copiado(s) para systemload.", amb.NomeIni, copiedCount, copiedCount == 1 ? "arquivo" : "arquivos"));

                                bool iniInativouRestWs = false;
                                if (openUpddistr)
                                {
                                    iniInativouRestWs = InativarRestEWebServicesNoIni(amb);
                                    AbrirProtheusNoUpddistr(amb, iniInativouRestWs);
                                }

                                string extraMsg = openUpddistr
                                    ? (iniInativouRestWs
                                        ? "REST/WebServices foram inativados no appserver.ini (backup salvo no histórico do .ini), o AppServer está sendo iniciado/reiniciado e o Protheus será aberto automaticamente no UPDDISTR."
                                        : "O AppServer está sendo iniciado (se parado) e o Protheus será aberto automaticamente no programa inicial UPDDISTR.")
                                    : "Agora você já pode executar o UPDDISTR no ambiente.";

                                StyledDialog.Info(this,
                                    "Dicionário Atualizado com Sucesso",
                                    string.Format("{0} {1} ({2:0.0} MB) {3} na pasta systemload de {4}.", copiedCount, copiedCount == 1 ? "arquivo" : "arquivos", mb, copiedCount == 1 ? "foi atualizado" : "foram atualizados", amb.NomeIni),
                                    string.Format("• Origem: {0}\n• Destino (systemload): {1}\n\n{2}",
                                        originDesc,
                                        systemLoadDir,
                                        extraMsg));
                            }
                        }));
                    });
                }

        private HashSet<int> ColetarPortasIniParaCascata(AmbienteInfo amb)
        {
            HashSet<int> ports = new HashSet<int>();
            Action<string> addPort = delegate(string raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return;
                int p;
                if (int.TryParse(raw.Trim(), out p) && p > 0 && p <= 65535)
                    ports.Add(p);
            };

            addPort(amb.WebAppPort);
            addPort(amb.TcpPort);
            addPort(amb.RestPort);
            addPort(amb.WebServicesPort);

            try
            {
                if (!string.IsNullOrEmpty(amb.IniPath) && File.Exists(amb.IniPath))
                {
                    List<IniSection> secs = ParseIniFile(amb.IniPath);
                    foreach (IniSection sec in secs)
                    {
                        if (sec.IsCommented) continue;
                        string secName = (sec.Name ?? "").Trim();
                        // Ignora portas de servicos externos (DBAccess / License) para nao derrubar o banco de outros ambientes
                        if (string.Equals(secName, "TOPCONNECT", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(secName, "DBACCESS", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(secName, "LICENSECLIENT", StringComparison.OrdinalIgnoreCase))
                            continue;

                        foreach (IniEntry e in sec.Entries)
                        {
                            if (e.IsPureComment || e.IsCommented || string.IsNullOrWhiteSpace(e.Key)) continue;
                            string k = e.Key.Trim();
                            if (string.Equals(k, "Port", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "MultiProtocolPort", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "TcpPort", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "RestPort", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "WebAppPort", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "SSLPort", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k, "ServerPort", StringComparison.OrdinalIgnoreCase) ||
                                (k.EndsWith("Port", StringComparison.OrdinalIgnoreCase) &&
                                 !k.StartsWith("DB", StringComparison.OrdinalIgnoreCase) &&
                                 !k.StartsWith("License", StringComparison.OrdinalIgnoreCase)))
                            {
                                addPort(e.Value);
                            }
                        }
                    }
                }
            }
            catch { }

            return ports;
        }

        private void MatarTodosServicosEmCascata(AmbienteInfo amb)
        {
            if (amb == null) return;

            HashSet<int> iniPorts = ColetarPortasIniParaCascata(amb);
            string portsLabel = iniPorts.Count > 0
                ? string.Join(", ", iniPorts.OrderBy(p => p).Select(p => p.ToString()).ToArray())
                : "(nenhuma porta numérica no .ini)";

            bool confirm = StyledDialog.AskYesNo(
                this,
                "Forçar parada de serviços",
                string.Format("Deseja forçar a parada de todos os serviços e processos ligados a '{0}'?", amb.NomeIni),
                string.Format("• Portas do appserver.ini que serão varridas: {0}\n• Pasta do executável: {1}\n• Ação: Para serviço Windows vinculado (se houver), identifica todos os processos usando essas portas ou essa pasta e encerra toda a árvore de processos (pai/filhos) em cascata.", portsLabel, amb.AppDir),
                "Forçar parada",
                "Cancelar");

            if (!confirm) return;

            amb.State = EnvRunState.Stopping;
            AtualizarVisualCard(amb);

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> killedLog = new List<string>();
                string errMsg = null;

                try
                {
                    // 1. Se tiver servico Windows registrado, tenta parar primeiro
                    if (amb.IsServiceRegistered && !string.IsNullOrEmpty(amb.ServiceName))
                    {
                        try
                        {
                            using (System.ServiceProcess.ServiceController sc = new System.ServiceProcess.ServiceController(amb.ServiceName))
                            {
                                if (sc.Status != System.ServiceProcess.ServiceControllerStatus.Stopped &&
                                    sc.Status != System.ServiceProcess.ServiceControllerStatus.StopPending)
                                {
                                    sc.Stop();
                                    sc.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                                    killedLog.Add("Serviço Windows parado: " + amb.ServiceName);
                                }
                            }
                        }
                        catch { }
                    }

                    int selfPid = Process.GetCurrentProcess().Id;
                    HashSet<int> targetPids = new HashSet<int>();
                    if (amb.Pid > 0 && amb.Pid != selfPid)
                        targetPids.Add(amb.Pid);

                    // 2. Varre todas as portas do .ini via netstat -ano
                    if (iniPorts.Count > 0)
                    {
                        try
                        {
                            ProcessStartInfo npsi = new ProcessStartInfo();
                            npsi.FileName = "netstat.exe";
                            npsi.Arguments = "-ano";
                            npsi.UseShellExecute = false;
                            npsi.RedirectStandardOutput = true;
                            npsi.CreateNoWindow = true;
                            using (Process np = Process.Start(npsi))
                            {
                                string output = np.StandardOutput.ReadToEnd();
                                np.WaitForExit(8000);
                                string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                foreach (string rawLine in lines)
                                {
                                    string line = rawLine.Trim();
                                    if (!line.StartsWith("TCP", StringComparison.OrdinalIgnoreCase) &&
                                        !line.StartsWith("UDP", StringComparison.OrdinalIgnoreCase))
                                        continue;

                                    string[] cols = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                                    if (cols.Length < 4) continue;

                                    int pidVal;
                                    if (!int.TryParse(cols[cols.Length - 1], out pidVal) || pidVal <= 4 || pidVal == selfPid)
                                        continue;

                                    bool matchesPort = false;
                                    // Local address (cols[1]) e Foreign address (cols[2] em TCP)
                                    for (int cIdx = 1; cIdx <= Math.Min(2, cols.Length - 2); cIdx++)
                                    {
                                        string endpoint = cols[cIdx];
                                        int colonIdx = endpoint.LastIndexOf(':');
                                        if (colonIdx > 0 && colonIdx < endpoint.Length - 1)
                                        {
                                            int epPort;
                                            if (int.TryParse(endpoint.Substring(colonIdx + 1), out epPort) && iniPorts.Contains(epPort))
                                            {
                                                matchesPort = true;
                                                break;
                                            }
                                        }
                                    }

                                    if (matchesPort)
                                        targetPids.Add(pidVal);
                                }
                            }
                        }
                        catch { }
                    }

                    // 3. Varre processos rodando a partir da mesma AppDir
                    string normAppDir = NormalizePath(amb.AppDir);
                    try
                    {
                        foreach (Process p in Process.GetProcesses())
                        {
                            try
                            {
                                if (p.Id <= 4 || p.Id == selfPid) continue;
                                string pPath = NativeWin32.GetProcessImagePathSafe(p.Id);
                                if (!string.IsNullOrEmpty(pPath) && NormalizePath(pPath).StartsWith(normAppDir, StringComparison.OrdinalIgnoreCase))
                                    targetPids.Add(p.Id);
                            }
                            catch { }
                            finally { try { p.Dispose(); } catch { } }
                        }
                    }
                    catch { }

                    // 4. Expande arvore de processos filhos em cascata via WMI
                    Dictionary<int, List<int>> childrenByParent = new Dictionary<int, List<int>>();
                    Dictionary<int, string> procNames = new Dictionary<int, string>();
                    try
                    {
                        using (System.Management.ManagementObjectSearcher searcher =
                            new System.Management.ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name FROM Win32_Process"))
                        {
                            foreach (System.Management.ManagementObject mo in searcher.Get())
                            {
                                try
                                {
                                    int pid = Convert.ToInt32(mo["ProcessId"]);
                                    int ppid = Convert.ToInt32(mo["ParentProcessId"]);
                                    string pname = Convert.ToString(mo["Name"]) ?? "";
                                    procNames[pid] = pname;
                                    List<int> list;
                                    if (!childrenByParent.TryGetValue(ppid, out list))
                                    {
                                        list = new List<int>();
                                        childrenByParent[ppid] = list;
                                    }
                                    list.Add(pid);
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }

                    Queue<int> q = new Queue<int>(targetPids);
                    while (q.Count > 0)
                    {
                        int cur = q.Dequeue();
                        List<int> kids;
                        if (childrenByParent.TryGetValue(cur, out kids))
                        {
                            foreach (int kid in kids)
                            {
                                if (kid > 4 && kid != selfPid && targetPids.Add(kid))
                                    q.Enqueue(kid);
                            }
                        }
                    }

                    // 5. Encerra todos os PIDs em cascata (taskkill /F /T + TerminateProcess)
                    foreach (int pid in targetPids.ToList())
                    {
                        string pname = procNames.ContainsKey(pid) ? procNames[pid] : "PID " + pid;
                        try
                        {
                            ProcessStartInfo tk = new ProcessStartInfo();
                            tk.FileName = "taskkill.exe";
                            tk.Arguments = string.Format("/F /T /PID {0}", pid);
                            tk.UseShellExecute = false;
                            tk.CreateNoWindow = true;
                            tk.WindowStyle = ProcessWindowStyle.Hidden;
                            using (Process tp = Process.Start(tk))
                            {
                                if (tp != null) tp.WaitForExit(4000);
                            }
                        }
                        catch { }

                        try
                        {
                            using (Process px = Process.GetProcessById(pid))
                            {
                                if (!px.HasExited) px.Kill();
                            }
                        }
                        catch { }
                        killedLog.Add(string.Format("{0} (PID {1})", pname, pid));
                    }
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    amb.State = EnvRunState.Stopped;
                    amb.Pid = 0;
                    AtualizarVisualCard(amb);
                    DispararAtualizacaoProcessosAsync();

                    RegistrarUsoFuncionalidade("forçou parada de serviços: " + amb.NomeIni);
                    RegistrarEventoHistoricoMonitoramento("Serviço", amb.NomeIni,
                        string.Format("Forçar parada de serviços executado nas portas [{0}]: {1} processo(s)/serviço(s) encerrado(s).", portsLabel, killedLog.Count));

                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        StyledDialog.Info(this, "Forçar parada de serviços", "Operação concluída com aviso.", errMsg);
                    }
                    else if (killedLog.Count == 0)
                    {
                        StyledDialog.Info(this,
                            "Nenhum Processo Encontrado",
                            string.Format("Nenhum processo ativo foi encontrado usando as portas ou a pasta de '{0}'.", amb.NomeIni),
                            "Portas varridas: " + portsLabel);
                    }
                    else
                    {
                        NotificarWindows("Parada Forçada Concluída",
                            string.Format("{0}: {1} processo(s) encerrado(s).", amb.NomeIni, killedLog.Count));
                        StyledDialog.Info(this,
                            "Forçar parada de serviços concluído",
                            string.Format("{0} processo(s)/serviço(s) vinculados a '{1}' foram encerrados.", killedLog.Count, amb.NomeIni),
                            "Portas varridas: " + portsLabel + "\n\nEncerrados:\n• " + string.Join("\n• ", killedLog.Take(20).ToArray()));
                    }
                }));
            });
        }

        private string LocalizarPastaApo(AmbienteInfo amb)
                {
                    if (amb == null) return null;
        
                    
                    string sourcePath = ObterChaveIniQualquerSecao(amb, "SOURCEPATH");
                    if (!string.IsNullOrWhiteSpace(sourcePath))
                    {
                        string spClean = sourcePath.Trim().Trim('"').Trim();
                        if (Directory.Exists(spClean))
                            return NormalizePath(spClean);
        
                        if (!string.IsNullOrEmpty(amb.AppDir))
                        {
                            string combined = Path.Combine(amb.AppDir, spClean.TrimStart('\\', '/'));
                            if (Directory.Exists(combined))
                                return NormalizePath(combined);
        
                            try
                            {
                                string rootDrive = Path.GetPathRoot(amb.AppDir);
                                if (!string.IsNullOrEmpty(rootDrive))
                                {
                                    string combinedDrive = Path.Combine(rootDrive, spClean.TrimStart('\\', '/'));
                                    if (Directory.Exists(combinedDrive))
                                        return NormalizePath(combinedDrive);
                                }
                            }
                            catch { }
                        }
        
                        string rootPathVal = ObterChaveIniQualquerSecao(amb, "ROOTPATH");
                        if (!string.IsNullOrWhiteSpace(rootPathVal))
                        {
                            string rpClean = rootPathVal.Trim().Trim('"').Trim();
                            string combinedRp = Path.Combine(rpClean, spClean.TrimStart('\\', '/'));
                            if (Directory.Exists(combinedRp))
                                return NormalizePath(combinedRp);
        
                            string parentRp = Path.GetDirectoryName(rpClean);
                            if (!string.IsNullOrEmpty(parentRp))
                            {
                                string combinedParentRp = Path.Combine(parentRp, spClean.TrimStart('\\', '/'));
                                if (Directory.Exists(combinedParentRp))
                                    return NormalizePath(combinedParentRp);
                            }
                        }
        
                        if (!string.IsNullOrEmpty(amb.PastaBase))
                        {
                            string combinedPb = Path.Combine(amb.PastaBase, spClean.TrimStart('\\', '/'));
                            if (Directory.Exists(combinedPb))
                                return NormalizePath(combinedPb);
                        }
                    }
        
                    
                    string rpoCustomVal = ObterChaveIniQualquerSecao(amb, "RPOCUSTOM");
                    if (!string.IsNullOrWhiteSpace(rpoCustomVal))
                    {
                        string rcClean = rpoCustomVal.Trim().Trim('"').Trim();
                        string dirRc = Path.GetDirectoryName(rcClean);
                        if (!string.IsNullOrEmpty(dirRc) && Directory.Exists(dirRc))
                            return NormalizePath(dirRc);
                    }
        
                    
                    if (!string.IsNullOrEmpty(amb.AppDir))
                    {
                        string directApo = Path.Combine(amb.AppDir, "apo");
                        if (Directory.Exists(directApo))
                            return NormalizePath(directApo);
        
                        DirectoryInfo cur = new DirectoryInfo(amb.AppDir);
                        for (int i = 0; i < 4 && cur != null; i++)
                        {
                            string candApo = Path.Combine(cur.FullName, "apo");
                            if (Directory.Exists(candApo))
                                return NormalizePath(candApo);
        
                            string candProtheusApo = Path.Combine(cur.FullName, "protheus", "apo");
                            if (Directory.Exists(candProtheusApo))
                                return NormalizePath(candProtheusApo);
        
                            string candDataApo = Path.Combine(cur.FullName, "protheus_data", "apo");
                            if (Directory.Exists(candDataApo))
                                return NormalizePath(candDataApo);
        
                            cur = cur.Parent;
                        }
                    }
        
                    
                    if (!string.IsNullOrEmpty(amb.PastaBase))
                    {
                        string pbApo = Path.Combine(amb.PastaBase, "apo");
                        if (Directory.Exists(pbApo))
                            return NormalizePath(pbApo);
        
                        string pbProtheusApo = Path.Combine(amb.PastaBase, "protheus", "apo");
                        if (Directory.Exists(pbProtheusApo))
                            return NormalizePath(pbProtheusApo);
                    }
        
                    
                    if (!string.IsNullOrEmpty(amb.AppDir) && Directory.Exists(amb.AppDir))
                    {
                        try
                        {
                            if (Directory.GetFiles(amb.AppDir, "*.rpo").Length > 0)
                                return NormalizePath(amb.AppDir);
                        }
                        catch { }
                    }
        
                    return null;
                }

        private string LocalizarRpoBaseAtual(string apoFolder, string preferredName)
                {
                    if (string.IsNullOrEmpty(apoFolder) || !Directory.Exists(apoFolder))
                        return null;
        
                    if (!string.IsNullOrEmpty(preferredName))
                    {
                        string direct = Path.Combine(apoFolder, preferredName);
                        if (File.Exists(direct))
                            return direct;
                    }
        
                    string[] files = Directory.GetFiles(apoFolder, "*.rpo", SearchOption.TopDirectoryOnly);
                    if (files.Length == 0) return null;
        
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileName(files[i]);
                        if (!name.StartsWith("custom", StringComparison.OrdinalIgnoreCase) &&
                            !name.StartsWith("mycustom", StringComparison.OrdinalIgnoreCase) &&
                            !name.StartsWith("tlpp", StringComparison.OrdinalIgnoreCase) &&
                            !name.StartsWith("appserver", StringComparison.OrdinalIgnoreCase))
                        {
                            return files[i];
                        }
                    }
        
                    return files[0];
                }

        private string SanitizePathName(string name)
                {
                    if (string.IsNullOrEmpty(name)) return "ambiente";
                    char[] invalids = Path.GetInvalidFileNameChars();
                    StringBuilder sb = new StringBuilder();
                    foreach (char c in name)
                    {
                        if (Array.IndexOf(invalids, c) < 0 && c != ' ' && c != '.' && c != ':')
                            sb.Append(c);
                        else
                            sb.Append('_');
                    }
                    return sb.ToString().Trim('_');
                }

        private string ObterPastaD1AppData(AmbienteInfo amb)
                {
                    string hash = Math.Abs((amb.AppDir ?? "").ToLowerInvariant().GetHashCode()).ToString("X8");
                    string safeName = SanitizePathName(amb.NomeIni) + "_" + hash;
                    string path = Path.Combine(_appDataDir, "d1", safeName);
                    if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                    return path;
                }

        private string ObterPastaNormalAppData(AmbienteInfo amb)
                {
                    string hash = Math.Abs((amb.AppDir ?? "").ToLowerInvariant().GetHashCode()).ToString("X8");
                    string safeName = SanitizePathName(amb.NomeIni) + "_" + hash;
                    string path = Path.Combine(_appDataDir, "normal", safeName);
                    if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                    return path;
                }

        private string DetectarVersaoDiagnosticsJson(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return null;
        
                    string[] candidatePaths = new string[]
                    {
                        Path.Combine(amb.AppDir, "tec", "appserver", "diagnostics.json"),
                        Path.Combine(amb.AppDir, "diagnostics.json"),
                        !string.IsNullOrEmpty(amb.ExePath) ? Path.Combine(Path.GetDirectoryName(amb.ExePath), "tec", "appserver", "diagnostics.json") : null,
                        !string.IsNullOrEmpty(amb.ExePath) ? Path.Combine(Path.GetDirectoryName(amb.ExePath), "diagnostics.json") : null,
                        Directory.GetParent(amb.AppDir) != null ? Path.Combine(Directory.GetParent(amb.AppDir).FullName, "tec", "appserver", "diagnostics.json") : null
                    };
        
                    foreach (string path in candidatePaths)
                    {
                        if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                        try
                        {
                            string json = File.ReadAllText(path);
                            var match = System.Text.RegularExpressions.Regex.Match(json, @"""app_environment""\s*:\s*""([^""]+)""", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            if (match.Success)
                            {
                                string val = match.Groups[1].Value.Replace("_", ".");
                                if (val.Contains("2310")) return "12.1.2310";
                                if (val.Contains("2410")) return "12.1.2410";
                                if (val.Contains("2510")) return "12.1.2510";
                                if (val.Contains("2610")) return "12.1.2610";
                                return val;
                            }
                        }
                        catch { }
                    }
                    return null;
                }

        private static void ConfigurarProtocoloTls()
                {
                    try
                    {
                        System.Net.ServicePointManager.Expect100Continue = true;
                        System.Net.ServicePointManager.SecurityProtocol =
                            (System.Net.SecurityProtocolType)3072 |
                            (System.Net.SecurityProtocolType)768 |
                            (System.Net.SecurityProtocolType)12288;
                    }
                    catch
                    {
                        try
                        {
                            System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072;
                        }
                        catch { }
                    }
                }

        private static string FormatarTamanhoRpo(long bytes)
                {
                    if (bytes <= 0) return "0 KB";
                    long kb = (bytes + 1023) / 1024;
                    if (kb >= 1024)
                        return string.Format("{0:N1} MB ({1:N0} KB)", bytes / (1024.0 * 1024.0), kb);
                    return string.Format("{0:N0} KB", kb);
                }

        private static string CriarBackupEmPastaOld(string sourceFile, string parentFolder, string backupFolderName)
                {
                    if (string.IsNullOrEmpty(sourceFile) || !File.Exists(sourceFile) || string.IsNullOrEmpty(parentFolder))
                        return null;

                    string backupDir = Path.Combine(parentFolder, backupFolderName);
                    if (!Directory.Exists(backupDir))
                        Directory.CreateDirectory(backupDir);

                    string baseName = Path.GetFileNameWithoutExtension(sourceFile);
                    string ext = Path.GetExtension(sourceFile);
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string backupPath = Path.Combine(backupDir, string.Format("{0}_{1}{2}", baseName, stamp, ext));
                    File.Copy(sourceFile, backupPath, true);
                    return backupPath;
                }

        private void MarcarNecessitaReinicio(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrEmpty(amb.AppDir)) return;
                    _envsNeedingRestart.Add(amb.AppDir);
                    RenderizarCards();
                }

        private void AlternarEstadoD1(AmbienteInfo amb, Button btnD1)
                {
                    try
                    {
                        string apoFolder = LocalizarPastaApo(amb);
                        if (string.IsNullOrEmpty(apoFolder) || !Directory.Exists(apoFolder))
                        {
                            StyledDialog.Info(this, "TOTVSHub", "Não foi possível localizar o diretório de repositórios (/apo) deste ambiente.");
                            return;
                        }

                        string normalFolder = ObterPastaNormalAppData(amb);
                        string d1Folder = ObterPastaD1AppData(amb);

                        string legacyD1 = Path.Combine(apoFolder, "totvshub_d1");
                        if (Directory.Exists(legacyD1))
                        {
                            try
                            {
                                foreach (string f in Directory.GetFiles(legacyD1))
                                {
                                    string dest = Path.Combine(d1Folder, Path.GetFileName(f));
                                    if (!File.Exists(dest)) File.Move(f, dest);
                                }
                                Directory.Delete(legacyD1, true);
                            }
                            catch { }
                        }

                        string legacyNormal = Path.Combine(apoFolder, "totvshub_normal");
                        if (Directory.Exists(legacyNormal))
                        {
                            try
                            {
                                foreach (string f in Directory.GetFiles(legacyNormal))
                                {
                                    string dest = Path.Combine(normalFolder, Path.GetFileName(f));
                                    if (!File.Exists(dest)) File.Move(f, dest);
                                }
                                Directory.Delete(legacyNormal, true);
                            }
                            catch { }
                        }

                        bool isCurrentlyActive = ObterD1Ativos().Contains(amb.AppDir);

                        if (isCurrentlyActive)
                        {
                            string[] normalFiles = Directory.GetFiles(normalFolder, "*.rpo");
                            if (normalFiles.Length == 0)
                            {
                                StyledDialog.Info(this, "TOTVSHub", "Não há arquivo de RPO padrão de backup no armazenamento do TOTVSHub para restaurar.");
                                return;
                            }

                            string normalRpoSource = normalFiles[0];
                            string normalFileName = Path.GetFileName(normalRpoSource);
                            string targetInApo = Path.Combine(apoFolder, normalFileName);

                            if (File.Exists(targetInApo))
                            {
                                try { File.Delete(targetInApo); } catch { }
                            }

                            File.Copy(normalRpoSource, targetInApo, true);

                            ObterD1Ativos().Remove(amb.AppDir);
                            SalvarD1Ativos();

                            UiTheme.ApplyRpoButtonStyle(btnD1, false);
                            btnD1.ToolTip = "D-1 Inativo (Clique para ativar D-1)";
                            MarcarNecessitaReinicio(amb);
                            RegistrarUsoFuncionalidade("desativou D-1");
                            RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, "D-1 desativado e RPO padrão restaurado.");
                            NotificarWindows("D-1 Desativado", string.Format("RPO padrão restaurado em {0}.", amb.NomeIni));
                        }
                        else
                        {
                            string[] d1Files = Directory.GetFiles(d1Folder, "*.rpo");

                            if (d1Files.Length == 0)
                            {
                                PerguntarBaixarOuInformarD1(amb, true);
                                return;
                            }

                            string d1SourcePath = d1Files[0];
                            string d1FileName = Path.GetFileName(d1SourcePath);

                            string currentRpoInApo = LocalizarRpoBaseAtual(apoFolder, d1FileName);
                            if (!string.IsNullOrEmpty(currentRpoInApo))
                            {
                                string normalTargetPath = Path.Combine(normalFolder, Path.GetFileName(currentRpoInApo));
                                if (!File.Exists(normalTargetPath))
                                    File.Copy(currentRpoInApo, normalTargetPath, true);
                            }

                            string activeTargetPath = Path.Combine(apoFolder, d1FileName);
                            File.Copy(d1SourcePath, activeTargetPath, true);

                            ObterD1Ativos().Add(amb.AppDir);
                            SalvarD1Ativos();

                            UiTheme.ApplyRpoButtonStyle(btnD1, true);
                            btnD1.ToolTip = "D-1 Ativo (Clique para desativar e restaurar RPO padrão)";
                            MarcarNecessitaReinicio(amb);
                            RegistrarUsoFuncionalidade("ativou D-1");
                            RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, "Repositório D-1 ativado na pasta /apo.");
                            NotificarWindows("D-1 Ativado", string.Format("Repositório D-1 ativado em {0}.", amb.NomeIni));
                        }
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "TOTVSHub", "Erro ao alterar RPO D-1: " + ex.Message + "\n\nSe o ambiente TOTVS estiver em execução, encerre-o antes de alterar os arquivos RPO.");
                    }
                }

        private static void CopiarArquivoComProgresso(string origem, string destino, Action<long, long> onProgress)
                {
                    long totalBytes = new FileInfo(origem).Length;
                    long copied = 0;
                    Stopwatch sw = Stopwatch.StartNew();
                    long lastTick = -1000;
                    byte[] buffer = new byte[4 * 1024 * 1024]; // 4 MB

                    using (FileStream fsIn = new FileStream(origem, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length))
                    using (FileStream fsOut = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length))
                    {
                        int read;
                        while ((read = fsIn.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            fsOut.Write(buffer, 0, read);
                            copied += read;
                            if (onProgress != null)
                            {
                                long nowMs = sw.ElapsedMilliseconds;
                                if (nowMs - lastTick >= 100 || copied >= totalBytes)
                                {
                                    lastTick = nowMs;
                                    onProgress(copied, totalBytes);
                                }
                            }
                        }
                    }
                }

        private bool AnexarD1Manualmente(AmbienteInfo amb, bool atualizarBase, Window ownerDlg = null, string preselectedFilePath = null, string initialSuggestedPath = null)
                {
                    if (amb == null) return false;

                    string chosenPath = preselectedFilePath;
                    if (string.IsNullOrWhiteSpace(chosenPath) || !File.Exists(chosenPath))
                    {
                        Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
                        dlg.Title = "Selecionar arquivo D-1 (.rpo) para " + amb.NomeIni;
                        dlg.Filter = "Arquivos RPO (*.rpo)|*.rpo";
                        dlg.CheckFileExists = true;

                        if (!string.IsNullOrWhiteSpace(initialSuggestedPath) && File.Exists(initialSuggestedPath))
                        {
                            try
                            {
                                dlg.InitialDirectory = Path.GetDirectoryName(initialSuggestedPath);
                                dlg.FileName = Path.GetFileName(initialSuggestedPath);
                            }
                            catch { }
                        }
                        else
                        {
                            string downloadsDir = Path.Combine(
                                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                "Downloads");
                            if (Directory.Exists(downloadsDir))
                                dlg.InitialDirectory = downloadsDir;
                        }

                        if (dlg.ShowDialog(ownerDlg ?? this) != true || string.IsNullOrEmpty(dlg.FileName) || !File.Exists(dlg.FileName))
                            return false;

                        chosenPath = dlg.FileName;
                    }

                    bool d1JaAtivo = ObterD1Ativos().Contains(amb.AppDir);
                    bool aplicarNaBase = atualizarBase || d1JaAtivo;

                    Window progDlg = new Window();
                    progDlg.Title = "Aplicando D-1 - " + amb.NomeIni;
                    progDlg.Icon = TotvsLogo.CreateTotvsWindowImageSource(_cachedSvgPath);
                    progDlg.Owner = ownerDlg ?? this;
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
                    progTitle.Text = "Processando D-1 para " + amb.NomeIni;
                    progTitle.Foreground = UiTheme.TextPrimary;
                    progTitle.FontSize = 15;
                    progTitle.FontWeight = FontWeights.Bold;
                    progTitle.Margin = new Thickness(0, 0, 0, 10);
                    progStack.Children.Add(progTitle);

                    TextBlock progStep = new TextBlock();
                    progStep.Text = "Preparando cópia do arquivo D-1...";
                    progStep.Foreground = UiTheme.AccentLightBlue;
                    progStep.FontSize = 12;
                    progStep.TextWrapping = TextWrapping.Wrap;
                    progStep.Margin = new Thickness(0, 0, 0, 10);
                    progStack.Children.Add(progStep);

                    ProgressBar progBar = new ProgressBar();
                    progBar.Height = 10;
                    progBar.Minimum = 0;
                    progBar.Maximum = 100;
                    progBar.Value = 0;
                    progBar.Foreground = UiTheme.AccentLightBlue;
                    progStack.Children.Add(progBar);

                    progOuter.Child = progStack;
                    progDlg.Content = progOuter;

                    bool opSuccess = false;
                    bool baseAtualizada = false;
                    string opError = null;
                    string finalFileName = Path.GetFileName(chosenPath);
                    long fileBytes = 0;

                    Action<string, double> setProgress = delegate(string msg, double pct)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            progStep.Text = msg;
                            progBar.IsIndeterminate = false;
                            progBar.Value = Math.Max(0, Math.Min(100, pct));
                        }));
                    };

                    progDlg.Loaded += delegate
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                string targetDir = ObterPastaD1AppData(amb);
                                if (!Directory.Exists(targetDir))
                                    Directory.CreateDirectory(targetDir);

                                string apoFolder = aplicarNaBase ? LocalizarPastaApo(amb) : null;
                                bool canApplyApo = aplicarNaBase && !string.IsNullOrEmpty(apoFolder) && Directory.Exists(apoFolder);
                                string currentRpoInApo = canApplyApo ? LocalizarRpoBaseAtual(apoFolder, "tttm120.rpo") : null;

                                string normalizedName = Path.GetFileName(chosenPath);
                                if (!string.IsNullOrEmpty(currentRpoInApo))
                                {
                                    normalizedName = Path.GetFileName(currentRpoInApo);
                                }
                                else if (normalizedName.StartsWith("tttm120_", StringComparison.OrdinalIgnoreCase))
                                {
                                    normalizedName = "tttm120.rpo";
                                }
                                finalFileName = normalizedName;

                                string destInAppData = Path.Combine(targetDir, finalFileName);
                                bool sameAsAppData = string.Equals(Path.GetFullPath(chosenPath), Path.GetFullPath(destInAppData), StringComparison.OrdinalIgnoreCase);

                                if (!sameAsAppData)
                                {
                                    foreach (string oldRpo in Directory.GetFiles(targetDir, "*.rpo"))
                                    {
                                        if (!string.Equals(Path.GetFullPath(oldRpo), Path.GetFullPath(chosenPath), StringComparison.OrdinalIgnoreCase))
                                        {
                                            try { File.Delete(oldRpo); } catch { }
                                        }
                                    }

                                    string tmpDest = destInAppData + ".copying";
                                    CopiarArquivoComProgresso(chosenPath, tmpDest, delegate(long done, long tot)
                                    {
                                        double pct = tot > 0 ? (done * 100.0) / tot : 0;
                                        string label = canApplyApo ? "Etapa 1/3: Salvando no repositório D-1" : "Salvando no repositório D-1";
                                        setProgress(string.Format("{0}: {1:0}% ({2} / {3})", label, pct, FormatarTamanhoRpo(done), FormatarTamanhoRpo(tot)), pct);
                                    });
                                    if (File.Exists(destInAppData))
                                    {
                                        try { File.Delete(destInAppData); } catch { }
                                    }
                                    File.Move(tmpDest, destInAppData);
                                }

                                fileBytes = new FileInfo(destInAppData).Length;

                                if (canApplyApo)
                                {
                                    string normalFolder = ObterPastaNormalAppData(amb);
                                    if (!string.IsNullOrEmpty(currentRpoInApo) && File.Exists(currentRpoInApo))
                                    {
                                        if (!d1JaAtivo)
                                        {
                                            string normalTargetPath = Path.Combine(normalFolder, Path.GetFileName(currentRpoInApo));
                                            if (!File.Exists(normalTargetPath))
                                            {
                                                CopiarArquivoComProgresso(currentRpoInApo, normalTargetPath, delegate(long done, long tot)
                                                {
                                                    double pct = tot > 0 ? (done * 100.0) / tot : 0;
                                                    setProgress(string.Format("Etapa 2/3: Salvando RPO padrão original: {0:0}% ({1} / {2})", pct, FormatarTamanhoRpo(done), FormatarTamanhoRpo(tot)), pct);
                                                });
                                            }
                                        }

                                        string backupDir = Path.Combine(apoFolder, "totvshub_rpo_old");
                                        if (!Directory.Exists(backupDir))
                                            Directory.CreateDirectory(backupDir);
                                        string baseName = Path.GetFileNameWithoutExtension(currentRpoInApo);
                                        string ext = Path.GetExtension(currentRpoInApo);
                                        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                                        string backupPath = Path.Combine(backupDir, string.Format("{0}_{1}{2}", baseName, stamp, ext));

                                        CopiarArquivoComProgresso(currentRpoInApo, backupPath, delegate(long done, long tot)
                                        {
                                            double pct = tot > 0 ? (done * 100.0) / tot : 0;
                                            setProgress(string.Format("Etapa 2/3: Criando backup em totvshub_rpo_old: {0:0}% ({1} / {2})", pct, FormatarTamanhoRpo(done), FormatarTamanhoRpo(tot)), pct);
                                        });
                                    }

                                    string activeTarget = Path.Combine(apoFolder, finalFileName);
                                    CopiarArquivoComProgresso(destInAppData, activeTarget, delegate(long done, long tot)
                                    {
                                        double pct = tot > 0 ? (done * 100.0) / tot : 0;
                                        setProgress(string.Format("Etapa 3/3: Aplicando D-1 na pasta /apo: {0:0}% ({1} / {2})", pct, FormatarTamanhoRpo(done), FormatarTamanhoRpo(tot)), pct);
                                    });
                                    baseAtualizada = true;
                                }

                                opSuccess = true;
                            }
                            catch (Exception ex)
                            {
                                opError = ex.Message;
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

                    if (opSuccess)
                    {
                        if (baseAtualizada)
                        {
                            ObterD1Ativos().Add(amb.AppDir);
                            SalvarD1Ativos();
                            MarcarNecessitaReinicio(amb);
                        }

                        RegistrarUsoFuncionalidade("atualizou D-1");
                        RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, string.Format("D-1 ({0}) atualizado na pasta do ambiente.", finalFileName));
                        NotificarWindows("D-1 Atualizado", string.Format("D-1 ({0}) salvo em {1}.", finalFileName, amb.NomeIni));

                        StyledDialog.Info(
                            ownerDlg ?? this,
                            "D-1 Aplicado com Sucesso",
                            string.Format("Arquivo \"{0}\" ({1}) salvo no repositório D-1 de {2}.", finalFileName, FormatarTamanhoRpo(fileBytes), amb.NomeIni),
                            baseAtualizada ? "O RPO ativo da base também foi atualizado (backup salvo em totvshub_rpo_old)." : "Clique no botão de calendário (D-1) no card para ativá-lo.");
                        return true;
                    }
                    else
                    {
                        StyledDialog.Info(ownerDlg ?? this, "Erro ao Informar D-1", "Não foi possível copiar o arquivo RPO selecionado.", opError ?? "Erro desconhecido.");
                        return false;
                    }
                }

        private void ResolverCaminhosRpoCustom(
                    AmbienteInfo amb,
                    out string baseDir,
                    out string customFolder,
                    out string activePath,
                    out string savedPath,
                    out string customFileName)
                {
                    baseDir = null;
                    customFolder = null;
                    activePath = null;
                    savedPath = null;
                    customFileName = "custom.rpo";

                    if (amb == null) return;

                    List<string> candidateDirs = new List<string>();
                    string rpoCustomVal = ObterChaveIniQualquerSecao(amb, "RPOCUSTOM");
                    if (!string.IsNullOrWhiteSpace(rpoCustomVal))
                    {
                        string rcClean = rpoCustomVal.Trim().Trim('"').Trim();
                        string fn = Path.GetFileName(rcClean);
                        if (!string.IsNullOrEmpty(fn))
                            customFileName = fn;

                        string rcDir = Path.GetDirectoryName(rcClean);
                        if (!string.IsNullOrEmpty(rcDir))
                        {
                            if (Directory.Exists(rcDir))
                                candidateDirs.Add(NormalizePath(rcDir));
                            else if (!string.IsNullOrEmpty(amb.AppDir))
                            {
                                string comb = Path.Combine(amb.AppDir, rcDir.TrimStart('\\', '/'));
                                if (Directory.Exists(comb))
                                    candidateDirs.Add(NormalizePath(comb));
                            }
                        }
                    }

                    string apoFolder = LocalizarPastaApo(amb);
                    if (!string.IsNullOrEmpty(apoFolder) && Directory.Exists(apoFolder))
                    {
                        string normApo = NormalizePath(apoFolder);
                        if (!candidateDirs.Any(d => string.Equals(d, normApo, StringComparison.OrdinalIgnoreCase)))
                            candidateDirs.Add(normApo);
                    }

                    if (!string.IsNullOrEmpty(amb.AppDir) && Directory.Exists(amb.AppDir))
                    {
                        string normApp = NormalizePath(amb.AppDir);
                        if (!candidateDirs.Any(d => string.Equals(d, normApp, StringComparison.OrdinalIgnoreCase)))
                            candidateDirs.Add(normApp);
                    }

                    if (candidateDirs.Count == 0) return;

                    // 1. Prioriza a pasta que possui arquivo custom ativo com tamanho > 0 bytes
                    string bestNonZeroDir = null;
                    long bestNonZeroBytes = 0;
                    string bestNonZeroFile = null;

                    foreach (string dir in candidateDirs)
                    {
                        string[] namesToTry = string.Equals(customFileName, "custom.rpo", StringComparison.OrdinalIgnoreCase)
                            ? new string[] { customFileName }
                            : new string[] { customFileName, "custom.rpo" };

                        foreach (string nm in namesToTry)
                        {
                            string p = Path.Combine(dir, nm);
                            if (File.Exists(p))
                            {
                                try
                                {
                                    long len = new FileInfo(p).Length;
                                    if (len > bestNonZeroBytes)
                                    {
                                        bestNonZeroBytes = len;
                                        bestNonZeroDir = dir;
                                        bestNonZeroFile = nm;
                                    }
                                }
                                catch { }
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(bestNonZeroDir))
                    {
                        baseDir = bestNonZeroDir;
                        customFileName = bestNonZeroFile;
                    }
                    else
                    {
                        // 2. Se nao houver ativo > 0KB, prioriza pasta que possui backup em totvshub_customrpo
                        foreach (string dir in candidateDirs)
                        {
                            string cf = Path.Combine(dir, "totvshub_customrpo");
                            if (Directory.Exists(cf))
                            {
                                try
                                {
                                    if (Directory.GetFiles(cf, "*.rpo").Length > 0)
                                    {
                                        baseDir = dir;
                                        break;
                                    }
                                }
                                catch { }
                            }
                        }

                        // 3. Caso contrario, verifica se alguma pasta possui custom.rpo (mesmo 0KB) ou usa a primeira candidata
                        if (string.IsNullOrEmpty(baseDir))
                        {
                            foreach (string dir in candidateDirs)
                            {
                                if (File.Exists(Path.Combine(dir, customFileName)) || File.Exists(Path.Combine(dir, "custom.rpo")))
                                {
                                    baseDir = dir;
                                    break;
                                }
                            }
                        }

                        if (string.IsNullOrEmpty(baseDir))
                            baseDir = candidateDirs[0];
                    }

                    customFolder = Path.Combine(baseDir, "totvshub_customrpo");
                    activePath = Path.Combine(baseDir, customFileName);
                    if (!File.Exists(activePath) && File.Exists(Path.Combine(baseDir, "custom.rpo")))
                    {
                        customFileName = "custom.rpo";
                        activePath = Path.Combine(baseDir, customFileName);
                    }

                    if (Directory.Exists(customFolder))
                    {
                        string exactSaved = Path.Combine(customFolder, customFileName);
                        if (File.Exists(exactSaved))
                        {
                            savedPath = exactSaved;
                        }
                        else
                        {
                            try
                            {
                                string[] inCustom = Directory.GetFiles(customFolder, "*.rpo");
                                if (inCustom.Length > 0)
                                {
                                    savedPath = inCustom[0];
                                    if (!File.Exists(activePath))
                                    {
                                        customFileName = Path.GetFileName(savedPath);
                                        activePath = Path.Combine(baseDir, customFileName);
                                    }
                                }
                            }
                            catch { }
                        }
                    }

                    if (string.IsNullOrEmpty(savedPath))
                        savedPath = Path.Combine(customFolder, customFileName);
                }

        private bool VerificarRpoCustomAtivo(AmbienteInfo amb)
                {
                    try
                    {
                        string baseDir, customFolder, activePath, savedPath, customFileName;
                        ResolverCaminhosRpoCustom(amb, out baseDir, out customFolder, out activePath, out savedPath, out customFileName);

                        bool activeExists = !string.IsNullOrEmpty(activePath) && File.Exists(activePath);
                        long activeBytes = activeExists ? new FileInfo(activePath).Length : 0;
                        bool savedExists = !string.IsNullOrEmpty(savedPath) && File.Exists(savedPath);

                        // Se existir arquivo em totvshub_customrpo e o vigente estiver com 0KB (gerado pelo appserver), considera DESATIVADO
                        if (savedExists && (!activeExists || activeBytes == 0))
                            return false;

                        if (activeExists && activeBytes > 0)
                            return true;
                    }
                    catch { }
                    return false;
                }

        private string ObterTamanhoCustomRpoFormatado(AmbienteInfo amb)
                {
                    try
                    {
                        string baseDir, customFolder, activePath, savedPath, customFileName;
                        ResolverCaminhosRpoCustom(amb, out baseDir, out customFolder, out activePath, out savedPath, out customFileName);

                        bool activeExists = !string.IsNullOrEmpty(activePath) && File.Exists(activePath);
                        long activeBytes = activeExists ? new FileInfo(activePath).Length : 0;
                        bool savedExists = !string.IsNullOrEmpty(savedPath) && File.Exists(savedPath);
                        long savedBytes = savedExists ? new FileInfo(savedPath).Length : 0;

                        if (activeExists && activeBytes > 0)
                            return FormatarTamanhoRpo(activeBytes);

                        if (savedExists)
                            return FormatarTamanhoRpo(savedBytes) + " no backup";

                        if (activeExists)
                            return "0 KB";
                    }
                    catch { }
                    return "-";
                }

        private void AlternarEstadoRpoCustom(AmbienteInfo amb, Button btnCustom, TextBlock lblSize)
                {
                    try
                    {
                        string baseDir, customFolder, activePath, savedPath, customFileName;
                        ResolverCaminhosRpoCustom(amb, out baseDir, out customFolder, out activePath, out savedPath, out customFileName);

                        if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir))
                        {
                            StyledDialog.Info(this, "TOTVSHub", "Não foi possível localizar o diretório de repositórios (/apo) deste ambiente.");
                            return;
                        }

                        bool activeExists = !string.IsNullOrEmpty(activePath) && File.Exists(activePath);
                        long activeBytes = activeExists ? new FileInfo(activePath).Length : 0;
                        bool savedExists = !string.IsNullOrEmpty(savedPath) && File.Exists(savedPath);
                        long savedBytes = savedExists ? new FileInfo(savedPath).Length : 0;

                        bool isActive = (activeExists && activeBytes > 0);

                        if (isActive)
                        {
                            // Caso ja exista algo em totvshub_customrpo E tambem exista um arquivo > 0KB fora da pasta:
                            // avisa que vai sobrescrever mostrando os dois arquivos e seus pesos
                            if (savedExists)
                            {
                                string aviso = "Já existe um RPOCustom guardado em totvshub_customrpo e também há um arquivo ativo fora da pasta.\n\nDesativar agora irá SOBRESCREVER o arquivo guardado:";
                                string detalhes = string.Format(
                                    "• Ativo (fora da pasta): {0} — {1}\n• Guardado (totvshub_customrpo): {2} — {3}\n\nDeseja continuar e sobrescrever?",
                                    Path.GetFileName(activePath), FormatarTamanhoRpo(activeBytes),
                                    Path.GetFileName(savedPath), FormatarTamanhoRpo(savedBytes));

                                bool confirmOverwrite = StyledDialog.AskYesNo(
                                    this,
                                    "Confirmar Sobrescrita de RPOCustom",
                                    aviso,
                                    detalhes,
                                    "Sobrescrever",
                                    "Cancelar");
                                if (!confirmOverwrite)
                                    return;

                                File.Delete(savedPath);
                            }

                            Directory.CreateDirectory(customFolder);
                            string destSaved = Path.Combine(customFolder, Path.GetFileName(activePath));
                            if (File.Exists(destSaved))
                                File.Delete(destSaved);

                            File.Move(activePath, destSaved);

                            UiTheme.ApplyRpoButtonStyle(btnCustom, false);
                            btnCustom.ToolTip = string.Format("RPOCustom ({0}) - Inativo (Clique para reativar)", ObterTamanhoCustomRpoFormatado(amb));
                            if (lblSize != null)
                                lblSize.Text = ObterTamanhoCustomRpoFormatado(amb);

                            MarcarNecessitaReinicio(amb);
                            RegistrarUsoFuncionalidade("desativou RPOCustom");
                            RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, "RPOCustom movido para backup (totvshub_customrpo).");
                            NotificarWindows("RPOCustom Desativado", string.Format("RPOCustom desativado em {0}.", amb.NomeIni));
                        }
                        else
                        {
                            if (!savedExists)
                            {
                                StyledDialog.Info(this, "TOTVSHub", "Nenhum arquivo RPOCustom válido foi encontrado na pasta ou em totvshub_customrpo para reativar.");
                                return;
                            }

                            // Se existe um arquivo vigente com 0KB (gerado automaticamente pelo appserver), remove-o silenciosamente antes de restaurar
                            if (activeExists && activeBytes == 0)
                            {
                                try { File.Delete(activePath); } catch { }
                            }

                            string restoreDest = Path.Combine(baseDir, Path.GetFileName(savedPath));
                            if (File.Exists(restoreDest))
                                File.Delete(restoreDest);

                            File.Move(savedPath, restoreDest);

                            UiTheme.ApplyRpoButtonStyle(btnCustom, true);
                            btnCustom.ToolTip = string.Format("RPOCustom ({0}) - Ativo (Clique para desativar)", ObterTamanhoCustomRpoFormatado(amb));
                            if (lblSize != null)
                                lblSize.Text = ObterTamanhoCustomRpoFormatado(amb);

                            MarcarNecessitaReinicio(amb);
                            RegistrarUsoFuncionalidade("ativou RPOCustom");
                            RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, "RPOCustom restaurado para a pasta /apo.");
                            NotificarWindows("RPOCustom Ativado", string.Format("RPOCustom ativado em {0}.", amb.NomeIni));
                        }
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "TOTVSHub", "Erro ao alternar RPOCustom: " + ex.Message + "\n\nSe o ambiente TOTVS estiver em execução, encerre-o antes de alterar os arquivos RPO.");
                    }
                }

        private void AtualizarWebAppDll(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrEmpty(amb.AppDir) || !Directory.Exists(amb.AppDir))
                    {
                        StyledDialog.Info(this, "Atualizar WebApp", "Pasta do AppServer não encontrada para este ambiente.");
                        return;
                    }

                    Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
                    dlg.Title = "Selecionar arquivo .dll do WebApp - " + amb.NomeIni;
                    dlg.Filter = "Bibliotecas WebApp (*.dll)|*.dll|Todos os arquivos (*.*)|*.*";
                    dlg.CheckFileExists = true;

                    if (dlg.ShowDialog(this) != true || string.IsNullOrEmpty(dlg.FileName) || !File.Exists(dlg.FileName))
                        return;

                    try
                    {
                        string srcDll = dlg.FileName;
                        string dllName = Path.GetFileName(srcDll);
                        long srcBytes = new FileInfo(srcDll).Length;

                        string targetDir = amb.AppDir;
                        string subWebApp = Path.Combine(amb.AppDir, "webapp");
                        if (Directory.Exists(subWebApp) && (File.Exists(Path.Combine(subWebApp, dllName)) || !File.Exists(Path.Combine(amb.AppDir, dllName))))
                        {
                            targetDir = subWebApp;
                        }

                        string destPath = Path.Combine(targetDir, dllName);
                        bool existsDest = File.Exists(destPath);
                        string extraInfo = existsDest
                            ? string.Format("O arquivo atual ({0}) será salvo em backup na pasta totvshub_webapp_old antes de ser substituído.", FormatarTamanhoRpo(new FileInfo(destPath).Length))
                            : "O arquivo será copiado diretamente para o diretório de destino.";

                        bool confirm = StyledDialog.AskYesNo(
                            this,
                            "Atualizar WebApp",
                            string.Format("Deseja aplicar o arquivo \"{0}\" ({1}) no ambiente {2}?", dllName, FormatarTamanhoRpo(srcBytes), amb.NomeIni),
                            string.Format("Destino: {0}\n\n{1}", destPath, extraInfo),
                            "Atualizar",
                            "Cancelar");

                        if (!confirm) return;

                        if (existsDest)
                        {
                            CriarBackupEmPastaOld(destPath, targetDir, "totvshub_webapp_old");
                        }

                        File.Copy(srcDll, destPath, true);
                        MarcarNecessitaReinicio(amb);
                        RegistrarUsoFuncionalidade("atualizou WebApp");
                        RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, string.Format("WebApp ({0}) atualizado na pasta do AppServer.", dllName));
                        NotificarWindows("WebApp Atualizado", string.Format("{0} atualizado em {1}.", dllName, amb.NomeIni));

                        StyledDialog.Info(
                            this,
                            "WebApp Atualizado",
                            string.Format("Arquivo \"{0}\" atualizado com sucesso em {1}.", dllName, amb.NomeIni),
                            "É necessário reiniciar o serviço para que a nova biblioteca entre em vigor.");
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(
                            this,
                            "Erro ao Atualizar WebApp",
                            "Não foi possível substituir a DLL do WebApp: " + ex.Message,
                            "Se o AppServer estiver em execução, pare o serviço antes de atualizar o arquivo .dll.");
                    }
                }

        private string ObterPastaClientDbAccess()
                {
                    if (_dbAccessConfig == null || string.IsNullOrWhiteSpace(_dbAccessConfig.FolderPath))
                    {
                        try { InicializarDbAccessConfig(); } catch { }
                    }

                    string dbFolder = (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.FolderPath))
                        ? NormalizePath(_dbAccessConfig.FolderPath)
                        : null;

                    if (string.IsNullOrEmpty(dbFolder) || !Directory.Exists(dbFolder))
                        return null;

                    string clientDirect = Path.Combine(dbFolder, "client");
                    if (Directory.Exists(clientDirect))
                        return clientDirect;

                    try
                    {
                        foreach (string sub in Directory.GetDirectories(dbFolder))
                        {
                            if (string.Equals(Path.GetFileName(sub), "client", StringComparison.OrdinalIgnoreCase))
                                return sub;
                        }
                    }
                    catch { }

                    return null;
                }

        private void AtualizarDbApiAppServer(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrEmpty(amb.AppDir) || !Directory.Exists(amb.AppDir))
                    {
                        StyledDialog.Info(this, "Atualizar DBApi", "Pasta do AppServer não encontrada para este ambiente.");
                        return;
                    }

                    string clientDir = ObterPastaClientDbAccess();
                    if (string.IsNullOrEmpty(clientDir) || !Directory.Exists(clientDir))
                    {
                        string dbPathInfo = (_dbAccessConfig != null && !string.IsNullOrWhiteSpace(_dbAccessConfig.FolderPath))
                            ? _dbAccessConfig.FolderPath
                            : "(pasta do DBAccess não configurada)";
                        StyledDialog.Info(
                            this,
                            "Pasta client não encontrada",
                            "Não foi possível localizar a pasta 'client' dentro do diretório do DBAccess.",
                            "Pasta do DBAccess atual: " + dbPathInfo + "\n\nVerifique a pasta do DBAccess em Configurações ou na aba DBAccess.");
                        return;
                    }

                    string[] clientFiles = Directory.GetFiles(clientDir, "*", SearchOption.AllDirectories);
                    if (clientFiles.Length == 0)
                    {
                        StyledDialog.Info(this, "Atualizar DBApi", "A pasta 'client' do DBAccess está vazia.", clientDir);
                        return;
                    }

                    string previewNames = string.Join(", ", clientFiles.Take(6).Select(f => Path.GetFileName(f)).ToArray());
                    if (clientFiles.Length > 6) { int extraF = clientFiles.Length - 6; previewNames += string.Format(" (+{0} {1})", extraF, extraF == 1 ? "arquivo" : "arquivos"); }

                    string runningWarn = amb.State == EnvRunState.Active
                        ? "\n\nATENÇÃO: Este AppServer está em execução. Arquivos em uso (como dbapi.dll) podem ficar bloqueados até o serviço ser parado."
                        : "";

                    bool confirm = StyledDialog.AskYesNo(
                        this,
                        "Atualizar DBApi — " + amb.NomeIni,
                        string.Format("Deseja copiar e sobrescrever {0} {1} da pasta client do DBAccess para '{2}'?", clientFiles.Length, clientFiles.Length == 1 ? "arquivo" : "arquivos", amb.NomeIni),
                        string.Format("• Origem: {0}\n• Destino: {1}\n• Arquivos: {2}{3}", clientDir, amb.AppDir, previewNames, runningWarn),
                        "Atualizar",
                        "Cancelar");
                    if (!confirm) return;

                    try
                    {
                        CopiarDiretorioRecursivo(clientDir, amb.AppDir, true);
                        if (amb.State == EnvRunState.Active)
                            MarcarNecessitaReinicio(amb);

                        RegistrarUsoFuncionalidade("atualizou DBApi");
                        RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, string.Format("DBApi atualizado ({0} arquivo(s) copiados).", clientFiles.Length));
                        NotificarWindows("DBApi Atualizado", string.Format("{0} {1} da pasta client para {2}.", clientFiles.Length, clientFiles.Length == 1 ? "arquivo copiado" : "arquivos copiados", amb.NomeIni));

                        StyledDialog.Info(
                            this,
                            "dbapi Atualizado com Sucesso",
                            string.Format("{0} {1} para o ambiente '{2}'!", clientFiles.Length, clientFiles.Length == 1 ? "arquivo copiado" : "arquivos copiados", amb.NomeIni),
                            string.Format("• Origem: {0}\n• Destino: {1}", clientDir, amb.AppDir));
                    }
                    catch (Exception ex)
                    {
                        NotificarWindows("Erro ao Atualizar DBApi", string.Format("Falha ao atualizar DBApi em {0}.", amb.NomeIni), System.Windows.Forms.ToolTipIcon.Error);
                        StyledDialog.Info(
                            this,
                            "Erro ao Atualizar DBApi",
                            "Não foi possível copiar os arquivos da pasta client para o AppServer: " + ex.Message,
                            "Se o AppServer estiver em execução, pare o serviço antes de atualizar o dbapi.");
                    }
                }

        private static void CopiarDiretorioRecursivo(string origemDir, string destinoDir, bool sobrescrever)
                {
                    if (!Directory.Exists(origemDir)) return;
                    if (!Directory.Exists(destinoDir))
                        Directory.CreateDirectory(destinoDir);

                    foreach (string arquivo in Directory.GetFiles(origemDir))
                    {
                        string destFile = Path.Combine(destinoDir, Path.GetFileName(arquivo));
                        File.Copy(arquivo, destFile, sobrescrever);
                    }

                    foreach (string subDir in Directory.GetDirectories(origemDir))
                    {
                        string destSub = Path.Combine(destinoDir, Path.GetFileName(subDir));
                        CopiarDiretorioRecursivo(subDir, destSub, sobrescrever);
                    }
                }

        private string ObterUltimaPastaBinarioSalva()
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(_lastBinaryDirPrefPath) && File.Exists(_lastBinaryDirPrefPath))
                        {
                            string saved = File.ReadAllText(_lastBinaryDirPrefPath, Encoding.UTF8).Trim();
                            if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved))
                                return saved;
                        }
                    }
                    catch { }
                    return null;
                }

        private void SalvarUltimaPastaBinario(string folderPath)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(_lastBinaryDirPrefPath) && !string.IsNullOrEmpty(folderPath))
                            File.WriteAllText(_lastBinaryDirPrefPath, folderPath.Trim(), Encoding.UTF8);
                    }
                    catch { }
                }

        private void TrocarAtualizarBinario(AmbienteInfo amb)
                {
                    if (amb == null || string.IsNullOrEmpty(amb.AppDir) || !Directory.Exists(amb.AppDir))
                    {
                        StyledDialog.Info(this, "Trocar / Atualizar Binário", "Diretório do AppServer não encontrado para este ambiente.");
                        return;
                    }

                    // Etapa A: Aviso de confirmação informando que o AppServer será derrubado
                    bool confirmStepA = StyledDialog.AskYesNo(
                        this,
                        "Trocar / Atualizar Binário — " + amb.NomeIni,
                        "ATENÇÃO: O serviço/processo do AppServer será derrubado para realizar a troca do binário.",
                        "A pasta atual será renomeada para backup (.old / .old1...) e substituída pela pasta do novo binário, preservando appserver.ini, webapp.dll, pasta webapp, pasta logs e atalho do appserver.exe.\n\nDeseja continuar?",
                        "Continuar",
                        "Cancelar");
                    if (!confirmStepA) return;

                    // Etapa B: Pedir onde está a pasta do novo binário e guardar
                    string lastBinDir = ObterUltimaPastaBinarioSalva();
                    string selectedBinFolder = SelecionarPastaModerna("Selecione a pasta contendo o novo binário do AppServer", lastBinDir);
                    if (string.IsNullOrWhiteSpace(selectedBinFolder))
                        return;
                    string sourceBinDir = NormalizePath(selectedBinFolder);

                    if (string.IsNullOrEmpty(sourceBinDir) || !Directory.Exists(sourceBinDir))
                    {
                        StyledDialog.Info(this, "Pasta Inválida", "A pasta selecionada para o novo binário não existe.");
                        return;
                    }

                    string originalDir = NormalizePath(amb.AppDir);
                    string parentDir = Path.GetDirectoryName(originalDir);
                    string dirBaseName = Path.GetFileName(originalDir);

                    if (string.IsNullOrEmpty(parentDir) || string.IsNullOrEmpty(dirBaseName))
                    {
                        StyledDialog.Info(this, "Diretório Inválido", "Não foi possível identificar o diretório pai do AppServer.");
                        return;
                    }

                    if (string.Equals(sourceBinDir, originalDir, StringComparison.OrdinalIgnoreCase) ||
                        sourceBinDir.StartsWith(originalDir + "\\", StringComparison.OrdinalIgnoreCase) ||
                        originalDir.StartsWith(sourceBinDir + "\\", StringComparison.OrdinalIgnoreCase))
                    {
                        StyledDialog.Info(this, "Pasta Inválida", "A pasta do novo binário não pode ser a mesma pasta (nem subpasta/pasta pai) do AppServer atual.");
                        return;
                    }

                    // Guarda a pasta do novo binário para futuras atualizações
                    SalvarUltimaPastaBinario(sourceBinDir);

                    if (!File.Exists(Path.Combine(sourceBinDir, "appserver.exe")))
                    {
                        bool confirmNoExe = StyledDialog.AskYesNo(
                            this,
                            "Verificar Pasta do Binário",
                            "O arquivo 'appserver.exe' não foi encontrado diretamente na raiz da pasta selecionada.",
                            "Pasta selecionada: " + sourceBinDir + "\n\nTem certeza de que esta é a pasta correta do novo binário?",
                            "Sim, continuar",
                            "Cancelar");
                        if (!confirmNoExe) return;
                    }

                    // Calcula o próximo nome disponível de backup (.old, .old1, .old2, ...)
                    string previewBackupName = dirBaseName + ".old";
                    if (Directory.Exists(Path.Combine(parentDir, previewBackupName)))
                    {
                        int n = 1;
                        while (Directory.Exists(Path.Combine(parentDir, dirBaseName + ".old" + n)))
                            n++;
                        previewBackupName = dirBaseName + ".old" + n;
                    }

                    // Confirmação final antes de derrubar o AppServer e executar a troca
                    bool confirmFinal = StyledDialog.AskYesNo(
                        this,
                        "Confirmar Troca de Binário",
                        string.Format("Confirma derrubar o AppServer '{0}' e aplicar o novo binário agora?", amb.NomeIni),
                        string.Format(
                            "• Novo binário: {0}\n• Destino: {1}\n• Backup anterior: {2}\n• Preservados da pasta anterior: appserver.ini, webapp.dll, pasta webapp, pasta logs e atalho do appserver.exe",
                            sourceBinDir, originalDir, Path.Combine(parentDir, previewBackupName)),
                        "Derrubar e Atualizar",
                        "Cancelar");
                    if (!confirmFinal) return;

                    // Janela de progresso modal leve enquanto executa etapas C..G em background
                    Window progDlg = new Window();
                    progDlg.Title = "Atualizando Binário — " + amb.NomeIni;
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
                    progTitle.Text = "Trocando binário de " + amb.NomeIni;
                    progTitle.Foreground = UiTheme.TextPrimary;
                    progTitle.FontSize = 15;
                    progTitle.FontWeight = FontWeights.Bold;
                    progTitle.Margin = new Thickness(0, 0, 0, 10);
                    progStack.Children.Add(progTitle);

                    TextBlock progStep = new TextBlock();
                    progStep.Text = "Etapa 1/5: Derrubando AppServer...";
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

                    bool fetchUser = _showProcessUser;
                    bool opSuccess = false;
                    string opError = null;
                    string finalBackupDir = null;
                    List<string> restoredItems = new List<string>();

                    progDlg.Loaded += delegate
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            string movedOldDir = null;
                            try
                            {
                                // Etapa C: Derrubar o AppServer
                                setStep("Etapa 1/5: Derrubando serviço/processo do AppServer...");
                                PararPorPidOuServico(amb);
                                Thread.Sleep(1200);
                                if (ColetarPidsAmbiente(amb).Count > 0)
                                {
                                    PararPorPidOuServico(amb);
                                    Thread.Sleep(1000);
                                }

                                // Etapa D: Renomear pasta atual para .old (ou .old1, .old2, ...)
                                setStep("Etapa 2/5: Renomeando pasta atual para backup (.old)...");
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
                                    throw new IOException("Não foi possível renomear a pasta atual do AppServer (" + originalDir + "). Verifique se algum arquivo/terminal ainda está aberto na pasta.", moveEx);

                                // Lembra exatamente a pasta anterior que acabou de ser removida/renomeada
                                movedOldDir = backupDir;
                                finalBackupDir = backupDir;

                                // Etapa E: Copiar novo binário para o local original (sem .old)
                                setStep("Etapa 3/5: Copiando novo binário para " + originalDir + "...");
                                CopiarDiretorioRecursivo(sourceBinDir, originalDir, true);

                                // Etapa F: Restaurar appserver.ini, webapp.dll, pasta webapp, pasta logs e atalho do appserver.exe da pasta imediatamente anterior, sobrescrevendo
                                setStep("Etapa 4/5: Restaurando appserver.ini, webapp, pasta logs e atalho do appserver.exe da versão anterior...");

                                string oldIni = Path.Combine(movedOldDir, "appserver.ini");
                                if (File.Exists(oldIni))
                                {
                                    File.Copy(oldIni, Path.Combine(originalDir, "appserver.ini"), true);
                                    restoredItems.Add("appserver.ini");
                                }

                                string oldWebAppRoot = Path.Combine(movedOldDir, "webapp.dll");
                                if (File.Exists(oldWebAppRoot))
                                {
                                    File.Copy(oldWebAppRoot, Path.Combine(originalDir, "webapp.dll"), true);
                                    restoredItems.Add("webapp.dll");
                                }

                                string oldWebAppDir = Path.Combine(movedOldDir, "webapp");
                                if (Directory.Exists(oldWebAppDir))
                                {
                                    CopiarDiretorioRecursivo(oldWebAppDir, Path.Combine(originalDir, "webapp"), true);
                                    restoredItems.Add("pasta webapp");
                                }

                                string oldLogsDir = Path.Combine(movedOldDir, "logs");
                                if (Directory.Exists(oldLogsDir))
                                {
                                    CopiarDiretorioRecursivo(oldLogsDir, Path.Combine(originalDir, "logs"), true);
                                    restoredItems.Add("pasta logs");
                                }

                                int copiedShortcuts = 0;
                                try
                                {
                                    foreach (string lnkFile in Directory.GetFiles(movedOldDir, "*.lnk", SearchOption.TopDirectoryOnly))
                                    {
                                        string lnkName = Path.GetFileName(lnkFile);
                                        bool isAppServerShortcut = lnkName.IndexOf("appserver", StringComparison.OrdinalIgnoreCase) >= 0;
                                        if (!isAppServerShortcut)
                                        {
                                            try
                                            {
                                                byte[] raw = File.ReadAllBytes(lnkFile);
                                                string asciiTxt = Encoding.ASCII.GetString(raw);
                                                string utf16Txt = Encoding.Unicode.GetString(raw);
                                                if (asciiTxt.IndexOf("appserver.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                    utf16Txt.IndexOf("appserver.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                                                {
                                                    isAppServerShortcut = true;
                                                }
                                            }
                                            catch { }
                                        }
                                        if (isAppServerShortcut)
                                        {
                                            File.Copy(lnkFile, Path.Combine(originalDir, lnkName), true);
                                            copiedShortcuts++;
                                        }
                                    }
                                }
                                catch { }
                                if (copiedShortcuts > 0)
                                {
                                    restoredItems.Add(copiedShortcuts == 1 ? "atalho do appserver.exe" : string.Format("{0} atalhos do appserver.exe", copiedShortcuts));
                                }

                                // Etapa G: Criar arquivo txt atualizado_binario_por_totvs_hub
                                setStep("Etapa 5/5: Gravando registro atualizado_binario_por_totvs_hub.txt...");
                                string markerPath = Path.Combine(originalDir, "atualizado_binario_por_totvs_hub.txt");
                                StringBuilder markerSb = new StringBuilder();
                                markerSb.AppendLine("Binário atualizado automaticamente pelo TOTVSHub");
                                markerSb.AppendLine("Data/Hora: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                                markerSb.AppendLine("Ambiente: " + amb.NomeIni);
                                markerSb.AppendLine("Origem do novo binário: " + sourceBinDir);
                                markerSb.AppendLine("Backup da pasta anterior: " + movedOldDir);
                                markerSb.AppendLine("Arquivos preservados: " + (restoredItems.Count > 0 ? string.Join(", ", restoredItems.ToArray()) : "nenhum encontrado na pasta anterior"));
                                File.WriteAllText(markerPath, markerSb.ToString(), Encoding.UTF8);

                                opSuccess = true;
                            }
                            catch (Exception ex)
                            {
                                opError = ex.Message;

                                // Rollback seguro se a pasta original já foi movida mas falhou durante a cópia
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

                    if (opSuccess)
                    {
                        amb.State = EnvRunState.Stopped;
                        amb.Pid = 0;
                        amb.ProcessUser = null;
                        _envsNeedingRestart.Remove(amb.AppDir);
                        try
                        {
                            if (File.Exists(amb.IniPath))
                                AtualizarDadosIniAmbiente(amb);
                        }
                        catch { }
                        SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser);
                        RecalcularAlertas();
                        RenderizarCards();

                        string preservedTxt = restoredItems.Count > 0
                            ? string.Join(", ", restoredItems.ToArray())
                            : "nenhum dos arquivos opcionais existia na pasta anterior";

                        RegistrarUsoFuncionalidade("trocou binario AppServer");
                        RegistrarEventoHistoricoMonitoramento("Pastas", amb.NomeIni, "Binário do AppServer trocado/atualizado na pasta.");
                        NotificarWindows("Binário Atualizado", string.Format("Binário de {0} atualizado com sucesso.", amb.NomeIni));

                        StyledDialog.Info(
                            this,
                            "Binário Atualizado com Sucesso",
                            string.Format("O binário de '{0}' foi atualizado com sucesso!", amb.NomeIni),
                            string.Format(
                                "• Backup anterior: {0}\n• Nova pasta ativa: {1}\n• Restaurados: {2}\n• Registro criado: atualizado_binario_por_totvs_hub.txt",
                                finalBackupDir, originalDir, preservedTxt));
                    }
                    else
                    {
                        SincronizarEstadoProcessosEServicos(new List<AmbienteInfo> { amb }, fetchUser);
                        AtualizarResumoEVisualCards();
                        NotificarWindows("Erro ao Trocar Binário", string.Format("Falha ao atualizar binário de {0}.", amb.NomeIni), System.Windows.Forms.ToolTipIcon.Error);

                        StyledDialog.Info(
                            this,
                            "Falha ao Trocar Binário",
                            "Ocorreu um erro durante a atualização do binário:",
                            opError ?? "Erro desconhecido.");
                    }
                }
        private void CopiarDadosCardParaClipboard(AmbienteInfo amb)
                {
                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine(string.Format("Ambiente: {0}", amb.NomeIni));
                        sb.AppendLine(string.Format("Status: {0}", amb.State));
                        if (amb.Pid > 0)
                        {
                            sb.AppendLine(string.Format("PID: {0} ({1})", amb.Pid, amb.RunningAsService ? "Serviço" : "Console"));
                            if (!string.IsNullOrEmpty(amb.ProcessUser))
                                sb.AppendLine(string.Format("Usuário: {0}", amb.ProcessUser));
                        }
                        sb.AppendLine(string.Format("Caminho: {0}", amb.AppDir));
                        if (!string.IsNullOrEmpty(amb.WebAppPort))
                            sb.AppendLine(string.Format("WebApp: {0}", amb.WebAppPort));
                        if (!string.IsNullOrEmpty(amb.TcpPort))
                            sb.AppendLine(string.Format("TCP: {0}", amb.TcpPort));
                        if (!string.IsNullOrEmpty(amb.RestPort))
                            sb.AppendLine(string.Format("REST: {0}", amb.RestPort));
                        if (!string.IsNullOrEmpty(amb.WebServicesPort))
                            sb.AppendLine(string.Format("WebServices: {0}", amb.WebServicesPort));
                        if (!string.IsNullOrEmpty(amb.SpecialKey))
                            sb.AppendLine(string.Format("SpecialKey: {0}", amb.SpecialKey));
                        if (!string.IsNullOrEmpty(amb.DBAlias))
                            sb.AppendLine(string.Format("DBAlias: {0}", amb.DBAlias));
                        if (!string.IsNullOrEmpty(amb.DBPort))
                            sb.AppendLine(string.Format("DBPort: {0}", amb.DBPort));
        
                        string nota;
                        if (_cardNotes.TryGetValue(amb.AppDir, out nota) && !string.IsNullOrWhiteSpace(nota))
                            sb.AppendLine(string.Format("Comentário: {0}", nota));
        
                        bool d1 = ObterD1Ativos().Contains(amb.AppDir);
                        sb.AppendLine(string.Format("D-1: {0}", d1 ? "Ativo" : "Inativo"));
        
                        bool custom = VerificarRpoCustomAtivo(amb);
                        sb.AppendLine(string.Format("RPOCustom: {0}", custom ? "Ativo" : "Inativo"));
        
                        Clipboard.SetDataObject(sb.ToString().TrimEnd(), true);
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "TOTVSHub", "Erro ao copiar dados para a área de transferência: " + ex.Message);
                    }
                }

        private void AbrirNoExplorer(string path)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(path)) return;
                        path = path.Trim().Trim('"');
        
                        if (Directory.Exists(path))
                        {
                            Process.Start("explorer.exe", path);
                        }
                        else if (File.Exists(path))
                        {
                            Process.Start("explorer.exe", "/select,\"" + path + "\"");
                        }
                        else
                        {
                            string parent = Path.GetDirectoryName(path);
                            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                                Process.Start("explorer.exe", parent);
                            else
                                StyledDialog.Info(this, "TOTVSHub", "Caminho não encontrado no sistema: " + path);
                        }
                    }
                    catch (Exception ex)
                    {
                        StyledDialog.Info(this, "TOTVSHub", "Erro ao abrir o Windows Explorer: " + ex.Message);
                    }
                }
    }
}
