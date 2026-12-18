using LOTA.DataAccess.Data;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using System.Data;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges/{collegeId:guid}/workspace")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[TypeFilter(typeof(UniqueConstraintExceptionFilter))]
[CollegeAuthorize(Roles.Role_Admin)]
public sealed partial class CollegeWorkspaceController(ApplicationDbContext db, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("courses")]
    public async Task<IActionResult> Courses(Guid collegeId, CancellationToken cancellationToken)
        => Ok(await CourseCatalog.List(db.Course, collegeId, cancellationToken));

    [HttpPost("courses")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(Guid collegeId, CollegeCourseRequest request, CancellationToken cancellationToken)
    {
        var validation = await ValidateCourse(collegeId, request, null, cancellationToken);
        if (validation is not null) return validation;
        var course = new Course
        {
            Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
            ExpectedAssessmentCount = request.ExpectedAssessmentCount, CourseName = request.Name.Trim(), CourseCode = request.Code.Trim(),
            Description = request.Description?.Trim() ?? string.Empty, QualificationId = request.QualificationId,
            IsActive = true, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow
        };
        if (request.Outcomes != null)
        {
            var error = await CourseCatalog.SetOutcomes(db, collegeId, course.Id, request.Outcomes, cancellationToken);
            if (error != null) return BadRequest(new { message = error });
        }
        db.Course.Add(course);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { course.Id });
    }

    [HttpPut("courses/{courseId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCourse(Guid collegeId, string courseId, CollegeCourseRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var course = await db.Course.SingleOrDefaultAsync(c => c.Id == courseId && c.CollegeId == collegeId, cancellationToken);
        if (course is null) return NotFound();
        var validation = await ValidateCourse(collegeId, request, courseId, cancellationToken);
        if (validation is not null) return validation;
        if (request.Outcomes != null)
        {
            var error = await CourseCatalog.SetOutcomes(db, collegeId, course.Id, request.Outcomes, cancellationToken);
            if (error != null) return Conflict(new { message = error });
        }
        course.ExpectedAssessmentCount = request.ExpectedAssessmentCount;
        course.CourseName = request.Name.Trim();
        course.CourseCode = request.Code.Trim();
        course.Description = request.Description?.Trim() ?? string.Empty;
        course.QualificationId = request.QualificationId;
        course.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private async Task<IActionResult?> ValidateCourse(Guid collegeId, CollegeCourseRequest request, string? exceptId, CancellationToken cancellationToken)
    {
        if (request.ExpectedAssessmentCount < 1) return BadRequest(new { message = "Enter a positive number of assessments." });
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code))
            return BadRequest(new { message = "Course name and code are required." });
        if (!await db.Qualification.AnyAsync(q => q.Id == request.QualificationId && q.CollegeId == collegeId && q.IsActive, cancellationToken))
            return BadRequest(new { message = "Select an active qualification in this college." });
        var code = request.Code.Trim();
        if (await db.Course.AnyAsync(c => c.CollegeId == collegeId && c.CourseCode == code && c.Id != exceptId, cancellationToken))
            return Conflict(new { message = "That course code is already in use in this college." });
        return null;
    }

    [HttpGet("qualifications")]
    public async Task<IActionResult> Qualifications(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.Qualification.AsNoTracking()
        .Where(q => q.CollegeId == collegeId).OrderBy(q => q.QualificationName)
        .Select(q => new { q.Id, q.QualificationName, q.Level, q.IsActive,
            QualificationTypeId = q.QualificationType != null && q.QualificationType.CollegeId == collegeId ? q.QualificationTypeId : null,
            QualificationType = q.QualificationType != null && q.QualificationType.CollegeId == collegeId ? q.QualificationType.QualificationTypeName : null })
        .ToListAsync(cancellationToken));

    [HttpGet("qualification-types")]
    public async Task<IActionResult> QualificationTypes(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.QualificationType.AsNoTracking()
        .Where(t => t.CollegeId == collegeId).OrderBy(t => t.QualificationTypeName)
        .Select(t => new { t.Id, t.QualificationTypeName }).ToListAsync(cancellationToken));

    [HttpPost("qualification-types")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateQualificationType(Guid collegeId, CreateQualificationTypeRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name)) return BadRequest(new { message = "Qualification type is required." });
        if (await db.QualificationType.AnyAsync(t => t.CollegeId == collegeId && t.QualificationTypeName == name, cancellationToken))
            return Conflict(new { message = "That qualification type already exists in this college." });
        var type = new QualificationType { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, QualificationTypeName = name };
        db.QualificationType.Add(type);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { type.Id, type.QualificationTypeName });
    }

    [HttpPost("qualifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateQualification(Guid collegeId, CollegeQualificationRequest request, CancellationToken cancellationToken)
    {
        var validation = await ValidateQualification(collegeId, request, null, cancellationToken);
        if (validation is not null) return validation;
        var qualification = new Qualification { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
            QualificationName = request.Name.Trim(), QualificationTypeId = request.TypeId, Level = request.Level,
            IsActive = true, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow };
        db.Qualification.Add(qualification);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { qualification.Id });
    }

    [HttpPut("qualifications/{qualificationId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQualification(Guid collegeId, string qualificationId, CollegeQualificationRequest request, CancellationToken cancellationToken)
    {
        var qualification = await db.Qualification.SingleOrDefaultAsync(q => q.Id == qualificationId && q.CollegeId == collegeId, cancellationToken);
        if (qualification is null) return NotFound();
        var validation = await ValidateQualification(collegeId, request, qualificationId, cancellationToken);
        if (validation is not null) return validation;
        qualification.QualificationName = request.Name.Trim();
        qualification.QualificationTypeId = request.TypeId;
        qualification.Level = request.Level;
        qualification.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("qualifications/{qualificationId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQualification(Guid collegeId, string qualificationId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var qualification = await db.Qualification.SingleOrDefaultAsync(q => q.CollegeId == collegeId && q.Id == qualificationId, ct);
        if (qualification is null) return NotFound();
        if (await db.Course.AnyAsync(c => c.CollegeId == collegeId && c.QualificationId == qualificationId, ct))
            return Conflict(new { message = "This qualification has associated courses. Reassign them before deleting it." });
        db.Qualification.Remove(qualification);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private async Task<IActionResult?> ValidateQualification(Guid collegeId, CollegeQualificationRequest request, string? exceptId, CancellationToken cancellationToken)
    {
        if (request.Level is < 1 or > 10) return BadRequest(new { message = "Select a level from 1 to 10." });
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest(new { message = "Qualification name is required." });
        if (!await db.QualificationType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select a qualification type in this college." });
        var name = request.Name.Trim();
        if (await db.Qualification.AnyAsync(q => q.CollegeId == collegeId && q.QualificationName == name && q.Id != exceptId, cancellationToken))
            return Conflict(new { message = "That qualification name already exists in this college." });
        return null;
    }

    [HttpGet("trimesters")]
    public async Task<IActionResult> Trimesters(Guid collegeId, CancellationToken cancellationToken, [FromQuery] int? academicYear = null)
    {
        var query = db.Trimester.AsNoTracking().Where(t => t.CollegeId == collegeId);
        query = academicYear.HasValue ? query.Where(t => t.AcademicYear == academicYear) : query.Where(t => t.IsActive);
        return Ok(await query.OrderByDescending(t => t.AcademicYear).ThenByDescending(t => t.TrimesterNumber)
            .Select(t => new { t.Id, t.AcademicYear, t.TrimesterNumber, t.IsActive, t.CreatedDate }).ToListAsync(cancellationToken));
    }

    [HttpPost("trimesters/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTrimesters(Guid collegeId, DeleteTrimestersRequest request, CancellationToken ct)
    {
        var ids = request.Ids.Distinct().ToArray();
        if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace)) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var terms = db.Trimester.Where(t => t.CollegeId == collegeId && ids.Contains(t.Id));
        if (await terms.CountAsync(ct) != ids.Length) return NotFound();

        var offerings = db.TrimesterCourse.Where(o => ids.Contains(o.TrimesterId));
        var error = await DeleteOfferingData(collegeId, offerings, ids, ct);
        if (error != null) return error;
        await terms.ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    // Called inside a serializable transaction. Check implicit FK cascades before deleting.
    private async Task<IActionResult?> DeleteOfferingData(Guid collegeId, IQueryable<TrimesterCourse> offerings, string[] ids, CancellationToken ct)
    {
        var offeringIds = offerings.Select(o => o.Id);
        var assessments = db.Assessment.Where(a => ids.Contains(a.TrimesterId) || offeringIds.Contains(a.CourseOfferingId));
        var enrolments = db.StudentCourse.Where(e => ids.Contains(e.TrimesterId) || offeringIds.Contains(e.CourseOfferingId));
        var assessmentIds = assessments.Select(a => a.Id);
        var mappings = db.AssessmentLearningOutcome.Where(m => assessmentIds.Contains(m.AssessmentId));
        var scores = db.StudentAssessmentScore.Where(s => assessmentIds.Contains(s.AssessmentId));
        var scoreIds = scores.Select(s => s.Id);
        var mappingIds = mappings.Select(m => m.Id);
        var results = db.StudentLOScore.Where(r => scoreIds.Contains(r.StudentAssessmentScoreId) || mappingIds.Contains(r.AssessmentLearningOutcomeId));
        if (await offerings.AnyAsync(o => o.CollegeId != collegeId || o.Course.CollegeId != collegeId, ct)
            || await assessments.AnyAsync(a => a.CollegeId != collegeId || a.TrimesterCourse == null || a.TrimesterCourse.TrimesterId != a.TrimesterId, ct)
            || await enrolments.AnyAsync(e => e.CollegeId != collegeId || e.TrimesterCourse.TrimesterId != e.TrimesterId, ct)
            || await mappings.AnyAsync(m => m.CollegeId != collegeId, ct)
            || await scores.AnyAsync(s => s.CollegeId != collegeId, ct)
            || await results.AnyAsync(r => r.CollegeId != collegeId || !scoreIds.Contains(r.StudentAssessmentScoreId)
                || !mappingIds.Contains(r.AssessmentLearningOutcomeId), ct))
            return Conflict(new { message = "Inconsistent trimester relationships. Nothing was deleted." });

        await results.Where(r => r.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await scores.Where(s => s.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await mappings.Where(m => m.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await assessments.Where(a => a.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await enrolments.Where(e => e.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await offerings.Where(o => o.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        return null;
    }

    [HttpPost("trimesters")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTrimester(Guid collegeId, CollegeTrimesterRequest request, CancellationToken cancellationToken)
    {
        if (await db.Trimester.AnyAsync(t => t.CollegeId == collegeId && t.AcademicYear == request.AcademicYear && t.TrimesterNumber == request.TrimesterNumber, cancellationToken))
            return Conflict(new { message = "That trimester already exists in this college." });
        var trimester = new Trimester { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, AcademicYear = request.AcademicYear,
            TrimesterNumber = request.TrimesterNumber, IsActive = true, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow };
        db.Trimester.Add(trimester);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { trimester.Id });
    }

    [HttpPut("trimesters/{trimesterId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTrimester(Guid collegeId, string trimesterId, CollegeTrimesterRequest request, CancellationToken cancellationToken)
    {
        var trimester = await db.Trimester.SingleOrDefaultAsync(t => t.Id == trimesterId && t.CollegeId == collegeId, cancellationToken);
        if (trimester is null) return NotFound();
        if (await db.Trimester.AnyAsync(t => t.CollegeId == collegeId && t.AcademicYear == request.AcademicYear && t.TrimesterNumber == request.TrimesterNumber && t.Id != trimesterId, cancellationToken))
            return Conflict(new { message = "That trimester already exists in this college." });
        trimester.AcademicYear = request.AcademicYear;
        trimester.TrimesterNumber = request.TrimesterNumber;
        trimester.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("offerings")]
    public async Task<IActionResult> Offerings(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.TrimesterCourse.AsNoTracking()
        .Where(o => o.CollegeId == collegeId && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId)
        .Select(o => new { o.Id, o.ExpectedAssessmentCount, o.CourseId, o.TrimesterId, o.IsActive, o.Course.CourseCode, o.Course.CourseName,
            o.Trimester.AcademicYear, o.Trimester.TrimesterNumber,
            TutorId = o.TutorId != null && db.BusinessMemberships.Any(m => m.CollegeId == collegeId && m.UserId == o.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor)) ? o.TutorId : null,
            TutorName = o.TutorId != null && db.BusinessMemberships.Any(m => m.CollegeId == collegeId && m.UserId == o.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor))
                ? o.Tutor!.FirstName + " " + o.Tutor.LastName : null })
        .ToListAsync(cancellationToken));

    [HttpPost("offerings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOffering(Guid collegeId, CollegeOfferingRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var validation = await ValidateOffering(collegeId, request, null, cancellationToken);
        if (validation is not null) return validation;
        var offering = new TrimesterCourse { ExpectedAssessmentCount = await PlannedCount(collegeId, request.CourseId, cancellationToken), Id = Guid.NewGuid().ToString(), CollegeId = collegeId, CourseId = request.CourseId,
            TrimesterId = request.TrimesterId, TutorId = string.IsNullOrWhiteSpace(request.TutorId) ? null : request.TutorId, IsActive = true,
            RegistrationDate = DateTime.UtcNow, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow };
        db.TrimesterCourse.Add(offering);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { offering.Id });
    }

    [HttpPut("offerings/{offeringId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOffering(Guid collegeId, string offeringId, CollegeOfferingRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId, cancellationToken);
        if (offering is null) return NotFound();
        var validation = await ValidateOffering(collegeId, request, offeringId, cancellationToken);
        if (validation is not null) return validation;
        if ((offering.CourseId != request.CourseId || offering.TrimesterId != request.TrimesterId)
            && (await db.Assessment.AnyAsync(a => a.CourseOfferingId == offeringId, cancellationToken)
                || await db.StudentCourse.AnyAsync(s => s.CourseOfferingId == offeringId, cancellationToken)))
            return Conflict(new { message = "Course and trimester cannot be changed after assessments or enrolments exist." });
        if (offering.CourseId != request.CourseId)
            offering.ExpectedAssessmentCount = await PlannedCount(collegeId, request.CourseId, cancellationToken);
        else if (request.ExpectedAssessmentCount is int count && count != offering.ExpectedAssessmentCount)
        {
            var assessments = db.Assessment.Where(a => a.CollegeId == collegeId && a.CourseOfferingId == offeringId);
            if (count < 1 || count < await assessments.CountAsync(cancellationToken))
                return BadRequest(new { message = "The count must be positive and cover existing assessments." });
            if (await db.StudentLOScore.AnyAsync(s => s.CollegeId == collegeId && s.IsRetake &&
                s.StudentAssessmentScore.CollegeId == collegeId && assessments.Any(a => a.Id == s.StudentAssessmentScore.AssessmentId), cancellationToken))
                return Conflict(new { message = "Cannot change the assessment count after retake results are recorded." });
            offering.ExpectedAssessmentCount = count;
        }
        offering.CourseId = request.CourseId;
        offering.TrimesterId = request.TrimesterId;
        offering.TutorId = string.IsNullOrWhiteSpace(request.TutorId) ? null : request.TutorId;
        offering.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private Task<int> PlannedCount(Guid collegeId, string courseId, CancellationToken ct) =>
        db.Course.Where(c => c.CollegeId == collegeId && c.Id == courseId).Select(c => c.ExpectedAssessmentCount).SingleAsync(ct);

    private async Task<IActionResult?> ValidateOffering(Guid collegeId, CollegeOfferingRequest request, string? exceptId, CancellationToken cancellationToken)
    {
        if (!await db.Course.AnyAsync(c => c.Id == request.CourseId && c.CollegeId == collegeId && c.IsActive, cancellationToken)
            || !await db.Trimester.AnyAsync(t => t.Id == request.TrimesterId && t.CollegeId == collegeId && t.IsActive, cancellationToken))
            return BadRequest(new { message = "Select an active course and trimester in this college." });
        if (!string.IsNullOrWhiteSpace(request.TutorId) && !await db.BusinessMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == request.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor), cancellationToken))
            return BadRequest(new { message = "Select an active tutor in this college." });
        if (await db.TrimesterCourse.AnyAsync(o => o.CollegeId == collegeId && o.CourseId == request.CourseId && o.TrimesterId == request.TrimesterId && o.Id != exceptId, cancellationToken))
            return Conflict(new { message = "This course is already offered in that trimester." });
        return null;
    }

    [HttpGet("offerings/{offeringId}/students")]
    public async Task<IActionResult> OfferingStudents(Guid collegeId, string offeringId, CancellationToken cancellationToken)
    {
        if (!await db.TrimesterCourse.AnyAsync(o => o.Id == offeringId && o.CollegeId == collegeId, cancellationToken)) return NotFound();
        var students = await db.StudentCourse.AsNoTracking()
            .Where(s => s.CollegeId == collegeId && s.CourseOfferingId == offeringId && s.IsActive == true
                && db.BusinessMemberships.Any(m => m.CollegeId == collegeId && m.UserId == s.StudentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student)))
            .Select(s => new { s.Id, s.StudentId, s.Student.FirstName, s.Student.LastName, s.Student.Email, s.Student.StudentNo })
            .ToListAsync(cancellationToken);
        return Ok(students);
    }

    [HttpPost("offerings/{offeringId}/students")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrolStudent(Guid collegeId, string offeringId, EnrolStudentRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var offering = await db.TrimesterCourse.AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == offeringId && o.CollegeId == collegeId && o.IsActive == true
                && o.Course.CollegeId == collegeId && o.Trimester.CollegeId == collegeId, cancellationToken);
        if (offering is null) return NotFound();
        if (!await db.BusinessMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == request.StudentId
                && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student), cancellationToken))
            return BadRequest(new { message = "Select an active student in this college." });
        if (await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.CourseOfferingId == offeringId && s.StudentId == request.StudentId, cancellationToken))
            return Conflict(new { message = "This student is already enrolled in the offering." });
        var enrolment = new StudentCourse { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
            StudentId = request.StudentId, CourseOfferingId = offeringId, TrimesterId = offering.TrimesterId,
            IsActive = true, RegistrationDate = DateTime.UtcNow, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow };
        db.StudentCourse.Add(enrolment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { enrolment.Id });
    }

    [HttpDelete("offerings/{offeringId}/students/{studentId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveEnrolment(Guid collegeId, string offeringId, string studentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.TrimesterCourse.AnyAsync(o => o.Id == offeringId && o.CollegeId == collegeId, cancellationToken)) return NotFound();
        var enrolments = await db.StudentCourse.Where(s => s.CollegeId == collegeId && s.CourseOfferingId == offeringId && s.StudentId == studentId).ToListAsync(cancellationToken);
        if (enrolments.Count == 0) return NotFound();
        if (enrolments.Count > 1) return Conflict(new { message = "Duplicate enrolments require review before removal." });
        if (await db.StudentAssessmentScore.AnyAsync(s => s.StudentId == studentId && s.Assessment.CourseOfferingId == offeringId, cancellationToken))
            return Conflict(new { message = "This student has assessment scores; review them before removing the enrolment." });
        db.StudentCourse.Remove(enrolments[0]);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("students")]
    public Task<IActionResult> Students(Guid collegeId, CancellationToken cancellationToken, [FromQuery] bool includeInactive = false)
        => ListMembers(collegeId, Roles.Role_Student, includeInactive, cancellationToken);

    [HttpGet("tutors")]
    public Task<IActionResult> Tutors(Guid collegeId, CancellationToken cancellationToken, [FromQuery] bool includeInactive = false)
        => ListMembers(collegeId, Roles.Role_Tutor, includeInactive, cancellationToken);

    private async Task<IActionResult> ListMembers(Guid collegeId, string memberRole, bool includeInactive, CancellationToken cancellationToken)
        => Ok(await db.BusinessMemberships.AsNoTracking()
        .Where(m => m.CollegeId == collegeId && (includeInactive || (m.IsActive && m.User.IsActive)) && m.Roles.Any(r => r.Role == memberRole))
        .OrderBy(m => m.User.LastName).ThenBy(m => m.User.FirstName).ThenBy(m => m.User.Email)
        .Select(m => new { m.User.Id, m.User.FirstName, m.User.LastName, m.User.Email,
            TutorNo = memberRole == Roles.Role_Tutor ? m.User.TutorNo : null,
            StudentNo = memberRole == Roles.Role_Student ? m.User.StudentNo : null,
            IsActive = m.IsActive && m.User.IsActive,
            CanEdit = m.IsActive && m.User.IsActive && !db.CollegeMemberships.Any(other => other.UserId == m.UserId && other.CollegeId != collegeId)
                && !m.Roles.Any(r => r.Role != memberRole)
                && !db.UserRoles.Any(ur => ur.UserId == m.UserId && db.Roles.Any(role => role.Id == ur.RoleId && role.Name != memberRole)) })
        .ToListAsync(cancellationToken));

    [HttpPost("members")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(Guid collegeId, AddCollegeMemberRequest request, CancellationToken cancellationToken)
    {
        if (!IsMemberRole(request.Role)) return BadRequest(new { message = "Select Tutor or Student." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return NotFound(new { message = "An active account with that email was not found." });
        if (await IsRestrictedAccount(user)) return Conflict(new { message = "This account is reserved for school administration." });
        var membership = await db.CollegeMemberships.Include(m => m.Roles)
            .SingleOrDefaultAsync(m => m.CollegeId == collegeId && m.UserId == user.Id, cancellationToken);
        if (membership is not null && !membership.IsActive)
            return Conflict(new { message = "The existing college membership is inactive." });
        if (request.Role == Roles.Role_Student && !string.IsNullOrWhiteSpace(request.StudentNo))
        {
            var number = request.StudentNo.Trim();
            if ((!string.IsNullOrEmpty(user.StudentNo) && !string.Equals(user.StudentNo, number, StringComparison.OrdinalIgnoreCase))
                || await StudentNumberTaken(number, cancellationToken, user.Id))
                return Conflict(new { message = "The student ID does not match this account or is already in use." });
            if (string.IsNullOrEmpty(user.StudentNo)) user.StudentNo = number;
        }
        if (membership is null)
        {
            membership = new CollegeMembership { CollegeId = collegeId, UserId = user.Id, IsActive = true };
            db.CollegeMemberships.Add(membership);
        }
        if (!membership.Roles.Any(r => r.Role == request.Role))
            membership.Roles.Add(new CollegeMembershipRole { CollegeId = collegeId, UserId = user.Id, Role = request.Role });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private Task<bool> StudentNumberTaken(string number, CancellationToken ct, string? exceptUser = null) =>
        db.Users.AnyAsync(u => u.Id != exceptUser && u.StudentNo != null && u.StudentNo.ToUpper() == number.ToUpper(), ct);

    [HttpPost("members/new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMember(Guid collegeId, CreateCollegeMemberRequest request, CancellationToken cancellationToken)
    {
        if (!IsMemberRole(request.Role)) return BadRequest(new { message = "Select Tutor or Student." });
        if (await users.FindByEmailAsync(request.Email) is not null)
            return Conflict(new { message = "An account with this email already exists. Assign the existing account instead." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var studentNo = request.Role == Roles.Role_Student ? request.StudentNo?.Trim() : null;
        if (request.Role == Roles.Role_Student)
        {
            if (string.IsNullOrWhiteSpace(studentNo)) return BadRequest(new { message = "Student ID is required." });
            if (await StudentNumberTaken(studentNo, cancellationToken))
                return Conflict(new { message = "Student ID is already in use." });
        }
        else if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            return BadRequest(new { message = "Enter both names." });
        var user = new ApplicationUser
        {
            UserName = request.Email, Email = request.Email, EmailConfirmed = true,
            FirstName = request.FirstName?.Trim() ?? "", LastName = request.LastName?.Trim() ?? "", StudentNo = studentNo,
            IsActive = true, MustChangePassword = true
        };
        var created = await users.CreateAsync(user, request.TemporaryPassword);
        if (!created.Succeeded)
            return BadRequest(new { message = string.Join(" ", created.Errors.Select(e => e.Description)) });
        db.CollegeMemberships.Add(new CollegeMembership { CollegeId = collegeId, UserId = user.Id, IsActive = true });
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = collegeId, UserId = user.Id, Role = request.Role });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Email, user.FirstName, user.LastName });
    }

    [HttpDelete("members/{userId}/roles/{role}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMemberRole(Guid collegeId, string userId, string role, CancellationToken cancellationToken)
    {
        if (!IsMemberRole(role)) return BadRequest(new { message = "Only Tutor or Student roles can be removed here." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var membershipRole = await db.CollegeMembershipRoles.SingleOrDefaultAsync(r => r.CollegeId == collegeId && r.UserId == userId && r.Role == role, cancellationToken);
        if (membershipRole is null) return NotFound();
        if (role == Roles.Role_Tutor && await db.TrimesterCourse.AnyAsync(o => o.CollegeId == collegeId && o.TutorId == userId && o.IsActive == true, cancellationToken))
            return Conflict(new { message = "Reassign the tutor's active course offerings before removing this role." });
        if (role == Roles.Role_Student && await db.StudentCourse.AnyAsync(s => s.CollegeId == collegeId && s.StudentId == userId && s.IsActive == true, cancellationToken))
            return Conflict(new { message = "Remove the student's active enrolments before removing this role." });
        db.CollegeMembershipRoles.Remove(membershipRole);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private static bool IsMemberRole(string role) => role == Roles.Role_Tutor || role == Roles.Role_Student;
    private async Task<bool> IsRestrictedAccount(ApplicationUser user) =>
        await users.IsInRoleAsync(user, Roles.Role_SuperAdmin);
}

public sealed record CollegeCourseRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(50)] string Code,
    [MaxLength(255)] string? Description,
    [Required] string QualificationId,
    List<CourseOutcomeInput>? Outcomes = null,
    [Range(1, int.MaxValue)] int ExpectedAssessmentCount = 0);
public sealed record AddCollegeMemberRequest([Required, EmailAddress, MaxLength(256)] string Email, [Required] string Role,
    [MaxLength(255)] string? StudentNo = null);
public sealed record CreateCollegeMemberRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [MaxLength(50)] string? FirstName,
    [MaxLength(50)] string? LastName,
    [Required] string TemporaryPassword,
    [Required] string Role,
    [MaxLength(255)] string? StudentNo = null);
public sealed record CreateQualificationTypeRequest([Required, MaxLength(50)] string Name);
public sealed record CollegeQualificationRequest([Required, MaxLength(50)] string Name, [Required] string TypeId, int Level);
public sealed record CollegeTrimesterRequest([Range(1900, 9999)] int AcademicYear, [Range(1, 3)] int TrimesterNumber);
public sealed record DeleteTrimestersRequest([Required] string[] Ids);
public sealed record CollegeOfferingRequest([Required] string CourseId, [Required] string TrimesterId, string? TutorId, [Range(1, int.MaxValue)] int? ExpectedAssessmentCount = null);
public sealed record EnrolStudentRequest([Required] string StudentId);
