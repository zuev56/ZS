using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Serilog;
using Zs.Common.Extensions;
using Zs.Home.Application.Features.RabbitMq;
using Zs.Home.Application.Features.VkUsers;
using Zs.Home.Application.Features.Weather.Data;
using Zs.Home.Application.Features.Weather.Data.Models;
using Zs.Home.Jobs.Hangfire.Extensions;
using Zs.Home.Jobs.Hangfire.Hangfire;
using Zs.Home.Jobs.Hangfire.HardwareAnalyzer;
using Zs.Home.Jobs.Hangfire.LogAnalyzer;
using Zs.Home.Jobs.Hangfire.Notification;
using Zs.Home.Jobs.Hangfire.Ping;
using Zs.Home.Jobs.Hangfire.UserWatcher;
using Zs.Home.Jobs.Hangfire.WeatherAnalyzer;
using Zs.Home.Jobs.Hangfire.WeatherRegistrator;
using Zs.Home.WebApi.Client.Bootstrap;
using PingCheckerSettings = Zs.Home.Jobs.Hangfire.Ping.PingCheckerSettings;
using Place = Zs.Home.Application.Features.Weather.Data.Models.Place;
using UserWatcherSettings = Zs.Home.Jobs.Hangfire.UserWatcher.UserWatcherSettings;

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureExternalAppConfiguration(args, Assembly.GetAssembly(typeof(Program))!);
builder.Host.UseSerilog();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Services
    .AddHangfire(builder.Configuration)
    .AddRabbitMq(builder.Configuration)
    .AddSingleton<RabbitMqService>()
    .AddHomeClient(builder.Configuration)
    .AddSingleton<Notifier>()
    .AddJobSettings(builder.Configuration)
    // TODO: Получать настройки из API
    .AddUserWatcher<UserWatcherSettings>(builder.Configuration)
    // TODO: Попробовать объединить с настройками из API и брать их оттуда
    .AddWeatherRegistrator(builder.Configuration)
    .AddEndpointsApiExplorer()
    .AddSwaggerGen();

var app = builder.Build();

app.Logger.LogProgramStartup();

// Ждём готовности инфраструктуры (postgresql, rabbitmq): при одновременном старте контейнеров
// после перезагрузки хоста зависимые сервисы могут быть ещё недоступны.
await app.Logger.RunUntilSuccessAsync("Инициализация базы данных WeatherRegistrator",
    () => InitializeWeatherRegistratorDatabaseAsync(app.Services));

await app.Logger.RunUntilSuccessAsync("Удаление блокировок Hangfire",
    () => DeleteHangfireLocksAsync(app.Services));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
// app.UseAuthorization();

app.UseHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [] });

AddRecurringJob<LogAnalyzerJob, LogAnalyzerSettings>(app);
AddRecurringJob<HardwareAnalyzerJob, HardwareAnalyzerSettings>(app);
AddRecurringJob<PingCheckerJob, PingCheckerSettings>(app);
AddRecurringJob<UserWatcherJob, UserWatcherSettings>(app);
AddRecurringJob<WeatherAnalyzerJob, WeatherAnalyzerSettings>(app);
AddRecurringJob<WeatherRegistratorJob, WeatherRegistratorSettings>(app);

await app.Logger.RunUntilSuccessAsync("Настройка RabbitMQ",
    () => SetupRabbitMq(app.Services));

app.Run();
return;

static void AddRecurringJob<TJob, TSettings>(WebApplication app)
    where TJob: IJob
    where TSettings: class, ICronSettings
{
    var jobSettings = app.Services.GetRequiredService<IOptions<TSettings>>().Value;

    RecurringJob.AddOrUpdate<TJob>(
        typeof(TJob).Name,
        job => job.ExecuteAsync(CancellationToken.None),
        jobSettings.CronExpression);
}

static async Task InitializeWeatherRegistratorDatabaseAsync(IServiceProvider serviceProvider)
{
    using var scope = serviceProvider.CreateScope();
    var scopedServices = scope.ServiceProvider;
    var dbContext = scopedServices.GetRequiredService<WeatherRegistratorDbContext>();

    await dbContext.Database.MigrateAsync();

    var settings = serviceProvider.GetRequiredService<IOptions<WeatherRegistratorSettings>>().Value;

    var dbPlaceIds = await dbContext.Places.Select(p => p.Id).ToListAsync();
    foreach (var place in settings.Places)
    {
        if (dbPlaceIds.Any(id => id == place.Id))
            continue;

        dbContext.Places.Add(new Place { Id = place.Id, Name = place.Name });
    }

    var dbSourceIds = await dbContext.Sources.Select(s => s.Id).ToListAsync();
    foreach (var sensor in settings.Sensors)
    {
        if (dbSourceIds.Any(id => id == sensor.Id))
            continue;

        dbContext.Sources.Add(new Source { Id = sensor.Id, PlaceId = sensor.PlaceId, Name = sensor.Name });
    }

    var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger<Program>();
    if (dbContext.ChangeTracker.HasChanges())
    {
        logger.LogInformationIfNeed("Tables 'source' and 'place' has been changed according to the configuration: {Changes}.", dbContext.ChangeTracker.ToDebugString());
        await dbContext.SaveChangesAsync();
    }
    else
    {
        logger.LogInformationIfNeed("Places and Sources in the database corresponds to the configuration.");
    }
}

static async Task DeleteHangfireLocksAsync(IServiceProvider serviceProvider)
{
    var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger<Program>();

    using var scope = serviceProvider.CreateScope();
    var scopedServices = scope.ServiceProvider;
    var dbContext = scopedServices.GetRequiredService<HangfireDbContext>();

    try
    {
        var deleted = await dbContext.Locks.ExecuteDeleteAsync();
        if (deleted > 0)
        {
            logger.LogInformationIfNeed("Hangfire locks have been removed.");
        }
    }
    catch (PostgresException e) when (e.MessageText.Contains("does not exist"))
    {
        logger.LogInformationIfNeed("Hangfire tables have not been created yet.");
    }
}

static Task SetupRabbitMq(IServiceProvider serviceProvider)
    => serviceProvider.GetRequiredService<RabbitMqService>()
        .SetupRabbitMqAsync();
