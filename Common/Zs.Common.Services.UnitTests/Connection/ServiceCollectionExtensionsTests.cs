using System;
using System.Collections.Generic;
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zs.Common.Services.Connection;

namespace Zs.Common.Services.UnitTests.Connection;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddConnectionAnalyzer_ShouldResolveAnalyzer_When_UrlsConfigured()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfiguration(new Dictionary<string, string?>
        {
            ["ConnectionAnalyzer:Urls:0"] = "ya.ru",
            ["ConnectionAnalyzer:Urls:1"] = "google.com",
        }));
        services.AddLogging();
        services.AddConnectionAnalyzer();

        using var provider = services.BuildServiceProvider();
        var analyzer = provider.GetRequiredService<IConnectionAnalyzer>();

        analyzer.Should().BeOfType<ConnectionAnalyzer>();
        analyzer.CurrentStatus.Should().Be(ConnectionStatus.Undefined);
    }

    [Fact]
    public void AddConnectionAnalyzer_ShouldUseRegisteredWebProxy()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfiguration(new Dictionary<string, string?>
        {
            ["ConnectionAnalyzer:Urls:0"] = "ya.ru",
        }));
        services.AddLogging();
        services.AddSingleton(new WebProxy("http://proxy:8080"));
        services.AddConnectionAnalyzer();

        using var provider = services.BuildServiceProvider();
        var analyzer = (ConnectionAnalyzer)provider.GetRequiredService<IConnectionAnalyzer>();

        analyzer.WebProxy.Should().NotBeNull();
        analyzer.WebProxy!.Address.Should().Be(new Uri("http://proxy:8080"));
    }

    [Fact]
    public void AddWebProxy_ShouldCreateProxy_WithoutCredentials()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfiguration(new Dictionary<string, string?>
        {
            ["Proxy:Address"] = "http://proxy:8080",
        }));
        services.AddWebProxy();

        using var provider = services.BuildServiceProvider();
        var proxy = provider.GetRequiredService<WebProxy>();

        proxy.Address.Should().Be(new Uri("http://proxy:8080"));
        proxy.Credentials.Should().BeNull();
    }

    [Fact]
    public void AddWebProxy_ShouldCreateProxy_WithCredentials()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(BuildConfiguration(new Dictionary<string, string?>
        {
            ["Proxy:Address"] = "http://proxy:8080",
            ["Proxy:UserName"] = "user",
            ["Proxy:Password"] = "password",
        }));
        services.AddWebProxy();

        using var provider = services.BuildServiceProvider();
        var proxy = provider.GetRequiredService<WebProxy>();

        proxy.Credentials.Should().BeOfType<NetworkCredential>()
            .Which.UserName.Should().Be("user");
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
}
