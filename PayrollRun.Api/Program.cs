using PayrollRun.Api.ErrorHandling;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Services;
using PayrollRun.Data;
using PayrollRun.Data.Repositories;

var builder = WebApplication.CreateBuilder(args);

// ---- Services ---------------------------------------------------------------

// The connection string comes from configuration, never from code. Locally it is in
// appsettings.json (Windows auth to LocalDB, so it contains no password). On any
// other machine override it with the environment variable ConnectionStrings__PayrollDb
// or `dotnet user-secrets`, so real credentials never end up in source control.
builder.Services.AddSingleton(new SqlConnectionFactory(
    builder.Configuration.GetConnectionString("PayrollDb") ?? ""));

// Scoped = one instance per HTTP request. They hold no state, so this is mostly
// convention, but it is the safe default if one ever needs per-request state.
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IPayrollRepository, PayrollRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IPayrollService, PayrollService>();

// MVC: API controllers (JSON) + MVC controllers with Razor views (HTML pages).
builder.Services.AddControllersWithViews()
    // Keep C# property names as they are (PascalCase), so the JSON fields match the
    // brief exactly: EmployeeId, Name, BasicSalary, ..., NetPay.
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = null);

// Every error response uses the standard ProblemDetails JSON shape (RFC 9457),
// so the frontend can always read `title` and `detail` the same way.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PayrollExceptionHandler>();

// .NET's built-in OpenAPI document generator (served at /openapi/v1.json).
builder.Services.AddOpenApi();

var app = builder.Build();

// ---- HTTP pipeline (order matters) ------------------------------------------

// First, so it catches exceptions thrown by everything after it.
app.UseExceptionHandler();
// Turns bare 404s/405s (e.g. a mistyped URL) into ProblemDetails too.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // Swagger UI at /swagger, reading the built-in OpenAPI document.
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "PayrollRun API v1"));
}

else
{
    // Outside development, force HTTPS. Locally the default `dotnet run` profile is
    // plain http, where a redirect has no https port to go to and only logs a warning.
    app.UseHttpsRedirection();
}

// Serves css/js/jQuery from wwwroot. Pages and API share one origin, so no CORS setup is needed.
app.UseStaticFiles();

// All controllers use attribute routes: [Route("api/...")] for the API,
// [HttpGet("")] / [HttpGet("payslip/...")] for the MVC pages.
app.MapControllers();

app.Run();
