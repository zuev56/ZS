using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class ExceptionExtensionsTests
{
    [Fact]
    public void ToText_ShouldContain_TypeMessageAndStackTrace()
    {
        var exception = new InvalidOperationException("Test message");

        var text = exception.ToText();

        text.Should().Contain(nameof(InvalidOperationException));
        text.Should().Contain("Test message");
        text.Should().Contain("StackTrace:");
    }

    // TrySaveToFile не покрыт: пишет файл в текущую рабочую директорию
    // (CWD тест-раннера) с именем, зависящим от времени.
    // Поведение проверяется только на уровне интеграционных сценариев.
}
