using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TecNM.Residency.Projects;

namespace RTecNM_V2_Backend.Tests;

public class PersistenceConflictTests
{
    [Fact]
    public void ProjectEndpointMapsOnlyTheActiveProposalIndexToConflict()
    {
        var filter = (ExceptionFilterAttribute)typeof(ProjectsController).GetCustomAttributes(false).Single(a => a is ExceptionFilterAttribute);
        var action = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        ExceptionContext Violation(string constraint) => new(action, [])
        {
            Exception = new DbUpdateException("write failed", new PostgresException("private database details", "ERROR", "ERROR", "23505", constraintName: constraint))
        };

        var conflict = Violation("ux_projects_one_active_per_student");
        filter.OnException(conflict);
        Assert.Equal(409, ((ObjectResult)conflict.Result!).StatusCode);
        Assert.Equal(true, conflict.ExceptionHandled);
        var otherIndex = Violation("unrelated_index");
        filter.OnException(otherIndex);
        Assert.Null(otherIndex.Result);
        Assert.Equal(false, otherIndex.ExceptionHandled);
    }
}
