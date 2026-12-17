using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace TOTVSHub
{
    public partial class MainWindow : Window
    {
        private const string DefaultTelemetryPingUrl = "http://10.171.83.139:5050/api/ping";
        private string _telemetryUrlOverride = null;
        private readonly object _telemetryCacheLock = new object();
        private string _telemetryCacheDate = "";
        private readonly HashSet<string> _telemetrySentToday = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _telemetryInFlight = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private string ObterCaminhoCacheTelemetria()
        {
            if (string.IsNullOrEmpty(_appDataDir)) return null;
            return Path.Combine(_appDataDir, "telemetry_daily.txt");
        }

        private void CarregarCacheTelemetriaHojeLocked(string todayKey)
        {
            if (string.Equals(_telemetryCacheDate, todayKey, StringComparison.Ordinal))
                return;

            _telemetryCacheDate = todayKey;
            _telemetrySentToday.Clear();
            _telemetryInFlight.Clear();

            try
            {
                string cachePath = ObterCaminhoCacheTelemetria();
                if (!string.IsNullOrEmpty(cachePath) && File.Exists(cachePath))
                {
                    string[] lines = File.ReadAllLines(cachePath, Encoding.UTF8);
                    if (lines.Length > 0 && string.Equals(lines[0].Trim(), todayKey, StringComparison.Ordinal))
                    {
                        for (int i = 1; i < lines.Length; i++)
                        {
                            string act = (lines[i] ?? "").Trim();
                            if (!string.IsNullOrEmpty(act))
                                _telemetrySentToday.Add(act);
                        }
                    }
                }
            }
            catch { }
        }

        private void SalvarCacheTelemetriaHojeLocked()
        {
            try
            {
                string cachePath = ObterCaminhoCacheTelemetria();
                if (string.IsNullOrEmpty(cachePath)) return;

                string dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                List<string> lines = new List<string>();
                lines.Add(_telemetryCacheDate);
                foreach (string act in _telemetrySentToday)
                {
                    lines.Add(act);
                }
                File.WriteAllLines(cachePath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private string ObterUrlTelemetria()
        {
            if (_telemetryUrlOverride == null)
            {
                _telemetryUrlOverride = "";
                try
                {
                    if (!string.IsNullOrEmpty(_appDataDir))
                    {
                        string overridePath = Path.Combine(_appDataDir, "telemetry_url.txt");
                        if (File.Exists(overridePath))
                        {
                            string val = File.ReadAllText(overridePath, Encoding.UTF8).Trim();
                            if (!string.IsNullOrEmpty(val))
                                _telemetryUrlOverride = val;
                        }
                    }
                }
                catch { }
            }
            return !string.IsNullOrEmpty(_telemetryUrlOverride) ? _telemetryUrlOverride : DefaultTelemetryPingUrl;
        }

        /// <summary>
        /// Envia ping silencioso em background (fire-and-forget) para o servidor de telemetria
        /// SOMENTE quando uma funcionalidade e realmente concluida e no maximo 1 vez por dia por acao.
        /// </summary>
        private void RegistrarUsoFuncionalidade(string acao)
        {
            if (string.IsNullOrWhiteSpace(acao)) return;

            string user = Environment.UserName;
            if (string.IsNullOrWhiteSpace(user)) user = "desconhecido";
            string cleanAction = acao.Trim();
            string todayKey = DateTime.Now.ToString("yyyy-MM-dd");

            lock (_telemetryCacheLock)
            {
                CarregarCacheTelemetriaHojeLocked(todayKey);
                if (_telemetrySentToday.Contains(cleanAction) || _telemetryInFlight.Contains(cleanAction))
                    return;
                _telemetryInFlight.Add(cleanAction);
            }

            string targetUrl = ObterUrlTelemetria();

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool sentOk = false;
                try
                {
                    Dictionary<string, object> payload = new Dictionary<string, object>();
                    payload["usuario"] = user;
                    payload["versao"] = UiTheme.AppVersion;
                    payload["acao"] = cleanAction;

                    JavaScriptSerializer js = new JavaScriptSerializer();
                    string json = js.Serialize(payload);
                    byte[] bytes = Encoding.UTF8.GetBytes(json);

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(targetUrl);
                    req.Method = "POST";
                    req.ContentType = "application/json; charset=utf-8";
                    req.Timeout = 2500;
                    req.ReadWriteTimeout = 2500;
                    req.ContentLength = bytes.Length;

                    using (Stream reqStream = req.GetRequestStream())
                    {
                        reqStream.Write(bytes, 0, bytes.Length);
                    }

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        sentOk = ((int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300);
                    }
                }
                catch
                {
                    // Silencioso: nunca trava nem exibe erro ao usuario se servidor estiver offline
                }
                finally
                {
                    lock (_telemetryCacheLock)
                    {
                        CarregarCacheTelemetriaHojeLocked(todayKey);
                        _telemetryInFlight.Remove(cleanAction);
                        if (sentOk)
                        {
                            _telemetrySentToday.Add(cleanAction);
                            SalvarCacheTelemetriaHojeLocked();
                        }
                    }
                }
            });
        }
    }
}
