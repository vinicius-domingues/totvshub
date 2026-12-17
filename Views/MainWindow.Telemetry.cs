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
        /// SOMENTE quando uma funcionalidade e realmente concluida.
        /// </summary>
        private void RegistrarUsoFuncionalidade(string acao)
        {
            if (string.IsNullOrWhiteSpace(acao)) return;

            string user = Environment.UserName;
            if (string.IsNullOrWhiteSpace(user)) user = "desconhecido";
            string cleanAction = acao.Trim();
            string targetUrl = ObterUrlTelemetria();

            ThreadPool.QueueUserWorkItem(delegate
            {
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
                        // Apenas consome resposta e fecha conexao limpa
                    }
                }
                catch
                {
                    // Silencioso: nunca trava nem exibe erro ao usuario se servidor estiver offline
                }
            });
        }
    }
}
