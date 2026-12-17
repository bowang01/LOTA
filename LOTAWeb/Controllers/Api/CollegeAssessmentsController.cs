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
    [HttpGet("assessment-types")]
    public async Task<IActionResult> Types(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.AssessmentType.AsNoTracking()
        .Where(t => t.CollegeId == collegeId).Select(t => new { t.Id, t.AssessmentTypeName }).ToListAsync(cancellationToken));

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
            .Select(o => new { o.TutorId }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, cancellationToken)) return NotFound();
        return Ok(await db.Assessment.AsNoTracking().Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.AssessmentName, a.Weight, a.Score, a.IsActive, a.AssessmentType.AssessmentTypeName })
            .ToListAsync(cancellationToken));
    }

    [HttpPost("offerings/{offeringId}/assessments")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid collegeId, string offeringId, CollegeAssessmentRequest request, CancellationToken cancellationToken)
    {
        if (!ValidRequest(request))
            return BadRequest(new { message = "Select distinct learning outcomes whose scores add up to the assessment score." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, cancellationToken)) return NotFound();
        if (!await db.AssessmentType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select an assessment type in this college." });
        var ids = request.Outcomes.Select(o => o.LearningOutcomeId).ToArray();
        if (await db.LearningOutcome.CountAsync(lo => ids.Contains(lo.Id) && lo.CollegeId == collegeId && lo.CourseId == offering.CourseId, cancellationToken) != ids.Length)
            return BadRequest(new { message = "Learning outcomes must belong to this course and college." });
        var weights = await db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId).Select(a => a.Weight).ToListAsync(cancellationToken);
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
            .Select(o => new { o.TutorId, o.CourseId }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.AssessmentType.CollegeId == collegeId)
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
        if (!ValidRequest(request)) return BadRequest(new { message = "Select distinct learning outcomes whose scores add up to the assessment score." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.IsActive == true
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.SingleOrDefaultAsync(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId, cancellationToken);
        if (assessment is null) return NotFound();
        if (await db.StudentAssessmentScore.AnyAsync(s => s.AssessmentId == assessmentId, cancellationToken)
            || await db.StudentLOScore.AnyAsync(s => s.AssessmentLearningOutcome.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment cannot be edited after student scores exist." });
        if (!await db.AssessmentType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select an assessment type in this college." });
        var ids = request.Outcomes.Select(o => o.LearningOutcomeId).ToArray();
        if (await db.LearningOutcome.CountAsync(lo => ids.Contains(lo.Id) && lo.CollegeId == collegeId && lo.CourseId == offering.CourseId, cancellationToken) != ids.Length)
            return BadRequest(new { message = "Learning outcomes must belong to this course and college." });
        var weights = await db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId && a.Id != assessmentId).Select(a => a.Weight).ToListAsync(cancellationToken);
        if (weights.Sum() + request.Weight > 100m) return Conflict(new { message = "Total assessment weight cannot exceed 100%." });
        var mappings = await db.AssessmentLearningOutcome.Where(m => m.AssessmentId == assessmentId).ToListAsync(cancellationToken);
        if (mappings.Any(m => m.CollegeId != collegeId)) return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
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
            .Select(o => new { o.TutorId }).SingleOrDefaultAsync(cancellationToken);
        if (offering is null || !await CanManage(collegeId, offering.TutorId, cancellationToken)) return NotFound();
        var assessment = await db.Assessment.SingleOrDefaultAsync(a => a.Id == assessmentId && a.CollegeId == collegeId && a.CourseOfferingId == offeringId, cancellationToken);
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

    private static bool ValidRequest(CollegeAssessmentRequest request) => !string.IsNullOrWhiteSpace(request.Name)
        && request.Weight >= 0 && request.Weight <= 100 && request.Score > 0 && request.Score <= 999.99m
        && decimal.Round(request.Weight, 2) == request.Weight && decimal.Round(request.Score, 2) == request.Score
        && request.Outcomes is { Count: > 0 }
        && request.Outcomes.All(o => o is not null && !string.IsNullOrWhiteSpace(o.LearningOutcomeId) && o.Score >= 0 && o.Score <= 999.99m && decimal.Round(o.Score, 2) == o.Score)
        && request.Outcomes.Select(o => o.LearningOutcomeId).Distinct(StringComparer.Ordinal).Count() == request.Outcomes.Count
        && request.Outcomes.Sum(o => o.Score) == request.Score;

    private async Task<bool> CanManage(Guid collegeId, string? tutorId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return false;
        var membership = await access.GetAccessAsync(userId, collegeId, cancellationToken);
        return membership?.Roles.Contains(Roles.Role_Admin, StringComparer.Ordinal) == true
            || (membership?.Roles.Contains(Roles.Role_Tutor, StringComparer.Ordinal) == true && userId == tutorId);
    }
}

public sealed record AssessmentTypeRequest([Required, MaxLength(50)] string Name);
public sealed record AssessmentOutcomeRequest([Required] string LearningOutcomeId, [property: JsonRequired] decimal Score);
public sealed record CollegeAssessmentRequest([Required, MaxLength(50)] string Name, [Required] string TypeId,
    [Range(typeof(decimal), "0", "100")] [property: JsonRequired] decimal Weight, [Range(typeof(decimal), "0.01", "999.99")] [property: JsonRequired] decimal Score,
    [Required] List<AssessmentOutcomeRequest> Outcomes);
