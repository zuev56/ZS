using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Xunit;
using Zs.Common.Models;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.WebApi.Models;

namespace Zs.VkActivity.WebApi.IntegrationTests;

/// <summary>
/// Интеграционные тесты маршрутов WebApi на TestServer: контроллеры, маршрутизация,
/// [ServiceFilter(ApiExceptionFilter)] и сериализация — как в проде. Зависимости (аналитик,
/// менеджер пользователей) — моки, БД и VK API не задействуются.
/// </summary>
public sealed class ApiRoutesTests : IDisposable
{
    private readonly TestHostFactory _factory = new();

    [Fact]
    public async Task GetPeriodInfo_ShouldReturnOkJson_When_AnalyzerSucceeds()
    {
        _factory.ActivityAnalyzer
            .Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(new DetailedActivity(CreateUser(1))
            {
                AnalyzedDaysCount = 10,
                ActivityDaysCount = 2
            }));

        var response = await _factory.Client.GetAsync("/api/activity/1/period/2023-06-01T00:00:00Z/2023-06-30T00:00:00Z");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        // camelCase-нейминг, как в прод-конфигурации Program.cs
        json.GetProperty("userId").GetInt32().Should().Be(1);
        json.GetProperty("userName").GetString().Should().Be("Ivan Ivanov");
        json.GetProperty("analyzedDaysCount").GetInt32().Should().Be(10);
    }

    [Fact]
    public async Task GetPeriodInfo_ShouldReturn500FaultJson_When_AnalyzerFails()
    {
        // Контроллер читает Result.Value -> FaultException -> ApiExceptionFilter -> 500 с JSON Fault
        _factory.ActivityAnalyzer
            .Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Fail<DetailedActivity>(new Fault("TestFault", "ошибка теста")));

        var response = await _factory.Client.GetAsync("/api/activity/1/period/2023-06-01T00:00:00Z/2023-06-30T00:00:00Z");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var content = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(content);
        doc.RootElement.GetProperty("Code").GetString().Should().Be("TestFault");
        doc.RootElement.GetProperty("Message").GetString().Should().Be("ошибка теста");
    }

    [Fact]
    public async Task GetDayInfo_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        _factory.ActivityAnalyzer
            .Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(new DetailedActivity(CreateUser(1))));

        var response = await _factory.Client.GetAsync("/api/activity/1/day/2023-06-15T00:00:00Z");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetFullTimeInfo_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        _factory.ActivityAnalyzer
            .Setup(m => m.GetUserStatisticsForPeriodAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result.Success(new DetailedActivity(CreateUser(1))));

        var response = await _factory.Client.GetAsync("/api/activity/1/fulltime");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetLastVisitDate_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        var lastVisit = new DateTime(2023, 06, 15, 10, 0, 0, DateTimeKind.Utc);
        _factory.ActivityAnalyzer
            .Setup(m => m.GetLastVisitDate(1))
            .ReturnsAsync(Result.Success(lastVisit));

        var response = await _factory.Client.GetAsync("/api/activity/1/last-utc");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<DateTime>()).Should().Be(lastVisit);
    }

    [Fact]
    public async Task IsOnline_ShouldReturnOk_When_AnalyzerSucceeds()
    {
        _factory.ActivityAnalyzer
            .Setup(m => m.IsOnline(1))
            .ReturnsAsync(Result.Success(true));

        var response = await _factory.Client.GetAsync("/api/activity/1/is-online");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<bool>()).Should().BeTrue();
    }

    [Fact]
    public async Task GetUser_ShouldReturnOkJson_When_UserManagerSucceeds()
    {
        _factory.UserManager
            .Setup(m => m.GetUserAsync(1))
            .ReturnsAsync(Result.Success(CreateUser(1)));

        var response = await _factory.Client.GetAsync("/api/Users/1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("id").GetInt32().Should().Be(1);
        json.GetProperty("firstName").GetString().Should().Be("Ivan");
        json.GetProperty("status").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetUser_ShouldReturn500_When_UserManagerFails()
    {
        _factory.UserManager
            .Setup(m => m.GetUserAsync(404))
            .ReturnsAsync(Result.Fail<User>(new Fault("User_404_NotFound")));

        var response = await _factory.Client.GetAsync("/api/Users/404");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task AddNewUsers_ShouldReturnBadRequest_When_EmptyArray()
    {
        var response = await _factory.Client.PostAsJsonAsync("/api/Users", Array.Empty<string>());

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("No VK user IDs to add");
        _factory.UserManager.Verify(m => m.AddUsersAsync(It.IsAny<string[]>()), Times.Never);
    }

    [Fact]
    public async Task AddNewUsers_ShouldReturnOkJson_When_UserManagerSucceeds()
    {
        _factory.UserManager
            .Setup(m => m.AddUsersAsync(It.IsAny<string[]>()))
            .ReturnsAsync(Result.Success(new List<User> { CreateUser(1), CreateUser(2) }));

        var response = await _factory.Client.PostAsJsonAsync("/api/Users", new[] { "ivan", "anna" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement[]>();
        json.Should().HaveCount(2);
    }

    [Fact]
    public async Task AddFriendsOf_ShouldReturnBadRequest_When_UserIdIsZero()
    {
        var response = await _factory.Client.PostAsync("/api/Users/friends/0", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("userId must be present");
    }

    [Fact]
    public async Task AddFriendsOf_ShouldReturnOkJson_When_UserManagerSucceeds()
    {
        _factory.UserManager
            .Setup(m => m.AddFriendsOf(1))
            .ReturnsAsync(Result.Success(new List<User> { CreateUser(2) }));

        var response = await _factory.Client.PostAsync("/api/Users/friends/1", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement[]>();
        json.Should().ContainSingle();
    }

    [Fact]
    public async Task GetUsersWithActivity_ShouldReturnOkJson_When_AnalyzerSucceeds()
    {
        _factory.ActivityAnalyzer
            .Setup(m => m.GetUsersWithActivityAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<string?>()))
            .ReturnsAsync(Result.Success(new List<ActivityListItem>
            {
                new(CreateUser(1)) { ActivitySec = 100, IsOnline = true }
            }));

        var response = await _factory.Client.GetAsync("/api/ListUsers/period/2023-06-01T00:00:00Z/2023-06-30T00:00:00Z?filterText=ivan");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement[]>();
        json.Should().ContainSingle();
        json[0].GetProperty("id").GetInt32().Should().Be(1);
        json[0].GetProperty("name").GetString().Should().Be("Ivan Ivanov");
        json[0].GetProperty("isOnline").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task GetHealthCheck_ShouldReturnOk_When_HeadRequest()
    {
        // Ветка GET требует реальной PostgreSQL и здесь не проверяется
        var request = new HttpRequestMessage(HttpMethod.Head, "/api/HealthCheck");

        var response = await _factory.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetSettings_ShouldReturnOk_When_ConfigurationAvailable()
    {
        var response = await _factory.Client.GetAsync("/api/Settings");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static User CreateUser(int id)
        => new()
        {
            Id = id,
            FirstName = "Ivan",
            LastName = "Ivanov",
            RawData = $"{{\"id\":{id}}}",
            Status = Status.Active,
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };

    public void Dispose() => _factory.Dispose();
}