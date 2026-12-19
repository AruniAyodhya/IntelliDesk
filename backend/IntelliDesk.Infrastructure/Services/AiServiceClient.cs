using System.Net.Http.Json;
using IntelliDesk.Application.DTOs.Ai;
using IntelliDesk.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace IntelliDesk.Infrastructure.Services;

public class AiServiceClient : IAiServiceClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AiServiceClient> _logger;

    public AiServiceClient(HttpClient httpClient, ILogger<AiServiceClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<AiAnalyseTicketResponse?> AnalyseTicketAsync(
        AiAnalyseTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Only send permitted non-PII fields plus optional trusted IDs for internal tools
            var payload = new AiAnalyseTicketRequest
            {
                Title = request.Title,
                Description = request.Description,
                Impact = request.Impact,
                TicketId = request.TicketId,
                RequesterId = request.RequesterId
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "/api/ai/analyse-ticket",
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "AI service returned status {StatusCode} for /api/ai/analyse-ticket.",
                    (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<AiAnalyseTicketResponse>(
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call AI service /api/ai/analyse-ticket.");
            return null;
        }
    }

    public async Task SendFeedbackAsync(
        AiFeedbackPayload payload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/ai/feedback",
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "AI service returned status {StatusCode} for /api/ai/feedback.",
                    (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to forward AI feedback to /api/ai/feedback.");
        }
    }

    public async Task<AiGenerateResolutionResponse?> GenerateResolutionAsync(
        AiGenerateResolutionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/ai/generate-resolution",
                request,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "AI service returned status {StatusCode} for /api/ai/generate-resolution.",
                    (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<AiGenerateResolutionResponse>(
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call AI service /api/ai/generate-resolution.");
            return null;
        }
    }

    public async Task<bool> ReindexKnowledgeBaseAsync(
        IEnumerable<AiReindexArticleDto> publishedArticles,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new AiReindexRequest
            {
                Articles = publishedArticles.ToList()
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "/api/ai/reindex",
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "AI service returned status {StatusCode} for /api/ai/reindex.",
                    (int)response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call AI service /api/ai/reindex.");
            return false;
        }
    }
}
