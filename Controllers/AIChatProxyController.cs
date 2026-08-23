using Microsoft.AspNetCore.Mvc;
using System.Net.Http;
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
        var baseUrl = _config["AIChat:BaseUrl"] ?? "https://localhost:7130/";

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

    [HttpPost("conversations")]
    public async Task<IActionResult> CreateConversation([FromBody] JsonElement body)
    {
        try
        {
            using var client = CreateClient();
            var content = new StringContent(body.GetRawText(), System.Text.Encoding.UTF8);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var resp = await client.PostAsync("api/AIChat/conversations", content);
            var respText = await resp.Content.ReadAsStringAsync();

            _logger.LogInformation("CreateConversation -> upstream {Url} returned {Status}", client.BaseAddress + "api/AIChat/conversations", resp.StatusCode);

            if (string.IsNullOrWhiteSpace(respText))
            {
                return StatusCode((int)resp.StatusCode, new { error = "Upstream API returned empty body", status = (int)resp.StatusCode });
            }

            return new ContentResult { Content = respText, ContentType = resp.Content.Headers.ContentType?.ToString() ?? "application/json", StatusCode = (int)resp.StatusCode };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateConversation proxy failed");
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
    public async Task<IActionResult> SendMessage(string id, [FromBody] JsonElement body)
    {
        try
        {
            using var client = CreateClient();
            var url = $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages";
            var content = new StringContent(body.GetRawText(), System.Text.Encoding.UTF8);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var resp = await client.PostAsync(url, content);
            var respText = await resp.Content.ReadAsStringAsync();

            _logger.LogInformation("SendMessage -> upstream {Url} returned {Status}", client.BaseAddress + url, resp.StatusCode);

            if (string.IsNullOrWhiteSpace(respText))
            {
                return StatusCode((int)resp.StatusCode, new { error = "Upstream API returned empty body", status = (int)resp.StatusCode });
            }

            return new ContentResult { Content = respText, ContentType = resp.Content.Headers.ContentType?.ToString() ?? "application/json", StatusCode = (int)resp.StatusCode };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SendMessage proxy failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
    }
}
