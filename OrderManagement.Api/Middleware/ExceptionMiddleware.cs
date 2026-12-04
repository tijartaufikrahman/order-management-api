using OrderManagement.Api.Exceptions;
using OrderManagement.Api.Models.DTOs;

namespace OrderManagement.Api.Middleware
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (AppException ex)
            {
                _logger.LogWarning(ex, "Business/API error ({StatusCode}): {Message}", ex.StatusCode, ex.Message);
                await SendErrorAsync(context, ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
                await SendErrorAsync(context, StatusCodes.Status500InternalServerError, "Terjadi kesalahan pada server.");
            }
        }

        private static Task SendErrorAsync(HttpContext context, int statusCode, string message)
        {
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";

            var response = new ApiResponse<object>
            {
                StatusCode = statusCode,
                Message = message
            };

            return context.Response.WriteAsJsonAsync(response);
        }
    }
}
