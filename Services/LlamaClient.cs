using System.Net;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace SampleAI.Services;

public class LlamaClient
{
    private readonly HttpClient _http;
    private readonly string _model;

    public LlamaClient(HttpClient http, IConfiguration config)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _model = config["Llama:Model"] ?? throw new ArgumentNullException("Llama:Model configuration is required");
    }

    //public async Task<string> ChatAsync(string prompt, string? model = null, int maxNewTokens = 256, CancellationToken ct = default)
    //{
    //    if (string.IsNullOrWhiteSpace(prompt)) return string.Empty;

    //    var targetModel = string.IsNullOrEmpty(model) ? _model : model;

    //    var baseAddress = _http.BaseAddress;
    //    var isLocalOllama = baseAddress != null && (baseAddress.IsLoopback || string.Equals(baseAddress.Host, "localhost", StringComparison.OrdinalIgnoreCase));

    //    if (isLocalOllama)
    //    {
    //        var ollamaPayload = new
    //        {
    //            model = targetModel,
    //            prompt = prompt,
    //            stream = false,
    //            options = new
    //            {
    //                num_predict = maxNewTokens
    //            }
    //        };
    //        using var resp = await _http.PostAsJsonAsync("api/generate", ollamaPayload, ct);
    //        resp.EnsureSuccessStatusCode();

    //        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);

    //        if (json.ValueKind == JsonValueKind.Object)
    //        {
    //            if (json.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
    //            {
    //                var first = choices[0];
    //                if (first.ValueKind == JsonValueKind.Object)
    //                {
    //                    if (first.TryGetProperty("text", out var t)) return t.GetString() ?? string.Empty;
    //                    if (first.TryGetProperty("content", out var c)) return c.GetString() ?? string.Empty;
    //                }
    //                else if (first.ValueKind == JsonValueKind.String)
    //                {
    //                    return first.GetString() ?? string.Empty;
    //                }
    //            }

    //            if (json.TryGetProperty("output", out var output) && output.ValueKind == JsonValueKind.Array && output.GetArrayLength() > 0)
    //            {
    //                var sb = new System.Text.StringBuilder();
    //                foreach (var item in output.EnumerateArray())
    //                {
    //                    if (item.ValueKind == JsonValueKind.String) sb.Append(item.GetString());
    //                    else sb.Append(item.ToString());
    //                }
    //                return sb.ToString();
    //            }
    //        }

    //        return json.ToString();
    //    }

    //    var payload = new
    //    {
    //        inputs = prompt,
    //        parameters = new { max_new_tokens = maxNewTokens }
    //    };

    //    using var hfResp = await _http.PostAsJsonAsync($"models/{targetModel}", payload, ct);
    //    hfResp.EnsureSuccessStatusCode();

    //    var hfJson = await hfResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);

    //    if (hfJson.ValueKind == JsonValueKind.Array && hfJson.GetArrayLength() > 0)
    //    {
    //        var first = hfJson.EnumerateArray().First();
    //        if (first.TryGetProperty("generated_text", out var gt))
    //            return gt.GetString() ?? string.Empty;
    //    }

    //    return hfJson.ToString();
    //}


    public async Task<string> ChatAsync(
    string prompt,
    string? model = null,
    int maxNewTokens = 512,
    CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            return string.Empty;

        var targetModel = string.IsNullOrWhiteSpace(model)
            ? _model
            : model;

        var ollamaPayload = new
        {
            model = targetModel,
            prompt = prompt,
            stream = false,
            options = new
            {
                num_predict = maxNewTokens
            }
        };

        using var resp = await _http.PostAsJsonAsync(
            "api/generate",
            ollamaPayload,
            ct);

        resp.EnsureSuccessStatusCode();

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(
            cancellationToken: ct);

        // Ollama response:
        // {
        //   "model": "llama3.2:3b",
        //   "response": "Java is...",
        //   "done": true
        // }

        if (json.ValueKind == JsonValueKind.Object &&
            json.TryGetProperty("response", out var response))
        {
            return response.GetString() ?? string.Empty;
        }

        return json.ToString();
    }
}
