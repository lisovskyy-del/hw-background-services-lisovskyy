using NotificationsDemo.Models;
using NotificationsDemo.Services;

namespace NotificationsDemo.Endpoints;

public static class BulkEndpoints
{
    public static void MapBulkEndpoints(this WebApplication app)
    {
        app.MapPost("/notifications/bulk-async", ScheduleBulk);
        app.MapGet("/jobs/{id:guid}", GetJobStatus);
    }

    private static IResult ScheduleBulk(
        BulkCreateNotificationRequest request,
        IBackgroundTaskQueue queue,
        JobTracker jobTracker,
        HttpContext httpContext)
    {
        var userIds = request.UserIds.Distinct().ToArray();
        if (userIds.Length is 0 or > 1000)
            return Results.BadRequest(new { message = "Від 1 до 1000 одержувачів." });

        if (queue.Count + userIds.Length > queue.Capacity)
        {
            httpContext.Response.Headers.RetryAfter = "5";
            return Results.Json(
                new
                {
                    message = "Черга переповнена, спробуйте пізніше.",
                    queued = queue.Count,
                    capacity = queue.Capacity
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var job = jobTracker.CreateJob(userIds.Length);
        var tasks = new List<Func<IServiceProvider, CancellationToken, Task>>(userIds.Length);

        foreach (var userId in userIds)
        {
            tasks.Add(async (services, cancellationToken) =>
            {
                var db = services.GetRequiredService<AppDbContext>();
                var broadcaster = services.GetRequiredService<NotificationBroadcaster>();
                var logger = services.GetRequiredService<ILogger<BackgroundTaskQueue>>();

                try
                {
                    await Task.Delay(500, cancellationToken); // імітація повільної відправки

                    if (userId == 13)
                        throw new InvalidOperationException("Поштовий сервер недоступний");

                    var notification = new Notification
                    {
                        UserId = userId,
                        Type = request.Type,
                        Message = request.Message,
                        ActionUrl = request.ActionUrl,
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow
                    };

                    db.Notifications.Add(notification);
                    await db.SaveChangesAsync(cancellationToken);

                    broadcaster.Broadcast(userId, new NotificationResponse(
                        notification.Id, notification.Type, notification.Message,
                        notification.ActionUrl, false, notification.CreatedAt));

                    job.IncrementSucceeded();
                    logger.LogInformation("Оброблено одержувача {UserId} (job {JobId})", userId, job.Id);
                }
                catch
                {
                    job.IncrementFailed();
                    throw;
                }
            });
        }

        var enqueued = 0;
        foreach (var task in tasks)
        {
            if (!queue.TryEnqueue(task))
            {
                httpContext.Response.Headers.RetryAfter = "5";
                return Results.Json(
                    new
                    {
                        message = "Не вдалося поставити всі задачі в чергу.",
                        queued = queue.Count,
                        capacity = queue.Capacity
                    },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            enqueued++;
        }

        return Results.Accepted($"/jobs/{job.Id}", new { jobId = job.Id, queued = enqueued });
    }

    private static IResult GetJobStatus(Guid id, JobTracker jobTracker)
    {
        var job = jobTracker.GetJob(id);
        if (job is null)
            return Results.NotFound(new { message = $"Задачу {id} не знайдено." });

        return Results.Ok(new
        {
            id = job.Id,
            total = job.Total,
            succeeded = job.Succeeded,
            failed = job.Failed,
            status = job.Status
        });
    }
}