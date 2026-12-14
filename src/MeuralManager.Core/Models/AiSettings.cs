namespace MeuralManager.Core.Models;

public enum AiProvider
{
    Claude,
    ChatGpt,
    Ollama,
}

public enum RenameStyle
{
    Professional,
    Creative,
}

public sealed record AiSettings
{
    // Cheap-by-default: naming a picture is a simple classification task, not something that
    // needs a flagship model - the user picks these explicitly if they want something else.
    public const string DefaultClaudeModel = "claude-haiku-5-5";
    public const string DefaultOpenAiModel = "gpt-6-luna";
    public const string DefaultOllamaUrl = "http://127.0.0.1:11434";
    public const string DefaultOllamaModel = "llava";

    public AiProvider Provider { get; init; } = AiProvider.Claude;
    public RenameStyle RenameStyle { get; init; } = RenameStyle.Professional;
    public string? ClaudeApiKey { get; init; }
    // Only needed for an "identity-linked" Claude API key (one tied to a user identity that
    // spans multiple workspaces in an org) - the API rejects such a key with a 400 unless every
    // request names which workspace it acts in. A plain workspace-scoped key doesn't need this.
    public string? ClaudeWorkspaceId { get; init; }
    public string? ClaudeModel { get; init; }
    public string? OpenAiApiKey { get; init; }
    public string? OpenAiModel { get; init; }
    public string? OllamaUrl { get; init; }
    public string? OllamaModel { get; init; }

    public string EffectiveClaudeModel => string.IsNullOrWhiteSpace(ClaudeModel) ? DefaultClaudeModel : ClaudeModel;
    public string EffectiveOpenAiModel => string.IsNullOrWhiteSpace(OpenAiModel) ? DefaultOpenAiModel : OpenAiModel;
    public string EffectiveOllamaUrl => string.IsNullOrWhiteSpace(OllamaUrl) ? DefaultOllamaUrl : OllamaUrl.TrimEnd('/');
    public string EffectiveOllamaModel => string.IsNullOrWhiteSpace(OllamaModel) ? DefaultOllamaModel : OllamaModel;

    public bool HasKeyFor(AiProvider provider) => provider switch
    {
        AiProvider.Claude => !string.IsNullOrWhiteSpace(ClaudeApiKey),
        AiProvider.ChatGpt => !string.IsNullOrWhiteSpace(OpenAiApiKey),
        AiProvider.Ollama => !string.IsNullOrWhiteSpace(OllamaUrl) && !string.IsNullOrWhiteSpace(OllamaModel) && Uri.TryCreate(EffectiveOllamaUrl, UriKind.Absolute, out var uri) && (uri.Scheme is "http" or "https") && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0,
        _ => false,
    };

    public static string MissingConfigurationMessage(AiProvider provider) => provider == AiProvider.Ollama
        ? "Configure an Ollama server URL and vision model in Settings."
        : $"No API key configured for {provider} - add one in Settings.";
}
