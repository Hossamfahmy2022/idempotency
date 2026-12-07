using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Distributed;

namespace idempotency
{
    public class idempotencyAttribute : ActionFilterAttribute
    {
        private readonly string _idempotencyKeyHeaderName = "X-Idempotency-Key";
        private readonly string _InProgressStatus = "in_progress";
        private class IdempotencyCacheEntry
        {
            public int StatusCode { get; set; }
            public object? Content { get; set; }
        }

        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.Request.Headers.TryGetValue(_idempotencyKeyHeaderName, out var idempotencyKey))
            {
                context.Result = new BadRequestObjectResult(new
                {
                    StatusCode = 400,
                    Content = "Missing or invalid Idempotency Key."
                });
                return;
            }

            var cacheKey = $"idempotency_{idempotencyKey}";
            var cache = context.HttpContext.RequestServices.GetService<IDistributedCache>();
            var cachedResponse = await cache.GetStringAsync(cacheKey);

            if (cachedResponse != null)
            {
                if (cachedResponse == _InProgressStatus)
                {
                    context.Result = new StatusCodeResult(409); // Conflict
                    return;
                }
                var cachedEntry = System.Text.Json.JsonSerializer.Deserialize<IdempotencyCacheEntry>(cachedResponse);
                if (cachedEntry != null)
                {
                    context.Result = new StatusCodeResult(cachedEntry.StatusCode);
                    return;
                }
            }
            else
            {
                await cache.SetStringAsync(cacheKey, _InProgressStatus, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(5) // Cache for 5 minutes
                });
                var executedContext = await next();
                if (executedContext.Result is ObjectResult objectResult)
                {
                    if (objectResult.StatusCode >= 200 && objectResult.StatusCode < 300)
                    {
                        var cacheEntry = new IdempotencyCacheEntry
                        {
                            StatusCode = objectResult.StatusCode ?? 200,
                            Content = objectResult.Value
                        };
                        var serializedEntry = System.Text.Json.JsonSerializer.Serialize(cacheEntry);
                        await cache.SetStringAsync(cacheKey, serializedEntry, new DistributedCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) // Cache for 5 minutes
                        });
                    }
                    else
                    {
                        await cache.RemoveAsync(cacheKey);
                    }

                }
            }

            await base.OnActionExecutionAsync(context, next);
        }
    }
}
