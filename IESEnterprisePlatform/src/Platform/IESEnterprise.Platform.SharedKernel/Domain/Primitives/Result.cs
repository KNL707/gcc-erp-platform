namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Represents the outcome of an operation that may succeed or fail
/// in an expected, domain-meaningful way.
///
/// Use Result when failure is a valid domain outcome (e.g. validation failure,
/// business rule violation). Use exceptions only for unexpected infrastructure
/// failures (DB unreachable, serialisation error).
///
/// Usage:
///   return Result.Success();
///   return Result.Failure("Opportunity is already closed.");
///   return Result{T}.Success(opportunity);
///   return Result{T}.Failure("Opportunity not found.");
/// </summary>
public class Result
{
    /// <summary>Returns true when the operation succeeded.</summary>
    public bool IsSuccess { get; }

    /// <summary>Returns true when the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// The error message describing why the operation failed.
    /// Empty string when IsSuccess is true.
    /// </summary>
    public string Error { get; }

    /// <summary>Initialises a Result.</summary>
    protected Result(bool isSuccess, string error)
    {
        if (isSuccess && !string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A successful result cannot carry an error.");
        if (!isSuccess && string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A failed result must carry an error message.");

        IsSuccess = isSuccess;
        Error     = error;
    }

    /// <summary>Creates a successful Result.</summary>
    public static Result Success() => new(true, string.Empty);

    /// <summary>Creates a failed Result with the specified error message.</summary>
    public static Result Failure(string error) => new(false, error);

    /// <summary>Creates a successful Result carrying a value.</summary>
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    /// <summary>Creates a failed Result{T} with the specified error message.</summary>
    public static Result<T> Failure<T>(string error) => Result<T>.Failure(error);
}

/// <summary>
/// A Result that carries a value on success.
/// </summary>
/// <typeparam name="T">The type of value returned on success.</typeparam>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    /// <summary>
    /// The value returned by the successful operation.
    /// Throws InvalidOperationException when accessed on a failed result.
    /// </summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException(
            $"Cannot access Value on a failed Result. Error: {Error}");

    private Result(bool isSuccess, string error, T? value)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>Creates a successful Result carrying the specified value.</summary>
    public static Result<T> Success(T value) => new(true, string.Empty, value);

    /// <summary>Creates a failed Result with the specified error message.</summary>
    public new static Result<T> Failure(string error) => new(false, error, default);
}
