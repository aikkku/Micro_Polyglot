using Microsoft.Agents.Builder.App;
using Microsoft.Agents.Core;
using Microsoft.Agents.Core.Models;
using Azure; // THIS IS MANDATORY
using Azure.AI.OpenAI;
using OpenAI.Chat;
using Microsoft.Extensions.Configuration;

public class MyMultilingualAgent : AgentApplication
{
    private readonly ChatClient _chatClient;

    public MyMultilingualAgent(AgentApplicationOptions options, IConfiguration config) : base(options)
    {
        // Initialize Azure OpenAI Client using configuration
        var endpoint = config["AZURE_OPENAI_ENDPOINT"] ?? throw new ArgumentNullException("AZURE_OPENAI_ENDPOINT");
        var key = config["AZURE_OPENAI_API_KEY"] ?? throw new ArgumentNullException("AZURE_OPENAI_API_KEY");
        var deploymentName = config["AZURE_OPENAI_DEPLOYMENT_NAME"] ?? throw new ArgumentNullException("AZURE_OPENAI_DEPLOYMENT_NAME");

        var client = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(key));
        _chatClient = client.GetChatClient(deploymentName);

        this.OnActivity(ActivityTypes.Message, async (context, turnState, cancellationToken) =>
        {
            var userText = context.Activity.Text ?? string.Empty;
            var analysis = await AnalyzeAndTranslate(userText);
            
            await context.SendActivityAsync($"**Sentiment:** {analysis.Sentiment}\n\n**Translation:** {analysis.TranslatedText}", cancellationToken: cancellationToken);
        });
    }

    private async Task<AnalysisResult> AnalyzeAndTranslate(string text)
    {
        var prompt = $"Translate the following Uzbek text to English and perform a sentiment analysis. Return the result in a format like 'Sentiment: [Result], Translation: [Result]': {text}";

        ChatCompletion completion = await _chatClient.CompleteChatAsync(new[] { 
            new UserChatMessage(prompt) 
        });

        var response = completion.Content[0].Text;
        // Basic parsing logic
        return new AnalysisResult { 
            TranslatedText = response, 
            Sentiment = "Analyzed" 
        };
    }
}

public class AnalysisResult
{
    public string TranslatedText { get; set; } = string.Empty;
    public string Sentiment { get; set; } = string.Empty;
}