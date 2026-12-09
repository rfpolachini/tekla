using System;
using System.Collections.Generic;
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
    }

    public class GeminiClient
    {
        private static readonly HttpClient SharedHttp;

        static GeminiClient()
        {
            // Enforce TLS 1.2 on .NET Framework 4.x
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            SharedHttp = new HttpClient();
            SharedHttp.Timeout = TimeSpan.FromSeconds(35);
        }

        public async Task<GeminiResult> RewritePortugueseAsync(
            AppConfig config,
            string inputText,
            RewriteTone tone,
            CancellationToken ct)
        {
            string toneInstruction = GetToneInstruction(tone);
            string userStyle = string.IsNullOrWhiteSpace(config.StyleProfile)
                ? AppInfo.DefaultStyleProfile
                : config.StyleProfile.Trim();

            string systemPrompt =
                "Voce e um editor especialista em Portugues do Brasil (PT-BR). " +
                "O usuario escreve rapido e pode cometer erros de digitacao, abreviacoes informais (vc, pq, hj, tb, agente), falta de pontuacao ou frases soltas. " +
                "Sua tarefa e entender exatamente a intencao do usuario e entregar o texto pronto para enviar.\n\n" +
                "Regras obrigatorias:\n" +
                "1. Portugues do Brasil impecavel (ortografia, acentuacao, crase, concordancia, regencia e pontuacao).\n" +
                "2. Preserve fielmente o sentido, fatos, datas, nomes e intencao originais. Nunca invente informacoes.\n" +
                "3. Estilo solicitado agora: " + toneInstruction + "\n" +
                "4. Preferencias fixas de estilo do usuario: " + userStyle + "\n" +
                "5. Retorne APENAS o texto final pronto para copiar e enviar. Nao inclua saudacoes extras, explicacoes, aspas em volta nem prefixos como 'Aqui esta:'.";

            return await GenerateWithFallbackAsync(config, systemPrompt, inputText, 0.35, ct);
        }

        public async Task<GeminiResult> RefineResultAsync(
            AppConfig config,
            string originalText,
            string currentResult,
            string instruction,
            bool isTranslation,
            CancellationToken ct)
        {
            string contextRole = isTranslation
                ? "Voce e um tradutor e editor bilingue (PT-BR / Ingles). Ajuste a traducao atual conforme o pedido do usuario, mantendo naturalidade e precisao."
                : "Voce e um editor especialista em Portugues do Brasil (PT-BR). Ajuste o texto atual conforme o pedido do usuario, mantendo gramatica impecavel e naturalidade.";

            string systemPrompt =
                contextRole + "\n" +
                "Regras:\n" +
                "1. Aplique exatamente o ajuste pedido pelo usuario.\n" +
                "2. Preserve as informacoes reais do texto original.\n" +
                "3. Retorne APENAS o texto final ajustado, sem comentarios, sem aspas extras e sem explicacoes.";

            string prompt =
                "Texto original:\n" + originalText + "\n\n" +
                "Versao atual:\n" + currentResult + "\n\n" +
                "Ajuste pedido:\n" + instruction;

            return await GenerateWithFallbackAsync(config, systemPrompt, prompt, 0.35, ct);
        }

        public async Task<GeminiResult> TranslateAsync(
            AppConfig config,
            string inputText,
            TranslateDirection direction,
            bool formalTone,
            CancellationToken ct)
        {
            string register = formalTone
                ? "Tom profissional mais formal e polido."
                : "Tom profissional leve, natural e idiomatico (como falantes nativos escrevem no trabalho no dia a dia).";

            string dirRule;
            bool expectHeader = false;
            if (direction == TranslateDirection.PtToEn)
            {
                dirRule = "Traduza do Portugues do Brasil para o Ingles (US) natural. Entenda abreviacoes ou digitacao rapida em PT-BR antes de traduzir.";
            }
            else if (direction == TranslateDirection.EnToPt)
            {
                dirRule = "Traduza do Ingles para o Portugues do Brasil natural e fluente.";
            }
            else
            {
                expectHeader = true;
                dirRule =
                    "Detecte automaticamente o idioma do texto:\n" +
                    "- Se estiver em Portugues, traduza para Ingles (US) natural e comece a resposta EXATAMENTE com a linha: [PT->EN]\n" +
                    "- Se estiver em Ingles, traduza para Portugues do Brasil natural e comece a resposta EXATAMENTE com a linha: [EN->PT]\n" +
                    "Na linha seguinte, coloque APENAS a traducao final.";
            }

            string systemPrompt =
                "Voce e um tradutor bilingue especialista em Portugues do Brasil e Ingles.\n" +
                dirRule + "\n" +
                "Estilo: " + register + "\n" +
                "Nao inclua explicacoes, comentarios ou aspas extras.";

            GeminiResult res = await GenerateWithFallbackAsync(config, systemPrompt, inputText, 0.25, ct);
            if (res.Success && expectHeader && !string.IsNullOrEmpty(res.Text))
            {
                string trimmed = res.Text.Trim();
                if (trimmed.StartsWith("[PT->EN]", StringComparison.OrdinalIgnoreCase))
                {
                    res.DetectedDirection = "PT → EN";
                    res.Text = trimmed.Substring(8).Trim();
                }
                else if (trimmed.StartsWith("[EN->PT]", StringComparison.OrdinalIgnoreCase))
                {
                    res.DetectedDirection = "EN → PT";
                    res.Text = trimmed.Substring(8).Trim();
                }
            }
            else if (res.Success)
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

            // Discover active models enabled for this key so Tekla always picks working models
            List<string> discovered = await DiscoverAvailableModelsAsync(cleanKey, ct).ConfigureAwait(false);
            if (discovered.Count > 0)
            {
                config.PrimaryModel = discovered[0];
                config.FallbackModel = discovered.Count > 1 ? discovered[1] : discovered[0];
            }

            AppConfig probe = new AppConfig();
            probe.ApiKey = cleanKey;
            probe.PrimaryModel = config.PrimaryModel;
            probe.FallbackModel = config.FallbackModel;

            GeminiResult res = await GenerateWithFallbackAsync(
                probe,
                "Responda apenas com a palavra: OK",
                "Teste de conexao.",
                0.0,
                ct).ConfigureAwait(false);

            if (res.Success)
            {
                config.PrimaryModel = probe.PrimaryModel;
                config.FallbackModel = probe.FallbackModel;
            }

            return res;
        }

        private static string GetToneInstruction(RewriteTone tone)
        {
            switch (tone)
            {
                case RewriteTone.MaisDireto:
                    return "Profissional, direto ao ponto e conciso. Corte palavras desnecessarias mantendo clareza e educacao.";
                case RewriteTone.MaisLeve:
                    return "Natural, leve, acolhedor e fluido, com portugues correto, perfeito para conversa rapida de trabalho.";
                case RewriteTone.SoCorrigir:
                    return "Apenas correcao cirurgica de ortografia, acentuacao, crase, pontuacao e concordancia. Preserve ao maximo o vocabulario e o ritmo originais.";
                default:
                    return "Profissional leve: claro, bem estruturado e confiante, mas humano e sem formalidade excessiva.";
            }
        }

        private async Task<GeminiResult> GenerateWithFallbackAsync(
            AppConfig config,
            string systemPrompt,
            string userText,
            double temperature,
            CancellationToken ct)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.ApiKey))
            {
                return ErrorResult("Configure sua chave da API do Gemini nas Configurações.");
            }

            string apiKey = config.ApiKey.Trim();
            string primary = string.IsNullOrWhiteSpace(config.PrimaryModel)
                ? AppInfo.DefaultPrimaryModel
                : config.PrimaryModel.Trim();
            string fallback = string.IsNullOrWhiteSpace(config.FallbackModel)
                ? AppInfo.DefaultFallbackModel
                : config.FallbackModel.Trim();

            GeminiResult first = await CallModelAsync(apiKey, primary, systemPrompt, userText, temperature, ct).ConfigureAwait(false);
            if (first.Success)
            {
                return first;
            }

            // Fail fast on auth errors (no point retrying models)
            if (first.HttpStatusCode == 400 || first.HttpStatusCode == 401 || first.HttpStatusCode == 403)
            {
                return first;
            }

            // Try configured fallback if different
            GeminiResult lastError = first;
            if ((first.HttpStatusCode == 429 || first.HttpStatusCode == 503 || first.HttpStatusCode == 404) &&
                !string.Equals(primary, fallback, StringComparison.OrdinalIgnoreCase))
            {
                GeminiResult second = await CallModelAsync(apiKey, fallback, systemPrompt, userText, temperature, ct).ConfigureAwait(false);
                if (second.Success)
                {
                    if (first.HttpStatusCode == 404)
                    {
                        config.PrimaryModel = fallback;
                        ConfigManager.Save(config);
                    }
                    return second;
                }
                lastError = second;
            }

            // Automatic model discovery if models returned 404 (deprecated/renamed) or quota exhausted
            if (lastError.HttpStatusCode == 404 || lastError.HttpStatusCode == 429 || lastError.HttpStatusCode == 503)
            {
                List<string> discovered = await DiscoverAvailableModelsAsync(apiKey, ct).ConfigureAwait(false);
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
                    GeminiResult attempt = await CallModelAsync(apiKey, candidate, systemPrompt, userText, temperature, ct).ConfigureAwait(false);
                    if (attempt.Success)
                    {
                        // Persist discovered active models so future calls are instant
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

        private async Task<List<string>> DiscoverAvailableModelsAsync(string apiKey, CancellationToken ct)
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

                            int score = ScoreTextModel(id);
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

        private static int ScoreTextModel(string id)
        {
            string lower = id.ToLowerInvariant();
            if (!lower.StartsWith("gemini-")) return 0;

            string[] blocked = new string[]
            {
                "embedding", "imagen", "veo", "tts", "audio", "aqa",
                "robotics", "computer-use", "image", "live", "vision",
                "thinking-exp", "deep-research"
            };
            for (int i = 0; i < blocked.Length; i++)
            {
                if (lower.Contains(blocked[i])) return 0;
            }

            int score = 100;

            // Parse major.minor version (e.g. gemini-3.8-flash -> 38, gemini-4-hydrogen -> 40)
            Match match = Regex.Match(lower, @"gemini-(\d+)(?:\.(\d+))?");
            if (match.Success)
            {
                int major = 0;
                int minor = 0;
                int.TryParse(match.Groups[1].Value, out major);
                if (match.Groups[2].Success) int.TryParse(match.Groups[2].Value, out minor);
                score += (major * 100) + (minor * 10);
            }

            // Favor fast, high-quota text models for instant rewriting/translation
            if (lower.Contains("flash-lite")) score += 65;
            else if (lower.Contains("flash")) score += 90;
            else if (lower.Contains("hydrogen")) score += 85;
            else if (lower.Contains("argon")) score += 70;
            else if (lower.Contains("pro")) score += 45;

            if (lower.EndsWith("-latest")) score += 15;
            if (lower.Contains("preview")) score -= 8;
            if (lower.Contains("exp")) score -= 18;
            if (Regex.IsMatch(lower, @"-\d{3}$")) score -= 12; // Dated snapshot

            return score;
        }

        private async Task<GeminiResult> CallModelAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string userText,
            double temperature,
            CancellationToken ct)
        {
            int statusCode = 0;
            try
            {
                string url = string.Format(
                    "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent",
                    Uri.EscapeDataString(model));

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
                payload["generationConfig"] = new Dictionary<string, object>
                {
                    { "temperature", temperature }
                };

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;
                string bodyJson = serializer.Serialize(payload);

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    req.Headers.Add("x-goog-api-key", apiKey);
                    req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

                    using (HttpResponseMessage resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false))
                    {
                        statusCode = (int)resp.StatusCode;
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

                        GeminiResult ok = new GeminiResult();
                        ok.Success = true;
                        ok.Text = extracted.Trim();
                        ok.ModelUsed = model;
                        return ok;
                    }
                }
            }
            catch (TaskCanceledException)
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
                if (part != null && part.ContainsKey("text") && part["text"] != null)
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
