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
            .Select(a => new { a.Id, a.AssessmentName, a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId, Active = a.TrimesterCourse.IsActive == true }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null) return NotFound();
        var permission = await GetPermission(collegeId, assessment.TutorId, assessment.Active, cancellationToken);
        if (permission is null) return NotFound();
        var mappings = await db.AssessmentLearningOutcome.AsNoTracking().Where(m => m.AssessmentId == assessmentId && m.CollegeId == collegeId
            && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == assessment.CourseId)
            .OrderBy(m => m.LearningOutcome!.LOName).Select(m => new { m.Id, m.LOId, Name = m.LearningOutcome!.LOName, Maximum = m.Score }).ToListAsync(cancellationToken);
        if (mappings.Count != await db.AssessmentLearningOutcome.CountAsync(m => m.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        var students = await db.StudentCourse.AsNoTracking().Where(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId && s.TrimesterId == assessment.TrimesterId && s.IsActive == true
            && db.BusinessMemberships.Any(m => m.CollegeId == collegeId && m.UserId == s.StudentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student)))
            .Select(s => new { s.StudentId, s.Student.FirstName, s.Student.LastName, s.Student.Email, s.Student.StudentNo }).ToListAsync(cancellationToken);
        var studentIds = students.Select(s => s.StudentId).ToArray();
        var scores = await db.StudentAssessmentScore.AsNoTracking().Where(s => s.CollegeId == collegeId && s.AssessmentId == assessmentId && studentIds.Contains(s.StudentId))
            .Select(s => new { s.StudentId, s.TotalScore, s.Status, Scores = s.StudentLOScores.Where(lo => lo.CollegeId == collegeId && lo.AssessmentLearningOutcome.CollegeId == collegeId && lo.AssessmentLearningOutcome.AssessmentId == assessmentId)
                .OrderBy(lo => lo.CreatedDate).Select(lo => new { lo.AssessmentLearningOutcomeId, lo.Score, lo.IsRetake, lo.IsActive }).ToList() }).ToListAsync(cancellationToken);
        var locked = permission != Roles.Role_Admin && await HasRetakes(collegeId, assessment.CourseOfferingId!, cancellationToken);
        return Ok(new { assessment.Id, assessment.AssessmentName, Locked = locked, Outcomes = mappings, Students = students, Scores = scores });
    }

    [HttpPut("students/{studentId}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Save(Guid collegeId, string assessmentId, string studentId, SaveCollegeScoresRequest request, CancellationToken cancellationToken) =>
        SaveRows(collegeId, assessmentId, [new(studentId, request.Scores)], null, cancellationToken);

    [HttpPut("batch")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Batch(Guid collegeId, string assessmentId, SaveScoreBatch request, CancellationToken cancellationToken) =>
        SaveRows(collegeId, assessmentId, request.Rows, null, cancellationToken);

    [HttpPut("students/{studentId}/attendance")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Attendance(Guid collegeId, string assessmentId, string studentId, AttendanceRequest request, CancellationToken cancellationToken) =>
        SaveRows(collegeId, assessmentId, [new(studentId, [])], request.NotAttended, cancellationToken);

    private async Task<IActionResult> SaveRows(Guid collegeId, string assessmentId, List<StudentScoreRow> rows, bool? absent, CancellationToken cancellationToken)
    {
        if (rows is null || rows.Count == 0 || rows.Any(r => r is null || string.IsNullOrWhiteSpace(r.StudentId))
            || rows.Select(r => r.StudentId).Distinct().Count() != rows.Count)
            return BadRequest(new { message = "Provide one row per student." });
        if (absent == null && rows.Any(request => request.Scores is null || request.Scores.Count == 0
            || request.Scores.Any(s => s is null || string.IsNullOrWhiteSpace(s.MappingId)
                || s.Score < 0 || s.Score > 999.99m || decimal.Round(s.Score, 2) != s.Score)
            || request.Scores.Select(s => s.MappingId).Distinct().Count() != request.Scores.Count))
            return BadRequest(new { message = "Provide one valid score for each learning outcome." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var assessment = await db.Assessment.AsNoTracking().Where(a => a.Id == assessmentId && a.CollegeId == collegeId
            && a.TrimesterCourse != null && a.TrimesterCourse.CollegeId == collegeId && a.TrimesterCourse.Course.CollegeId == collegeId
            && a.TrimesterCourse.Trimester.CollegeId == collegeId && a.TrimesterId == a.TrimesterCourse.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId, Active = a.TrimesterCourse.IsActive == true }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null) return NotFound();
        var permission = await GetPermission(collegeId, assessment.TutorId, assessment.Active, cancellationToken);
        if (permission is null) return NotFound();
        if (permission != Roles.Role_Admin && await HasRetakes(collegeId, assessment.CourseOfferingId!, cancellationToken))
            return Conflict(new { message = "This course offering has retake records and tutor editing is unavailable." });
        var ids = rows.Select(r => r.StudentId).ToArray();
        var enrolled = await db.StudentCourse.Where(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId
            && s.TrimesterId == assessment.TrimesterId && ids.Contains(s.StudentId) && s.IsActive == true
            && db.BusinessMemberships.Any(m => m.CollegeId == collegeId && m.UserId == s.StudentId && m.IsActive && m.User.IsActive
                && m.Roles.Any(r => r.Role == Roles.Role_Student))).Select(s => s.StudentId).Distinct().ToListAsync(cancellationToken);
        if (ids.Except(enrolled).Any())
            return BadRequest(new { message = "Students must be active members enrolled in this offering." });
        var mappings = await db.AssessmentLearningOutcome.AsNoTracking().Where(m => m.AssessmentId == assessmentId && m.CollegeId == collegeId
            && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId && m.LearningOutcome.CourseId == assessment.CourseId)
            .Select(m => new { m.Id, m.Score }).ToListAsync(cancellationToken);
        if (mappings.Count != await db.AssessmentLearningOutcome.CountAsync(m => m.AssessmentId == assessmentId, cancellationToken))
            return Conflict(new { message = "Assessment learning outcome ownership is inconsistent." });
        if (absent == null && rows.Any(row => mappings.Count != row.Scores.Count
            || row.Scores.Any(s => !mappings.Any(m => m.Id == s.MappingId && s.Score <= m.Score))))
            return BadRequest(new { message = "Provide one score within the maximum for each assessment learning outcome." });
        var records = await db.StudentAssessmentScore.Where(s => s.CollegeId == collegeId && s.AssessmentId == assessmentId && ids.Contains(s.StudentId))
            .Include(s => s.StudentLOScores).ToListAsync(cancellationToken);
        if (records.GroupBy(r => r.StudentId).Any(g => g.Count() > 1) || records.Any(r =>
            r.StudentLOScores.GroupBy(s => s.AssessmentLearningOutcomeId).Any(g => g.Count() > 1)
            || r.StudentLOScores.Any(s => s.IsRetake || s.CollegeId != collegeId || !mappings.Any(m => m.Id == s.AssessmentLearningOutcomeId))))
            return Conflict(new { message = "Retakes or inconsistent score records require review." });
        var existingRows = records.ToDictionary(r => r.StudentId);
        foreach (var row in rows)
        {
            if (!existingRows.TryGetValue(row.StudentId, out var record))
            {
                if (absent == false) continue;
                record = new StudentAssessmentScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, AssessmentId = assessmentId,
                    StudentId = row.StudentId, IsActive = true, CreatedDate = DateTime.UtcNow };
                db.StudentAssessmentScore.Add(record);
            }
            record.Status = absent == true ? "NotAttended" : null;
            record.UpdatedDate = DateTime.UtcNow;
            if (absent != null) continue;
            record.TotalScore = row.Scores.Sum(s => s.Score);
            foreach (var item in row.Scores)
            {
                var existing = record.StudentLOScores.SingleOrDefault(s => s.AssessmentLearningOutcomeId == item.MappingId);
                if (existing == null)
                    record.StudentLOScores.Add(new StudentLOScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
                        AssessmentLearningOutcomeId = item.MappingId, Score = item.Score, IsActive = true, CreatedDate = DateTime.UtcNow });
                else { existing.Score = item.Score; existing.UpdatedDate = DateTime.UtcNow; }
            }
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
            .Select(a => new { a.CourseOfferingId, a.TrimesterId, a.TrimesterCourse!.CourseId, a.TrimesterCourse.TutorId, Active = a.TrimesterCourse.IsActive == true }).SingleOrDefaultAsync(cancellationToken);
        if (assessment is null || await GetPermission(collegeId, assessment.TutorId, assessment.Active, cancellationToken) is null) return NotFound();
        if (!await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.CourseOfferingId == assessment.CourseOfferingId && s.TrimesterId == assessment.TrimesterId && s.StudentId == studentId && s.IsActive == true, cancellationToken)
            || !await db.BusinessMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == studentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student), cancellationToken))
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
        AddRetake(collegeId, current[0], request.Score);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("~/api/colleges/{collegeId:guid}/offerings/{offeringId}/results/students/{studentId}/retakes")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResultRetakes(Guid collegeId, string offeringId, string studentId, ResultRetakeRequest request, CancellationToken ct)
    {
        if (request.Scores is not { Count: > 0 } || request.Scores.Any(s => s == null || string.IsNullOrWhiteSpace(s.MappingId)
            || s.Score < 0 || decimal.Round(s.Score, 2) != s.Score)
            || request.Scores.Select(s => s.MappingId).Distinct().Count() != request.Scores.Count)
            return BadRequest(new { message = "Enter one valid score for each failed assessment." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var offering = await db.TrimesterCourse.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId
            && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, ct);
        if (offering == null || await GetPermission(collegeId, offering.TutorId, offering.IsActive == true, ct) == null) return NotFound();
        if (!await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.CourseOfferingId == offeringId && s.IsActive == true
            && s.TrimesterId == offering.TrimesterId && s.StudentId == studentId, ct)
            || !await db.BusinessMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == studentId && m.IsActive
                && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student), ct)) return NotFound();

        var assessments = await db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId
            && a.TrimesterId == offering.TrimesterId && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.Score }).ToListAsync(ct);
        var ids = assessments.Select(a => a.Id).ToArray();
        var totals = await db.StudentAssessmentScore.Where(s => s.CollegeId == collegeId && s.StudentId == studentId && s.IsActive
            && ids.Contains(s.AssessmentId)).Select(s => new { s.Id, s.AssessmentId, s.TotalScore, s.Status }).ToListAsync(ct);
        if (ids.Length == 0 || totals.Count != ids.Length || totals.Select(t => t.AssessmentId).Distinct().Count() != ids.Length
            || totals.Sum(t => t.Status == "NotAttended" ? 0 : t.TotalScore) * 2 < assessments.Sum(a => a.Score))
            return Conflict(new { message = "Results must be complete with at least 50% overall." });

        var mappings = await db.AssessmentLearningOutcome.Where(m => m.CollegeId == collegeId && ids.Contains(m.AssessmentId)
            && m.LOId == request.OutcomeId && m.LearningOutcome != null && m.LearningOutcome.CollegeId == collegeId
            && m.LearningOutcome.CourseId == offering.CourseId && m.Score > 0)
            .Select(m => new { m.Id, m.AssessmentId, m.Score }).ToListAsync(ct);
        var mappingIds = mappings.Select(m => m.Id).ToArray();
        var recordIds = totals.Select(t => t.Id).ToArray();
        var marks = await db.StudentLOScore.Where(s => s.CollegeId == collegeId && s.IsActive
            && recordIds.Contains(s.StudentAssessmentScoreId) && mappingIds.Contains(s.AssessmentLearningOutcomeId)).ToListAsync(ct);
        var failures = new Dictionary<string, StudentLOScore>();
        foreach (var mapping in mappings)
        {
            var total = totals.Single(t => t.AssessmentId == mapping.AssessmentId);
            var matches = marks.Where(s => s.StudentAssessmentScoreId == total.Id && s.AssessmentLearningOutcomeId == mapping.Id).ToList();
            if (total.Status == "NotAttended" || matches.Count != 1 || matches[0].IsRetake)
                return Conflict(new { message = "This outcome has missing marks, an absence or an existing retake." });
            if (matches[0].Score * 2 < mapping.Score) failures.Add(mapping.Id, matches[0]);
        }
        if (request.Scores.Count != failures.Count || request.Scores.Any(s => !failures.ContainsKey(s.MappingId)
            || !mappings.Any(m => m.Id == s.MappingId && s.Score <= m.Score)))
            return BadRequest(new { message = "Provide a score within the maximum for every failed assessment of this outcome." });
        foreach (var entry in request.Scores) AddRetake(collegeId, failures[entry.MappingId], entry.Score);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private void AddRetake(Guid collegeId, StudentLOScore previous, decimal score)
    {
        previous.IsActive = false;
        previous.UpdatedDate = DateTime.UtcNow;
        db.StudentLOScore.Add(new StudentLOScore { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, StudentAssessmentScoreId = previous.StudentAssessmentScoreId,
            AssessmentLearningOutcomeId = previous.AssessmentLearningOutcomeId, Score = score, IsActive = true, IsRetake = true, CreatedDate = DateTime.UtcNow, RetakeDate = DateTime.UtcNow });
    }

    private Task<bool> HasRetakes(Guid collegeId, string offeringId, CancellationToken cancellationToken) =>
        db.StudentLOScore.AnyAsync(s => s.CollegeId == collegeId && s.IsRetake
            && s.StudentAssessmentScore.CollegeId == collegeId && s.StudentAssessmentScore.Assessment.CollegeId == collegeId
            && s.StudentAssessmentScore.Assessment.CourseOfferingId == offeringId, cancellationToken);

    private async Task<string?> GetPermission(Guid collegeId, string? tutorId, bool active, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return null;
        var membership = await access.GetAccessAsync(userId, collegeId, cancellationToken);
        if (membership?.Roles.Contains(Roles.Role_Admin, StringComparer.Ordinal) == true) return Roles.Role_Admin;
        if (active && membership?.Roles.Contains(Roles.Role_Tutor, StringComparer.Ordinal) == true && userId == tutorId) return Roles.Role_Tutor;
        return null;
    }
}

public sealed record CollegeScoreEntry([Required] string MappingId, [property: JsonRequired] decimal Score);
public sealed record SaveCollegeScoresRequest([Required] List<CollegeScoreEntry> Scores);
public sealed record CollegeRetakeRequest([Required] string MappingId, [property: JsonRequired] decimal Score);

public sealed record StudentScoreRow([Required] string StudentId, [Required] List<CollegeScoreEntry> Scores);
public sealed record SaveScoreBatch([Required] List<StudentScoreRow> Rows);
public sealed record ResultRetakeRequest([Required] string OutcomeId, [Required] List<CollegeScoreEntry> Scores);
public sealed record AttendanceRequest([property: JsonRequired] bool NotAttended);
