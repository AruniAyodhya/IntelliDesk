namespace IntelliDesk.Application.Settings;

public class AiServiceSettings
{
    public const string SectionName = "AiService";

    public string BaseUrl { get; set; } = "http://localhost:8000";
    public string InternalApiKey { get; set; } = string.Empty;
}
