using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SampleAI.Services;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SampleAI.Controllers;

[ApiController]
[Route("ai/proxy")]
public class AIChatProxyController : ControllerBase
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<AIChatProxyController> _logger;
    private readonly LlamaClient _llama;

    public AIChatProxyController(IHttpClientFactory httpFactory, IConfiguration config, ILogger<AIChatProxyController> logger, LlamaClient llama)
    {
        _httpFactory = httpFactory;
        _config = config;
        _logger = logger;
         _llama = llama;
    }

    // Create conversation then immediately send the provided message (development flow)
    [HttpPost("conversations/create-and-send")]
    public async Task<IActionResult> CreateAndSend([FromBody] JsonElement body)
    {
        try
        {
            using var client = CreateClient();

            // Create conversation using same hard-coded payload used by CreateConversation
            var payload = new
            {
                tenantId = "3fa85f64-5717-4562-b3fc-2c963f66afa6",
                userId = 6,
                title = "Chat",
                maxTurns = 7,
                contextType = "Chat",
                contextEntityType = "Chat",
                contextId = 6
            };

            var payloadJson = JsonSerializer.Serialize(payload);
            using var content = new StringContent(payloadJson, Encoding.UTF8, "application/json");

            var createUrl = "api/AIChat/conversations";
            var createResp = await client.PostAsync(createUrl, content);
            var createText = await createResp.Content.ReadAsStringAsync();

            if (!createResp.IsSuccessStatusCode)
            {
                _logger.LogWarning("CreateAndSend: upstream create failed {Status} {Body}", createResp.StatusCode, createText);
                return StatusCode((int)createResp.StatusCode, createText);
            }

            // parse conversation id from create response
            string convId = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(createText))
                {
                    using var doc = JsonDocument.Parse(createText);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("conversationId", out var cid)) convId = cid.GetString();
                    else if (root.TryGetProperty("conversation_id", out var cid2)) convId = cid2.GetString();
                    else if (root.TryGetProperty("id", out var idp)) convId = idp.GetString();
                    else if (root.TryGetProperty("ConversationId", out var cid3)) convId = cid3.GetString();
                }
            }
            catch (JsonException) { /* ignore */ }

            if (string.IsNullOrWhiteSpace(convId))
            {
                _logger.LogWarning("CreateAndSend: could not extract conversation id from create response: {Resp}", createText);
                return StatusCode(500, new { error = "Could not determine conversation id", upstream = createText });
            }

            // Get message from request body. Accept { content: "..." } or plain string
            string messageContent = null;
            try
            {
                if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                    messageContent = c.GetString();
                else if (body.ValueKind == JsonValueKind.String)
                    messageContent = body.GetString();
            }
            catch { }

            if (string.IsNullOrEmpty(messageContent)) messageContent = "Hello";

            var msgPayload = new
            {
                role = "User",
                content = messageContent
            };

            var msgJson = JsonSerializer.Serialize(msgPayload);
            using var msgContent = new StringContent(msgJson, Encoding.UTF8, "application/json");

            var msgUrl = $"api/AIChat/conversations/{Uri.EscapeDataString(convId)}/messages";
            var msgResp = await client.PostAsync(msgUrl, msgContent);
            var msgText = await msgResp.Content.ReadAsStringAsync();

            // Return combined result
            return Ok(new
            {
                conversation = JsonSerializer.Deserialize<object>(createText),
                messageResponse = msgResp.IsSuccessStatusCode ? JsonSerializer.Deserialize<object>(msgText) : new { status = (int)msgResp.StatusCode, body = msgText }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateAndSend failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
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
            var client = new HttpClient(handler)
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = TimeSpan.FromMinutes(5)
            };
            return client;
        }

        var clientDefault = _httpFactory.CreateClient();

        clientDefault.BaseAddress = new Uri(baseUrl);
        clientDefault.Timeout = TimeSpan.FromMinutes(5);

        return clientDefault;
    }

    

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
                title = "Conversation",
                maxTurns = 7,
                contextType = "Conversation",
                contextEntityType = "Conversation",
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

    [HttpGet("conversations")]
    public async Task<IActionResult> GetConversations()
    {
        try
        {
            using var client = CreateClient();
            var url = "api/AIChat/conversations";
            var response = await client.GetAsync(url);
            var responseText = await response.Content.ReadAsStringAsync();

            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                Content = responseText,
                ContentType = response.Content.Headers.ContentType?.ToString() ?? "application/json"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetConversations proxy failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
    }

    [HttpGet("conversations/{id}/messages/all")]
    public async Task<IActionResult> GetAllMessages(string id)
    {
        try
        {
            if (!Guid.TryParse(id, out _))
                return BadRequest(new { error = "Invalid conversation ID." });

            using var client = CreateClient();
            var url = $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages/all";
            var response = await client.GetAsync(url);
            var responseText = await response.Content.ReadAsStringAsync();

            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                Content = responseText,
                ContentType = response.Content.Headers.ContentType?.ToString() ?? "application/json"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAllMessages proxy failed");
            return Problem(detail: ex.Message, statusCode: 502);
        }
    }

    //[HttpPost("conversations/{id}/messages")]
    //public async Task<IActionResult> SendMessage(
    //string id,
    //[FromBody] SendMessageRequest request)
    //{
    //    try
    //    {
    //        using var client = CreateClient();

    //        // Validate conversation ID
    //        if (!Guid.TryParse(id, out var conversationId))
    //        {
    //            return BadRequest(new
    //            {
    //                error = "Invalid conversation ID."
    //            });
    //        }

    //        // Make sure body ConversationId matches URL
    //        request.ConversationId = conversationId;

    //        // Serialize request
    //        var payloadJson = JsonSerializer.Serialize(request);

    //        _logger.LogInformation(
    //            "SendMessage payload: {Payload}",
    //            payloadJson);

    //        using var content = new StringContent(
    //            payloadJson,
    //            Encoding.UTF8,
    //            "application/json");

    //        var url =
    //            $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages";

    //        _logger.LogInformation(
    //            "Calling upstream API: {Url}",
    //            client.BaseAddress + url);

    //        var resp = await client.PostAsync(url, content);

    //        var respText =
    //            await resp.Content.ReadAsStringAsync();

    //        _logger.LogInformation(
    //            "Upstream response: {StatusCode} - {Response}",
    //            resp.StatusCode,
    //            respText);

    //        if (string.IsNullOrWhiteSpace(respText))
    //        {
    //            return StatusCode(
    //                (int)resp.StatusCode,
    //                new
    //                {
    //                    error = "Upstream API returned empty body",
    //                    status = (int)resp.StatusCode
    //                });
    //        }

    //        return new ContentResult
    //        {
    //            Content = respText,

    //            ContentType =
    //                resp.Content.Headers.ContentType?.ToString()
    //                ?? "application/json",

    //            StatusCode = (int)resp.StatusCode
    //        };
    //    }
    //    catch (Exception ex)
    //    {
    //        _logger.LogError(
    //            ex,
    //            "SendMessage proxy failed");

    //        return StatusCode(502, new
    //        {
    //            error = ex.Message,
    //            innerError = ex.InnerException?.Message
    //        });
    //    }
    //}
    [HttpPost("conversations/{id}/messages")]
    public async Task<IActionResult> SendMessage(
    string id,
    [FromBody] SendMessageRequest request)
    {
        try
        {
            // Validate conversation ID
            if (!Guid.TryParse(id, out var conversationId))
            {
                return BadRequest(new
                {
                    error = "Invalid conversation ID."
                });
            }

            // Validate message
            if (string.IsNullOrWhiteSpace(request.Content))
            {
                return BadRequest(new
                {
                    error = "Message content is required."
                });
            }

            request.ConversationId = conversationId;

            using var client = CreateClient();

            // Load the latest messages so Ollama can answer with conversation context.
            var historyUrl =
                $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages?limit=3";

            using var historyResponse = await client.GetAsync(historyUrl);
            var historyText = await historyResponse.Content.ReadAsStringAsync();

            if (!historyResponse.IsSuccessStatusCode)
            {
                return StatusCode((int)historyResponse.StatusCode, new
                {
                    error = "Failed to load conversation history.",
                    response = historyText
                });
            }

            var recentMessages = JsonSerializer.Deserialize<List<MessageResponse>>(
                historyText,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }) ?? new List<MessageResponse>();

            // -----------------------------------------
            // Call Ollama
            // -----------------------------------------

            var promptBuilder = new StringBuilder();
            promptBuilder.AppendLine("You are a helpful chatbot. Use the recent conversation when answering.");
            promptBuilder.AppendLine();

            foreach (var message in recentMessages)
            {
                if (string.IsNullOrWhiteSpace(message.Content))
                    continue;

                var role = string.Equals(message.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "Assistant"
                    : "User";

                promptBuilder.AppendLine($"{role}: {message.Content}");
            }

            promptBuilder.AppendLine($"User: {request.Content}");
            promptBuilder.Append("Assistant:");

            var aiResponse = await _llama.ChatAsync(
                promptBuilder.ToString(),
                "llama3.2:3b",
                maxNewTokens: 500);

            if (string.IsNullOrWhiteSpace(aiResponse))
            {
                return StatusCode(502, new
                {
                    error = "Ollama returned an empty response."
                });
            }

            // -----------------------------------------
            // Send USER message to AIChat API
            // -----------------------------------------

            var userPayload = new
            {
                conversationId = conversationId,
                role = "User",
                content = request.Content,
                functionName = request.FunctionName,
                functionArgs = request.FunctionArgs
            };

            var userJson = JsonSerializer.Serialize(userPayload);

            using var userContent = new StringContent(
                userJson,
                Encoding.UTF8,
                "application/json");

            var url =
                $"api/AIChat/conversations/{Uri.EscapeDataString(id)}/messages/save";

            var userResp = await client.PostAsync(
                url,
                userContent);

            var userRespText =
                await userResp.Content.ReadAsStringAsync();

            if (!userResp.IsSuccessStatusCode)
            {
                return StatusCode(
                    (int)userResp.StatusCode,
                    new
                    {
                        error = "Failed to save user message.",
                        response = userRespText
                    });
            }

            // -----------------------------------------
            // Return to UI
            // -----------------------------------------

            return Ok(new
            {
                conversationId = conversationId,
                userMessage = request.Content,
                assistantMessage = aiResponse
            });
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

    private sealed class MessageResponse
    {
        public long MessageId { get; set; }
        public Guid ConversationId { get; set; }
        public string? Role { get; set; }
        public string? Content { get; set; }
        public DateTime CreatedDate { get; set; }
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
