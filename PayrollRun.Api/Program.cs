using PayrollRun.Api.ErrorHandling;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Services;
using PayrollRun.Data;
using PayrollRun.Data.Repositories;

var builder = WebApplication.CreateBuilder(args);

// Connection string comes from configuration (appsettings.json or the
// ConnectionStrings__PayrollDb environment variable), not from code.
builder.Services.AddSingleton(new SqlConnectionFactory(
    builder.Configuration.GetConnectionString("PayrollDb") ?? ""));

builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IPayrollRepository, PayrollRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IPayrollService, PayrollService>();

// API controllers (JSON) + MVC controller with Razor views (HTML page)
builder.Services.AddControllersWithViews()
    // Keep PascalCase property names so JSON fields match the brief (EmployeeId, NetPay, ...)
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = null);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PayrollExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "PayrollRun API v1"));
}
else
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.MapControllers();

app.Run();
