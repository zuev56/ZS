using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Zs.Common.Exceptions;
using Zs.Common.Models;

namespace Zs.VkActivity.WebApi.UnitTests;

/// <summary>
/// Unit-тесты <see cref="ApiExceptionFilter"/>: глобальный фильтр обработки исключений контроллеров.
/// FaultException -> 500 с JSON-содержимым Fault; прочие исключения -> 500 "Internal Server Error".
/// </summary>
public sealed class ApiExceptionFilterTests
{
    [Fact]
    public void Constructor_ShouldThrow_When_LoggerIsNull()
    {
        var act = () => new ApiExceptionFilter(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public void OnException_ShouldReturnFaultJson_When_FaultException()
    {
        var filter = new ApiExceptionFilter(Mock.Of<ILogger<ApiExceptionFilter>>());
        var fault = new Fault("TestFault", "Тестовая ошибка");
        var context = CreateContext(new FaultException(fault));

        filter.OnException(context);

        context.ExceptionHandled.Should().BeTrue();
        var result = context.Result.Should().BeOfType<ContentResult>().Subject;
        result.StatusCode.Should().Be(500);

        using var doc = System.Text.Json.JsonDocument.Parse(result.Content);
        doc.RootElement.GetProperty("Code").GetString().Should().Be("TestFault");
        doc.RootElement.GetProperty("Message").GetString().Should().Be("Тестовая ошибка");
    }

    [Fact]
    public void OnException_ShouldReturnInternalServerError_When_OtherException()
    {
        var filter = new ApiExceptionFilter(Mock.Of<ILogger<ApiExceptionFilter>>());
        var context = CreateContext(new InvalidOperationException("boom"));

        filter.OnException(context);

        context.ExceptionHandled.Should().BeTrue();
        var result = context.Result.Should().BeOfType<ContentResult>().Subject;
        result.StatusCode.Should().Be(500);
        result.Content.Should().Be("Internal Server Error");
    }

    [Fact]
    public void OnException_ShouldLogError_When_AnyException()
    {
        // LogErrorIfNeed логирует только при IsEnabled(Error) — настраиваем мок явно
        var logger = new Mock<ILogger<ApiExceptionFilter>>();
        logger.Setup(m => m.IsEnabled(LogLevel.Error)).Returns(true);
        var filter = new ApiExceptionFilter(logger.Object);
        var context = CreateContext(new FaultException("fault message"));

        filter.OnException(context);

        logger.Verify(
            m => m.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("TestAction error")),
                It.IsAny<FaultException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    private static ExceptionContext CreateContext(Exception exception)
    {
        var context = new ExceptionContext(
            new ActionContext(
                new DefaultHttpContext(),
                new Microsoft.AspNetCore.Routing.RouteData(),
                new ControllerActionDescriptor { DisplayName = "TestAction" }),
            new List<IFilterMetadata>())
        {
            Exception = exception
        };

        return context;
    }
}