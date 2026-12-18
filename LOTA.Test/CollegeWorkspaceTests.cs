using System.Text.Json;
using ClosedXML.Excel;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Moq;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace LOTA.Test;

public sealed class CollegeWorkspaceTests
{
    private static IFormFile Workbook(FileContentResult template, params (string First, string Second)[] rows)
    {
        using var book = new XLWorkbook(new MemoryStream(template.FileContents));
        for (var i = 0; i < rows.Length; i++)
        {
            book.Worksheet(1).Cell(i + 2, 1).Value = rows[i].First;
            book.Worksheet(1).Cell(i + 2, 2).Value = rows[i].Second;
            if (book.Worksheet(1).Cell(1, 3).GetString() == "NumberOfAssessments") book.Worksheet(1).Cell(i + 2, 3).Value = 3;
        }
        var stream = new MemoryStream();
        book.SaveAs(stream);
        stream.Position = 0;
        return new FormFile(stream, 0, stream.Length, "file", "test.xlsx");
    }

    [Fact]
    public async Task DatabaseEnforcesCourseCodeUniquenessWithinCollege()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        db.Colleges.AddRange(new College { Id = first, Code = "U1", Name = "First" }, new College { Id = second, Code = "U2", Name = "Second" });
        db.Course.AddRange(new Course { Id = "u1", CollegeId = first, CourseCode = "SAME", CourseName = "First", Description = "" },
            new Course { Id = "u2", CollegeId = second, CourseCode = "SAME", CourseName = "Second", Description = "" });
        await db.SaveChangesAsync();
        db.Course.Add(new Course { Id = "u3", CollegeId = first, CourseCode = "SAME", CourseName = "Duplicate", Description = "" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CourseAndStudentListsOnlyContainSelectedCollegeRecords(bool absentQuiz)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        db.Colleges.AddRange(new College { Id = first, Code = "A", Name = "A" }, new College { Id = second, Code = "B", Name = "B" });
        db.QualificationType.AddRange(new QualificationType { Id = "type-test", QualificationTypeName = "Type", CollegeId = first }, new QualificationType { Id = "type-other", QualificationTypeName = "Other", CollegeId = second });
        db.Qualification.AddRange(
            new Qualification { Id = "qa", QualificationName = "A qualification", QualificationTypeId = "type-test", CollegeId = first, Level = 1 },
            new Qualification { Id = "qb", QualificationName = "B qualification", QualificationTypeId = "type-test", CollegeId = second, Level = 1 });
        db.Course.AddRange(
            new Course { Id = "a", CourseName = "First college course", CourseCode = "A1", Description = "", CollegeId = first },
            new Course { Id = "b", CourseName = "Second college course", CourseCode = "B1", Description = "", CollegeId = second });
        db.Users.AddRange(new ApplicationUser { Id = "s1", UserName = "s1", FirstName = "First", LastName = "Student" }, new ApplicationUser { Id = "s2", UserName = "s2", FirstName = "Second", LastName = "Student" });
        db.CollegeMemberships.AddRange(new CollegeMembership { CollegeId = first, UserId = "s1" }, new CollegeMembership { CollegeId = second, UserId = "s2" });
        db.CollegeMembershipRoles.AddRange(new CollegeMembershipRole { CollegeId = first, UserId = "s1", Role = Roles.Role_Student }, new CollegeMembershipRole { CollegeId = second, UserId = "s2", Role = Roles.Role_Student });
        await db.SaveChangesAsync();
        var store = new Mock<IUserStore<ApplicationUser>>();
        var users = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        var controller = new CollegeWorkspaceController(db, users.Object);

        var courses = Assert.IsType<OkObjectResult>(await controller.Courses(first, default));
        var courseJson = JsonSerializer.Serialize(courses.Value);
        Assert.Contains("First college course", courseJson);
        Assert.DoesNotContain("Second college course", courseJson);

        var students = Assert.IsType<OkObjectResult>(await controller.Students(first, default));
        var studentJson = JsonSerializer.Serialize(students.Value);
        Assert.Contains("s1", studentJson);
        Assert.DoesNotContain("s2", studentJson);

        var crossCollege = new CollegeCourseRequest("New course", "NEW", "", "qb", ExpectedAssessmentCount: 3);
        Assert.IsType<BadRequestObjectResult>(await controller.CreateCourse(first, crossCollege, default));
        Assert.IsType<NotFoundResult>(await controller.UpdateCourse(first, "b", crossCollege, default));
        var valid = new CollegeCourseRequest("New course", "NEW", "", "qa", ExpectedAssessmentCount: 3);
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateCourse(first, valid, default)).StatusCode);
        Assert.IsType<BadRequestObjectResult>(await controller.CreateCourse(first, valid with { ExpectedAssessmentCount = 0 }, default));
        var created = await db.Course.SingleAsync(c => c.CourseCode == "NEW");
        Assert.Equal(first, created.CollegeId);
        Assert.Equal("qa", created.QualificationId);
        Assert.IsType<ConflictObjectResult>(await controller.CreateCourse(first, valid, default));
        var outcomes = new CollegeLearningOutcomesController(db);
        var outcomeRequest = new CollegeLearningOutcomeRequest("LO Test", "Test outcome");
        Assert.IsType<NotFoundResult>(await outcomes.Create(first, "b", outcomeRequest, default));
        Assert.Equal(201, Assert.IsType<ObjectResult>(await outcomes.Create(first, created.Id, outcomeRequest, default)).StatusCode);
        var outcome = await db.LearningOutcome.SingleAsync(lo => lo.CourseId == created.Id && lo.LOName == "LO Test");
        Assert.Equal(first, outcome.CollegeId);
        Assert.IsType<NotFoundResult>(await outcomes.Update(second, created.Id, outcome.Id, outcomeRequest, default));
        Assert.IsType<NoContentResult>(await outcomes.Update(first, created.Id, outcome.Id, new CollegeLearningOutcomeRequest("LO Updated", "Updated"), default));
        Assert.IsType<BadRequestObjectResult>(await controller.CreateQualification(first, new CollegeQualificationRequest("New qualification", "type-other", 1), default));
        Assert.IsType<NotFoundResult>(await controller.UpdateQualification(first, "qb", new CollegeQualificationRequest("Changed", "type-test", 1), default));
        var qualificationRequest = new CollegeQualificationRequest("New qualification", "type-test", 1);
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateQualification(first, qualificationRequest, default)).StatusCode);
        Assert.Equal(first, (await db.Qualification.SingleAsync(q => q.QualificationName == "New qualification")).CollegeId);
        Assert.IsType<ConflictObjectResult>(await controller.CreateQualification(first, qualificationRequest, default));
        var unused = await db.Qualification.SingleAsync(q => q.QualificationName == "New qualification");
        Assert.IsType<BadRequestObjectResult>(await controller.UpdateQualification(first, unused.Id, qualificationRequest with { Level = 11 }, default));
        Assert.IsType<NoContentResult>(await controller.UpdateQualification(first, unused.Id, qualificationRequest with { Level = 10 }, default));
        Assert.IsType<NotFoundResult>(await controller.DeleteQualification(second, unused.Id, default));
        Assert.IsType<ConflictObjectResult>(await controller.DeleteQualification(first, "qa", default));
        Assert.IsType<NoContentResult>(await controller.DeleteQualification(first, unused.Id, default));
        Assert.False(await db.Qualification.AnyAsync(q => q.Id == unused.Id));
        Assert.True(await db.Qualification.AnyAsync(q => q.Id == "qa"));
        db.Trimester.Add(new Trimester { Id = "other-trimester", AcademicYear = 2345, TrimesterNumber = 1, CollegeId = second });
        await db.SaveChangesAsync();
        var trimesterRequest = new CollegeTrimesterRequest(2345, 1);
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateTrimester(first, trimesterRequest, default)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await controller.CreateTrimester(first, trimesterRequest, default));
        Assert.IsType<NotFoundResult>(await controller.UpdateTrimester(first, "other-trimester", trimesterRequest, default));
        Assert.Equal(first, (await db.Trimester.SingleAsync(t => t.AcademicYear == 2345 && t.CollegeId == first)).CollegeId);

        var existing = await db.Users.SingleAsync(u => u.Id == "s1");
        users.Setup(u => u.FindByEmailAsync("s1@example.test")).ReturnsAsync(existing);
        users.Setup(u => u.IsInRoleAsync(existing, It.IsAny<string>())).ReturnsAsync(false);
        Assert.IsType<NoContentResult>(await controller.AddMember(first, new AddCollegeMemberRequest("s1@example.test", Roles.Role_Tutor), default));
        Assert.IsType<NoContentResult>(await controller.AddMember(second, new AddCollegeMemberRequest("s1@example.test", Roles.Role_Student), default));
        Assert.Equal(2, await db.CollegeMembershipRoles.CountAsync(r => r.CollegeId == first && r.UserId == "s1"));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.CollegeId == second && r.UserId == "s1" && r.Role == Roles.Role_Student));
        Assert.IsType<BadRequestObjectResult>(await controller.AddMember(second, new AddCollegeMemberRequest("s1@example.test", Roles.Role_Admin), default));
        users.Setup(u => u.IsInRoleAsync(existing, Roles.Role_SuperAdmin)).ReturnsAsync(true);
        Assert.IsType<ConflictObjectResult>(await controller.AddMember(second, new AddCollegeMemberRequest("s1@example.test", Roles.Role_Student), default));
        var trimester = await db.Trimester.SingleAsync(t => t.AcademicYear == 2345 && t.CollegeId == first);
        Assert.IsType<BadRequestObjectResult>(await controller.CreateOffering(first, new CollegeOfferingRequest("b", trimester.Id, null), default));
        Assert.IsType<BadRequestObjectResult>(await controller.CreateOffering(first, new CollegeOfferingRequest(created.Id, "other-trimester", null), default));
        Assert.IsType<BadRequestObjectResult>(await controller.CreateOffering(first, new CollegeOfferingRequest(created.Id, trimester.Id, "s2"), default));
        var offering = new CollegeOfferingRequest(created.Id, trimester.Id, "s1");
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateOffering(first, offering, default)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await controller.CreateOffering(first, offering, default));
        var savedOffering = await db.TrimesterCourse.SingleAsync(o => o.CollegeId == first && o.CourseId == created.Id);
        Assert.Equal(3, savedOffering.ExpectedAssessmentCount);
        Assert.IsType<BadRequestObjectResult>(await controller.EnrolStudent(first, savedOffering.Id, new EnrolStudentRequest("s2"), default));
        Assert.IsType<NotFoundResult>(await controller.EnrolStudent(second, savedOffering.Id, new EnrolStudentRequest("s2"), default));
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.EnrolStudent(first, savedOffering.Id, new EnrolStudentRequest("s1"), default)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await controller.EnrolStudent(first, savedOffering.Id, new EnrolStudentRequest("s1"), default));
        var enrolment = await db.StudentCourse.SingleAsync(s => s.StudentId == "s1" && s.CourseOfferingId == savedOffering.Id);
        Assert.Equal(first, enrolment.CollegeId);
        Assert.Equal(trimester.Id, enrolment.TrimesterId);
        Assert.IsType<ConflictObjectResult>(await controller.RemoveMemberRole(first, "s1", Roles.Role_Tutor, default));
        Assert.IsType<ConflictObjectResult>(await controller.RemoveTutors(first, new(["s1"]), default));
        Assert.IsType<ConflictObjectResult>(await controller.RemoveMemberRole(first, "s1", Roles.Role_Student, default));
        Assert.IsType<ConflictObjectResult>(await controller.RemoveStudents(first, new(["s1"]), default));
        Assert.IsType<BadRequestObjectResult>(await controller.RemoveMemberRole(first, "s1", Roles.Role_Admin, default));
        Assert.IsType<NoContentResult>(await controller.RemoveMemberRole(second, "s1", Roles.Role_Student, default));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.CollegeId == first && r.UserId == "s1" && r.Role == Roles.Role_Student));
        var assessments = new CollegeAssessmentsController(db, new CollegeAccessService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "s1") }, "test"))
            } }
        };
        Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.CreateType(first, new AssessmentTypeRequest("Test type"), default)).StatusCode);
        var assessmentType = await db.AssessmentType.SingleAsync(t => t.CollegeId == first && t.AssessmentTypeName == "Test type");
        var wrongOutcome = new CollegeAssessmentRequest("Test", assessmentType.Id, 30, 100, new List<AssessmentOutcomeRequest> { new("missing", 100) });
        Assert.IsType<BadRequestObjectResult>(await assessments.Create(first, savedOffering.Id, wrongOutcome, default));
        var wrongSum = new CollegeAssessmentRequest("Test", assessmentType.Id, 30, 100, new List<AssessmentOutcomeRequest> { new(outcome.Id, 99) });
        Assert.IsType<BadRequestObjectResult>(await assessments.Create(first, savedOffering.Id, wrongSum, default));
        var assessmentRequest = new CollegeAssessmentRequest("Test", assessmentType.Id, 60, 100, new List<AssessmentOutcomeRequest> { new(outcome.Id, 100) });
        Assert.IsType<BadRequestObjectResult>(await assessments.Create(first, savedOffering.Id, assessmentRequest with { Weight = 0 }, default));
        Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.Create(first, savedOffering.Id, assessmentRequest, default)).StatusCode);
        var savedAssessment = await db.Assessment.SingleAsync(a => a.CollegeId == first && a.CourseOfferingId == savedOffering.Id);
        Assert.Equal(trimester.Id, savedAssessment.TrimesterId);
        Assert.Equal(first, (await db.AssessmentLearningOutcome.SingleAsync(a => a.AssessmentId == savedAssessment.Id)).CollegeId);
        Assert.IsType<OkObjectResult>(await assessments.Detail(first, savedOffering.Id, savedAssessment.Id!, default));
        var assigned = Assert.IsType<OkObjectResult>(await assessments.Management(first, default, true));
        var group = Assert.Single(JsonSerializer.SerializeToElement(assigned.Value).EnumerateArray());
        Assert.Equal(savedOffering.Id, group.GetProperty("Id").GetString());
        Assert.True(group.GetProperty("Current").GetBoolean());
        var card = Assert.Single(group.GetProperty("Assessments").EnumerateArray());
        Assert.False(card.GetProperty("HasScores").GetBoolean());
        Assert.Equal(savedAssessment.Id, card.GetProperty("Id").GetString());
        Assert.IsType<ForbidResult>(await assessments.Management(second, default));
        var extraAssessment = assessmentRequest with { Weight = 40, Name = "Quiz" };
        Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.Create(first, savedOffering.Id, extraAssessment, default)).StatusCode);
        var quiz = await db.Assessment.SingleAsync(a => a.CourseOfferingId == savedOffering.Id && a.AssessmentName == "Quiz");
        Assert.IsType<NoContentResult>(await assessments.Delete(first, savedOffering.Id, quiz.Id!, default));
        Assert.IsType<NoContentResult>(await assessments.Update(first, savedOffering.Id, savedAssessment.Id!, assessmentRequest, default));
        Assert.IsType<NotFoundResult>(await assessments.Update(second, savedOffering.Id, savedAssessment.Id!, assessmentRequest, default));
        var overWeight = new CollegeAssessmentRequest("Second", assessmentType.Id, 50, 100, new List<AssessmentOutcomeRequest> { new(outcome.Id, 100) });
        Assert.IsType<ConflictObjectResult>(await assessments.Create(first, savedOffering.Id, overWeight, default));
        var scoreController = new CollegeScoresController(db, new CollegeAccessService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "s1") }, "test"))
            } }
        };
        var mapping = await db.AssessmentLearningOutcome.SingleAsync(a => a.AssessmentId == savedAssessment.Id);
        var validScores = new SaveCollegeScoresRequest(new List<CollegeScoreEntry> { new(mapping.Id!, 70) });
        Assert.IsType<BadRequestObjectResult>(await scoreController.Save(first, savedAssessment.Id!, "s2", validScores, default));
        Assert.IsType<NotFoundResult>(await scoreController.Save(second, savedAssessment.Id!, "s2", validScores, default));
        Assert.IsType<BadRequestObjectResult>(await scoreController.Save(first, savedAssessment.Id!, "s1", new SaveCollegeScoresRequest(new List<CollegeScoreEntry> { new(mapping.Id!, 101) }), default));
        var row = new StudentScoreRow("s1", validScores.Scores);
        Assert.IsType<NotFoundResult>(await scoreController.Batch(second, savedAssessment.Id!, new([row]), default));
        Assert.IsType<BadRequestObjectResult>(await scoreController.Batch(first, savedAssessment.Id!, new([row, row]), default));
        Assert.IsType<BadRequestObjectResult>(await scoreController.Batch(first, savedAssessment.Id!, new([row, new("s2", row.Scores)]), default));
        Assert.False(await db.StudentAssessmentScore.AnyAsync(s => s.AssessmentId == savedAssessment.Id));
        Assert.IsType<BadRequestObjectResult>(await scoreController.Attendance(first, savedAssessment.Id!, "s2", new(true), default));
        Assert.IsType<NoContentResult>(await scoreController.Attendance(first, savedAssessment.Id!, "s1", new(true), default));
        Assert.Equal("NotAttended", (await db.StudentAssessmentScore.SingleAsync(s => s.AssessmentId == savedAssessment.Id)).Status);
        Assert.IsType<NoContentResult>(await scoreController.Batch(first, savedAssessment.Id!, new([row]), default));
        Assert.Null((await db.StudentAssessmentScore.SingleAsync(s => s.AssessmentId == savedAssessment.Id)).Status);
        Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.CreateType(first, new AssessmentTypeRequest("Corrected type"), default)).StatusCode);
        var correctedType = await db.AssessmentType.SingleAsync(t => t.CollegeId == first && t.AssessmentTypeName == "Corrected type");
        var corrected = assessmentRequest with { Name = "Corrected", TypeId = correctedType.Id, Weight = 55 };
        Assert.IsType<NoContentResult>(await assessments.Update(first, savedOffering.Id, savedAssessment.Id!, corrected, default));
        Assert.Equal("Corrected", savedAssessment.AssessmentName);
        Assert.Equal(correctedType.Id, savedAssessment.AssessmentTypeId);
        Assert.Equal(55, savedAssessment.Weight);
        Assert.IsType<ConflictObjectResult>(await assessments.Update(first, savedOffering.Id, savedAssessment.Id!, corrected with
            { Score = 99, Outcomes = new List<AssessmentOutcomeRequest> { new(outcome.Id, 99) } }, default));
        Assert.IsType<BadRequestObjectResult>(await assessments.Update(first, savedOffering.Id, savedAssessment.Id!, corrected with
            { Outcomes = new List<AssessmentOutcomeRequest> { new("missing", 100) } }, default));
        Assert.IsType<NoContentResult>(await assessments.Update(first, savedOffering.Id, savedAssessment.Id!, assessmentRequest, default));
        Assert.IsType<ConflictObjectResult>(await assessments.Delete(first, savedOffering.Id, savedAssessment.Id!, default));
        var savedScore = await db.StudentAssessmentScore.Include(s => s.StudentLOScores).SingleAsync(s => s.AssessmentId == savedAssessment.Id && s.StudentId == "s1");
        Assert.Equal(70, savedScore.TotalScore);
        Assert.Equal(first, savedScore.CollegeId);
        Assert.Equal(first, Assert.Single(savedScore.StudentLOScores).CollegeId);
        Assert.IsType<ConflictObjectResult>(await controller.RemoveEnrolment(first, savedOffering.Id, "s1", default));
        Assert.IsType<NotFoundResult>(await controller.RemoveEnrolment(second, savedOffering.Id, "s1", default));
        Assert.IsType<OkObjectResult>(await scoreController.Sheet(first, savedAssessment.Id!, default));
        db.Users.Add(new ApplicationUser { Id = "t2", UserName = "t2", FirstName = "Other", LastName = "Tutor" });
        db.CollegeMemberships.Add(new CollegeMembership { CollegeId = first, UserId = "t2" });
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = first, UserId = "t2", Role = Roles.Role_Tutor });
        await db.SaveChangesAsync();
        var otherTutor = new CollegeScoresController(db, new CollegeAccessService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "t2") }, "test"))
            } }
        };
        Assert.IsType<NotFoundResult>(await otherTutor.Sheet(first, savedAssessment.Id!, default));
        var unassigned = new CollegeAssessmentsController(db, new CollegeAccessService(db))
            { ControllerContext = otherTutor.ControllerContext };
        var hidden = Assert.IsType<OkObjectResult>(await unassigned.Management(first, default, false, savedOffering.Id));
        Assert.Empty(JsonSerializer.SerializeToElement(hidden.Value).EnumerateArray());
        Assert.IsType<NotFoundResult>(await unassigned.Detail(first, savedOffering.Id, savedAssessment.Id!, default));
        Assert.IsType<NotFoundResult>(await unassigned.Update(first, savedOffering.Id, savedAssessment.Id!, assessmentRequest, default));
        Assert.IsType<NotFoundResult>(await unassigned.Delete(first, savedOffering.Id, savedAssessment.Id!, default));
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = first, UserId = "t2", Role = Roles.Role_Admin });
        await db.SaveChangesAsync();
        var adminView = Assert.IsType<OkObjectResult>(await unassigned.Management(first, default, false, savedOffering.Id));
        var overview = Assert.Single(JsonSerializer.SerializeToElement(adminView.Value).EnumerateArray());
        Assert.True(overview.GetProperty("Assessments")[0].GetProperty("HasScores").GetBoolean());
        var tutorView = Assert.IsType<OkObjectResult>(await unassigned.Management(first, default, true));
        Assert.Empty(JsonSerializer.SerializeToElement(tutorView.Value).EnumerateArray());
        db.CollegeMembershipRoles.Remove(await db.CollegeMembershipRoles.SingleAsync(r => r.CollegeId == first && r.UserId == "t2" && r.Role == Roles.Role_Admin));
        await db.SaveChangesAsync();
        Assert.IsType<NotFoundResult>(await otherTutor.Batch(first, savedAssessment.Id!, new([row]), default));
        Assert.IsType<NotFoundResult>(await otherTutor.Attendance(first, savedAssessment.Id!, "s1", new(true), default));
        Assert.IsType<NotFoundResult>(await otherTutor.Save(first, savedAssessment.Id!, "s1", validScores, default));
        Assert.IsType<NoContentResult>(await scoreController.Save(first, savedAssessment.Id!, "s1", new SaveCollegeScoresRequest(new List<CollegeScoreEntry> { new(mapping.Id!, 40) }), default));
        {
            var retake = new ResultRetakeRequest(outcome.Id!, [new(mapping.Id!, 75)]);
            Assert.IsType<ConflictObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            Assert.IsType<NotFoundResult>(await scoreController.ResultRetakes(second, savedOffering.Id, "s1", retake, default));
            Assert.IsType<NotFoundResult>(await otherTutor.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.Create(first, savedOffering.Id, extraAssessment with { Weight = 20 }, default)).StatusCode);
            var resultsQuiz = await db.Assessment.SingleAsync(a => a.CourseOfferingId == savedOffering.Id && a.AssessmentName == "Quiz");
            var quizMapping = await db.AssessmentLearningOutcome.SingleAsync(m => m.AssessmentId == resultsQuiz.Id);
            Assert.IsType<NoContentResult>(await scoreController.Save(first, resultsQuiz.Id!, "s1", new([new(quizMapping.Id!, 60)]), default));
            Assert.IsType<ConflictObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake with { Scores = [new(quizMapping.Id!, 70)] }, default));
            Assert.Equal(201, Assert.IsType<ObjectResult>(await assessments.Create(first, savedOffering.Id, extraAssessment with { Weight = 20, Name = "Project" }, default)).StatusCode);
            var project = await db.Assessment.SingleAsync(a => a.CourseOfferingId == savedOffering.Id && a.AssessmentName == "Project");
            var projectMapping = await db.AssessmentLearningOutcome.SingleAsync(m => m.AssessmentId == project.Id);
            Assert.IsType<NoContentResult>(await scoreController.Save(first, resultsQuiz.Id!, "s1", new([new(quizMapping.Id!, 30)]), default));
            Assert.IsType<ConflictObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            Assert.IsType<NoContentResult>(await scoreController.Save(first, project.Id!, "s1", new([new(projectMapping.Id!, 79)]), default));
            Assert.IsType<ConflictObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            foreach (var assessmentId in new[] { savedAssessment.Id!, resultsQuiz.Id!, project.Id! })
                Assert.IsType<NoContentResult>(await scoreController.Attendance(first, assessmentId, "s1", new(true), default));
            Assert.IsType<ConflictObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            foreach (var assessmentId in new[] { savedAssessment.Id!, resultsQuiz.Id! })
                Assert.IsType<NoContentResult>(await scoreController.Attendance(first, assessmentId, "s1", new(false), default));
            Assert.IsType<NoContentResult>(await scoreController.Save(first, project.Id!, "s1", new([new(projectMapping.Id!, 80)]), default));
            Assert.IsType<ConflictObjectResult>(await assessments.Create(first, savedOffering.Id, extraAssessment, default));
            Assert.IsType<BadRequestObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            var invalidBatch = retake with { Scores = [new(mapping.Id!, 75), new(quizMapping.Id!, 101)] };
            Assert.IsType<BadRequestObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", invalidBatch, default));
            Assert.False(await db.StudentLOScore.AnyAsync(s => s.CollegeId == first && s.IsRetake));
            if (absentQuiz)
            {
                Assert.IsType<NoContentResult>(await scoreController.Attendance(first, resultsQuiz.Id!, "s1", new(true), default));
                Assert.IsType<BadRequestObjectResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", invalidBatch, default));
            }
            else retake = retake with { Scores = [new(mapping.Id!, 75), new(quizMapping.Id!, 0)] };
            Assert.IsType<NoContentResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            retake.Scores[0] = new(mapping.Id!, 25);
            Assert.IsType<NoContentResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            Assert.True(await db.StudentLOScore.AnyAsync(s => s.AssessmentLearningOutcomeId == mapping.Id && s.IsActive && s.IsRetake && s.Score == 25));
            retake.Scores[0] = new(mapping.Id!, 75);
            Assert.IsType<NoContentResult>(await scoreController.ResultRetakes(first, savedOffering.Id, "s1", retake, default));
            Assert.Equal(!absentQuiz, await db.StudentLOScore.AnyAsync(s => s.AssessmentLearningOutcomeId == quizMapping.Id && s.IsActive && s.IsRetake && s.Score == 0));
        }
        var history = await db.StudentLOScore.AsNoTracking().Where(s => s.StudentAssessmentScoreId == savedScore.Id).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Contains(history, s => !s.IsActive && s.Score == 40);
        Assert.Contains(history, s => s.IsActive && s.IsRetake && s.Score == 75 && s.CollegeId == first);
        Assert.IsType<ConflictObjectResult>(await scoreController.Save(first, savedAssessment.Id!, "s1", validScores, default));
        var studentController = new CollegeStudentController(db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "s1") }, "test"))
            } }
        };
        var result = Assert.IsType<OkObjectResult>(await studentController.Results(first, default));
        var resultJson = JsonSerializer.Serialize(result.Value);
        Assert.IsType<ForbidResult>(await studentController.Results(second, default));
        Assert.Contains("\"TotalScore\":40", resultJson);
        Assert.Contains("\"Score\":75", resultJson);
        Assert.Contains("New course", resultJson);
        Assert.Contains("LO Updated", resultJson);
        Assert.DoesNotContain("Second college course", resultJson);

        var teaching = new CollegeTeachingController(db, new CollegeAccessService(db))
            { ControllerContext = otherTutor.ControllerContext };
        var courseFile = Workbook(Assert.IsType<FileContentResult>(controller.CourseTemplate(first)),
            ("Spreadsheet course", "XL01"), ("Duplicate", "xl01"));
        var courseReport = Assert.IsType<OkObjectResult>(await controller.ImportCourses(first, "qa", courseFile, default));
        Assert.Equal(1, JsonSerializer.SerializeToElement(courseReport.Value).GetProperty("created").GetInt32());
        var imported = await db.Course.SingleAsync(c => c.CourseCode == "XL01");
        Assert.Equal(first, imported.CollegeId);
        Assert.IsType<NoContentResult>(await controller.UpdateCourse(first, imported.Id,
            new("Updated", "XL01", "", "qa", [new(null, "LO1", "First")], 3), default));
        Assert.IsType<ConflictObjectResult>(await controller.UpdateCourse(first, imported.Id,
            new("Updated", "XL01", "", "qa", [new(outcome.Id, "LO1", "Wrong course")], 3), default));
        Assert.IsType<NoContentResult>(await controller.DeleteCourses(first, new([imported.Id]), default));
        Assert.False(await db.LearningOutcome.AnyAsync(lo => lo.CourseId == imported.Id));
        Assert.IsType<NotFoundResult>(await teaching.Roster(first, savedOffering.Id, default));
        Assert.IsType<NotFoundResult>(await teaching.Edit(first, created.Id, new("blocked", []), default));
        teaching.ControllerContext = studentController.ControllerContext;
        Assert.IsType<OkObjectResult>(await teaching.Roster(first, savedOffering.Id, default));
        Assert.IsType<NotFoundResult>(await teaching.Roster(second, savedOffering.Id, default));
        Assert.IsType<ConflictObjectResult>(await teaching.Remove(first, savedOffering.Id, "s1", default));
        Assert.IsType<ConflictObjectResult>(await teaching.Edit(first, created.Id, new("blocked", []), default));
        var changes = new TeachingCourseRequest("updated", [new(outcome.Id, "LO Updated", "updated")]);
        Assert.IsType<NoContentResult>(await teaching.Edit(first, created.Id, changes, default));
        Assert.IsType<ConflictObjectResult>(await controller.DeleteCourses(first, new([created.Id]), default));
        Assert.IsType<NotFoundResult>(await controller.DeleteCourses(first, new(["a", "b"]), default));
        Assert.IsType<BadRequestObjectResult>(await controller.CreateOfferings(first,
            new([new("a", trimester.Id, "s1"), new("b", trimester.Id, null)]), default));
        Assert.False(await db.TrimesterCourse.AnyAsync(o => o.CourseId == "a"));
        Assert.IsType<NoContentResult>(await controller.CreateOfferings(first, new([new("a", trimester.Id, "s1")]), default));
        var additional = await db.TrimesterCourse.SingleAsync(o => o.CourseId == "a");
        Assert.IsType<NotFoundResult>(await teaching.Add(first, additional.Id, new(["s1", "s2"]), default));
        Assert.IsType<NoContentResult>(await teaching.Add(first, additional.Id, new(["s1"]), default));
        Assert.IsType<NoContentResult>(await teaching.Remove(first, additional.Id, "s1", default));
        existing.StudentNo = "00001";
        existing.Email = "student1@example.test";
        await db.SaveChangesAsync();
        var studentFile = Workbook(Assert.IsType<FileContentResult>(teaching.Template(first)),
            ("00001", "wrong@example.test"), ("00001", ""), ("", existing.Email));
        var enrolReport = Assert.IsType<OkObjectResult>(await teaching.Import(first, additional.Id, studentFile, default));
        Assert.Equal(1, JsonSerializer.SerializeToElement(enrolReport.Value).GetProperty("created").GetInt32());
        Assert.Equal(2, JsonSerializer.SerializeToElement(enrolReport.Value).GetProperty("errors").GetArrayLength());
        Assert.IsType<NotFoundResult>(await controller.DeleteOffering(second, additional.Id, default));
        Assert.IsType<NoContentResult>(await controller.DeleteOffering(first, additional.Id, default));
        Assert.False(await db.StudentCourse.AnyAsync(e => e.CourseOfferingId == additional.Id));
        Assert.True(await db.StudentCourse.AnyAsync(e => e.CourseOfferingId == savedOffering.Id));
        Assert.IsType<NoContentResult>(await controller.DeleteCourses(first, new(["a"]), default));

        var extra = new Trimester { Id = "extra", CollegeId = first, AcademicYear = 2345, TrimesterNumber = 2, IsActive = false };
        db.Trimester.Add(extra);
        await db.SaveChangesAsync();
        var terms = Assert.IsType<OkObjectResult>(await controller.Trimesters(first, default, 2345));
        Assert.Contains("extra", JsonSerializer.Serialize(terms.Value));
        Assert.DoesNotContain("other-trimester", JsonSerializer.Serialize(terms.Value));
        Assert.IsType<NotFoundResult>(await controller.DeleteTrimesters(first, new(new[] { trimester.Id, "other-trimester" }), default));
        Assert.True(await db.Trimester.AnyAsync(t => t.Id == trimester.Id));
        var batch = new DeleteTrimestersRequest(new[] { trimester.Id, extra.Id });
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER block_delete BEFORE DELETE ON Trimester BEGIN SELECT RAISE(ABORT, 'rollback'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => controller.DeleteTrimesters(first, batch, default));
        Assert.Equal(2, await db.StudentLOScore.CountAsync(s => s.StudentAssessmentScoreId == savedScore.Id));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER block_delete");
        Assert.IsType<NoContentResult>(await controller.DeleteTrimesters(first, batch, default));
        Assert.False(await db.StudentLOScore.AnyAsync(s => s.StudentAssessmentScoreId == savedScore.Id));
        Assert.False(await db.StudentCourse.AnyAsync(s => s.TrimesterId == trimester.Id));
        Assert.False(await db.TrimesterCourse.AnyAsync(s => s.TrimesterId == trimester.Id));
        Assert.False(await db.Trimester.AnyAsync(t => batch.Ids.Contains(t.Id)));
        Assert.True(await db.Trimester.AnyAsync(t => t.Id == "other-trimester"));
        Assert.True(await db.Course.AnyAsync(c => c.Id == created.Id));
    }
}
