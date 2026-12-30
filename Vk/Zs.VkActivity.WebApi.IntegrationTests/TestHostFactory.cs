using System;
using System.Net.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Zs.VkActivity.Common.Abstractions;
using Zs.VkActivity.WebApi;
using Zs.VkActivity.WebApi.Abstractions;
using Zs.VkActivity.WebApi.Controllers;

namespace Zs.VkActivity.WebApi.IntegrationTests;

/// <summary>
/// Тестовый хост WebApi на TestServer: реальные контроллеры и маршруты,
/// но IActivityAnalyzer/IUserManager подменены моками (БД и VK API не нужны).
/// Program.cs намеренно НЕ используется: он поднимает реальный Npgsql с EnsureCreated-циклом.
/// </summary>
public sealed class TestHostFactory : IDisposable
{
    public Mock<IActivityAnalyzer> ActivityAnalyzer { get; } = new();
    public Mock<IUserManager> UserManager { get; } = new();

    private readonly IHost _host;

    public TestHostFactory()
    {
        _host = new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    // JSON-опции повторяют прод-настройку из Program.cs
                    services.AddControllers()
                        .AddApplicationPart(typeof(ActivityLogController).Assembly)
                        .AddJsonOptions(o =>
                        {
                            o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
                            o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
                        });
                    services.AddScoped<ApiExceptionFilter>();
                    services.AddSingleton(ActivityAnalyzer.Object);
                    services.AddSingleton(UserManager.Object);
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });
            })
            .Start();

        Client = _host.GetTestClient();
    }

    public HttpClient Client { get; }

    public void Dispose()
    {
        Client.Dispose();
        _host.Dispose();
    }
}