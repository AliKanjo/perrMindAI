using PeerMindAI.Data;

namespace PeerMindAI.Services;

/// <summary>Every AI feature calls the AI through this method, so every request is logged the same way (FR-13).</summary>
public static class AiRequestLogging
{
    /// <summary>
    /// Asks the AI and records the request in ai_usage_logs (tokens and answer time, or the error when it failed).
    /// A failure is written to the server log and thrown again as AiServiceException with a friendly message.
    /// </summary>
    public static async Task<AiClient.Answer> AskAndLogAsync(this AiClient ai, AssistantRepository usageLog, ILogger logger,
        int userId, string feature, string systemPrompt, string userMessage, int maxTokens = 700, bool jsonOnly = false)
    {
        try
        {
            var answer = await ai.AskAsync(systemPrompt, userMessage, maxTokens, jsonOnly);
            await usageLog.LogUsageAsync(userId, ai.Model, answer.InputTokens, answer.OutputTokens, answer.LatencyMs,
                succeeded: true, error: null, feature: feature);
            return answer;
        }
        catch (AiServiceException ex)
        {
            logger.LogWarning("{Feature} request failed: {Details}", feature, ex.TechnicalDetails);
            await usageLog.LogUsageAsync(userId, ai.Model, 0, 0, 0, succeeded: false, error: ex.TechnicalDetails, feature: feature);
            throw;
        }
    }
}
