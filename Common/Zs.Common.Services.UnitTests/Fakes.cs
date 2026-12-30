using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Zs.Common.Services.UnitTests;

/// <summary>
/// Ручная заглушка ILogger (без Moq): собирает записи для проверок в тестах.
/// </summary>
public class FakeLogger : ILogger
{
    public record Entry(LogLevel LogLevel, string Message);

    public List<Entry> Entries { get; } = new();

    /// <summary>Уровни, которые считаются включёнными (IsEnabled).</summary>
    public HashSet<LogLevel> EnabledLevels { get; } = new();

    public bool IsEnabled(LogLevel logLevel) => EnabledLevels.Contains(logLevel);

    /// <summary>Включает все уровни логирования.</summary>
    public FakeLogger EnableAllLevels()
    {
        EnabledLevels.UnionWith(Enum.GetValues<LogLevel>());
        return this;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add(new Entry(logLevel, formatter(state, exception)));
    }
}

/// <summary>
/// Обобщённая версия фейкового логгера для ILogger&lt;T&gt;.
/// </summary>
public sealed class FakeLogger<T> : FakeLogger, ILogger<T>
{
}

/// <summary>
/// Ручная заглушка ILoggerFactory: создаёт логгеры со всеми включёнными
/// уровнями и сохраняет ссылки для проверок в тестах.
/// </summary>
public sealed class FakeLoggerFactory : ILoggerFactory
{
    private readonly FakeLogger _sharedLogger = new();

    public FakeLogger SharedLogger => _sharedLogger.EnableAllLevels();

    /// <summary>Все логгеры, созданные через CreateLogger&lt;T&gt;().</summary>
    public List<FakeLogger> CreatedLoggers { get; } = new();

    public ILogger CreateLogger(string categoryName) => _sharedLogger.EnableAllLevels();

    public ILogger<T> CreateLogger<T>()
    {
        var logger = new FakeLogger<T>();
        logger.EnableAllLevels();
        CreatedLoggers.Add(logger);
        return logger;
    }

    public bool IsEnabled(LogLevel logLevel) => _sharedLogger.IsEnabled(logLevel);

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }
}

/// <summary>
/// Ручная заглушка HttpMessageHandler: перехватывает запрос и отдаёт настроенный ответ.
/// </summary>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }
    public string? LastContent { get; private set; }
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Responder { get; set; }

    public void SetupResponse(string json, System.Net.HttpStatusCode statusCode = System.Net.HttpStatusCode.OK)
    {
        Responder = (_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        });
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        LastContent = request.Content == null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken);

        if (Responder != null)
        {
            return await Responder(request, cancellationToken);
        }

        return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("[]", System.Text.Encoding.UTF8, "application/json"),
        };
    }
}

/// <summary>
/// Ручная заглушка IHttpClientFactory с фиксированным обработчиком.
/// </summary>
public sealed class FakeHttpClientFactory : IHttpClientFactory
{
    private readonly HttpClient _httpClient;

    public FakeHttpClientFactory(HttpMessageHandler handler)
    {
        _httpClient = new HttpClient(handler);
    }

    public HttpClient CreateClient(string? name = null) => _httpClient;
}
