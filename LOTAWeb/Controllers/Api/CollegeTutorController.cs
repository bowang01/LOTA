using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges/{collegeId:guid}/tutor")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[CollegeAuthorize(Roles.Role_Tutor)]
public sealed class CollegeTutorController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("offerings")]
    public async Task<IActionResult> Offerings(Guid collegeId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        return Ok(await db.TrimesterCourse.AsNoTracking().Where(o => o.CollegeId == collegeId && o.TutorId == userId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId)
            .Select(o => new { o.Id, o.CourseId, o.TrimesterId, o.Course.CourseCode, o.Course.CourseName, o.Trimester.AcademicYear, o.Trimester.TrimesterNumber })
            .ToListAsync(cancellationToken));
    }

    [HttpGet("offerings/{offeringId}/learning-outcomes")]
    public async Task<IActionResult> LearningOutcomes(Guid collegeId, string offeringId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var offering = await db.TrimesterCourse.AsNoTracking().Where(o => o.Id == offeringId && o.CollegeId == collegeId && o.TutorId == userId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId).Select(o => new { o.CourseId }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null) return NotFound();
        return Ok(await db.LearningOutcome.AsNoTracking().Where(lo => lo.CollegeId == collegeId && lo.CourseId == offering.CourseId)
            .Select(lo => new { lo.Id, lo.LOName, lo.Description }).ToListAsync(cancellationToken));
    }

    [HttpGet("offerings/{offeringId}/assessments")]
    public async Task<IActionResult> Assessments(Guid collegeId, string offeringId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!await db.TrimesterCourse.AnyAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.TutorId == userId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken)) return NotFound();
        return Ok(await db.Assessment.AsNoTracking().Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId
            && a.TrimesterCourse != null && a.TrimesterId == a.TrimesterCourse.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.AssessmentName, a.Weight, a.Score, a.AssessmentType.AssessmentTypeName }).ToListAsync(cancellationToken));
    }
}
