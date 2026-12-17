using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

public sealed class UniqueConstraintExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } })
        {
            context.Result = new ConflictObjectResult(new { message = "A record with these values already exists in this college." });
            context.ExceptionHandled = true;
        }
    }
}
