namespace StudentID.Core.DTOs;

public enum ServiceErrorKind
{
    None,
    NotFound,
    Validation,
    Conflict
}

public sealed record ServiceResult<T>(
    bool IsSuccess,
    T? Value = default,
    ServiceErrorKind ErrorKind = ServiceErrorKind.None,
    string? ErrorMessage = null)
{
    public static ServiceResult<T> Ok(T value) => new(true, value);
    public static ServiceResult<T> NotFound(string message) => new(false, default, ServiceErrorKind.NotFound, message);
    public static ServiceResult<T> Validation(string message) => new(false, default, ServiceErrorKind.Validation, message);
    public static ServiceResult<T> Conflict(string message) => new(false, default, ServiceErrorKind.Conflict, message);
}
