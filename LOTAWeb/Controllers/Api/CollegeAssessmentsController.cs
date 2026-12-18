using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Text.Json.Serialization;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges/{collegeId:guid}")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[TypeFilter(typeof(UniqueConstraintExceptionFilter))]
[CollegeAuthorize(Roles.Role_Admin, Roles.Role_Tutor)]
public sealed class CollegeAssessmentsController(ApplicationDbContext db, CollegeAccessService access) : ControllerBase
{
    [HttpGet("assessments/management")]
    public async Task<IActionResult> Management(Guid collegeId, CancellationToken ct,
        [FromQuery] bool tutor = false, [FromQuery] string? offeringId = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var membership = await access.GetAccessAsync(userId, collegeId, ct);
        if (membership == null) return Forbid();
        var assignedOnly = tutor || !membership.Roles.Contains(Roles.Role_Admin);
        if (assignedOnly && !membership.Roles.Contains(Roles.Role_Tutor)) return Forbid();
        var offerings = db.TrimesterCourse.AsNoTracking().Where(o => o.CollegeId == collegeId
            && o.Trimester.CollegeId == collegeId && o.Course.CollegeId == collegeId);
        if (assignedOnly) offerings = offerings.Where(o => o.TutorId == userId && o.IsActive == true);
        if (offeringId != null) offerings = offerings.Where(o => o.Id == offeringId);
        var latest = await db.Trimester.AsNoTracking().Where(t => t.CollegeId == collegeId && t.IsActive)
            .OrderByDescending(t => t.AcademicYear).ThenByDescending(t => t.TrimesterNumber).Select(t => t.Id).FirstOrDefaultAsync(ct);
        var groups = await offerings.OrderBy(o => o.Course.CourseName).ThenBy(o => o.Course.CourseCode)
            .ThenByDescending(o => o.Trimester.AcademicYear).ThenByDescending(o => o.Trimester.TrimesterNumber)
            .Select(o => new
            {
                o.Id, o.ExpectedAssessmentCount, o.CourseId, o.Course.CourseCode, o.Course.CourseName, o.Trimester.AcademicYear, o.Trimester.TrimesterNumber,
                Current = o.TrimesterId == latest, Active = o.IsActive == true,
                Assessments = o.Assessments.Where(a => a.CollegeId == collegeId && a.TrimesterId == o.TrimesterId
                    && a.AssessmentType.CollegeId == collegeId)
                    .OrderBy(a => a.CreatedDate).ThenBy(a => a.Id)
                    .Select(a => new
                    {
                        a.Id, a.AssessmentName, a.AssessmentType.AssessmentTypeName, a.Weight, a.Score,
                        HasScores = db.StudentAssessmentScore.Any(s => s.CollegeId == collegeId && s.AssessmentId == a.Id)
                            || db.StudentLOScore.Any(s => s.CollegeId == collegeId && s.AssessmentLearningOutcome.CollegeId == collegeId
                                && s.AssessmentLearningOutcome.AssessmentId == a.Id)
                    }).ToList()
            }).ToListAsync(ct);
        return Ok(groups);
    }

    [HttpGet("assessment-types")]
    public async Task<IActionResult> Types(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.AssessmentType.AsNoTracking()
        .Where(t => t.CollegeId == collegeId).OrderBy(t => t.AssessmentTypeName)
        .Select(t => new { t.Id, t.AssessmentTypeName }).ToListAsync(cancellationToken));

    [HttpPost("assessment-types")]
    [ValidateAntiForgeryToken]
    [CollegeAuthorize(Roles.Role_Admin)]
    public async Task<IActionResult> CreateType(Guid collegeId, AssessmentTypeRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name)) return BadRequest(new { message = "Assessment type is required." });
        if (await db.AssessmentType.AnyAsync(t => t.CollegeId == collegeId && t.AssessmentTypeName == name, cancellationToken))
            return Conflict(new { message = "That assessment type already exists in this college." });
        var type = new AssessmentType { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, AssessmentTypeName = name };
        db.AssessmentType.Add(type);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { type.Id, type.AssessmentTypeName });
    }

    [HttpGet("offerings/{offeringId}/assessments")]
    public async Task<IActionResult> List(Guid collegeId, string offeringId, CancellationToken cancellationToken)
    {
        var offering = await db.TrimesterCourse.AsNoTracking().Where(o => o.Id == offeringId && o.CollegeId == collegeId && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId)
            .Select(o => new { o.TutorId, o.TrimesterId, o.IsActive }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, offering.IsActive == true, cancellationToken)) return NotFound();
        return Ok(await db.Assessment.AsNoTracking().Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.TrimesterId == offering.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.AssessmentName, a.Weight, a.Score, a.IsActive, a.AssessmentType.AssessmentTypeName })
            .ToListAsync(cancellationToken));
    }

    [HttpPost("offerings/{offeringId}/assessments")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid collegeId, string offeringId, CollegeAssessmentRequest request, CancellationToken cancellationToken)
    {
        if (!ValidRequest(request))
            return BadRequest(new { message = "Use a weight above 0 and up to 100%, and distinct learning outcomes with scores up to 150 that add up to the assessment score." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, offering.IsActive == true, cancellationToken)) return NotFound();
        if (!await WithinOutcomeLimit(collegeId, request, cancellationToken))
            return BadRequest(new { message = "A tutor can allocate up to 100 points per learning outcome." });
        if (!await db.AssessmentType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select an assessment type in this college." });
        var ids = request.Outcomes.Select(o => o.LearningOutcomeId).ToArray();
        if (await db.LearningOutcome.CountAsync(lo => ids.Contains(lo.Id) && lo.CollegeId == collegeId && lo.CourseId == offering.CourseId, cancellationToken) != ids.Length)
            return BadRequest(new { message = "Learning outcomes must belong to this course and college." });
        var weights = await db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId).Select(a => a.Weight).ToListAsync(cancellationToken);
        if (weights.Count >= offering.ExpectedAssessmentCount)
            return Conflict(new { message = "This offering already has all planned assessments." });
        var weight = weights.Sum();
        if (weight + request.Weight > 100m) return Conflict(new { message = "Total assessment weight cannot exceed 100%." });
        var assessment = new Assessment { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, CourseOfferingId = offeringId,
            TrimesterId = offering.TrimesterId, AssessmentTypeId = request.TypeId, AssessmentName = request.Name.Trim(),
            Weight = request.Weight, Score = request.Score, IsActive = true, CreatedDate = DateTime.UtcNow,
            CreatedBy = User.FindFirstValue(ClaimTypes.NameIdentifier) };
        db.Assessment.Add(assessment);
        foreach (var outcome in request.Outcomes)
            db.AssessmentLearningOutcome.Add(new AssessmentLearningOutcome { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
                AssessmentId = assessment.Id, LOId = outcome.LearningOutcomeId, Score = outcome.Score });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { assessment.Id });
    }

    [HttpGet("offerings/{offeringId}/assessments/{assessmentId}")]
    public async Task<IActionResult> Detail(Guid collegeId, string offeringId, string assessmentId, CancellationToken cancellationToken)
    {
        var offering = await db.TrimesterCourse.AsNoTracking().Where(o => o.Id == offeringId && o.CollegeId == collegeId && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId)
            .Select(o => new { o.TutorId, o.CourseId, o.TrimesterId, o.IsActive }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, offering.IsActive == true, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.TrimesterId == offering.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, Name = a.AssessmentName, TypeId = a.AssessmentTypeId, a.Weight, a.Score }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null) return NotFound();
        var outcomes = await db.AssessmentLearningOutcome.AsNoTracking().Where(m => m.CollegeId == collegeId && m.AssessmentId == assessmentId
            && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == offering.CourseId)
            .Select(m => new { LearningOutcomeId = m.LOId, m.Score }).ToListAsync(cancellationToken);
        if (outcomes.Count != await db.AssessmentLearningOutcome.CountAsync(m => m.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        return Ok(new { assessment.Id, assessment.Name, assessment.TypeId, assessment.Weight, assessment.Score, Outcomes = outcomes });
    }

    [HttpPut("offerings/{offeringId}/assessments/{assessmentId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid collegeId, string offeringId, string assessmentId, CollegeAssessmentRequest request, CancellationToken cancellationToken)
    {
        if (!ValidRequest(request)) return BadRequest(new { message = "Use a weight above 0 and up to 100%, and distinct learning outcomes with scores up to 150 that add up to the assessment score." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, offering.IsActive == true, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.SingleOrDefaultAsync(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.TrimesterId == offering.TrimesterId && a.AssessmentType.CollegeId == collegeId, cancellationToken);
        if (assessment is null) return NotFound();
        var hasScores = await db.StudentAssessmentScore.AnyAsync(s => s.AssessmentId == assessmentId, cancellationToken)
            || await db.StudentLOScore.AnyAsync(s => s.AssessmentLearningOutcome.AssessmentId == assessmentId, cancellationToken);
        if (!hasScores && !await WithinOutcomeLimit(collegeId, request, cancellationToken))
            return BadRequest(new { message = "A tutor can allocate up to 100 points per learning outcome." });
        if (!await db.AssessmentType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select an assessment type in this college." });
        var ids = request.Outcomes.Select(o => o.LearningOutcomeId).ToArray();
        if (await db.LearningOutcome.CountAsync(lo => ids.Contains(lo.Id) && lo.CollegeId == collegeId && lo.CourseId == offering.CourseId, cancellationToken) != ids.Length)
            return BadRequest(new { message = "Learning outcomes must belong to this course and college." });
        var weights = await db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.Id != assessmentId).Select(a => a.Weight).ToListAsync(cancellationToken);
        if (weights.Sum() + request.Weight > 100m) return Conflict(new { message = "Total assessment weight cannot exceed 100%." });
        var mappings = await db.AssessmentLearningOutcome.Where(m => m.AssessmentId == assessmentId).ToListAsync(cancellationToken);
        if (mappings.Any(m => m.CollegeId != collegeId)) return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        if (hasScores && (assessment.Score != request.Score || mappings.Count != request.Outcomes.Count
            || mappings.Any(m => !request.Outcomes.Any(o => o.LearningOutcomeId == m.LOId && o.Score == m.Score))))
            return Conflict(new { message = "The assessment score and learning outcomes cannot be changed after student scores exist." });
        foreach (var mapping in mappings.Where(m => !ids.Contains(m.LOId))) db.AssessmentLearningOutcome.Remove(mapping);
        foreach (var item in request.Outcomes)
        {
            var matches = mappings.Where(m => m.LOId == item.LearningOutcomeId).ToList();
            if (matches.Count > 1) return Conflict(new { message = "Duplicate learning outcome mappings require review." });
            if (matches.Count == 0) db.AssessmentLearningOutcome.Add(new AssessmentLearningOutcome { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, AssessmentId = assessmentId, LOId = item.LearningOutcomeId, Score = item.Score });
            else matches[0].Score = item.Score;
        }
        assessment.AssessmentName = request.Name.Trim(); assessment.AssessmentTypeId = request.TypeId;
        assessment.Weight = request.Weight; assessment.Score = request.Score; assessment.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("offerings/{offeringId}/assessments/{assessmentId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid collegeId, string offeringId, string assessmentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking().Where(o => o.Id == offeringId && o.CollegeId == collegeId && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId)
            .Select(o => new { o.TutorId, o.TrimesterId, o.IsActive }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, offering.IsActive == true, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.SingleOrDefaultAsync(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.TrimesterId == offering.TrimesterId && a.AssessmentType.CollegeId == collegeId, cancellationToken);
        if (assessment is null) return NotFound();
        if (await db.StudentAssessmentScore.AnyAsync(s => s.AssessmentId == assessmentId, cancellationToken)
            || await db.StudentLOScore.AnyAsync(s => s.AssessmentLearningOutcome.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment cannot be deleted after student scores exist." });
        var mappings = await db.AssessmentLearningOutcome.Where(m => m.AssessmentId == assessmentId).ToListAsync(cancellationToken);
        if (mappings.Any(m => m.CollegeId != collegeId)) return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        db.AssessmentLearningOutcome.RemoveRange(mappings);
        db.Assessment.Remove(assessment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private async Task<bool> WithinOutcomeLimit(Guid collegeId, CollegeAssessmentRequest request, CancellationToken ct)
    {
        if (request.Outcomes.All(o => o.Score <= 100m)) return true;
        var membership = await access.GetAccessAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, collegeId, ct);
        return membership?.Roles.Contains(Roles.Role_Admin) == true;
    }

    private static bool ValidRequest(CollegeAssessmentRequest request) => !string.IsNullOrWhiteSpace(request.Name)
        && request.Weight > 0 && request.Weight <= 100 && request.Score > 0 && request.Score <= 999.99m
        && decimal.Round(request.Weight, 2) == request.Weight && decimal.Round(request.Score, 2) == request.Score
        && request.Outcomes is { Count: > 0 }
        && request.Outcomes.All(o => o is not null && !string.IsNullOrWhiteSpace(o.LearningOutcomeId) && o.Score >= 0 && o.Score <= 150m && decimal.Round(o.Score, 2) == o.Score)
        && request.Outcomes.Select(o => o.LearningOutcomeId).Distinct(StringComparer.Ordinal).Count() == request.Outcomes.Count
        && request.Outcomes.Sum(o => o.Score) == request.Score;

    private async Task<bool> CanManage(Guid collegeId, string? tutorId, bool active, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return false;
        var membership = await access.GetAccessAsync(userId, collegeId, cancellationToken);
        return membership?.Roles.Contains(Roles.Role_Admin, StringComparer.Ordinal) == true
            || (active && membership?.Roles.Contains(Roles.Role_Tutor, StringComparer.Ordinal) == true && userId == tutorId);
    }
}

public sealed record AssessmentTypeRequest([Required, MaxLength(50)] string Name);
public sealed record AssessmentOutcomeRequest([Required] string LearningOutcomeId, [property: JsonRequired] decimal Score);
public sealed record CollegeAssessmentRequest([Required, MaxLength(50)] string Name, [Required] string TypeId,
    [Range(typeof(decimal), "0.01", "100")] [property: JsonRequired] decimal Weight, [Range(typeof(decimal), "0.01", "999.99")] [property: JsonRequired] decimal Score,
    [Required] List<AssessmentOutcomeRequest> Outcomes);
