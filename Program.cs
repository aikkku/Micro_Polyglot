using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Net.Http.Headers;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();

var app = builder.Build();

// ── MCP Server manifest ──────────────────────────────────────────────────────
app.MapGet("/.well-known/mcp.json", () => new
{
    schema_version = "v1",
    name_for_human = "MicroPolyglot",
    name_for_model = "micropolyglot",
    description_for_human = "Multilingual support agent for enterprise customer service",
    description_for_model = "Translates customer support tickets, analyzes sentiment, and retrieves grounded answers from company knowledge base.",
    auth = new { type = "none" },
    api = new { type = "openapi", url = "/openapi.json" }
});

// ── Shared: call Azure OpenAI via raw HTTP (works with all API versions) ─────
static async Task<string> CallAzureOpenAI(
    IHttpClientFactory httpFactory,
    string endpoint, string key, string deployment,
    string systemPrompt, string userMessage)
{
    var http = httpFactory.CreateClient();
    http.DefaultRequestHeaders.Add("api-key", key);

    // Try both API versions - new Foundry first, classic second
    string[] apiVersions = ["2024-12-01-preview"];
    
    var payload = JsonSerializer.Serialize(new
    {
        messages = new[]
        {
            new { role = "system", content = systemPrompt },
            new { role = "user", content = userMessage }
        },
        max_completion_tokens = 1000
    });

    // Normalize endpoint - remove trailing slash and /openai suffix
    var baseUrl = endpoint.TrimEnd('/').TrimEnd();
    if (baseUrl.EndsWith("/openai")) baseUrl = baseUrl[..^7];
    if (baseUrl.EndsWith("/openai/v1")) baseUrl = baseUrl[..^10];

    Exception? lastEx = null;
    foreach (var version in apiVersions)
    {
        var url = $"{baseUrl}/openai/deployments/{deployment}/chat/completions?api-version={version}";
        try
        {
            var response = await http.PostAsync(url,
                new StringContent(payload, Encoding.UTF8, "application/json"));
            
            var body = await response.Content.ReadAsStringAsync();
            
            if (!response.IsSuccessStatusCode)
            {
                lastEx = new Exception($"HTTP {(int)response.StatusCode}: {body}");
                continue;
            }

            var json = JsonDocument.Parse(body);
            return json.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? "";
        }
        catch (Exception ex)
        {
            lastEx = ex;
        }
    }
    throw lastEx ?? new Exception("All API versions failed");
}

// ── Tool: Analyze and translate a support ticket ─────────────────────────────
app.MapPost("/tools/analyze_ticket", async (
    [FromBody] AnalyzeTicketRequest req,
    IConfiguration config,
    IHttpClientFactory httpFactory) =>
{
    var endpoint   = config["AZURE_OPENAI_ENDPOINT"]       ?? throw new Exception("Missing AZURE_OPENAI_ENDPOINT");
    var key        = config["AZURE_OPENAI_API_KEY"]        ?? throw new Exception("Missing AZURE_OPENAI_API_KEY");
    var deployment = config["AZURE_OPENAI_DEPLOYMENT_NAME"] ?? "o4-mini";

    var systemPrompt = """
        You are a multilingual enterprise support assistant.
        Given a customer support message (possibly in Uzbek, Russian, or another language):
        1. Detect the language
        2. Translate it to English
        3. Identify the core issue/intent in one sentence
        4. Assess sentiment: Urgent / Stressed / Neutral / Positive
        5. Suggest the relevant policy category to look up

        Respond ONLY in JSON with keys: detected_language, english_translation, core_issue, sentiment, policy_category
        No markdown, no extra text, just the JSON object.
        """;

    var raw = await CallAzureOpenAI(httpFactory, endpoint, key, deployment, systemPrompt, req.TicketText);

    var clean = raw.Trim();
    if (clean.StartsWith("```")) clean = clean.Split('\n', 2)[1];
    if (clean.EndsWith("```")) clean = clean[..clean.LastIndexOf("```")];

    return Results.Ok(JsonSerializer.Deserialize<object>(clean.Trim()));
});

// ── Tool: Look up policy via Foundry IQ ──────────────────────────────────────
app.MapPost("/tools/lookup_policy", async (
    [FromBody] PolicyLookupRequest req,
    IConfiguration config,
    IHttpClientFactory httpFactory) =>
{
    var foundryEndpoint = config["FOUNDRY_IQ_ENDPOINT"];
    var foundryKey      = config["FOUNDRY_IQ_KEY"];

    if (string.IsNullOrEmpty(foundryEndpoint) || string.IsNullOrEmpty(foundryKey))
        return Results.Ok(MockKnowledgeBase.Lookup(req.Query));

    var http = httpFactory.CreateClient();
    http.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", foundryKey);

    var payload = JsonSerializer.Serialize(new { query = req.Query, top = 3 });

    var response = await http.PostAsync(
        $"{foundryEndpoint}/retrieval/search",
        new StringContent(payload, Encoding.UTF8, "application/json"));

    if (!response.IsSuccessStatusCode)
        return Results.Ok(MockKnowledgeBase.Lookup(req.Query));

    var body = await response.Content.ReadAsStringAsync();
    return Results.Ok(JsonSerializer.Deserialize<object>(body));
});

// ── Tool: Draft a response in the customer's language ────────────────────────
app.MapPost("/tools/draft_response", async (
    [FromBody] DraftResponseRequest req,
    IConfiguration config,
    IHttpClientFactory httpFactory) =>
{
    var endpoint   = config["AZURE_OPENAI_ENDPOINT"]       ?? throw new Exception("Missing AZURE_OPENAI_ENDPOINT");
    var key        = config["AZURE_OPENAI_API_KEY"]        ?? throw new Exception("Missing AZURE_OPENAI_API_KEY");
    var deployment = config["AZURE_OPENAI_DEPLOYMENT_NAME"] ?? "o4-mini";

    var systemPrompt = $"""
        You are a professional, empathetic customer support agent.
        Draft a helpful response to the customer based on the policy information provided.
        Write the response in {req.TargetLanguage}.
        Be warm, clear, and concise. Include the specific policy details where relevant.
        """;

    var userMessage = $"""
        Customer issue: {req.CoreIssue}
        Customer sentiment: {req.Sentiment}
        Policy information: {req.PolicyInfo}
        """;

    var draft = await CallAzureOpenAI(httpFactory, endpoint, key, deployment, systemPrompt, userMessage);
    return Results.Ok(new { draft });
});

app.Run();

// ── Models ───────────────────────────────────────────────────────────────────
record AnalyzeTicketRequest(string TicketText);
record PolicyLookupRequest(string Query);
record DraftResponseRequest(
    string CoreIssue,
    string Sentiment,
    string PolicyInfo,
    string TargetLanguage);

// ── Mock knowledge base ───────────────────────────────────────────────────────
static class MockKnowledgeBase
{
    static readonly Dictionary<string, object> _entries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tuition"] = new {
            source = "University Billing Policy v2.3",
            content = "Students experiencing financial hardship may request a 15-day grace period for tuition payments. Submit form FIN-04 to the Bursar's office. International students on F-1 visas are eligible for payment plans of up to 3 installments per semester.",
            cited = true
        },
        ["enrollment"] = new {
            source = "Enrollment & Registration Policy",
            content = "Late enrollment is permitted until the end of Week 2 each semester with advisor approval. A $150 late registration fee applies. Students on academic probation require Dean's signature.",
            cited = true
        },
        ["housing"] = new {
            source = "Student Housing Agreement 2026",
            content = "Room assignment changes can be requested during the first 2 weeks of the semester. Early termination of housing contract requires 30 days written notice and a $500 administrative fee, waived for medical or family emergencies with documentation.",
            cited = true
        },
        ["visa"] = new {
            source = "International Student Services Handbook",
            content = "F-1 visa holders must maintain full-time enrollment (12+ credits undergraduate, 9+ credits graduate). Reduced course load requires DSO authorization. CPT/OPT applications must be submitted 90 days before the intended start date.",
            cited = true
        },
        ["payment"] = new {
            source = "University Billing Policy v2.3",
            content = "Students experiencing financial hardship may request a 15-day grace period for tuition payments. Submit form FIN-04 to the Bursar's office. International students on F-1 visas are eligible for payment plans of up to 3 installments per semester.",
            cited = true
        }
    };

    public static object Lookup(string query)
    {
        foreach (var (key, value) in _entries)
            if (query.Contains(key, StringComparison.OrdinalIgnoreCase))
                return new { results = new[] { value } };

        return new {
            results = new[] {
                new {
                    source = "General Support Policy",
                    content = "For issues not covered by standard policy, please escalate to the relevant department head. Response time is 2-3 business days for standard requests, 24 hours for urgent matters.",
                    cited = true
                }
            }
        };
    }
}