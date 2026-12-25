using Game.Contracts;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;
using MagicOnion.Server.Filters;
using Npgsql;

namespace Game.Server.Hosting;

/// <summary>A refusal the app can act on. Thrown inside a change, it also undoes the change.</summary>
public sealed class RefusedException(StatusCode status, string code) : Exception(code)
{
    public StatusCode Status { get; } = status;

    public static RefusedException BadRequest() => new(StatusCode.InvalidArgument, ErrorCodes.BadRequest);
    public static RefusedException NotLoggedIn() => new(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn);
    public static RefusedException NotFound() => new(StatusCode.NotFound, ErrorCodes.NotFound);
    public static RefusedException TooManyRequests() => new(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests);
    public static RefusedException RequestIdReused() => new(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused);
}

internal static class Faults
{
    private const string IdleInTransactionSessionTimeout = "25P03"; // Npgsql has no name for it

    /// <summary>Errors on the way to a call, such as the session lookup. Errors inside a call: FaultFilter.</summary>
    public static async Task CatchFaults(HttpContext http, RequestDelegate next)
    {
        try
        {
            await next(http);
        }
        catch (RefusedException e) when (!http.Response.HasStarted)
        {
            Answer(http, e.Status, e.Message);
        }
        catch (Exception e) when (IsPassing(e) && !http.Response.HasStarted)
        {
            Answer(http, StatusCode.Unavailable, ErrorCodes.TryAgain);
        }
    }

    /// <summary>
    /// The database was away, too busy, or cut us off. Such a fault can also hit the commit itself, and then nobody knows
    /// whether it happened. That is why the app repeats with the same request id.
    /// </summary>
    public static bool IsPassing(Exception e) => e switch
    {
        PostgresException p => p.IsTransient || p.SqlState is
            PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled or
            PostgresErrorCodes.AdminShutdown or IdleInTransactionSessionTimeout,
        NpgsqlException => true,
        _ => false,
    };

    /// <summary>A gRPC answer that has only a status.</summary>
    public static void Answer(HttpContext http, StatusCode status, string code)
    {
        http.Response.StatusCode = StatusCodes.Status200OK;
        http.Response.ContentType = "application/grpc";
        http.Response.Headers["grpc-status"] = ((int)status).ToString();
        http.Response.Headers["grpc-message"] = code;
    }
}

/// <summary>Turns every error inside a call into a status with a code. The details go to our log, never to the app.</summary>
internal sealed class FaultFilter : IMagicOnionServiceFilter
{
    public async ValueTask Invoke(ServiceContext context, Func<ServiceContext, ValueTask> next)
    {
        try
        {
            await next(context);
        }
        catch (RefusedException e)
        {
            throw new ReturnStatusException(e.Status, e.Message);
        }
        catch (ReturnStatusException)
        {
            throw;
        }
        catch (OperationCanceledException) when (context.CallContext.CancellationToken.IsCancellationRequested)
        {
            throw new ReturnStatusException(StatusCode.Cancelled, ErrorCodes.TryAgain);
        }
        catch (Exception e)
        {
            var passing = Faults.IsPassing(e);
            var log = context.ServiceProvider.GetRequiredService<ILogger<FaultFilter>>();
            log.Log(passing ? LogLevel.Warning : LogLevel.Error, e, "{Call} failed", context.CallContext.Method);
            throw passing
                ? new ReturnStatusException(StatusCode.Unavailable, ErrorCodes.TryAgain)
                : new ReturnStatusException(StatusCode.Internal, ErrorCodes.Internal);
        }
    }
}
