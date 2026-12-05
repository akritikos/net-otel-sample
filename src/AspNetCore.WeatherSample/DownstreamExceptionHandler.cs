namespace Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

/// <summary>Exposes downstream transport failures without returning a successful forecast.</summary>
/// <param name="problems">The standard Problem Details writer.</param>
/// <param name="logger">The correlated error logger.</param>
internal sealed partial class DownstreamExceptionHandler(
  IProblemDetailsService problems,
  ILogger<DownstreamExceptionHandler> logger) : IExceptionHandler
{
  /// <inheritdoc />
  public async ValueTask<bool> TryHandleAsync(
    HttpContext httpContext,
    Exception exception,
    CancellationToken cancellationToken)
  {
    var status = exception switch
    {
      HttpRequestException => StatusCodes.Status502BadGateway,
      OperationCanceledException when !httpContext.RequestAborted.IsCancellationRequested => StatusCodes.Status504GatewayTimeout,
      _ => 0,
    };

    if (status == 0)
    {
      return false;
    }

    DownstreamFailed(logger, exception);
    httpContext.Response.StatusCode = status;
    return await problems.TryWriteAsync(new ProblemDetailsContext
    {
      HttpContext = httpContext,
      ProblemDetails = new()
      {
        Status = status,
        Title = status == 502 ? "A downstream service failed." : "A downstream service timed out.",
      },
    });
  }

  /// <summary>Records a failed downstream operation within its current trace.</summary>
  [LoggerMessage(Level = LogLevel.Error, Message = "Weather downstream request failed")]
  private static partial void DownstreamFailed(ILogger logger, Exception exception);
}
