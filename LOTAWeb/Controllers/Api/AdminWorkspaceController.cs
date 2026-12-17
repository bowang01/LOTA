using LOTA.Model;
using LOTA.Service.Service.IService;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LOTAWeb.Controllers.Api;

// These endpoints match the existing global Admin scope; college isolation is not implemented.
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Role_Admin)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
public sealed class AdminWorkspaceController(
    ICourseService courses,
    IStudentService students,
    ITutorService tutors,
    ITrimesterService trimesters,
    IQualificationService qualifications) : ControllerBase
{
    [HttpGet("courses")]
    public async Task<IActionResult> Courses() => Ok(await courses.GetAllCoursesAsync());

    [HttpGet("students")]
    public async Task<IActionResult> Students() => Ok(await students.GetAllStudentsAsync());

    [HttpGet("tutors")]
    public async Task<IActionResult> Tutors() => Ok((await tutors.GetAllTutorsAsync()).Select(t => new
    {
        t.Id, t.FirstName, t.LastName, t.Email, t.TutorNo, t.IsActive
    }));

    [HttpGet("trimesters")]
    public async Task<IActionResult> Trimesters() => Ok(await trimesters.GetActiveTrimestersAsync());

    [HttpGet("qualifications")]
    public async Task<IActionResult> Qualifications() => Ok(await qualifications.GetAllQualificationsAsync());
}

public sealed class RequireCompletedPasswordChangeFilter(UserManager<ApplicationUser> users) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = await users.GetUserAsync(context.HttpContext.User);
        if (user is null || !user.IsActive)
            context.Result = new UnauthorizedResult();
        else if (user.MustChangePassword)
            context.Result = new ObjectResult(new { message = "Change your password before accessing this resource." }) { StatusCode = StatusCodes.Status403Forbidden };
        else
            await next();
    }
}
