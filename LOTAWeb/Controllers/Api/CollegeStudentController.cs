using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges/{collegeId:guid}/student")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[CollegeAuthorize(Roles.Role_Student)]
public sealed class CollegeStudentController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("results")]
    public async Task<IActionResult> Results(Guid collegeId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var offerings = await db.StudentCourse.AsNoTracking()
            .Where(s => s.StudentId == userId && s.CollegeId == collegeId && s.IsActive == true
                && s.TrimesterCourse.CollegeId == collegeId && s.TrimesterCourse.Course.CollegeId == collegeId
                && s.TrimesterCourse.Trimester.CollegeId == collegeId && s.TrimesterId == s.TrimesterCourse.TrimesterId)
            .Select(s => new { OfferingId = s.CourseOfferingId, s.TrimesterCourse.Course.CourseCode, s.TrimesterCourse.Course.CourseName,
                s.TrimesterCourse.Trimester.AcademicYear, s.TrimesterCourse.Trimester.TrimesterNumber })
            .ToListAsync(cancellationToken);
        var offeringIds = offerings.Select(o => o.OfferingId).Distinct().ToArray();
        var assessments = await db.Assessment.AsNoTracking()
            .Where(a => a.CollegeId == collegeId && a.CourseOfferingId != null && offeringIds.Contains(a.CourseOfferingId)
                && a.TrimesterCourse != null && a.TrimesterCourse.CollegeId == collegeId && a.TrimesterId == a.TrimesterCourse.TrimesterId
                && a.AssessmentType.CollegeId == collegeId)
            .Select(a => new { a.Id, a.AssessmentName, a.CourseOfferingId, a.Weight, Maximum = a.Score, a.AssessmentType.AssessmentTypeName })
            .ToListAsync(cancellationToken);
        var assessmentIds = assessments.Select(a => a.Id).ToArray();
        var results = await db.StudentLOScore.AsNoTracking()
            .Where(s => s.CollegeId == collegeId && s.IsActive && s.StudentAssessmentScore.IsActive && s.StudentAssessmentScore.CollegeId == collegeId && s.StudentAssessmentScore.StudentId == userId
                && assessmentIds.Contains(s.StudentAssessmentScore.AssessmentId)
                && s.AssessmentLearningOutcome.CollegeId == collegeId && s.AssessmentLearningOutcome.AssessmentId == s.StudentAssessmentScore.AssessmentId
                && s.AssessmentLearningOutcome.LearningOutcome != null && s.AssessmentLearningOutcome.LearningOutcome.CollegeId == collegeId
                && s.AssessmentLearningOutcome.Assessment != null && s.AssessmentLearningOutcome.Assessment.TrimesterCourse != null
                && s.AssessmentLearningOutcome.LearningOutcome.CourseId == s.AssessmentLearningOutcome.Assessment.TrimesterCourse.CourseId)
            .Select(s => new { AssessmentId = s.StudentAssessmentScore.AssessmentId, LearningOutcome = s.AssessmentLearningOutcome.LearningOutcome!.LOName,
                s.Score, Maximum = s.AssessmentLearningOutcome.Score, s.IsRetake, s.RetakeDate })
            .ToListAsync(cancellationToken);
        return Ok(new { Offerings = offerings.Select(o => new { o.OfferingId, o.CourseCode, o.CourseName, o.AcademicYear, o.TrimesterNumber,
            Assessments = assessments.Where(a => a.CourseOfferingId == o.OfferingId).Select(a => new { a.Id, a.AssessmentName, a.AssessmentTypeName,
                a.Weight, a.Maximum, Outcomes = results.Where(r => r.AssessmentId == a.Id) }) }) });
    }
}
