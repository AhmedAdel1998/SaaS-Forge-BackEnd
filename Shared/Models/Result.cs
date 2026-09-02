using System.Text.Json.Serialization;

namespace SaaSForge.Shared.Models;

/// <summary>
/// Outcome of a request handler.
/// </summary>
/// <remarks>
/// The private setters are marked [JsonInclude] on purpose: System.Text.Json skips properties
/// without an accessible setter, so a serialized Result round-tripped through the distributed
/// cache came back as IsSuccess=false with a null payload and a 0 status code.
/// </remarks>
public class Result<T>
{
    [JsonInclude]
    public bool IsSuccess { get; private set; }

    [JsonInclude]
    public T? Data { get; private set; }

    [JsonInclude]
    public string? Error { get; private set; }

    [JsonInclude]
    public int StatusCode { get; private set; }

    [JsonInclude]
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
    [JsonInclude]
    public bool IsSuccess { get; private set; }

    [JsonInclude]
    public string? Error { get; private set; }

    [JsonInclude]
    public int StatusCode { get; private set; }

    [JsonInclude]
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
