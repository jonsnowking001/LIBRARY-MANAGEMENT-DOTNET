namespace LibraryManagementSystem.Services;

public class ServiceResult
{
    public bool Succeeded { get; protected init; }
    public string? ErrorMessage { get; protected init; }

    public static ServiceResult Ok() => new() { Succeeded = true };
    public static ServiceResult Fail(string errorMessage) => new() { Succeeded = false, ErrorMessage = errorMessage };
}

public sealed class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private init; }

    public static ServiceResult<T> Ok(T data) => new() { Succeeded = true, Data = data };
    public new static ServiceResult<T> Fail(string errorMessage) => new() { Succeeded = false, ErrorMessage = errorMessage };
}
