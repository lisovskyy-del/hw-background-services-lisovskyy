using Microsoft.EntityFrameworkCore;
using NotificationsDemo.Endpoints;
using NotificationsDemo.Models;
using NotificationsDemo.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=notifications.db"));
builder.Services.AddSingleton<NotificationBroadcaster>();
builder.Services.AddSingleton<JobTracker>();

var queueCapacity = builder.Configuration.GetValue("Queue:Capacity", 100);
builder.Services.AddSingleton<IBackgroundTaskQueue>(_ => new BackgroundTaskQueue(queueCapacity));

builder.Services.AddHostedService<StartupReporter>();
builder.Services.AddHostedService<NotificationSimulator>();
builder.Services.AddHostedService<NotificationCleanupService>();
builder.Services.AddHostedService<QueuedHostedService>();

builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(20));

builder.Services.AddOpenApi();
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.MapOpenApi();
app.MapScalarApiReference();
app.MapNotificationEndpoints();
app.MapBulkEndpoints();

app.UseDefaultFiles();
app.UseStaticFiles();

app.Run();