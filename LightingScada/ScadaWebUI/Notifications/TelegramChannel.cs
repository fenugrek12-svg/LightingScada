using Microsoft.Extensions.Options;

namespace ScadaWebUI.Notifications;

/// <summary>
/// Канал сповіщень через Telegram Bot API (метод sendMessage).
/// Токен і ChatId задаються через dotnet user-secrets і не потрапляють у репозиторій.
/// </summary>
public class TelegramChannel : INotificationChannel
{
    private readonly IHttpClientFactory _factory;
    private readonly TelegramOptions _options;
    private readonly ILogger<TelegramChannel> _logger;

    public TelegramChannel(
        IHttpClientFactory factory,
        IOptions<TelegramOptions> options,
        ILogger<TelegramChannel> logger)
    {
        _factory = factory;
        _options = options.Value;
        _logger = logger;
    }

    public string Name => "Telegram";

    public bool IsConfigured =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.BotToken)
        && !string.IsNullOrWhiteSpace(_options.ChatId);

    public async Task<bool> SendAsync(string message)
    {
        if (!IsConfigured)
        {
            return false;
        }

        string url = $"https://api.telegram.org/bot{_options.BotToken}/sendMessage";

        var fields = new Dictionary<string, string>
        {
            ["chat_id"] = _options.ChatId,
            ["text"] = message
        };

        using var content = new FormUrlEncodedContent(fields);

        try
        {
            HttpClient client = _factory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            HttpResponseMessage response = await client.PostAsync(url, content);

            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            string body = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("Telegram відхилив повідомлення: {Status} {Body}", (int)response.StatusCode, body);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Telegram недоступний: {Message}", ex.Message);
            return false;
        }
    }
}
