using System.ComponentModel.DataAnnotations;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges/{collegeId:guid}/courses/{courseId}/learning-outcomes")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[CollegeAuthorize(Roles.Role_Admin)]
public sealed class CollegeLearningOutcomesController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid collegeId, string courseId, CancellationToken cancellationToken)
    {
        if (!await db.Course.AnyAsync(c => c.Id == courseId && c.CollegeId == collegeId, cancellationToken)) return NotFound();
        return Ok(await db.LearningOutcome.AsNoTracking().Where(lo => lo.CollegeId == collegeId && lo.CourseId == courseId)
            .Select(lo => new { lo.Id, lo.LOName, lo.Description }).ToListAsync(cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid collegeId, string courseId, CollegeLearningOutcomeRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Course.AnyAsync(c => c.Id == courseId && c.CollegeId == collegeId && c.IsActive, cancellationToken)) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new { message = "Name and description are required." });
        var lo = new LearningOutcome { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, CourseId = courseId,
            LOName = request.Name.Trim(), Description = request.Description.Trim(), CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow };
        db.LearningOutcome.Add(lo);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { lo.Id });
    }

    [HttpPut("{learningOutcomeId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid collegeId, string courseId, string learningOutcomeId, CollegeLearningOutcomeRequest request, CancellationToken cancellationToken)
    {
        var lo = await db.LearningOutcome.SingleOrDefaultAsync(x => x.Id == learningOutcomeId && x.CollegeId == collegeId && x.CourseId == courseId && x.Course.CollegeId == collegeId, cancellationToken);
        if (lo is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new { message = "Name and description are required." });
        lo.LOName = request.Name.Trim(); lo.Description = request.Description.Trim(); lo.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

public sealed record CollegeLearningOutcomeRequest([Required, MaxLength(50)] string Name, [Required, MaxLength(255)] string Description);
