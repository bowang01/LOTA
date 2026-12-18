using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController, Authorize]
[Route("api/colleges/{collegeId:guid}/teaching")]
[CollegeAuthorize(Roles.Role_Admin, Roles.Role_Tutor)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[TypeFilter(typeof(UniqueConstraintExceptionFilter))]
public sealed class CollegeTeachingController(ApplicationDbContext db, CollegeAccessService access) : ControllerBase
{
    private IQueryable<TrimesterCourse> Assigned(Guid collegeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.TrimesterCourse.Where(o => o.CollegeId == collegeId && o.Course.CollegeId == collegeId
            && o.Trimester.CollegeId == collegeId && o.IsActive == true && userId != null && o.TutorId == userId);
    }

    [HttpGet("courses"), CollegeAuthorize(Roles.Role_Tutor)]
    public async Task<IActionResult> MyCourses(Guid collegeId, CancellationToken ct)
    {
        var ids = Assigned(collegeId).Select(o => o.CourseId);
        return Ok(await CourseCatalog.List(db.Course.Where(c => ids.Contains(c.Id)), collegeId, ct));
    }

    [HttpPut("courses/{courseId}"), CollegeAuthorize(Roles.Role_Tutor), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid collegeId, string courseId, TeachingCourseRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var course = await Assigned(collegeId).Where(o => o.CourseId == courseId).Select(o => o.Course).FirstOrDefaultAsync(ct);
        if (course == null) return NotFound();
        var error = await CourseCatalog.SetOutcomes(db, collegeId, courseId, request.Outcomes, ct);
        if (error != null) return Conflict(new { message = error });
        course.Description = request.Description?.Trim() ?? "";
        course.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private async Task<TrimesterCourse?> Offering(Guid collegeId, string offeringId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return null;
        var member = await access.GetAccessAsync(userId, collegeId, ct);
        if (member == null) return null;
        var admin = member.Roles.Contains(Roles.Role_Admin);
        if (!admin && !member.Roles.Contains(Roles.Role_Tutor)) return null;
        return await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.CollegeId == collegeId && o.Id == offeringId
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId
            && (admin || (o.TutorId == userId && o.IsActive == true)), ct);
    }

    private IQueryable<ApplicationUser> Students(Guid collegeId) => db.BusinessMemberships.AsNoTracking()
        .Where(m => m.CollegeId == collegeId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student))
        .Select(m => m.User);

    [HttpGet("offerings/{offeringId}/students")]
    public async Task<IActionResult> Roster(Guid collegeId, string offeringId, CancellationToken ct, [FromQuery] string? search = null)
    {
        var offering = await Offering(collegeId, offeringId, ct);
        if (offering == null) return NotFound();
        var enrolled = db.StudentCourse.Where(e => e.CollegeId == collegeId && e.CourseOfferingId == offeringId
            && e.TrimesterId == offering.TrimesterId && e.IsActive == true).Select(e => e.StudentId);
        var students = Students(collegeId);
        if (search == null) students = students.Where(s => enrolled.Contains(s.Id));
        else
        {
            var term = search.Trim();
            if (term.Length == 0) return BadRequest();
            students = students.Where(s => !enrolled.Contains(s.Id) && ((s.FirstName + " " + s.LastName).Contains(term)
                || (s.Email != null && s.Email.Contains(term)) || (s.StudentNo != null && s.StudentNo.Contains(term))));
        }
        return Ok(await students.OrderBy(s => s.LastName).ThenBy(s => s.FirstName)
            .Select(s => new { s.Id, s.FirstName, s.LastName, s.Email, s.StudentNo }).ToListAsync(ct));
    }

    [HttpPost("offerings/{offeringId}/students"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(Guid collegeId, string offeringId, IdSelection request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var offering = await Offering(collegeId, offeringId, ct);
        if (offering == null || offering.IsActive != true) return NotFound();
        var ids = request.Ids.Distinct().ToArray();
        if (await Students(collegeId).CountAsync(s => ids.Contains(s.Id), ct) != ids.Length) return NotFound();
        if (await db.StudentCourse.AnyAsync(e => e.CollegeId == collegeId && e.CourseOfferingId == offeringId && ids.Contains(e.StudentId), ct))
            return Conflict(new { message = "A selected student already has an enrolment. Refresh the roster." });
        foreach (var id in ids) Enrol(collegeId, offering, id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private void Enrol(Guid collegeId, TrimesterCourse offering, string id) =>
        db.StudentCourse.Add(new StudentCourse { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, StudentId = id,
            CourseOfferingId = offering.Id, TrimesterId = offering.TrimesterId, IsActive = true,
            RegistrationDate = DateTime.UtcNow, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow });

    [HttpDelete("offerings/{offeringId}/students/{studentId}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid collegeId, string offeringId, string studentId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var offering = await Offering(collegeId, offeringId, ct);
        if (offering == null || !await Students(collegeId).AnyAsync(s => s.Id == studentId, ct)) return NotFound();
        var enrolment = await db.StudentCourse.SingleOrDefaultAsync(e => e.CourseOfferingId == offeringId && e.CollegeId == collegeId
            && e.StudentId == studentId && e.TrimesterId == offering.TrimesterId, ct);
        if (enrolment == null) return NotFound();
        if (await db.StudentAssessmentScore.AnyAsync(s => s.StudentId == studentId && s.Assessment.CourseOfferingId == offeringId, ct))
            return Conflict(new { message = "Students with assessment scores cannot be removed." });
        db.StudentCourse.Remove(enrolment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("students/template")]
    public IActionResult Template(Guid collegeId) => CourseSheet.Template(false);

    [HttpPost("offerings/{offeringId}/import"), ValidateAntiForgeryToken, RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Import(Guid collegeId, string offeringId, IFormFile file, CancellationToken ct)
    {
        List<(int Row, string First, string Second, string Count)> rows;
        try { rows = CourseSheet.Read(file, false); }
        catch (InvalidDataException e) { return BadRequest(new { message = e.Message }); }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var offering = await Offering(collegeId, offeringId, ct);
        if (offering == null || offering.IsActive != true) return NotFound();
        var students = await Students(collegeId).Select(s => new { s.Id, s.StudentNo, s.Email }).ToListAsync(ct);
        var numbers = students.ToLookup(s => s.StudentNo, StringComparer.OrdinalIgnoreCase);
        var emails = students.ToLookup(s => s.Email, StringComparer.OrdinalIgnoreCase);
        var enrolled = (await db.StudentCourse.Where(e => e.CollegeId == collegeId && e.CourseOfferingId == offeringId)
            .Select(e => e.StudentId).ToListAsync(ct)).ToHashSet();
        var errors = new List<string>();
        foreach (var (row, number, email, _) in rows)
        {
            var matches = (number.Length > 0 ? numbers[number] : emails[email])
                .Where(s => email.Length == 0 || string.Equals(email, s.Email, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count != 1) errors.Add($"Row {row}: No unique matching student in this college.");
            else if (!enrolled.Add(matches[0].Id)) errors.Add($"Row {row}: Already enrolled.");
            else Enrol(collegeId, offering, matches[0].Id);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { created = rows.Count - errors.Count, errors });
    }
}

public sealed record TeachingCourseRequest([MaxLength(255)] string? Description, [Required] List<CourseOutcomeInput> Outcomes);
