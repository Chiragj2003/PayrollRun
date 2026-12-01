using Microsoft.AspNetCore.Mvc;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Api.Controllers;

// [ApiController] gives automatic 400s for malformed input and binds JSON bodies.
[ApiController]
[Route("api/employees")]
[Produces("application/json")]
public sealed class EmployeesController(IEmployeeService employeeService) : ControllerBase
{
    /// <summary>Returns all employees, active and inactive.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<Employee>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<Employee>>> GetAll(CancellationToken cancellationToken)
        => Ok(await employeeService.GetAllAsync(cancellationToken));
}
