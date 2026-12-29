using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Zs.Common.Extensions;

public static class StartupExtensions
{
    /// <summary>
    /// Выполняет операцию, связанную с инфраструктурой (база данных, брокер сообщений и т.п.),
    /// повторяя попытки при ошибках, пока она не выполнится успешно.
    /// Предназначена для использования при старте приложения: зависимые сервисы могут быть ещё не готовы
    /// (например, при одновременном старте контейнеров после перезагрузки хоста).
    /// </summary>
    /// <param name="logger">Логгер для сообщений о неудачных попытках.</param>
    /// <param name="operationName">Название операции для логов.</param>
    /// <param name="operation">Операция, ожидающая успеха.</param>
    /// <param name="retryDelay">Пауза между попытками.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static async Task RunUntilSuccessAsync(
        this ILogger logger,
        string operationName,
        Func<Task> operation,
        TimeSpan? retryDelay = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(operation);

        var delay = retryDelay ?? TimeSpan.FromSeconds(5);
        var attempt = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await operation();
                return;
            }
            catch (Exception e)
            {
                attempt++;
                logger.LogWarning("{Operation}: ошибка (попытка {Attempt}): {ExceptionType}: {ErrorMessage}. Повтор через {RetryDelay}.",
                    operationName, attempt, e.GetType().Name, e.Message, delay);

                await Task.Delay(delay, cancellationToken);
            }
        }
    }
}
