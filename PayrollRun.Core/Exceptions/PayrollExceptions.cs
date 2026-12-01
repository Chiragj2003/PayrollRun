namespace PayrollRun.Core.Exceptions;

// Business errors. The API maps them to HTTP status codes in PayrollExceptionHandler.

public abstract class PayrollException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>Invalid input, e.g. month 13.</summary>
public sealed class PayrollValidationException(string message, Exception? innerException = null)
    : PayrollException(message, innerException);

/// <summary>A payroll run already exists for the month.</summary>
public sealed class PayrollAlreadyExistsException(string message, Exception? innerException = null)
    : PayrollException(message, innerException);

/// <summary>Payroll can't be run yet, e.g. attendance is missing.</summary>
public sealed class PayrollCannotRunException(string message, Exception? innerException = null)
    : PayrollException(message, innerException);

/// <summary>Attempt to change a finalised run.</summary>
public sealed class PayrollRunFinalisedException(string message, Exception? innerException = null)
    : PayrollException(message, innerException);
