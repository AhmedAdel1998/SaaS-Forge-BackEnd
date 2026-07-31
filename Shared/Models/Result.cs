namespace SaaSForge.Shared.Models;

public class Result<T>
{
    public bool IsSuccess { get; private set; }
    public T? Data { get; private set; }
    public string? Error { get; private set; }
    public int StatusCode { get; private set; }
    public List<string> Errors { get; private set; } = [];

    public static Result<T> Success(T data, int statusCode = 200) => new()
    {
        IsSuccess = true,
        Data = data,
        StatusCode = statusCode
    };

    public static Result<T> Failure(string error, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = error,
        StatusCode = statusCode,
        Errors = [error]
    };

    public static Result<T> Failure(List<string> errors, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = errors.FirstOrDefault(),
        StatusCode = statusCode,
        Errors = errors
    };
}

public class Result
{
    public bool IsSuccess { get; private set; }
    public string? Error { get; private set; }
    public int StatusCode { get; private set; }
    public List<string> Errors { get; private set; } = [];

    public static Result Success(int statusCode = 200) => new()
    {
        IsSuccess = true,
        StatusCode = statusCode
    };

    public static Result Failure(string error, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = error,
        StatusCode = statusCode,
        Errors = [error]
    };

    public static Result Failure(List<string> errors, int statusCode = 400) => new()
    {
        IsSuccess = false,
        Error = errors.FirstOrDefault(),
        StatusCode = statusCode,
        Errors = errors
    };
}
