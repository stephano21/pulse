using Microsoft.AspNetCore.Diagnostics;

namespace Pulse.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is InvalidOperationException ex)
        {
            log.LogWarning(ex, "Error de negocio");
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            // ProblemDetails (title/detail) para que los clientes muestren el motivo real; `error` se
            // mantiene por compatibilidad con clientes viejos que leían ese campo.
            await httpContext.Response.WriteAsJsonAsync(
                new { type = "about:blank", title = "Solicitud inválida", status = 400, detail = ex.Message, error = ex.Message },
                options: null,
                contentType: "application/problem+json",
                cancellationToken);
            return true;
        }

        return false;
    }
}
