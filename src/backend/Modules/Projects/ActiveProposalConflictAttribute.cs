using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace TecNM.Residency.Projects;

internal sealed class ActiveProposalConflictAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not DbUpdateException
            { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_projects_one_active_per_student" } })
            return;

        context.Result = new ConflictObjectResult(new
        {
            message = "Ya cuentas con un anteproyecto vigente. No puedes registrar una nueva solicitud hasta que sea dictaminado o cancelado."
        });
        context.ExceptionHandled = true;
    }
}
