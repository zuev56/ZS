using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace Zs.Common.UnitTests;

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
