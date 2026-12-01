using Microsoft.Data.SqlClient;
using PayrollRun.Core.Exceptions;

namespace PayrollRun.Data;

/// <summary>
/// Turns the custom error numbers raised by our stored procedures and triggers
/// (THROW 5000x) into Core business exceptions.
/// </summary>
// This keeps SqlException inside the Data layer: services and controllers only
// ever see PayrollException types and never need to know SQL error numbers.
internal static class SqlErrorTranslator
{
    // Must match the numbers documented at the top of 03_StoredProcedures.sql.
    private const int InvalidInput = 50001;
    private const int PayrollAlreadyExists = 50002;
    private const int PayrollCannotRun = 50003;
    private const int PayrollRunFinalised = 50004;

    /// <summary>Returns the matching business exception, or null if this is an unexpected SQL error.</summary>
    public static PayrollException? Translate(SqlException ex) => ex.Number switch
    {
        // ex.Message is the text we wrote ourselves in the THROW, so it's safe
        // and useful to show to the user.
        InvalidInput => new PayrollValidationException(ex.Message, ex),
        PayrollAlreadyExists => new PayrollAlreadyExistsException(ex.Message, ex),
        PayrollCannotRun => new PayrollCannotRunException(ex.Message, ex),
        PayrollRunFinalised => new PayrollRunFinalisedException(ex.Message, ex),
        // Anything else (timeouts, deadlocks, server down...) is unexpected: return
        // null so the original exception keeps flowing and becomes a 500, whose
        // details are logged but never shown to the user.
        _ => null
    };
}
