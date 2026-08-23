using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Net.Http.Json;
using System.Text.Json;

namespace SampleAI.Pages
{
    public class ChatModel : PageModel
    {
        private readonly IConfiguration _config;

        public ChatModel(IConfiguration config)
        {
            _config = config;
        }

        // Expose API base url to the page so client-side JS can call it directly
        public string ApiBaseUrl => _config["AIChat:BaseUrl"] ?? "https://localhost:7130/";
        // Expose optional tenant/user config to help the UI create valid requests
        public string ApiTenantId => _config["AIChat:TenantId"] ?? string.Empty;
        public int ApiUserId => int.Parse(_config["AIChat:UserId"] ?? "0");

        // Lightweight properties kept for server render; client will manage conversations in JS
        [BindProperty]
        public string ConversationId { get; set; } = string.Empty;

        public void OnGet()
        {
        }
    }
}
