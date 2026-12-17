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
[Route("api/colleges/{collegeId:guid}/assessments/{assessmentId}/scores")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[TypeFilter(typeof(UniqueConstraintExceptionFilter))]
[CollegeAuthorize(Roles.Role_Admin, Roles.Role_Tutor)]
public sealed class CollegeScoresController(ApplicationDbContext db, CollegeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Sheet(Guid collegeId, string assessmentId, CancellationToken cancellationToken)
    {
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId
            && a.TrimesterCourse != null && a.TrimesterCourse.CollegeId == collegeId && a.TrimesterCourse.Course.CollegeId == collegeId
            && a.TrimesterCourse.Trimester.CollegeId == collegeId && a.TrimesterId == a.TrimesterCourse.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.AssessmentName, a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null) return NotFound();
        var permission = await GetPermission(collegeId, assessment.TutorId, cancellationToken);
        if (permission is null) return NotFound();
        var mappings = await db.AssessmentLearningOutcome.AsNoTracking().Where(m => m.AssessmentId == assessmentId && m.CollegeId == collegeId
            && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == assessment.CourseId)
            .Select(m => new { m.Id, Name = m.LearningOutcome!.LOName, Maximum = m.Score }).ToListAsync(cancellationToken);
        if (mappings.Count != await db.AssessmentLearningOutcome.CountAsync(m => m.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        var students = await db.StudentCourse.AsNoTracking().Where(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId && s.TrimesterId == assessment.TrimesterId && s.IsActive == true
            && db.CollegeMemberships.Any(m => m.CollegeId == collegeId && m.UserId == s.StudentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student)))
            .Select(s => new { s.StudentId, s.Student.FirstName, s.Student.LastName, s.Student.Email }).ToListAsync(cancellationToken);
        var studentIds = students.Select(s => s.StudentId).ToArray();
        var scores = await db.StudentAssessmentScore.AsNoTracking().Where(s => s.CollegeId == collegeId && s.AssessmentId == assessmentId && studentIds.Contains(s.StudentId))
            .Select(s => new { s.StudentId, s.TotalScore, Scores = s.StudentLOScores.Where(lo => lo.CollegeId == collegeId && lo.AssessmentLearningOutcome.CollegeId == collegeId && lo.AssessmentLearningOutcome.AssessmentId == assessmentId)
                .Select(lo => new { lo.AssessmentLearningOutcomeId, lo.Score, lo.IsRetake, lo.IsActive }).ToList() }).ToListAsync(cancellationToken);
        return Ok(new { assessment.Id, assessment.AssessmentName, Outcomes = mappings, Students = students, Scores = scores });
    }

    [HttpPut("students/{studentId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid collegeId, string assessmentId, string studentId, SaveCollegeScoresRequest request, CancellationToken cancellationToken)
    {
        if (request.Scores is null || request.Scores.Count == 0 || request.Scores.Any(s => s is null || string.IsNullOrWhiteSpace(s.MappingId)
                || s.Score < 0 || s.Score > 999.99m || decimal.Round(s.Score, 2) != s.Score)
            || request.Scores.Select(s => s.MappingId).Distinct(StringComparer.Ordinal).Count() != request.Scores.Count)
            return BadRequest(new { message = "Provide one valid score for each learning outcome." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId
            && a.TrimesterCourse != null && a.TrimesterCourse.CollegeId == collegeId && a.TrimesterCourse.Course.CollegeId == collegeId
            && a.TrimesterCourse.Trimester.CollegeId == collegeId && a.TrimesterId == a.TrimesterCourse.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null) return NotFound();
        var permission = await GetPermission(collegeId, assessment.TutorId, cancellationToken);
        if (permission is null) return NotFound();
        if (permission != Roles.Role_Admin && await db.StudentLOScore.AnyAsync(s => s.CollegeId == collegeId && s.IsRetake
            && s.StudentAssessmentScore.CollegeId == collegeId && s.StudentAssessmentScore.Assessment.CollegeId == collegeId
            && s.StudentAssessmentScore.Assessment.CourseOfferingId == assessment.CourseOfferingId, cancellationToken))
            return Conflict(new { message = "This course offering has retake records and tutor editing is unavailable." });
        if (!await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId && s.TrimesterId == assessment.TrimesterId && s.StudentId == studentId && s.IsActive == true, cancellationToken)
            || !await db.CollegeMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == studentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student), cancellationToken))
            return BadRequest(new { message = "Student must be an active member enrolled in this offering." });
        var mappings = await db.AssessmentLearningOutcome.AsNoTracking().Where(m => m.AssessmentId == assessmentId && m.CollegeId == collegeId
            && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == assessment.CourseId)
            .Select(m => new { m.Id, m.Score }).ToListAsync(cancellationToken);
        if (mappings.Count != await db.AssessmentLearningOutcome.CountAsync(m => m.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        if (mappings.Count != request.Scores.Count || request.Scores.Any(s => !mappings.Any(m => m.Id == s.MappingId && s.Score <= m.Score)))
            return BadRequest(new { message = "Provide one score within the maximum for each assessment learning outcome." });
        var records = await db.StudentAssessmentScore.Where(s => s.CollegeId == collegeId && s.AssessmentId == assessmentId && s.StudentId == studentId)
            .Include(s => s.StudentLOScores).ToListAsync(cancellationToken);
        if (records.Count > 1) return Conflict(new { message = "Multiple score records exist; resolve them before editing." });
        var record = records.SingleOrDefault();
        if (record is not null && record.StudentLOScores.Any(s => s.IsRetake || s.CollegeId != collegeId))
            return Conflict(new { message = "Retake or inconsistent score records require the existing review process." });
        if (record is not null && record.StudentLOScores.Any(s => !mappings.Any(m => m.Id == s.AssessmentLearningOutcomeId)))
            return Conflict(new { message = "Existing scores do not match this assessment." });
        if (record is null)
        {
            record = new StudentAssessmentScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, AssessmentId = assessmentId,
                StudentId = studentId, IsActive = true, CreatedDate = DateTime.UtcNow };
            db.StudentAssessmentScore.Add(record);
        }
        record.TotalScore = request.Scores.Sum(s => s.Score); record.UpdatedDate = DateTime.UtcNow;
        foreach (var item in request.Scores)
        {
            var existing = record.StudentLOScores.Where(s => s.AssessmentLearningOutcomeId == item.MappingId).ToList();
            if (existing.Count > 1) return Conflict(new { message = "Duplicate score records require review." });
            if (existing.Count == 0)
                record.StudentLOScores.Add(new StudentLOScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
                    AssessmentLearningOutcomeId = item.MappingId, Score = item.Score, IsActive = true, CreatedDate = DateTime.UtcNow });
            else { existing[0].Score = item.Score; existing[0].UpdatedDate = DateTime.UtcNow; }
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("students/{studentId}/retakes")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Retake(Guid collegeId, string assessmentId, string studentId, CollegeRetakeRequest request, CancellationToken cancellationToken)
    {
        if (request.Score < 0 || request.Score > 999.99m || decimal.Round(request.Score, 2) != request.Score)
            return BadRequest(new { message = "Enter a valid retake score." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId
            && a.TrimesterCourse != null && a.TrimesterCourse.CollegeId == collegeId && a.TrimesterCourse.Course.CollegeId == collegeId
            && a.TrimesterCourse.Trimester.CollegeId == collegeId && a.TrimesterId == a.TrimesterCourse.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null || await GetPermission(collegeId, assessment.TutorId, cancellationToken) is null) return NotFound();
        if (!await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId && s.TrimesterId == assessment.TrimesterId && s.StudentId == studentId && s.IsActive == true, cancellationToken)
            || !await db.CollegeMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == studentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student), cancellationToken))
            return BadRequest(new { message = "Student must be an active member enrolled in this offering." });
        var mapping = await db.AssessmentLearningOutcome.AsNoTracking().SingleOrDefaultAsync(m => m.Id == request.MappingId && m.AssessmentId == assessmentId
            && m.CollegeId == collegeId && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == assessment.CourseId, cancellationToken);
        if (mapping is null) return NotFound();
        if (mapping.Score <= 0 || request.Score > mapping.Score)
            return BadRequest(new { message = "Retake score cannot exceed the learning outcome maximum." });
        var records = await db.StudentAssessmentScore.Where(s => s.CollegeId == collegeId && s.AssessmentId == assessmentId && s.StudentId == studentId)
            .Select(s => s.Id).ToListAsync(cancellationToken);
        if (records.Count != 1) return Conflict(new { message = "A single existing assessment score is required for a retake." });
        var current = await db.StudentLOScore.Where(s => s.CollegeId == collegeId && s.StudentAssessmentScoreId == records[0]
            && s.AssessmentLearningOutcomeId == request.MappingId && s.IsActive).ToListAsync(cancellationToken);
        if (current.Count != 1) return Conflict(new { message = "A single active learning outcome score is required for a retake." });
        if (current[0].Score * 2 >= mapping.Score) return Conflict(new { message = "A retake is available only for a score below 50%." });
        current[0].IsActive = false;
        current[0].UpdatedDate = DateTime.UtcNow;
        db.StudentLOScore.Add(new StudentLOScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, StudentAssessmentScoreId = records[0],
            AssessmentLearningOutcomeId = request.MappingId, Score = request.Score, IsActive = true, IsRetake = true, CreatedDate = DateTime.UtcNow, RetakeDate = DateTime.UtcNow });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private async Task<string?> GetPermission(Guid collegeId, string? tutorId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return null;
        var membership = await access.GetAccessAsync(userId, collegeId, cancellationToken);
        if (membership?.Roles.Contains(Roles.Role_Admin, StringComparer.Ordinal) == true) return Roles.Role_Admin;
        if (membership?.Roles.Contains(Roles.Role_Tutor, StringComparer.Ordinal) == true && userId == tutorId) return Roles.Role_Tutor;
        return null;
    }
}

public sealed record CollegeScoreEntry([Required] string MappingId, [property: JsonRequired] decimal Score);
public sealed record SaveCollegeScoresRequest([Required] List<CollegeScoreEntry> Scores);
public sealed record CollegeRetakeRequest([Required] string MappingId, [property: JsonRequired] decimal Score);
