namespace OrderManagement.Api.Models.DTOs
{
    public class ApiResponse<T>
    {
        public int StatusCode { get; set; } = StatusCodes.Status200OK;
        public string Message { get; set; } = string.Empty;
        public T? Data { get; set; }
    }
}
