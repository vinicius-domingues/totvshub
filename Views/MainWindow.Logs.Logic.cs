using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private HubActiveTab _previousTabBeforeLogs = HubActiveTab.Ambientes;
        private DispatcherTimer _logsRefreshTimer;
        private string _activeLogFilePath;
        private string _activeLogFolderPath;
        private string _activeLogServiceOrigin;
        private string _activeLogTypeHint;
        private Border _logTabsHost;
        private Dictionary<string, List<string>> _customMonitoredLogs;
        private int _activeLogPid;
        private bool _activeLogAutoScroll = true;
        private long _activeLogLastFileLength = 0;
        private TextBox _logsConsoleTextBox;
        private TextBlock _logsBreadcrumbSub;
        private TextBlock _logCardCpuValue;
        private TextBlock _logCardRamValue;
        private TextBlock _logCardStatusValue;
        private TextBlock _logCardSizeValue;
        private Canvas _cpuSparklineCanvas;
        private Canvas _ramSparklineCanvas;
        private TextBox _logSearchBox;

        private List<double> _cpuHistory = new List<double>();
        private List<double> _ramHistory = new List<double>();
        private const int MaxHistorySamples = 30;

        private TimeSpan _activeLogLastCpuTime = TimeSpan.Zero;
        private DateTime _activeLogLastCpuSample = DateTime.MinValue;
        private string _cachedFullLogContent = "";
        private string _logQuickChipFilter = "";
        private Border _logErrorCountBadge;
        private TextBlock _logErrorCountBadgeText;
        private Border _logLargeSizeBadge;

        private void ExportarArquivoLogAtual()
        {
            if (string.IsNullOrEmpty(_activeLogFilePath) || !File.Exists(_activeLogFilePath))
            {
                StyledDialog.Info(this, "TOTVSHub", "Nenhum arquivo de log para salvar.");
                return;
            }
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.FileName = Path.GetFileName(_activeLogFilePath);
            sfd.Filter = "Arquivos de Log (*.log)|*.log|Todos os Arquivos (*.*)|*.*";
            if (sfd.ShowDialog() == true)
            {
                try
                {
                    File.Copy(_activeLogFilePath, sfd.FileName, true);
                    StyledDialog.Info(this, "TOTVSHub", "Log exportado com sucesso!");
                }
                catch (Exception ex)
                {
                    StyledDialog.Info(this, "Erro", "Erro ao salvar arquivo: " + ex.Message);
                }
            }
        }

        private void CopiarTextoLogParaClipboard()
        {
            if (_logsConsoleTextBox != null)
            {
                try { Clipboard.SetText(_logsConsoleTextBox.Text); } catch { }
            }
        }

        private void AbrirLogNoEditorExterno()
        {
            if (!string.IsNullOrEmpty(_activeLogFilePath) && File.Exists(_activeLogFilePath))
            {
                try { Process.Start(_activeLogFilePath); } catch { }
            }
        }

        private static bool EhArquivoLogTextoValido(string filePath, bool insideDedicatedLogsFolder)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            string fileName = Path.GetFileName(filePath);
            if (string.IsNullOrEmpty(fileName)) return false;

            // Ignora marcadores internos do TOTVSHub
            if (string.Equals(fileName, "binario_atualizado_por_totvshub.txt", StringComparison.OrdinalIgnoreCase))
                return false;

            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (ext == ".log" || ext == ".out")
                return true;

            if (ext == ".txt")
                return true;

            // Arquivos sem extensao: aceita se estiver dentro de pasta de logs ou se parecer arquivo texto (sem bytes nulos)
            if (string.IsNullOrEmpty(ext))
            {
                if (!insideDedicatedLogsFolder)
                {
                    string lower = fileName.ToLowerInvariant();
                    if (!lower.Contains("log") && !lower.Contains("console") &&
                        !lower.Contains("treports") && !lower.Contains("smartview") &&
                        !lower.Contains("error") && !lower.Contains("agent"))
                        return false;
                }

                try
                {
                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        byte[] buf = new byte[512];
                        int read = fs.Read(buf, 0, buf.Length);
                        for (int i = 0; i < read; i++)
                        {
                            if (buf[i] == 0) return false;
                        }
                    }
                    return true;
                }
                catch
                {
                    return insideDedicatedLogsFolder;
                }
            }

            return false;
        }

        private List<string> DescobrirArquivosDeLog(string folderPath, string logTypeHint)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath))
                return result;

            try
            {
                List<string> dirsToScan = new List<string>();
                string normMain = NormalizePath(folderPath);
                dirsToScan.Add(normMain);

                string subLogs = Path.Combine(normMain, "logs");
                if (Directory.Exists(subLogs))
                    dirsToScan.Add(NormalizePath(subLogs));

                List<string> priorityNames = new List<string>();
                if (string.Equals(logTypeHint, "dbaccess", StringComparison.OrdinalIgnoreCase))
                {
                    priorityNames.Add("dbconsole.log");
                    priorityNames.Add("dbaccess.log");
                }
                else if (string.Equals(logTypeHint, "smartview", StringComparison.OrdinalIgnoreCase))
                {
                    priorityNames.Add("smartview.log");
                    priorityNames.Add("backend.log");
                    priorityNames.Add("web.log");
                }
                else
                {
                    priorityNames.Add("console.log");
                    priorityNames.Add("appserver.log");
                }

                foreach (string scanDir in dirsToScan)
                {
                    foreach (string name in priorityNames)
                    {
                        string candidate = Path.Combine(scanDir, name);
                        if (File.Exists(candidate) && !result.Any(r => string.Equals(r, candidate, StringComparison.OrdinalIgnoreCase)))
                        {
                            result.Add(candidate);
                        }
                    }
                }

                List<FileInfo> discovered = new List<FileInfo>();
                foreach (string scanDir in dirsToScan)
                {
                    string dirName = Path.GetFileName(scanDir.TrimEnd('\\'));
                    bool isDedicatedLogs = string.Equals(dirName, "logs", StringComparison.OrdinalIgnoreCase) ||
                                           string.Equals(logTypeHint, "smartview", StringComparison.OrdinalIgnoreCase);

                    string[] files = Directory.GetFiles(scanDir, "*", SearchOption.TopDirectoryOnly);
                    foreach (string f in files)
                    {
                        if (!EhArquivoLogTextoValido(f, isDedicatedLogs)) continue;
                        if (result.Any(r => string.Equals(r, f, StringComparison.OrdinalIgnoreCase))) continue;
                        try { discovered.Add(new FileInfo(f)); } catch { }
                    }
                }

                // Ordena dos mais recentes para os mais antigos (log de hoje sempre na 1a aba!)
                foreach (FileInfo fi in discovered.OrderByDescending(x => x.LastWriteTimeUtc).ThenByDescending(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (!result.Any(r => string.Equals(r, fi.FullName, StringComparison.OrdinalIgnoreCase)))
                        result.Add(fi.FullName);
                }
            }
            catch { }

            try
            {
                List<string> extras = ObterLogsCustomizadosPasta(folderPath);
                foreach (string extraFile in extras)
                {
                    if (!string.IsNullOrEmpty(extraFile) && File.Exists(extraFile) &&
                        !result.Any(r => string.Equals(r, extraFile, StringComparison.OrdinalIgnoreCase)))
                    {
                        result.Add(extraFile);
                    }
                }
            }
            catch { }

            return result;
        }

        private Dictionary<string, List<string>> ObterLogsCustomizadosMapa()
        {
            if (_customMonitoredLogs != null)
                return _customMonitoredLogs;

            _customMonitoredLogs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!string.IsNullOrEmpty(_customLogsPrefPath) && File.Exists(_customLogsPrefPath))
                {
                    foreach (string line in File.ReadAllLines(_customLogsPrefPath, Encoding.UTF8))
                    {
                        int sep = line.IndexOf('|');
                        if (sep > 0)
                        {
                            string dir = NormalizePath(line.Substring(0, sep).Trim());
                            string logFile = NormalizePath(line.Substring(sep + 1).Trim());
                            if (!string.IsNullOrEmpty(dir) && !string.IsNullOrEmpty(logFile))
                            {
                                List<string> list;
                                if (!_customMonitoredLogs.TryGetValue(dir, out list))
                                {
                                    list = new List<string>();
                                    _customMonitoredLogs[dir] = list;
                                }
                                if (!list.Any(x => string.Equals(x, logFile, StringComparison.OrdinalIgnoreCase)))
                                    list.Add(logFile);
                            }
                        }
                    }
                }
            }
            catch { }
            return _customMonitoredLogs;
        }

        private void SalvarLogsCustomizadosMapa()
        {
            try
            {
                if (string.IsNullOrEmpty(_customLogsPrefPath)) return;
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, List<string>> kv in ObterLogsCustomizadosMapa())
                {
                    foreach (string file in kv.Value)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(file))
                            lines.Add(kv.Key + "|" + file);
                    }
                }
                File.WriteAllLines(_customLogsPrefPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private List<string> ObterLogsCustomizadosPasta(string folderPath)
        {
            List<string> list;
            string key = NormalizePath(folderPath);
            if (!string.IsNullOrEmpty(key) && ObterLogsCustomizadosMapa().TryGetValue(key, out list))
                return list;
            return new List<string>();
        }

        private bool EhLogCustomizado(string folderPath, string filePath)
        {
            if (string.IsNullOrEmpty(folderPath) || string.IsNullOrEmpty(filePath)) return false;
            List<string> list = ObterLogsCustomizadosPasta(folderPath);
            string normFile = NormalizePath(filePath);
            return list.Any(x => string.Equals(NormalizePath(x), normFile, StringComparison.OrdinalIgnoreCase));
        }

        private void AdicionarArquivoLogMonitorado()
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Title = "Selecionar arquivo de log para monitorar";
            ofd.Filter = "Arquivos de Log (*.log;*.txt;*.out)|*.log;*.txt;*.out|Todos os arquivos (*.*)|*.*";
            ofd.CheckFileExists = true;
            if (!string.IsNullOrEmpty(_activeLogFolderPath) && Directory.Exists(_activeLogFolderPath))
                ofd.InitialDirectory = _activeLogFolderPath;

            if (ofd.ShowDialog(this) != true || string.IsNullOrEmpty(ofd.FileName) || !File.Exists(ofd.FileName))
                return;

            string normFolder = NormalizePath(_activeLogFolderPath);
            string normFile = NormalizePath(ofd.FileName);
            if (string.IsNullOrEmpty(normFolder))
                normFolder = NormalizePath(Path.GetDirectoryName(normFile));

            Dictionary<string, List<string>> map = ObterLogsCustomizadosMapa();
            List<string> list;
            if (!map.TryGetValue(normFolder, out list))
            {
                list = new List<string>();
                map[normFolder] = list;
            }
            if (!list.Any(x => string.Equals(NormalizePath(x), normFile, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(normFile);
                SalvarLogsCustomizadosMapa();
            }

            _activeLogFilePath = normFile;
            _activeLogLastFileLength = 0;
            if (_logsBreadcrumbSub != null)
                _logsBreadcrumbSub.Text = Path.GetFileName(normFile);

            AtualizarAbasArquivosLog();
            RecarregarLogSelecionadoAsync();
        }

        private void RemoverArquivoLogMonitorado(string filePath)
        {
            string normFolder = NormalizePath(_activeLogFolderPath);
            string normFile = NormalizePath(filePath);
            Dictionary<string, List<string>> map = ObterLogsCustomizadosMapa();
            List<string> list;
            if (!string.IsNullOrEmpty(normFolder) && map.TryGetValue(normFolder, out list))
            {
                list.RemoveAll(x => string.Equals(NormalizePath(x), normFile, StringComparison.OrdinalIgnoreCase));
                SalvarLogsCustomizadosMapa();
            }

            List<string> updated = DescobrirArquivosDeLog(_activeLogFolderPath, _activeLogTypeHint);
            if (string.Equals(NormalizePath(_activeLogFilePath), normFile, StringComparison.OrdinalIgnoreCase))
            {
                _activeLogFilePath = updated.FirstOrDefault();
                _activeLogLastFileLength = 0;
                if (_logsBreadcrumbSub != null)
                    _logsBreadcrumbSub.Text = !string.IsNullOrEmpty(_activeLogFilePath) ? Path.GetFileName(_activeLogFilePath) : "Sem logs disponíveis";
            }

            AtualizarAbasArquivosLog();
            RecarregarLogSelecionadoAsync();
        }

        private void RecarregarLogSelecionadoAsync()
        {
            if (string.IsNullOrEmpty(_activeLogFilePath) || !File.Exists(_activeLogFilePath))
            {
                if (_logsConsoleTextBox != null)
                {
                    _logsConsoleTextBox.Text = string.Format("[{0:HH:mm:ss}] Arquivo de log não encontrado em: {1}", DateTime.Now, _activeLogFilePath ?? "<vazio>");
                }
                if (_logCardSizeValue != null) _logCardSizeValue.Text = "0 KB";
                return;
            }

            string targetFile = _activeLogFilePath;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string content = "";
                long fileLength = 0;

                try
                {
                    FileInfo fi = new FileInfo(targetFile);
                    fileLength = fi.Length;
                    content = LerUltimasLinhasArquivo(targetFile, 1000);
                }
                catch (Exception ex)
                {
                    content = "Erro ao ler arquivo de log: " + ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.Equals(_activeLogFilePath, targetFile, StringComparison.OrdinalIgnoreCase))
                        return;

                    _activeLogLastFileLength = fileLength;
                    _cachedFullLogContent = content;

                    if ((_logSearchBox != null && !string.IsNullOrEmpty(_logSearchBox.Text)) || !string.IsNullOrEmpty(_logQuickChipFilter))
                    {
                        FiltrarLinhasLogVisiveis(_logSearchBox != null ? _logSearchBox.Text : "");
                    }
                    else if (_logsConsoleTextBox != null)
                    {
                        _logsConsoleTextBox.Text = content;
                        if (_activeLogAutoScroll)
                        {
                            _logsConsoleTextBox.ScrollToEnd();
                        }
                    }

                    AtualizarIndicadoresLog(fileLength);
                }));
            });
        }

        private void AtualizarIndicadoresLog(long fileLength)
        {
            if (_logCardSizeValue != null)
            {
                _logCardSizeValue.Text = FormatarTamanhoArquivo(fileLength);
                bool isLarge = fileLength >= (100L * 1024L * 1024L);
                _logCardSizeValue.Foreground = isLarge ? UiTheme.AccentRed : UiTheme.TextPrimary;
                if (_logLargeSizeBadge != null)
                    _logLargeSizeBadge.Visibility = isLarge ? Visibility.Visible : Visibility.Collapsed;
            }

            if (_logErrorCountBadge != null && _logErrorCountBadgeText != null)
            {
                int errCount = 0;
                int teCount = 0;
                if (!string.IsNullOrEmpty(_cachedFullLogContent))
                {
                    string[] allLines = _cachedFullLogContent.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string ln in allLines)
                    {
                        if (ln.IndexOf("THREAD ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            teCount++;
                            errCount++;
                        }
                        else if (ln.IndexOf("DBError", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 ln.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            errCount++;
                        }
                    }
                }

                if (teCount > 0)
                {
                    _logErrorCountBadge.Background = UiTheme.BrushFromHex("#7F1D1D");
                    _logErrorCountBadge.BorderBrush = UiTheme.AccentRed;
                    _logErrorCountBadgeText.Foreground = System.Windows.Media.Brushes.White;
                    _logErrorCountBadgeText.Text = string.Format("⚠ {0} erro(s) • {1} THREAD ERROR", errCount, teCount);
                }
                else if (errCount > 0)
                {
                    _logErrorCountBadge.Background = UiTheme.BrushFromHex("#451A03");
                    _logErrorCountBadge.BorderBrush = UiTheme.AccentAmber;
                    _logErrorCountBadgeText.Foreground = UiTheme.AccentAmber;
                    _logErrorCountBadgeText.Text = string.Format("{0} erro(s)", errCount);
                }
                else
                {
                    _logErrorCountBadge.Background = UiTheme.TagBg;
                    _logErrorCountBadge.BorderBrush = UiTheme.BorderSubtle;
                    _logErrorCountBadgeText.Foreground = UiTheme.TextMuted;
                    _logErrorCountBadgeText.Text = "0 erros";
                }
            }
        }

        private void TruncarOuArquivarLogAtual()
        {
            if (string.IsNullOrEmpty(_activeLogFilePath) || !File.Exists(_activeLogFilePath))
            {
                StyledDialog.Info(this, "TOTVSHub", "Nenhum arquivo de log selecionado para limpar/arquivar.");
                return;
            }

            string fileName = Path.GetFileName(_activeLogFilePath);
            long sizeBytes = 0;
            try { sizeBytes = new FileInfo(_activeLogFilePath).Length; } catch { }

            StyledDialog.DialogChoice choice = StyledDialog.AskWithToggle(
                this,
                "Rotação / Limpeza de Log",
                string.Format("Deseja limpar o arquivo '{0}' ({1})?", fileName, FormatarTamanhoArquivo(sizeBytes)),
                "Evita lentidão no AppServer e consumo excessivo de disco. Quando a opção abaixo está marcada, uma cópia arquivada (.old) é salva antes de zerar o arquivo.",
                "Arquivar cópia (.old com data/hora) antes de truncar",
                true,
                "Limpar Log Agora",
                "#D97706",
                "#F59E0B");

            if (choice == StyledDialog.DialogChoice.Cancel)
                return;

            bool archiveFirst = (choice == StyledDialog.DialogChoice.Yes);
            try
            {
                string archivedPath = null;
                if (archiveFirst)
                {
                    string dir = Path.GetDirectoryName(_activeLogFilePath);
                    string baseName = Path.GetFileNameWithoutExtension(_activeLogFilePath);
                    string ext = Path.GetExtension(_activeLogFilePath);
                    archivedPath = Path.Combine(dir, string.Format("{0}_{1}{2}.old", baseName, DateTime.Now.ToString("yyyyMMdd_HHmmss"), ext));
                    using (FileStream src = new FileStream(_activeLogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (FileStream dst = new FileStream(archivedPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[81920];
                        int r;
                        while ((r = src.Read(buf, 0, buf.Length)) > 0)
                            dst.Write(buf, 0, r);
                    }
                }

                using (FileStream fs = new FileStream(_activeLogFilePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                {
                    fs.SetLength(0);
                    fs.Flush();
                }

                _activeLogLastFileLength = 0;
                _cachedFullLogContent = "";
                if (_logsConsoleTextBox != null) _logsConsoleTextBox.Text = "";
                AtualizarIndicadoresLog(0);

                RegistrarUsoFuncionalidade("truncou/arquivou log"); NotificarWindows("Log Limpo", archiveFirst
                    ? string.Format("{0} arquivado e truncado com sucesso.", fileName)
                    : string.Format("{0} truncado com sucesso.", fileName));

                StyledDialog.Info(this, "Log Limpo",
                    string.Format("O arquivo '{0}' foi truncado com sucesso!", fileName),
                    archiveFirst && !string.IsNullOrEmpty(archivedPath)
                        ? "Cópia arquivada salva em:\n" + archivedPath
                        : "O arquivo foi zerado sem criar cópia.");
            }
            catch (Exception ex)
            {
                StyledDialog.Info(this, "Erro ao Truncar Log", "Não foi possível truncar o arquivo de log.", ex.Message);
            }
        }

        private void FiltrarLinhasLogVisiveis(string query)
        {
            if (_logsConsoleTextBox == null) return;
            string chip = (_logQuickChipFilter ?? "").Trim();
            string q = (query ?? "").Trim();

            if (string.IsNullOrEmpty(chip) && string.IsNullOrEmpty(q))
            {
                _logsConsoleTextBox.Text = _cachedFullLogContent;
                if (_activeLogAutoScroll) _logsConsoleTextBox.ScrollToEnd();
                return;
            }

            string[] lines = _cachedFullLogContent.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            List<string> filtered = new List<string>();

            foreach (string line in lines)
            {
                if (!string.IsNullOrEmpty(chip) && line.IndexOf(chip, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (!string.IsNullOrEmpty(q) && line.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                filtered.Add(line);
            }

            _logsConsoleTextBox.Text = string.Join(Environment.NewLine, filtered.ToArray());
        }

        private static string LerUltimasLinhasArquivo(string filePath, int maxLines)
        {
            if (!File.Exists(filePath)) return "";

            try
            {
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long length = fs.Length;
                    long bufferSize = Math.Min(length, 512 * 1024);
                    fs.Seek(length - bufferSize, SeekOrigin.Begin);

                    byte[] buffer = new byte[bufferSize];
                    int bytesRead = fs.Read(buffer, 0, (int)bufferSize);

                    string text = Encoding.Default.GetString(buffer, 0, bytesRead);
                    string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);

                    if (lines.Length <= maxLines)
                        return text;

                    int skip = lines.Length - maxLines;
                    return string.Join(Environment.NewLine, lines.Skip(skip).ToArray());
                }
            }
            catch (Exception ex)
            {
                return "Falha ao acessar o log: " + ex.Message;
            }
        }

        private void IniciarTimerLogs()
        {
            if (_logsRefreshTimer != null)
                _logsRefreshTimer.Stop();

            _logsRefreshTimer = new DispatcherTimer();
            _logsRefreshTimer.Interval = TimeSpan.FromMilliseconds(1500);
            _logsRefreshTimer.Tick += delegate
            {
                AtualizarMetricasETailLog();
            };
            _logsRefreshTimer.Start();
        }

        private void PararTimerLogs()
        {
            if (_logsRefreshTimer != null)
            {
                _logsRefreshTimer.Stop();
                _logsRefreshTimer = null;
            }
        }

        private void AtualizarMetricasETailLog()
        {
            int currentPid = _activeLogPid;
            if (currentPid > 0)
            {
                double cpu;
                long ramMb;
                NativeWin32.GetProcessCpuAndRam(currentPid, ref _activeLogLastCpuTime, ref _activeLogLastCpuSample, out cpu, out ramMb);

                if (_logCardCpuValue != null) _logCardCpuValue.Text = string.Format("{0:0.0}%", cpu);
                if (_logCardRamValue != null) _logCardRamValue.Text = string.Format("{0} MB", ramMb);
                if (_logCardStatusValue != null)
                {
                    _logCardStatusValue.Text = "Ativo (PID " + currentPid + ")";
                    _logCardStatusValue.Foreground = UiTheme.AccentGreen;
                }

                _cpuHistory.Add(cpu);
                if (_cpuHistory.Count > MaxHistorySamples) _cpuHistory.RemoveAt(0);

                _ramHistory.Add((double)ramMb);
                if (_ramHistory.Count > MaxHistorySamples) _ramHistory.RemoveAt(0);

                DesenharSparkline(_cpuSparklineCanvas, _cpuHistory, UiTheme.AccentLightBlue);
                DesenharSparkline(_ramSparklineCanvas, _ramHistory, UiTheme.AccentGreen);
            }
            else
            {
                if (_logCardCpuValue != null) _logCardCpuValue.Text = "0.0%";
                if (_logCardRamValue != null) _logCardRamValue.Text = "0 MB";
                if (_logCardStatusValue != null)
                {
                    _logCardStatusValue.Text = "Parado / Offline";
                    _logCardStatusValue.Foreground = UiTheme.TextMuted;
                }
            }

            if (string.IsNullOrEmpty(_activeLogFilePath) || !File.Exists(_activeLogFilePath)) return;

            string targetFile = _activeLogFilePath;
            long prevLen = _activeLogLastFileLength;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    FileInfo fi = new FileInfo(targetFile);
                    long newLen = fi.Length;
                    if (newLen != prevLen)
                    {
                        string fresh = LerUltimasLinhasArquivo(targetFile, 1000);
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!string.Equals(_activeLogFilePath, targetFile, StringComparison.OrdinalIgnoreCase))
                                return;

                            _activeLogLastFileLength = newLen;
                            _cachedFullLogContent = fresh;
                            if ((_logSearchBox != null && !string.IsNullOrEmpty(_logSearchBox.Text)) || !string.IsNullOrEmpty(_logQuickChipFilter))
                            {
                                FiltrarLinhasLogVisiveis(_logSearchBox != null ? _logSearchBox.Text : "");
                            }
                            else if (_logsConsoleTextBox != null)
                            {
                                _logsConsoleTextBox.Text = fresh;
                                if (_activeLogAutoScroll)
                                {
                                    _logsConsoleTextBox.ScrollToEnd();
                                }
                            }
                            if (_logCardSizeValue != null)
                            {
                                AtualizarIndicadoresLog(newLen);
                            }
                        }));
                    }
                }
                catch { }
            });
        }

        private static string FormatarTamanhoArquivo(long bytes)
        {
            if (bytes <= 0) return "0 KB";
            if (bytes < 1024 * 1024)
                return string.Format("{0:0.0} KB", bytes / 1024.0);
            return string.Format("{0:0.00} MB", bytes / (1024.0 * 1024.0));
        }
    }
}
