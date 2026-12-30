using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Zs.Common.Services.Http;

namespace Zs.Common.Services.UnitTests.Http;

public sealed class RequestTests
{
    private sealed class TestDto
    {
        public string? Name { get; set; }
    }

    [Fact]
    public async Task GetAsync_ShouldDeserializeResponse()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetupResponse("""{"Name": "value"}""");
        var request = Request.Create("http://test.local/api", new FakeHttpClientFactory(handler));

        var result = await request.GetAsync<TestDto>();

        result!.Name.Should().Be("value");
        handler.LastRequest!.RequestUri!.ToString().Should().Be("http://test.local/api");
    }

    [Fact]
    public async Task GetAsync_ShouldSendConfiguredHeaders()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetupResponse("{}");
        var request = Request.Create("http://test.local/api", new FakeHttpClientFactory(handler))
            .WithHeaders(new Dictionary<string, string?> { ["X-Test"] = "1" });

        await request.GetAsync<TestDto>();

        handler.LastRequest!.Headers.Contains("X-Test").Should().BeTrue();
        handler.LastRequest.Headers.GetValues("X-Test").Should().Equal("1");
    }

    [Fact]
    public async Task GetAsync_ShouldLogError_AndRethrow_When_RequestFails()
    {
        var handler = new FakeHttpMessageHandler
        {
            Responder = static (_, __) => throw new HttpRequestException("network error"),
        };
        var logger = new FakeLogger().EnableAllLevels();
        var request = Request.Create("http://test.local/api", new FakeHttpClientFactory(handler))
            .WithLogger(logger);

        var act = () => request.GetAsync<TestDto>();

        await act.Should().ThrowAsync<HttpRequestException>();
        logger.Entries.Should().ContainSingle(e => e.LogLevel == LogLevel.Error);
    }

    [Fact]
    public async Task PostAsync_ShouldReturnStatusCode_AndSendPayload()
    {
        var handler = new FakeHttpMessageHandler();
        handler.SetupResponse("{}", HttpStatusCode.Created);
        var request = Request.Create("http://test.local/api", new FakeHttpClientFactory(handler));

        var statusCode = await request.PostAsync(new { Value = 42 });

        statusCode.Should().Be(HttpStatusCode.Created);
        handler.LastContent.Should().Contain("42");
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
    }

    [Fact]
    public async Task PostAsync_ShouldRethrow_When_RequestFails()
    {
        var handler = new FakeHttpMessageHandler
        {
            Responder = static (_, __) => throw new HttpRequestException("network error"),
        };
        var request = Request.Create("http://test.local/api", new FakeHttpClientFactory(handler));

        var act = () => request.PostAsync(new { Value = 42 });

        await act.Should().ThrowAsync<HttpRequestException>();
    }
}
