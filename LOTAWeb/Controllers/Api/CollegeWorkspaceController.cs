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
public sealed class CollegeWorkspaceController(ApplicationDbContext db, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("courses")]
    public async Task<IActionResult> Courses(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.Course.AsNoTracking()
        .Where(c => c.CollegeId == collegeId)
        .Select(c => new { c.Id, c.CourseCode, c.CourseName, c.Description, c.IsActive,
            QualificationId = c.Qualification != null && c.Qualification.CollegeId == collegeId ? c.QualificationId : null,
            QualificationName = c.Qualification != null && c.Qualification.CollegeId == collegeId ? c.Qualification.QualificationName : null })
        .ToListAsync(cancellationToken));

    [HttpPost("courses")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(Guid collegeId, CollegeCourseRequest request, CancellationToken cancellationToken)
    {
        var validation = await ValidateCourse(collegeId, request, null, cancellationToken);
        if (validation is not null) return validation;
        var course = new Course
        {
            Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
            CourseName = request.Name.Trim(), CourseCode = request.Code.Trim(),
            Description = request.Description?.Trim() ?? string.Empty, QualificationId = request.QualificationId,
            IsActive = true, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow
        };
        db.Course.Add(course);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { course.Id });
    }

    [HttpPut("courses/{courseId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCourse(Guid collegeId, string courseId, CollegeCourseRequest request, CancellationToken cancellationToken)
    {
        var course = await db.Course.SingleOrDefaultAsync(c => c.Id == courseId && c.CollegeId == collegeId, cancellationToken);
        if (course is null) return NotFound();
        var validation = await ValidateCourse(collegeId, request, courseId, cancellationToken);
        if (validation is not null) return validation;
        course.CourseName = request.Name.Trim();
        course.CourseCode = request.Code.Trim();
        course.Description = request.Description?.Trim() ?? string.Empty;
        course.QualificationId = request.QualificationId;
        course.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<IActionResult?> ValidateCourse(Guid collegeId, CollegeCourseRequest request, string? exceptId, CancellationToken cancellationToken)
    {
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
        .Where(q => q.CollegeId == collegeId)
        .Select(q => new { q.Id, q.QualificationName, q.Level, q.IsActive,
            QualificationTypeId = q.QualificationType != null && q.QualificationType.CollegeId == collegeId ? q.QualificationTypeId : null,
            QualificationType = q.QualificationType != null && q.QualificationType.CollegeId == collegeId ? q.QualificationType.QualificationTypeName : null })
        .ToListAsync(cancellationToken));

    [HttpGet("qualification-types")]
    public async Task<IActionResult> QualificationTypes(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.QualificationType.AsNoTracking()
        .Where(t => t.CollegeId == collegeId).Select(t => new { t.Id, t.QualificationTypeName }).ToListAsync(cancellationToken));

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

    private async Task<IActionResult?> ValidateQualification(Guid collegeId, CollegeQualificationRequest request, string? exceptId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest(new { message = "Qualification name is required." });
        if (!await db.QualificationType.AnyAsync(t => t.Id == request.TypeId && t.CollegeId == collegeId, cancellationToken))
            return BadRequest(new { message = "Select a qualification type in this college." });
        var name = request.Name.Trim();
        if (await db.Qualification.AnyAsync(q => q.CollegeId == collegeId && q.QualificationName == name && q.Id != exceptId, cancellationToken))
            return Conflict(new { message = "That qualification name already exists in this college." });
        return null;
    }

    [HttpGet("trimesters")]
    public async Task<IActionResult> Trimesters(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.Trimester.AsNoTracking()
        .Where(t => t.CollegeId == collegeId && t.IsActive)
        .Select(t => new { t.Id, t.AcademicYear, t.TrimesterNumber, t.IsActive }).ToListAsync(cancellationToken));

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
        .Select(o => new { o.Id, o.CourseId, o.TrimesterId, o.IsActive, o.Course.CourseCode, o.Course.CourseName,
            o.Trimester.AcademicYear, o.Trimester.TrimesterNumber,
            TutorId = o.TutorId != null && db.CollegeMemberships.Any(m => m.CollegeId == collegeId && m.UserId == o.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor)) ? o.TutorId : null,
            TutorName = o.TutorId != null && db.CollegeMemberships.Any(m => m.CollegeId == collegeId && m.UserId == o.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor))
                ? o.Tutor!.FirstName + " " + o.Tutor.LastName : null })
        .ToListAsync(cancellationToken));

    [HttpPost("offerings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOffering(Guid collegeId, CollegeOfferingRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var validation = await ValidateOffering(collegeId, request, null, cancellationToken);
        if (validation is not null) return validation;
        var offering = new TrimesterCourse { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, CourseId = request.CourseId,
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
        offering.CourseId = request.CourseId;
        offering.TrimesterId = request.TrimesterId;
        offering.TutorId = string.IsNullOrWhiteSpace(request.TutorId) ? null : request.TutorId;
        offering.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private async Task<IActionResult?> ValidateOffering(Guid collegeId, CollegeOfferingRequest request, string? exceptId, CancellationToken cancellationToken)
    {
        if (!await db.Course.AnyAsync(c => c.Id == request.CourseId && c.CollegeId == collegeId && c.IsActive, cancellationToken)
            || !await db.Trimester.AnyAsync(t => t.Id == request.TrimesterId && t.CollegeId == collegeId && t.IsActive, cancellationToken))
            return BadRequest(new { message = "Select an active course and trimester in this college." });
        if (!string.IsNullOrWhiteSpace(request.TutorId) && !await db.CollegeMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == request.TutorId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor), cancellationToken))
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
                && db.CollegeMemberships.Any(m => m.CollegeId == collegeId && m.UserId == s.StudentId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student)))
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
        if (!await db.CollegeMemberships.AnyAsync(m => m.CollegeId == collegeId && m.UserId == request.StudentId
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
    public async Task<IActionResult> Students(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.CollegeMemberships.AsNoTracking()
        .Where(m => m.CollegeId == collegeId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Student))
        .Select(m => new { m.User.Id, m.User.FirstName, m.User.LastName, m.User.Email, m.User.StudentNo, m.User.IsActive })
        .ToListAsync(cancellationToken));

    [HttpGet("tutors")]
    public async Task<IActionResult> Tutors(Guid collegeId, CancellationToken cancellationToken) => Ok(await db.CollegeMemberships.AsNoTracking()
        .Where(m => m.CollegeId == collegeId && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Tutor))
        .Select(m => new { m.User.Id, m.User.FirstName, m.User.LastName, m.User.Email, m.User.TutorNo, m.User.IsActive })
        .ToListAsync(cancellationToken));

    [HttpPost("members")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(Guid collegeId, AddCollegeMemberRequest request, CancellationToken cancellationToken)
    {
        if (!IsMemberRole(request.Role)) return BadRequest(new { message = "Select Tutor or Student." });
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return NotFound(new { message = "An active account with that email was not found." });
        if (await IsRestrictedAccount(user)) return Conflict(new { message = "This account is reserved for platform or school administration." });
        var membership = await db.CollegeMemberships.Include(m => m.Roles)
            .SingleOrDefaultAsync(m => m.CollegeId == collegeId && m.UserId == user.Id, cancellationToken);
        if (membership is not null && !membership.IsActive)
            return Conflict(new { message = "The existing college membership is inactive." });
        if (membership is null)
        {
            membership = new CollegeMembership { CollegeId = collegeId, UserId = user.Id, IsActive = true };
            db.CollegeMemberships.Add(membership);
        }
        if (!membership.Roles.Any(r => r.Role == request.Role))
            membership.Roles.Add(new CollegeMembershipRole { CollegeId = collegeId, UserId = user.Id, Role = request.Role });
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("members/new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMember(Guid collegeId, CreateCollegeMemberRequest request, CancellationToken cancellationToken)
    {
        if (!IsMemberRole(request.Role)) return BadRequest(new { message = "Select Tutor or Student." });
        if (await users.FindByEmailAsync(request.Email) is not null)
            return Conflict(new { message = "An account with this email already exists. Assign the existing account instead." });
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new ApplicationUser
        {
            UserName = request.Email, Email = request.Email, EmailConfirmed = true,
            FirstName = request.FirstName, LastName = request.LastName, IsActive = true, MustChangePassword = true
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
    [Required] string QualificationId);
public sealed record AddCollegeMemberRequest([Required, EmailAddress, MaxLength(256)] string Email, [Required] string Role);
public sealed record CreateCollegeMemberRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(50)] string FirstName,
    [Required, MaxLength(50)] string LastName,
    [Required] string TemporaryPassword,
    [Required] string Role);
public sealed record CreateQualificationTypeRequest([Required, MaxLength(50)] string Name);
public sealed record CollegeQualificationRequest([Required, MaxLength(50)] string Name, [Required] string TypeId, int Level);
public sealed record CollegeTrimesterRequest([Range(1900, 9999)] int AcademicYear, [Range(1, 3)] int TrimesterNumber);
public sealed record CollegeOfferingRequest([Required] string CourseId, [Required] string TrimesterId, string? TutorId);
public sealed record EnrolStudentRequest([Required] string StudentId);
