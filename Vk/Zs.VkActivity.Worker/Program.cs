using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Zs.Common.Extensions;
using Zs.Common.Services.Connection;
using Zs.Common.Services.Logging.DelayedLogger;
using Zs.Common.Services.Scheduling;
using Zs.VkActivity.Common;
using Zs.VkActivity.Common.Abstractions;
using Zs.VkActivity.Common.Services;
using Zs.VkActivity.Data;
using Zs.VkActivity.Data.Abstractions;
using Zs.VkActivity.Data.Repositories;
using Zs.VkActivity.Worker.Abstractions;
using Zs.VkActivity.Worker.Services;

[assembly: InternalsVisibleTo("Zs.VkActivity.Worker.UnitTests")]
[assembly: InternalsVisibleTo("Zs.VkActivity.Worker.IntegrationTests")]

var host = Host.CreateDefaultBuilder(args)
    .UseSerilog()
    .ConfigureExternalAppConfiguration(args, Assembly.GetAssembly(typeof(Program))!)
    .ConfigureServices(ConfigureServices)
    .Build();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(host.Services.GetRequiredService<IConfiguration>())
    .CreateLogger();

var logger = host.Services.GetRequiredService<ILogger<Program>>();
logger.LogProgramStartup();

await host.RunAsync();


static void ConfigureServices(HostBuilderContext context, IServiceCollection services)
{
    services.AddDbContext<VkActivityContext>(options =>
        options.UseNpgsql(context.Configuration.GetConnectionString(AppSettings.ConnectionStrings.Default)));

    services.AddScoped<IDbContextFactory<VkActivityContext>, VkActivityContextFactory>();

    services.AddConnectionAnalyzer();
    services.AddVkIntegration(context.Configuration);
    services.AddSingleton<IScheduler, Scheduler>();

    services.AddOptions<DelayedLoggerSettings>()
        .Bind(context.Configuration.GetSection(DelayedLoggerSettings.SectionName))
        .ValidateOnStart();

    // TODO: Create Factory!
    services.AddSingleton<IDelayedLogger<ActivityLogger>, DelayedLogger<ActivityLogger>>();
    services.AddSingleton<IDelayedLogger<WorkerService>, DelayedLogger<WorkerService>>();

    services.AddScoped<IUserManager, UserManager>();
    services.AddScoped<IActivityLogger, ActivityLogger>();

    services.AddScoped<IActivityLogItemsRepository, ActivityLogItemsRepository>();
    services.AddScoped<IUsersRepository, UsersRepository>();

    using (var serviceScope = services.BuildServiceProvider().GetService<IServiceScopeFactory>()!.CreateScope())
    {
        using var dbContext = serviceScope.ServiceProvider.GetRequiredService<VkActivityContext>();

        // Ждём готовности postgresql: при одновременном старте контейнеров после перезагрузки хоста
        // база может быть ещё недоступна. Без ожидания EnsureCreated() роняет процесс на старте,
        // и docker перезапускает контейнер по кругу (нагрузка на ЦП).
        var attempt = 0;
        while (true)
        {
            try
            {
                dbContext.Database.EnsureCreated();
                break;
            }
            catch (Exception e)
            {
                attempt++;
                Console.WriteLine($"EnsureCreated: ошибка (попытка {attempt}): {e.GetType().Name}: {e.Message}. Повтор через 5 секунд...");
                Thread.Sleep(TimeSpan.FromSeconds(5));
            }
        }
    }

    services.AddHostedService<WorkerService>();
}
