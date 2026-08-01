#pragma warning disable SKEXP0001, SKEXP0010, CS0618
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Microsoft.SemanticKernel.Embeddings;
using Microsoft.SemanticKernel.ChatCompletion;

namespace ItemShopHub.Configuration;

public static class SemanticKernelConfig
{
    // Azure OpenAI. The previous GitHub Models endpoint (models.inference.ai.azure.com) has
    // been retired. ChatDeployment/EmbeddingDeployment are Azure *deployment* names, not model
    // ids — they are whatever you named them in the Azure portal.
    public static void AddSemanticKernel(this IServiceCollection services, IConfiguration config)
    {
        var endpoint = config["AzureOpenAI:Endpoint"] ?? string.Empty;
        var apiKey = config["AzureOpenAI:Key"] ?? config["AzureOpenAI:ApiKey"] ?? string.Empty;
        var chatDeployment = config["AzureOpenAI:ChatDeployment"] ?? "gpt-5-mini";
        var embeddingDeployment = config["AzureOpenAI:EmbeddingDeployment"] ?? "text-embedding-3-small";

        var builder = services.AddKernel();

        // Both are required — an endpoint without a key (or vice versa) can't talk to Azure,
        // so fall back rather than failing at first use.
        if (!string.IsNullOrWhiteSpace(apiKey) && !string.IsNullOrWhiteSpace(endpoint))
        {
            builder.AddAzureOpenAIChatCompletion(
                deploymentName: chatDeployment, endpoint: endpoint, apiKey: apiKey);

            // SK's built-in Azure embedding connector replaces the hand-rolled HTTP client the
            // GitHub Models path needed: Azure uses api-key headers and a versioned
            // /openai/deployments/{name}/embeddings route, not a bare Bearer POST to /embeddings.
            builder.AddAzureOpenAITextEmbeddingGeneration(
                deploymentName: embeddingDeployment, endpoint: endpoint, apiKey: apiKey);
        }
        else
        {
            services.AddSingleton<ITextEmbeddingGenerationService, SimpleDeterministicEmbeddingService>();
            services.AddSingleton<IChatCompletionService, NoOpChatCompletionService>();
        }
    }

    // Simple deterministic fallback embedding (used only when no API key)
    private sealed class SimpleDeterministicEmbeddingService : ITextEmbeddingGenerationService
    {
        public string ModelId => "fallback-hash-embedding";
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();

        public Task<IList<ReadOnlyMemory<float>>> GenerateEmbeddingsAsync(
            IList<string> data,
            Kernel? kernel,
            CancellationToken cancellationToken)
        {
            IList<ReadOnlyMemory<float>> result = new List<ReadOnlyMemory<float>>(data.Count);
            foreach (var text in data)
            {
                var vec = new float[32];
                foreach (var ch in text)
                {
                    vec[ch % vec.Length] += 1f;
                }
                var norm = (float)Math.Sqrt(vec.Sum(v => v * v)) + 1e-6f;
                for (int i = 0; i < vec.Length; i++) vec[i] /= norm;
                result.Add(new ReadOnlyMemory<float>(vec));
            }
            return Task.FromResult(result);
        }
    }


    private sealed class NoOpChatCompletionService : IChatCompletionService
    {
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();
        public string ModelId => "fallback-noop-chat";

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings,
            Kernel? kernel,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<ChatMessageContent> list = new List<ChatMessageContent>
            {
                new ChatMessageContent(AuthorRole.Assistant, "AI not configured.", modelId: ModelId)
            };
            return Task.FromResult(list);
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings,
            Kernel? kernel,
            CancellationToken cancellationToken)
        {
            return GetStream();
            async IAsyncEnumerable<StreamingChatMessageContent> GetStream()
            {
                yield return new StreamingChatMessageContent(AuthorRole.Assistant, "AI not configured.", modelId: ModelId);
                await Task.CompletedTask;
            }
        }
    }
}
#pragma warning restore SKEXP0001, SKEXP0010, CS0618
