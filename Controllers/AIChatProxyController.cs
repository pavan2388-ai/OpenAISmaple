using Microsoft.AspNetCore.Mvc;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;

namespace SampleAI.Controllers;

[ApiController]
[Route("ai/proxy")]
public class AIChatProxyController : ControllerBase
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<AIChatProxyController> _logger;

    public AIChatProxyController(IHttpClientFactory httpFactory, IConfiguration config, ILogger<AIChatProxyController> logger)
    {
        _httpFactory = httpFactory;
        _config = config;
        _logger = logger;
    }

    private HttpClient CreateClient()
    {
        var baseUrl = _config["AIChat:BaseUrl"] ?? "http://localhost:5227/";

        // If the target is localhost (development) or explicitly allowed, permit insecure TLS for dev certs.
        // Prefer trusting the dev certificate (dotnet dev-certs) over allowing insecure validation.
        var allowInsecure = string.Equals(_config["AIChat:AllowInsecure"], "true", StringComparison.OrdinalIgnoreCase);
        var isLocal = false;
        try
        {
            var u = new Uri(baseUrl);
            isLocal = u.IsLoopback || string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            // ignore
        }

        if (isLocal || allowInsecure)
        {
            var handler = new HttpClientHandler();
            // Accept any server certificate for local development only
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
            var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
            return client;
        }

        var clientDefault = _httpFactory.CreateClient();
        clientDefault.BaseAddress = new Uri(baseUrl);
        return clientDefault;
    }

    //[HttpPost("conversations")]
    //public async Task<IActionResult> CreateConversation([FromBody] JsonElement body)
    //{
    //    try
    //    {
    //        using var client = CreateClient();

    //        // Build merged payload ensuring TenantId and UserId are valid.
    //        var raw = body.GetRawText();
    //        string payloadJson;
    //        try
    //        {
    //            string defaultTenant = "00000000-0000-0000-0000-000000000000";
    //            int defaultUser = 1;

    //            string title = "Web Chat";
    //            int maxTurns = 50;

    //            if (!string.IsNullOrWhiteSpace(raw) && raw.Trim() != "{}")
    //            {
    //                try
    //                {
    //                    using var doc = JsonDocument.Parse(raw);
    //                    var root = doc.RootElement;
    //                    if (root.TryGetProperty("Title", out var t) && t.ValueKind == JsonValueKind.String)
    //                        title = t.GetString() ?? title;
    //                    if (root.TryGetProperty("MaxTurns", out var mt) && mt.ValueKind == JsonValueKind.Number && mt.TryGetInt32(out var v))
    //                        maxTurns = v;
    //                    if (root.TryGetProperty("TenantId", out var ten) && ten.ValueKind == JsonValueKind.String)
    //                    {
    //                        var tenStr = ten.GetString();
    //                        if (!string.IsNullOrWhiteSpace(tenStr) && Guid.TryParse(tenStr, out _))
    //                        {
    //                            defaultTenant = tenStr!; // use provided
    //                        }
    //                    }
    //                    if (root.TryGetProperty("UserId", out var uid) && uid.ValueKind == JsonValueKind.Number && uid.TryGetInt32(out var ui))
    //                    {
    //                        defaultUser = ui; // use provided
    //                    }
    //                }
    //                catch (JsonException) { /* ignore parse errors and fall back to defaults */ }
    //            }

                //            // Use the requested test payload by default for development so upstream receives valid data
                //            var merged = new
                //            {
                //                tenantId = string.IsNullOrWhiteSpace(defaultTenant) ? "3fa85f64-5717-4562-b3fc-2c963f66afa6" : defaultTenant,
                //                userId = defaultUser == 0 ? 6 : defaultUser,
                //                title = title,
                //                maxTurns = maxTurns,
                //                contextType = "dsdsdsd",
                //                contextEntityType = "dsdsdsd",
                //                contextId = 6
                //            };

                //            payloadJson = JsonSerializer.Serialize(merged);
                //            _logger.LogInformation("CreateConversation: sending merged payload for upstream: {Payload}", payloadJson);
    //        }
    //        catch (Exception ex)
    //        {
    //            _logger.LogError(ex, "Failed to build merged payload");
    //            payloadJson = "{\"TenantId\":\"00000000-0000-0000-0000-000000000000\",\"UserId\":1}";
    //        }

    //        var content = new StringContent(payloadJson, System.Text.Encoding.UTF8);
    //        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
    //        var resp = await client.PostAsync("api/AIChat/conversations", content);
    //        var respText = await resp.Content.ReadAsStringAsync();

    //        _logger.LogInformation("CreateConversation -> upstream {Url} returned {Status}", client.BaseAddress + "api/AIChat/conversations", resp.StatusCode);

    //        if (string.IsNullOrWhiteSpace(respText))
    //        {
    //            return StatusCode((int)resp.StatusCode, new { error = "Upstream API returned empty body", status = (int)resp.StatusCode });
    //        }

    //        return new ContentResult { Content = respText, ContentType = resp.Content.Headers.ContentType?.ToString() ?? "application/json", StatusCode = (int)resp.StatusCode };
    //    }
    //    catch (Exception ex)
    //    {
    //        _logger.LogError(ex, "CreateConversation proxy failed");
    //        return Problem(detail: ex.Message, statusCode: 502);
    //    }
    //}

    [HttpPost("conversations")]
    public async Task<IActionResult> CreateConversation()
    {
        try
        {
            using var client = CreateClient();

            // Hard-coded payload for testing
            var payload = new
            {
                tenantId = "3fa85f64-5717-4562-b3fc-2c963f66afa6",
                userId = 6,
                title = "dsdsdsdsds",
                maxTurns = 7,
                contextType = "dsdsdsd",
                contextEntityType = "dsdsdsd",
                contextId = 6
            };

            var payloadJson = JsonSerializer.Serialize(payload);

            _logger.LogInformation(
                "CreateConversation payload: {Payload}",
                payloadJson);

            using var content = new StringContent(
                payloadJson,
                Encoding.UTF8,
                "application/json");

            var url = "api/AIChat/conversations";

            _logger.LogInformation(
                "Calling upstream API: {Url}",
                client.BaseAddress + url);

            var resp = await client.PostAsync(url, content);

            var respText = await resp.Content.ReadAsStringAsync();

            _logger.LogInformation(
                "Upstream API returned: {StatusCode}, Response: {Response}",
                resp.StatusCode,
                respText);

            return new ContentResult
            {
                StatusCode = (int)resp.StatusCode,
                Content = respText,
                ContentType = resp.Content.Headers.ContentType?.ToString()
                             ?? "application/json"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateConversation proxy failed");

            return StatusCode(502, new
            {
                error = ex.Message,
                innerError = ex.InnerException?.Message
            });
        }
    }


    //[HttpPost("conversations")]
    //public async Task<IActionResult> CreateConversation(
    //[FromBody] CreateConversationRequest request)
    //{
    //    try
    //    {
    //        using var client = CreateClient();

    //        var payloadJson = JsonSerializer.Serialize(request);

    //        using var content = new StringContent(
    //            payloadJson,
    //            Encoding.UTF8,
    //            "application/json");

    //        var response = await client.PostAsync(
    //            "api/AIChat/conversations",
    //            content);

    //        var responseBody =
    //            await response.Content.ReadAsStringAsync();

    //        return new ContentResult
    //        {
    //            StatusCode = (int)response.StatusCode,
    //            Content = responseBody,
    //            ContentType = "application/json"
    //        };
    //    }
    //    catch (Exception ex)
    //    {
    //        _logger.LogError(ex,
    //            "CreateConversation proxy failed");

    //        return StatusCode(502, new
    //        {
    //            error = ex.Message,
    //            innerError = ex.InnerException?.Message
    //        });
    //    }
    //}


    // Debugging endpoint to verify upstream connectivity from the proxy server.
    [HttpGet("_ping")]
    public async Task<IActionResult> Ping()
    {
        try
        {
            using var client = CreateClient();

            // simple GET to base
            HttpResponseMessage baseResp;
            try
            {
                baseResp = await client.GetAsync("/");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ping base GET failed");
                return Problem(detail: "GET base failed: " + ex.Message, statusCode: 502);
            }

            var baseText = await baseResp.Content.ReadAsStringAsync();

            // POST create conversation with defaults
            var payload = new
            {
                TenantId = "00000000-0000-0000-0000-000000000000",
                UserId = 1,
                Title = "Ping",
                MaxTurns = 1
            };

            var content = new StringContent(System.Text.Json.JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            HttpResponseMessage postResp;
            try
            {
                postResp = await client.PostAsync("api/AIChat/conversations", content);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ping POST failed");
                return Problem(detail: "POST create failed: " + ex.Message, statusCode: 502);
            }

            var postText = await postResp.Content.ReadAsStringAsync();

            return Ok(new
            {
                baseCheck = new { status = (int)baseResp.StatusCode, snippet = (baseText != null && baseText.Length > 1000) ? baseText.Substring(0, 1000) : baseText },
                create = new { status = (int)postResp.StatusCode, body = postText }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ping failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
    }

    [HttpGet("conversations/{id}")]
    public async Task<IActionResult> GetConversation(string id)
    {
        try
        {
            using var client = CreateClient();
            var url = $"api/AIChat/conversations/{Uri.EscapeDataString(id)}";
            var resp = await client.GetAsync(url);
            var respText = await resp.Content.ReadAsStringAsync();

            _logger.LogInformation("GetConversation -> upstream {Url} returned {Status}", client.BaseAddress + url, resp.StatusCode);

            if (string.IsNullOrWhiteSpace(respText))
            {
                return StatusCode((int)resp.StatusCode, new { error = "Upstream API returned empty body", status = (int)resp.StatusCode });
            }

            return new ContentResult { Content = respText, ContentType = resp.Content.Headers.ContentType?.ToString() ?? "application/json", StatusCode = (int)resp.StatusCode };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetConversation proxy failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
    }

    [HttpPost("conversations/{id}/messages")]
    public async Task<IActionResult> SendMessage(string id)
    {
        try
        {
            using var client = CreateClient();

            // Hard-coded payload matching SendMessageRequest
            var payload = new
            {
                conversationId = Guid.Parse(id),
                role = "User",
                content = "What is a case?",
                functionName = (string?)null,
                functionArgs = (string?)null
            };

            var payloadJson = JsonSerializer.Serialize(payload);

            _logger.LogInformation(
                "SendMessage payload: {Payload}",
                payloadJson);

            using var content = new StringContent(
                payloadJson,
                Encoding.UTF8,
                "application/json");

            var url =
                $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages";

            _logger.LogInformation(
                "Calling upstream API: {Url}",
                client.BaseAddress + url);

            var resp = await client.PostAsync(url, content);

            var respText =
                await resp.Content.ReadAsStringAsync();

            _logger.LogInformation(
                "Upstream response: {StatusCode} - {Response}",
                resp.StatusCode,
                respText);

            if (string.IsNullOrWhiteSpace(respText))
            {
                return StatusCode(
                    (int)resp.StatusCode,
                    new
                    {
                        error = "Upstream API returned empty body",
                        status = (int)resp.StatusCode
                    });
            }

            return new ContentResult
            {
                Content = respText,
                ContentType =
                    resp.Content.Headers.ContentType?.ToString()
                    ?? "application/json",
                StatusCode = (int)resp.StatusCode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SendMessage proxy failed");

            return StatusCode(502, new
            {
                error = ex.Message,
                innerError = ex.InnerException?.Message
            });
        }
    }

    public class SendMessageRequest
    {
        public Guid ConversationId { get; set; }
        public string? Role { get; set; }
        public string? Content { get; set; }
        public string? FunctionName { get; set; }
        public string? FunctionArgs { get; set; }
    }
    public class CreateConversationRequest
    {
        public Guid TenantId { get; set; }

        public int UserId { get; set; }

        public string Title { get; set; } = string.Empty;

        public int MaxTurns { get; set; }

        public string? ContextType { get; set; }

        public string? ContextEntityType { get; set; }

        public int? ContextId { get; set; }
    }
}
