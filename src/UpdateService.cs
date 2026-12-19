using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Tekla
{
    public class UpdateInfo
    {
        public bool IsAvailable { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseNotes { get; set; }
        public string DownloadUrl { get; set; }
        public string HtmlUrl { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class UpdateService
    {
        private static readonly HttpClient Http;
        private static readonly HttpClient NoRedirectHttp;

        static UpdateService()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;

            Http = new HttpClient();
            Http.Timeout = TimeSpan.FromSeconds(15);
            Http.DefaultRequestHeaders.Add("User-Agent", AppInfo.Name + "/" + AppInfo.Version);
            Http.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");

            HttpClientHandler noRedirectHandler = new HttpClientHandler();
            noRedirectHandler.AllowAutoRedirect = false;
            NoRedirectHttp = new HttpClient(noRedirectHandler);
            NoRedirectHttp.Timeout = TimeSpan.FromSeconds(15);
            NoRedirectHttp.DefaultRequestHeaders.Add("User-Agent", AppInfo.Name + "/" + AppInfo.Version);
        }

        public static async Task<UpdateInfo> CheckForUpdateAsync(string repo)
        {
            UpdateInfo result = new UpdateInfo();
            result.IsAvailable = false;

            if (string.IsNullOrWhiteSpace(repo) || repo.IndexOf('/') < 0)
            {
                result.ErrorMessage = "Repositório GitHub inválido.";
                return result;
            }

            string cleanRepo = repo.Trim();

            try
            {
                // Primary check via github.com/releases/latest redirect (immune to api.github.com 60 req/h IP rate limits / HTTP 403)
                string latestWebUrl = string.Format("https://github.com/{0}/releases/latest", cleanRepo);
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, latestWebUrl))
                using (HttpResponseMessage resp = await NoRedirectHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    int code = (int)resp.StatusCode;
                    if (code >= 300 && code < 400 && resp.Headers.Location != null)
                    {
                        string loc = resp.Headers.Location.ToString();
                        string tag = ExtractTagFromReleaseUrl(loc);
                        if (!string.IsNullOrEmpty(tag))
                        {
                            string cleanLatest = tag.TrimStart('v', 'V').Trim();
                            result.LatestVersion = cleanLatest;
                            result.HtmlUrl = loc.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                ? loc
                                : "https://github.com" + loc;
                            result.DownloadUrl = string.Format(
                                "https://github.com/{0}/releases/download/{1}/Tekla.exe",
                                cleanRepo,
                                Uri.EscapeDataString(tag));

                            Version currentVer;
                            Version latestVer;
                            if (TryParseSemVer(AppInfo.Version, out currentVer) && TryParseSemVer(cleanLatest, out latestVer))
                            {
                                result.IsAvailable = latestVer > currentVer;
                            }

                            if (result.IsAvailable)
                            {
                                // Best-effort enrichment of release notes (never fails the update if api.github.com is rate-limited)
                                await TryEnrichFromApiAsync(cleanRepo, result).ConfigureAwait(false);
                            }

                            return result;
                        }
                    }

                    if (resp.StatusCode == HttpStatusCode.NotFound)
                    {
                        result.ErrorMessage = "Nenhuma release publicada ainda neste repositório.";
                        return result;
                    }
                }

                // Fallback to GitHub REST API if redirect did not return a tag
                return await CheckViaApiFallbackAsync(cleanRepo).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result.ErrorMessage = "Falha ao verificar atualizações: " + ex.Message;
                return result;
            }
        }

        private static string ExtractTagFromReleaseUrl(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            const string marker = "/releases/tag/";
            int idx = location.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            string tag = location.Substring(idx + marker.Length).Trim();
            int q = tag.IndexOfAny(new char[] { '?', '#', '/' });
            if (q >= 0) tag = tag.Substring(0, q);
            return Uri.UnescapeDataString(tag);
        }

        private static async Task TryEnrichFromApiAsync(string cleanRepo, UpdateInfo info)
        {
            try
            {
                string url = string.Format("https://api.github.com/repos/{0}/releases/latest", cleanRepo);
                using (HttpResponseMessage resp = await Http.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                    if (root != null && root.ContainsKey("body") && root["body"] != null)
                    {
                        info.ReleaseNotes = root["body"].ToString().Trim();
                    }
                }
            }
            catch
            {
                // Ignore API rate limit / transient errors gracefully
            }
        }

        private static async Task<UpdateInfo> CheckViaApiFallbackAsync(string cleanRepo)
        {
            UpdateInfo result = new UpdateInfo();
            result.IsAvailable = false;

            string url = string.Format("https://api.github.com/repos/{0}/releases/latest", cleanRepo);
            using (HttpResponseMessage resp = await Http.GetAsync(url).ConfigureAwait(false))
            {
                if (resp.StatusCode == HttpStatusCode.NotFound)
                {
                    result.ErrorMessage = "Nenhuma release publicada ainda neste repositório.";
                    return result;
                }
                if (!resp.IsSuccessStatusCode)
                {
                    result.ErrorMessage = string.Format("Não foi possível consultar o GitHub (HTTP {0}).", (int)resp.StatusCode);
                    return result;
                }

                string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    result.ErrorMessage = "Resposta inválida da API do GitHub.";
                    return result;
                }

                string tag = root.ContainsKey("tag_name") && root["tag_name"] != null ? root["tag_name"].ToString() : "";
                string cleanLatest = tag.TrimStart('v', 'V').Trim();
                result.LatestVersion = cleanLatest;
                result.ReleaseNotes = root.ContainsKey("body") && root["body"] != null ? root["body"].ToString().Trim() : "";
                result.HtmlUrl = root.ContainsKey("html_url") && root["html_url"] != null ? root["html_url"].ToString() : "";

                if (root.ContainsKey("assets"))
                {
                    object[] assets = root["assets"] as object[];
                    if (assets != null)
                    {
                        for (int i = 0; i < assets.Length; i++)
                        {
                            Dictionary<string, object> asset = assets[i] as Dictionary<string, object>;
                            if (asset == null) continue;
                            string name = asset.ContainsKey("name") && asset["name"] != null ? asset["name"].ToString() : "";
                            string dl = asset.ContainsKey("browser_download_url") && asset["browser_download_url"] != null
                                ? asset["browser_download_url"].ToString()
                                : "";
                            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(dl))
                            {
                                result.DownloadUrl = dl;
                                if (string.Equals(name, "Tekla.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    break;
                                }
                            }
                        }
                    }
                }

                Version currentVer;
                Version latestVer;
                if (TryParseSemVer(AppInfo.Version, out currentVer) && TryParseSemVer(cleanLatest, out latestVer))
                {
                    result.IsAvailable = latestVer > currentVer && !string.IsNullOrEmpty(result.DownloadUrl);
                }
                return result;
            }
        }

        public static async Task<string> DownloadAndApplyUpdateAsync(UpdateInfo info, Action<string> onStatus)
        {
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl))
            {
                return "Link de download da atualização não encontrado.";
            }

            string currentExe = Assembly.GetExecutingAssembly().Location;
            string currentDir = Path.GetDirectoryName(currentExe);

            // Check write permission before downloading
            if (!CanWriteToDirectory(currentDir))
            {
                return "Sem permissão para substituir o executável nesta pasta. Mova o Tekla.exe para uma pasta do seu usuário (ex: Documentos\\Apps) ou baixe pela página da Release.";
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "Tekla_update");
            string newExePath = Path.Combine(tempDir, "Tekla_new.exe");
            string scriptPath = Path.Combine(tempDir, "apply_update.ps1");

            try
            {
                if (!Directory.Exists(tempDir))
                {
                    Directory.CreateDirectory(tempDir);
                }

                if (onStatus != null) onStatus("Baixando Tekla v" + info.LatestVersion + "...");

                using (HttpClient dlClient = new HttpClient())
                {
                    dlClient.Timeout = TimeSpan.FromMinutes(2);
                    dlClient.DefaultRequestHeaders.Add("User-Agent", AppInfo.Name + "/" + AppInfo.Version);

                    byte[] bytes = await dlClient.GetByteArrayAsync(info.DownloadUrl).ConfigureAwait(false);
                    if (bytes == null || bytes.Length < 10240 || bytes[0] != 0x4D || bytes[1] != 0x5A)
                    {
                        return "Arquivo baixado não parece um executável válido. Tente baixar manualmente no GitHub.";
                    }

                    File.WriteAllBytes(newExePath, bytes);
                }

                if (onStatus != null) onStatus("Aplicando atualização e reiniciando...");

                int pid = Process.GetCurrentProcess().Id;
                string psScript =
                    "$ErrorActionPreference = 'SilentlyContinue'\r\n" +
                    "for ($i = 0; $i -lt 40; $i++) {\r\n" +
                    "    if (-not (Get-Process -Id " + pid + " -ErrorAction SilentlyContinue)) { break }\r\n" +
                    "    Start-Sleep -Milliseconds 250\r\n" +
                    "}\r\n" +
                    "$src = '" + EscapeSingleQuotes(newExePath) + "'\r\n" +
                    "$dst = '" + EscapeSingleQuotes(currentExe) + "'\r\n" +
                    "for ($r = 0; $r -lt 20; $r++) {\r\n" +
                    "    try {\r\n" +
                    "        Copy-Item -Path $src -Destination $dst -Force -ErrorAction Stop\r\n" +
                    "        break\r\n" +
                    "    } catch {\r\n" +
                    "        Start-Sleep -Milliseconds 300\r\n" +
                    "    }\r\n" +
                    "}\r\n" +
                    "Start-Process -FilePath $dst -ArgumentList '--updated'\r\n" +
                    "Start-Sleep -Seconds 1\r\n" +
                    "Remove-Item -Path '" + EscapeSingleQuotes(tempDir) + "' -Recurse -Force\r\n";

                File.WriteAllText(scriptPath, psScript, Encoding.UTF8);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);

                return null; // Null means success — caller should shut down app now
            }
            catch (Exception ex)
            {
                return "Erro ao baixar atualização: " + ex.Message;
            }
        }

        private static bool CanWriteToDirectory(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".tekla_write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string EscapeSingleQuotes(string path)
        {
            return path.Replace("'", "''");
        }

        private static bool TryParseSemVer(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            int dash = text.IndexOf('-');
            string core = dash > 0 ? text.Substring(0, dash) : text;
            return Version.TryParse(core, out version);
        }
    }
}
