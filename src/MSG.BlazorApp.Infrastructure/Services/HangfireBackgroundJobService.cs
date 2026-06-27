using System.Linq.Expressions;
using Hangfire;
using MSG.BlazorApp.Application.Interfaces;

namespace MSG.BlazorApp.Infrastructure.Services;

public class HangfireBackgroundJobService : IBackgroundJobService
{
    private readonly IBackgroundJobClient _client;
    private readonly IRecurringJobManager _recurring;

    public HangfireBackgroundJobService(IBackgroundJobClient client, IRecurringJobManager recurring)
    {
        _client = client;
        _recurring = recurring;
    }

    public string Enqueue<T>(Expression<Func<T, Task>> methodCall)
        => _client.Enqueue(methodCall);

    public string Schedule<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay)
        => _client.Schedule(methodCall, delay);

    public string Schedule<T>(Expression<Func<T, Task>> methodCall, DateTimeOffset enqueueAt)
        => _client.Schedule(methodCall, enqueueAt);

    public void AddOrUpdateRecurring<T>(string jobId, Expression<Func<T, Task>> methodCall, string cronExpression)
        => _recurring.AddOrUpdate(jobId, methodCall, cronExpression);

    public void RemoveRecurringIfExists(string jobId)
        => _recurring.RemoveIfExists(jobId);
}
