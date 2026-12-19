using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Tekla
{
    public enum RewriteTone
    {
        ProfissionalLeve,
        MaisDireto,
        MaisLeve,
        SoCorrigir
    }

    public enum TranslateDirection
    {
        Auto,
        PtToEn,
        EnToPt
    }

    public class GeminiResult
    {
        public bool Success { get; set; }
        public string Text { get; set; }
        public string DetectedDirection { get; set; }
        public string ModelUsed { get; set; }
        public string ErrorMessage { get; set; }
        public int HttpStatusCode { get; set; }
        public double ElapsedSeconds { get; set; }
    }

    public class GeminiClient
    {
        private static readonly HttpClient SharedHttp;
        private static readonly HashSet<string> ModelsWithoutThinkingConfig;
        private static readonly object SyncLock;

        static GeminiClient()
        {
            // Optimize .NET Framework 4.x HTTPS latency (TLS 1.2, no 100-Continue wait, no Nagle delay)
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.UseNagleAlgorithm = false;
            ServicePointManager.DefaultConnectionLimit = 10;

            SharedHttp = new HttpClient();
            SharedHttp.Timeout = TimeSpan.FromSeconds(30);
            ModelsWithoutThinkingConfig = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SyncLock = new object();
        }

        public async Task<GeminiResult> RewritePortugueseAsync(
            AppConfig config,
            string inputText,
            RewriteTone tone,
            Action<string> onPartialText,
            CancellationToken ct)
        {
            string toneInstruction = GetToneInstruction(tone);
            string userStyle = string.IsNullOrWhiteSpace(config.StyleProfile)
                ? AppInfo.DefaultStyleProfile
                : config.StyleProfile.Trim();

            string systemPrompt =
                "Editor de Portugues do Brasil (PT-BR). Entenda textos digitados rapido (abreviacoes como vc, pq, hj, tb, agente) e reescreva com gramatica, crase e pontuacao impecaveis, mantendo fielmente sentido, fatos e nomes.\n" +
                "Tom: " + toneInstruction + "\n" +
                "Estilo do usuario: " + userStyle + "\n" +
                "Responda APENAS com o texto final pronto para enviar (sem explicacoes nem aspas).";

            return await GenerateWithFallbackAsync(config, systemPrompt, inputText, 0.3, false, onPartialText, null, ct);
        }

        public async Task<GeminiResult> RefineResultAsync(
            AppConfig config,
            string originalText,
            string currentResult,
            string instruction,
            bool isTranslation,
            Action<string> onPartialText,
            CancellationToken ct)
        {
            string role = isTranslation
                ? "Tradutor bilingue PT-BR/Ingles. Ajuste a traducao conforme pedido, mantendo naturalidade."
                : "Editor de PT-BR. Ajuste o texto atual conforme pedido, mantendo gramatica impecavel e fatos do original.";

            string systemPrompt = role + " Responda APENAS com o texto final ajustado, sem explicacoes nem aspas.";

            string prompt =
                "Original:\n" + originalText + "\n\n" +
                "Atual:\n" + currentResult + "\n\n" +
                "Ajuste:\n" + instruction;

            return await GenerateWithFallbackAsync(config, systemPrompt, prompt, 0.3, false, onPartialText, null, ct);
        }

        public async Task<GeminiResult> TranslateAsync(
            AppConfig config,
            string inputText,
            TranslateDirection direction,
            bool formalTone,
            Action<string> onPartialText,
            Action<string> onDirectionDetected,
            CancellationToken ct)
        {
            string register = formalTone
                ? "Tom profissional mais formal."
                : "Tom profissional leve e natural no trabalho.";

            string dirRule;
            bool expectHeader = false;
            if (direction == TranslateDirection.PtToEn)
            {
                dirRule = "Traduza de PT-BR (entendendo digitacao rapida/abreviacoes) para Ingles (US) natural.";
            }
            else if (direction == TranslateDirection.EnToPt)
            {
                dirRule = "Traduza de Ingles para PT-BR natural e fluente.";
            }
            else
            {
                expectHeader = true;
                dirRule =
                    "Detecte o idioma: se PT-BR traduza para Ingles (US) comecando exatamente com [PT->EN] na primeira linha; " +
                    "se Ingles traduza para PT-BR comecando exatamente com [EN->PT] na primeira linha. Depois coloque apenas a traducao.";
            }

            string systemPrompt =
                "Tradutor bilingue PT-BR <-> Ingles. " + dirRule + " " + register +
                " Retorne apenas a traducao (sem comentarios nem aspas).";

            GeminiResult res = await GenerateWithFallbackAsync(
                config, systemPrompt, inputText, 0.2, expectHeader, onPartialText, onDirectionDetected, ct);

            if (res.Success && !expectHeader)
            {
                res.DetectedDirection = direction == TranslateDirection.PtToEn ? "PT → EN" : "EN → PT";
            }

            return res;
        }

        public async Task<GeminiResult> TestApiKeyAsync(AppConfig config, string apiKey, CancellationToken ct)
        {
            string cleanKey = apiKey != null ? apiKey.Trim() : "";
            if (string.IsNullOrEmpty(cleanKey))
            {
                return ErrorResult("Informe sua chave da API do Gemini.");
            }

            bool preferLite = config == null || config.SpeedProfile != "balanced";
            List<string> discovered = await DiscoverAvailableModelsAsync(cleanKey, preferLite, ct).ConfigureAwait(false);
            if (discovered.Count > 0)
            {
                config.PrimaryModel = discovered[0];
                config.FallbackModel = discovered.Count > 1 ? discovered[1] : discovered[0];
            }

            AppConfig probe = new AppConfig();
            probe.ApiKey = cleanKey;
            probe.SpeedProfile = config.SpeedProfile;
            probe.PrimaryModel = string.IsNullOrWhiteSpace(config.PrimaryModel) ? AppInfo.DefaultPrimaryModel : config.PrimaryModel;
            probe.FallbackModel = string.IsNullOrWhiteSpace(config.FallbackModel) ? AppInfo.DefaultFallbackModel : config.FallbackModel;

            GeminiResult res = await GenerateWithFallbackAsync(
                probe,
                "Responda apenas: OK",
                "Teste.",
                0.0,
                false,
                null,
                null,
                ct).ConfigureAwait(false);

            if (res.Success)
            {
                config.PrimaryModel = probe.PrimaryModel;
                config.FallbackModel = probe.FallbackModel;
            }

            return res;
        }

        public async Task<string> RefreshBestModelsAsync(AppConfig config, CancellationToken ct)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.ApiKey))
            {
                return null;
            }
            bool preferLite = config.SpeedProfile != "balanced";
            List<string> discovered = await DiscoverAvailableModelsAsync(config.ApiKey.Trim(), preferLite, ct).ConfigureAwait(false);
            if (discovered.Count > 0)
            {
                config.PrimaryModel = discovered[0];
                config.FallbackModel = discovered.Count > 1 ? discovered[1] : discovered[0];
                ConfigManager.Save(config);
                return config.PrimaryModel;
            }
            return null;
        }

        private static string GetToneInstruction(RewriteTone tone)
        {
            switch (tone)
            {
                case RewriteTone.MaisDireto:
                    return "Profissional, conciso e direto ao ponto, mantendo educacao.";
                case RewriteTone.MaisLeve:
                    return "Natural, leve, caloroso e fluido, ideal para conversa rapida de trabalho.";
                case RewriteTone.SoCorrigir:
                    return "Correcao cirurgica de ortografia, acentuacao, crase, pontuacao e concordancia, preservando ao maximo as palavras originais.";
                default:
                    return "Profissional leve: claro, bem estruturado e confiante, mas humano e sem formalidade excessiva.";
            }
        }

        private async Task<GeminiResult> GenerateWithFallbackAsync(
            AppConfig config,
            string systemPrompt,
            string userText,
            double temperature,
            bool expectDirectionHeader,
            Action<string> onPartialText,
            Action<string> onDirectionDetected,
            CancellationToken ct)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.ApiKey))
            {
                return ErrorResult("Configure sua chave da API do Gemini nas Configurações.");
            }

            Stopwatch sw = Stopwatch.StartNew();
            string apiKey = config.ApiKey.Trim();
            bool preferLite = config.SpeedProfile != "balanced";

            // If primary model is empty (e.g., migrated from slow model), auto-discover fastest active model first
            if (string.IsNullOrWhiteSpace(config.PrimaryModel))
            {
                List<string> initialModels = await DiscoverAvailableModelsAsync(apiKey, preferLite, ct).ConfigureAwait(false);
                if (initialModels.Count > 0)
                {
                    config.PrimaryModel = initialModels[0];
                    config.FallbackModel = initialModels.Count > 1 ? initialModels[1] : initialModels[0];
                    ConfigManager.Save(config);
                }
                else
                {
                    config.PrimaryModel = AppInfo.DefaultPrimaryModel;
                    config.FallbackModel = AppInfo.DefaultFallbackModel;
                }
            }

            string primary = config.PrimaryModel.Trim();
            string fallback = string.IsNullOrWhiteSpace(config.FallbackModel)
                ? AppInfo.DefaultFallbackModel
                : config.FallbackModel.Trim();

            GeminiResult first = await CallModelSmartAsync(
                apiKey, primary, systemPrompt, userText, temperature, expectDirectionHeader, onPartialText, onDirectionDetected, ct).ConfigureAwait(false);
            if (first.Success)
            {
                first.ElapsedSeconds = sw.Elapsed.TotalSeconds;
                return first;
            }

            if (first.HttpStatusCode == 400 || first.HttpStatusCode == 401 || first.HttpStatusCode == 403)
            {
                return first;
            }

            GeminiResult lastError = first;
            if ((first.HttpStatusCode == 429 || first.HttpStatusCode == 503 || first.HttpStatusCode == 404) &&
                !string.Equals(primary, fallback, StringComparison.OrdinalIgnoreCase))
            {
                GeminiResult second = await CallModelSmartAsync(
                    apiKey, fallback, systemPrompt, userText, temperature, expectDirectionHeader, onPartialText, onDirectionDetected, ct).ConfigureAwait(false);
                if (second.Success)
                {
                    if (first.HttpStatusCode == 404)
                    {
                        config.PrimaryModel = fallback;
                        ConfigManager.Save(config);
                    }
                    second.ElapsedSeconds = sw.Elapsed.TotalSeconds;
                    return second;
                }
                lastError = second;
            }

            if (lastError.HttpStatusCode == 404 || lastError.HttpStatusCode == 429 || lastError.HttpStatusCode == 503)
            {
                List<string> discovered = await DiscoverAvailableModelsAsync(apiKey, preferLite, ct).ConfigureAwait(false);
                int tried = 0;
                for (int i = 0; i < discovered.Count && tried < 4; i++)
                {
                    string candidate = discovered[i];
                    if (string.Equals(candidate, primary, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(candidate, fallback, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    tried++;
                    GeminiResult attempt = await CallModelSmartAsync(
                        apiKey, candidate, systemPrompt, userText, temperature, expectDirectionHeader, onPartialText, onDirectionDetected, ct).ConfigureAwait(false);
                    if (attempt.Success)
                    {
                        config.PrimaryModel = candidate;
                        for (int j = 0; j < discovered.Count; j++)
                        {
                            if (!string.Equals(discovered[j], candidate, StringComparison.OrdinalIgnoreCase))
                            {
                                config.FallbackModel = discovered[j];
                                break;
                            }
                        }
                        ConfigManager.Save(config);
                        attempt.ElapsedSeconds = sw.Elapsed.TotalSeconds;
                        return attempt;
                    }
                    lastError = attempt;
                    if (attempt.HttpStatusCode == 400 || attempt.HttpStatusCode == 401 || attempt.HttpStatusCode == 403)
                    {
                        break;
                    }
                }
            }

            return lastError;
        }

        private async Task<GeminiResult> CallModelSmartAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string userText,
            double temperature,
            bool expectDirectionHeader,
            Action<string> onPartialText,
            Action<string> onDirectionDetected,
            CancellationToken ct)
        {
            bool useThinkingConfig;
            lock (SyncLock)
            {
                useThinkingConfig = !ModelsWithoutThinkingConfig.Contains(model);
            }

            bool useStream = onPartialText != null;
            GeminiResult res = useStream
                ? await CallModelStreamAsync(apiKey, model, systemPrompt, userText, temperature, useThinkingConfig, expectDirectionHeader, onPartialText, onDirectionDetected, ct).ConfigureAwait(false)
                : await CallModelOnceAsync(apiKey, model, systemPrompt, userText, temperature, useThinkingConfig, expectDirectionHeader, ct).ConfigureAwait(false);

            // Auto-recover if a specific model rejects thinkingConfig with HTTP 400
            if (!res.Success && useThinkingConfig && res.HttpStatusCode == 400 &&
                res.ErrorMessage != null &&
                res.ErrorMessage.IndexOf("thinking", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                lock (SyncLock)
                {
                    ModelsWithoutThinkingConfig.Add(model);
                }
                res = useStream
                    ? await CallModelStreamAsync(apiKey, model, systemPrompt, userText, temperature, false, expectDirectionHeader, onPartialText, onDirectionDetected, ct).ConfigureAwait(false)
                    : await CallModelOnceAsync(apiKey, model, systemPrompt, userText, temperature, false, expectDirectionHeader, ct).ConfigureAwait(false);
            }

            return res;
        }

        private async Task<List<string>> DiscoverAvailableModelsAsync(string apiKey, bool preferLite, CancellationToken ct)
        {
            List<string> results = new List<string>();
            try
            {
                string url = "https://generativelanguage.googleapis.com/v1beta/models?pageSize=100";
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    req.Headers.Add("x-goog-api-key", apiKey);
                    using (HttpResponseMessage resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            return results;
                        }

                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        JavaScriptSerializer serializer = new JavaScriptSerializer();
                        serializer.MaxJsonLength = 4 * 1024 * 1024;
                        Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                        if (root == null || !root.ContainsKey("models"))
                        {
                            return results;
                        }

                        object[] models = root["models"] as object[];
                        if (models == null) return results;

                        List<KeyValuePair<int, string>> scored = new List<KeyValuePair<int, string>>();
                        for (int i = 0; i < models.Length; i++)
                        {
                            Dictionary<string, object> m = models[i] as Dictionary<string, object>;
                            if (m == null || !m.ContainsKey("name") || m["name"] == null) continue;
                            if (!SupportsGenerateContent(m)) continue;

                            string id = m["name"].ToString();
                            if (id.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
                            {
                                id = id.Substring(7);
                            }

                            int score = ScoreTextModel(id, preferLite);
                            if (score > 0)
                            {
                                scored.Add(new KeyValuePair<int, string>(score, id));
                            }
                        }

                        scored.Sort(delegate(KeyValuePair<int, string> a, KeyValuePair<int, string> b)
                        {
                            return b.Key.CompareTo(a.Key);
                        });

                        for (int i = 0; i < scored.Count; i++)
                        {
                            results.Add(scored[i].Value);
                        }
                    }
                }
            }
            catch
            {
                // Ignore discovery errors gracefully
            }
            return results;
        }

        private static bool SupportsGenerateContent(Dictionary<string, object> modelObj)
        {
            if (!modelObj.ContainsKey("supportedGenerationMethods")) return false;
            object[] methods = modelObj["supportedGenerationMethods"] as object[];
            if (methods == null) return false;
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i] != null && string.Equals(methods[i].ToString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static int ScoreTextModel(string id, bool preferLite)
        {
            string lower = id.ToLowerInvariant();
            if (!lower.StartsWith("gemini-")) return 0;

            string[] blocked = new string[]
            {
                "embedding", "imagen", "veo", "tts", "audio", "aqa",
                "robotics", "computer-use", "image", "live", "vision",
                "thinking", "deep-research", "2.0-pro", "1.0", "1.5"
            };
            for (int i = 0; i < blocked.Length; i++)
            {
                if (lower.Contains(blocked[i])) return 0;
            }

            // Tier by speed class FIRST so heavy reasoning models never outrank fast Flash/Lite models
            int tierScore;
            if (lower.Contains("flash-lite"))
            {
                tierScore = preferLite ? 1200 : 1020;
            }
            else if (lower.Contains("flash"))
            {
                tierScore = preferLite ? 1050 : 1200;
            }
            else if (lower.Contains("hydrogen"))
            {
                tierScore = preferLite ? 980 : 1120;
            }
            else if (lower.Contains("argon"))
            {
                tierScore = 400;
            }
            else if (lower.Contains("pro") || lower.Contains("neon") || lower.Contains("carbon") || lower.Contains("ultra"))
            {
                // Heavy reasoning models: only as absolute last resort
                tierScore = 150;
            }
            else
            {
                tierScore = 500;
            }

            // Version bonus within same speed tier
            int versionScore = 0;
            Match match = Regex.Match(lower, @"gemini-(\d+)(?:\.(\d+))?");
            if (match.Success)
            {
                int major = 0;
                int minor = 0;
                int.TryParse(match.Groups[1].Value, out major);
                if (match.Groups[2].Success) int.TryParse(match.Groups[2].Value, out minor);
                versionScore = (major * 25) + (minor * 3);
            }

            int score = tierScore + versionScore;

            if (lower.EndsWith("-latest")) score += 12;
            if (lower.Contains("preview")) score -= 6;
            if (lower.Contains("exp")) score -= 18;
            if (Regex.IsMatch(lower, @"-\d{3}$")) score -= 10;

            return score;
        }

        private static string BuildPayloadJson(
            string model,
            string systemPrompt,
            string userText,
            double temperature,
            bool includeThinkingConfig)
        {
            Dictionary<string, object> genConfig = new Dictionary<string, object>();
            genConfig["temperature"] = temperature;
            genConfig["maxOutputTokens"] = 1024;

            if (includeThinkingConfig)
            {
                Dictionary<string, object> thinkingConfig = BuildMinimalThinkingConfig(model);
                if (thinkingConfig != null)
                {
                    genConfig["thinkingConfig"] = thinkingConfig;
                }
            }

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["systemInstruction"] = new Dictionary<string, object>
            {
                {
                    "parts", new object[]
                    {
                        new Dictionary<string, object> { { "text", systemPrompt } }
                    }
                }
            };
            payload["contents"] = new object[]
            {
                new Dictionary<string, object>
                {
                    { "role", "user" },
                    {
                        "parts", new object[]
                        {
                            new Dictionary<string, object> { { "text", userText } }
                        }
                    }
                }
            };
            payload["generationConfig"] = genConfig;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            return serializer.Serialize(payload);
        }

        private static Dictionary<string, object> BuildMinimalThinkingConfig(string model)
        {
            string lower = (model ?? "").ToLowerInvariant();
            if (lower.Contains("2.5"))
            {
                Dictionary<string, object> cfg = new Dictionary<string, object>();
                cfg["thinkingBudget"] = 0;
                return cfg;
            }
            if (lower.Contains("gemini-3") || lower.Contains("gemini-4") || lower.Contains("flash"))
            {
                Dictionary<string, object> cfg = new Dictionary<string, object>();
                cfg["thinkingLevel"] = "MINIMAL";
                return cfg;
            }
            return null;
        }

        private async Task<GeminiResult> CallModelStreamAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string userText,
            double temperature,
            bool includeThinkingConfig,
            bool expectDirectionHeader,
            Action<string> onPartialText,
            Action<string> onDirectionDetected,
            CancellationToken ct)
        {
            try
            {
                string url = string.Format(
                    "https://generativelanguage.googleapis.com/v1beta/models/{0}:streamGenerateContent?alt=sse",
                    Uri.EscapeDataString(model));

                string bodyJson = BuildPayloadJson(model, systemPrompt, userText, temperature, includeThinkingConfig);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    req.Headers.Add("x-goog-api-key", apiKey);
                    req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

                    using (HttpResponseMessage resp = await SharedHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                    {
                        int statusCode = (int)resp.StatusCode;
                        if (!resp.IsSuccessStatusCode)
                        {
                            string errBody = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                            GeminiResult err = ErrorResult(FormatApiError(serializer, statusCode, errBody));
                            err.HttpStatusCode = statusCode;
                            return err;
                        }

                        StringBuilder rawBuilder = new StringBuilder();
                        string detectedDir = null;
                        bool headerResolved = !expectDirectionHeader;

                        using (Stream stream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            while (!reader.EndOfStream)
                            {
                                ct.ThrowIfCancellationRequested();
                                string line = await reader.ReadLineAsync().ConfigureAwait(false);
                                if (string.IsNullOrWhiteSpace(line)) continue;
                                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                                string dataJson = line.Substring(5).Trim();
                                if (string.IsNullOrEmpty(dataJson) || dataJson == "[DONE]") continue;

                                string chunk = ExtractResponseText(serializer, dataJson);
                                if (string.IsNullOrEmpty(chunk)) continue;

                                rawBuilder.Append(chunk);
                                string currentRaw = rawBuilder.ToString();

                                if (!headerResolved)
                                {
                                    string trimmedStart = currentRaw.TrimStart();
                                    if (trimmedStart.Length < 8 && trimmedStart.StartsWith("["))
                                    {
                                        // Wait for complete [PT->EN] or [EN->PT] tag before streaming
                                        continue;
                                    }

                                    if (trimmedStart.StartsWith("[PT->EN]", StringComparison.OrdinalIgnoreCase))
                                    {
                                        detectedDir = "PT → EN";
                                        headerResolved = true;
                                        if (onDirectionDetected != null) onDirectionDetected(detectedDir);
                                    }
                                    else if (trimmedStart.StartsWith("[EN->PT]", StringComparison.OrdinalIgnoreCase))
                                    {
                                        detectedDir = "EN → PT";
                                        headerResolved = true;
                                        if (onDirectionDetected != null) onDirectionDetected(detectedDir);
                                    }
                                    else
                                    {
                                        headerResolved = true;
                                    }
                                }

                                if (headerResolved && onPartialText != null)
                                {
                                    string display = StripDirectionTag(currentRaw);
                                    if (!string.IsNullOrEmpty(display))
                                    {
                                        onPartialText(display);
                                    }
                                }
                            }
                        }

                        string finalRaw = rawBuilder.ToString().Trim();
                        if (string.IsNullOrWhiteSpace(finalRaw))
                        {
                            return ErrorResult("O Gemini retornou uma resposta vazia. Tente reformular o texto.");
                        }

                        if (expectDirectionHeader && string.IsNullOrEmpty(detectedDir))
                        {
                            if (finalRaw.StartsWith("[PT->EN]", StringComparison.OrdinalIgnoreCase))
                                detectedDir = "PT → EN";
                            else if (finalRaw.StartsWith("[EN->PT]", StringComparison.OrdinalIgnoreCase))
                                detectedDir = "EN → PT";
                        }

                        GeminiResult ok = new GeminiResult();
                        ok.Success = true;
                        ok.Text = StripDirectionTag(finalRaw).Trim();
                        ok.DetectedDirection = detectedDir;
                        ok.ModelUsed = model;
                        return ok;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (ct.IsCancellationRequested)
                {
                    return ErrorResult("Cancelado.");
                }
                return ErrorResult("Tempo esgotado ao conectar no Gemini. Verifique sua internet.");
            }
            catch (HttpRequestException)
            {
                return ErrorResult("Sem conexão com a internet para consultar o Gemini.");
            }
            catch (Exception ex)
            {
                return ErrorResult("Erro inesperado: " + ex.Message);
            }
        }

        private async Task<GeminiResult> CallModelOnceAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string userText,
            double temperature,
            bool includeThinkingConfig,
            bool expectDirectionHeader,
            CancellationToken ct)
        {
            try
            {
                string url = string.Format(
                    "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent",
                    Uri.EscapeDataString(model));

                string bodyJson = BuildPayloadJson(model, systemPrompt, userText, temperature, includeThinkingConfig);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    req.Headers.Add("x-goog-api-key", apiKey);
                    req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

                    using (HttpResponseMessage resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false))
                    {
                        int statusCode = (int)resp.StatusCode;
                        string respBody = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

                        if (!resp.IsSuccessStatusCode)
                        {
                            GeminiResult err = ErrorResult(FormatApiError(serializer, statusCode, respBody));
                            err.HttpStatusCode = statusCode;
                            return err;
                        }

                        string extracted = ExtractResponseText(serializer, respBody);
                        if (string.IsNullOrWhiteSpace(extracted))
                        {
                            return ErrorResult("O Gemini retornou uma resposta vazia. Tente reformular o texto.");
                        }

                        string trimmed = extracted.Trim();
                        string detectedDir = null;
                        if (expectDirectionHeader)
                        {
                            if (trimmed.StartsWith("[PT->EN]", StringComparison.OrdinalIgnoreCase))
                                detectedDir = "PT → EN";
                            else if (trimmed.StartsWith("[EN->PT]", StringComparison.OrdinalIgnoreCase))
                                detectedDir = "EN → PT";
                        }

                        GeminiResult ok = new GeminiResult();
                        ok.Success = true;
                        ok.Text = StripDirectionTag(trimmed).Trim();
                        ok.DetectedDirection = detectedDir;
                        ok.ModelUsed = model;
                        return ok;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (ct.IsCancellationRequested)
                {
                    return ErrorResult("Cancelado.");
                }
                return ErrorResult("Tempo esgotado ao conectar no Gemini. Verifique sua internet.");
            }
            catch (HttpRequestException)
            {
                return ErrorResult("Sem conexão com a internet para consultar o Gemini.");
            }
            catch (Exception ex)
            {
                return ErrorResult("Erro inesperado: " + ex.Message);
            }
        }

        private static string StripDirectionTag(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string t = text.TrimStart();
            if (t.StartsWith("[PT->EN]", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("[EN->PT]", StringComparison.OrdinalIgnoreCase))
            {
                return t.Substring(8).TrimStart('\r', '\n', ' ');
            }
            return text;
        }

        private static string ExtractResponseText(JavaScriptSerializer serializer, string json)
        {
            object rootObj = serializer.DeserializeObject(json);
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("candidates")) return null;

            object[] candidates = root["candidates"] as object[];
            if (candidates == null || candidates.Length == 0) return null;

            Dictionary<string, object> firstCand = candidates[0] as Dictionary<string, object>;
            if (firstCand == null || !firstCand.ContainsKey("content")) return null;

            Dictionary<string, object> content = firstCand["content"] as Dictionary<string, object>;
            if (content == null || !content.ContainsKey("parts")) return null;

            object[] parts = content["parts"] as object[];
            if (parts == null || parts.Length == 0) return null;

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                Dictionary<string, object> part = parts[i] as Dictionary<string, object>;
                if (part == null) continue;

                // Never leak internal reasoning/thought tokens into output
                if (part.ContainsKey("thought") && part["thought"] is bool && (bool)part["thought"])
                {
                    continue;
                }

                if (part.ContainsKey("text") && part["text"] != null)
                {
                    sb.Append(part["text"].ToString());
                }
            }
            return sb.ToString();
        }

        private static string FormatApiError(JavaScriptSerializer serializer, int code, string body)
        {
            if (code == 400 && body != null && body.IndexOf("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Chave da API do Gemini inválida. Confira se copiou a chave completa do Google AI Studio.";
            }
            if (code == 401 || code == 403)
            {
                return "Chave sem permissão ou inválida. Gere uma nova no Google AI Studio.";
            }
            if (code == 429)
            {
                return "Limite temporário do plano gratuito atingido. Aguarde alguns segundos e tente novamente.";
            }
            if (code == 503)
            {
                return "Servidores do Gemini ocupados no momento. Tente novamente em instantes.";
            }

            string detail = ExtractApiErrorMessage(serializer, body);
            if (!string.IsNullOrWhiteSpace(detail))
            {
                return string.Format("Erro do Gemini (HTTP {0}): {1}", code, detail);
            }
            return string.Format("Erro da API do Gemini (HTTP {0}).", code);
        }

        private static string ExtractApiErrorMessage(JavaScriptSerializer serializer, string body)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(body)) return null;
                Dictionary<string, object> root = serializer.DeserializeObject(body) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("error")) return null;
                Dictionary<string, object> err = root["error"] as Dictionary<string, object>;
                if (err == null || !err.ContainsKey("message") || err["message"] == null) return null;
                string msg = err["message"].ToString().Trim();
                if (msg.Length > 140) msg = msg.Substring(0, 140) + "...";
                return msg;
            }
            catch
            {
                return null;
            }
        }

        private static GeminiResult ErrorResult(string message)
        {
            GeminiResult r = new GeminiResult();
            r.Success = false;
            r.ErrorMessage = message;
            return r;
        }
    }
}
