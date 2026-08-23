using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SampleAI.Services;

namespace SampleAI.Pages
{
    public class IndexModel : PageModel
    {
        private readonly LlamaClient _llama;

        public IndexModel(LlamaClient llama) => _llama = llama;

        [BindProperty]
        public string InputText { get; set; } = "I need a leave request for tomorrow";

        [BindProperty]
        public string UserName { get; set; } = "";

        [BindProperty]
        public int Length { get; set; } = 100;

        [BindProperty]
        public string Tone { get; set; } = "Formal";

        [BindProperty]
        public string Language { get; set; } = "English";

        [BindProperty]
        public string OutputType { get; set; } = "Message";

        [BindProperty]
        public string ModelName { get; set; } = "llama3.2:3b";

        public string ResponseText { get; set; } = string.Empty;

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (string.IsNullOrWhiteSpace(InputText)) return Page();

            // Build a structured prompt for the model
            //var sb = new System.Text.StringBuilder();
            //sb.AppendLine($"You are an assistant. Produce a {Tone.ToLower()} short message in {Language}.");
            //sb.AppendLine($"Target length: approx {Length} characters.");
            //sb.AppendLine($"Output type: {OutputType}.");
            //sb.AppendLine();
            //sb.AppendLine("Context:");
            //sb.AppendLine($"- Request: {InputText.Trim()}");
            //sb.AppendLine($"- Sender name: {UserName.Trim()}");
            //sb.AppendLine();
            //sb.AppendLine("Respond only with the message (no extra commentary).");

            //var prompt = sb.ToString();


            var finalPrompt = $"""
        You are a professional writing assistant.

        User's name:
        {UserName}

        User's request:
        {InputText}

        Instructions:
        - Use the name when appropriate.
        - Keep the response within {Length} characters.
        - Writing style: {Tone}.
        - Do not explain your process.
        - Return only the final answer.
        """;


            // Call LlamaClient (will use local Ollama when BaseUrl is localhost)
            var maxNewTokens = MapLengthToTokens(Length);
            ResponseText = await _llama.ChatAsync(finalPrompt, ModelName, maxNewTokens: maxNewTokens);

            return Page();
        }

        private static int MapLengthToTokens(int length)
        {
            // Rough heuristic: 1 token ~= 4 characters. Use conservative multipliers.
            // Ensure there's a minimum token budget for instructions/context.
            return length switch
            {
                <= 50 => 32,
                <= 100 => 64,
                <= 200 => 128,
                <= 500 => 320,
                _ => Math.Max(128, length / 4)
            };
        }
    }
}
