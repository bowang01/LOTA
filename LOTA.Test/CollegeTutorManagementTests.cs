using System.Text.Json;
using ClosedXML.Excel;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace LOTA.Test;

public class CollegeTutorManagementTests
{
    [Fact]
    public async Task ImportEditAndRemoveRespectAccountAndCollegeBoundaries()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddDataProtection();
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await db.Database.EnsureCreatedAsync();
        var first = Guid.NewGuid();
        var other = Guid.NewGuid();
        db.Colleges.AddRange(new College { Id = first, Name = "A", Code = "A" }, new College { Id = other, Name = "B", Code = "B" });
        await db.SaveChangesAsync();
        var controller = new CollegeWorkspaceController(db, users);
        var template = Assert.IsType<FileContentResult>(controller.TutorTemplate(first));
        using var workbook = new XLWorkbook(new MemoryStream(template.FileContents));
        var sheet = workbook.Worksheet(1);
        for (var i = 2; i <= 4; i++)
        {
            sheet.Cell(i, 1).Value = "Test";
            sheet.Cell(i, 2).Value = "Tutor";
            sheet.Cell(i, 3).Value = i == 3 ? "invalid" : "test@example.org";
        }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        var file = new FormFile(stream, 0, stream.Length, "file", "test.xlsx");
        var sender = new Mock<IEmailSender>(MockBehavior.Strict);
        var result = Assert.IsType<OkObjectResult>(await controller.ImportTutors(first, file, sender.Object,
            Options.Create(new SmtpOptions()), new ConfigurationBuilder().Build(), default));
        var data = JsonSerializer.SerializeToElement(result.Value);
        Assert.Equal(1, data.GetProperty("created").GetInt32());
        Assert.Equal(2, data.GetProperty("errors").GetArrayLength());
        sender.VerifyNoOtherCalls();
        var tutor = await users.FindByEmailAsync("test@example.org");
        Assert.NotNull(tutor);
        var edit = new EditMemberRequest("New", "Name", "changed@example.org", "Test!1234");
        Assert.IsType<NotFoundResult>(await controller.UpdateTutor(other, tutor.Id, edit, default));
        Assert.IsType<NoContentResult>(await controller.UpdateTutor(first, tutor.Id, edit, default));
        Assert.True(await users.CheckPasswordAsync(tutor, edit.Password!));
        Assert.Equal(tutor.Id, (await users.FindByEmailAsync(edit.Email))!.Id);
        Assert.True(tutor.MustChangePassword);
        tutor.IsActive = false;
        await db.SaveChangesAsync();
        var active = Assert.IsType<OkObjectResult>(await controller.Tutors(first, default));
        var roster = Assert.IsType<OkObjectResult>(await controller.Tutors(first, default, true));
        Assert.DoesNotContain(edit.Email, JsonSerializer.Serialize(active.Value));
        Assert.Contains(edit.Email, JsonSerializer.Serialize(roster.Value));
        Assert.IsType<NotFoundResult>(await controller.UpdateTutor(first, tutor.Id, edit, default));
        tutor.IsActive = true;
        await db.SaveChangesAsync();
        Assert.IsType<NoContentResult>(await controller.AddMember(other, new(edit.Email, Roles.Role_Tutor), default));
        Assert.IsType<ConflictObjectResult>(await controller.UpdateTutor(first, tutor.Id, edit, default));
        Assert.IsType<NoContentResult>(await controller.AddMember(first, new(edit.Email, Roles.Role_Student), default));
        Assert.IsType<NotFoundResult>(await controller.RemoveTutors(first, new([tutor.Id, "unknown"]), default));
        Assert.IsType<NoContentResult>(await controller.RemoveTutors(first, new([tutor.Id]), default));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == tutor.Id && r.CollegeId == first && r.Role == Roles.Role_Student));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == tutor.Id && r.CollegeId == other && r.Role == Roles.Role_Tutor));
        Assert.False(await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == tutor.Id && r.CollegeId == first && r.Role == Roles.Role_Tutor));

        var studentTemplate = Assert.IsType<FileContentResult>(controller.StudentTemplate(first));
        using var studentBook = new XLWorkbook(new MemoryStream(studentTemplate.FileContents));
        var students = studentBook.Worksheet(1);
        students.Cell("A2").Value = "00123";
        students.Cell("D2").Value = "student@example.org";
        students.Cell("A3").Value = "00123";
        students.Cell("D3").Value = "duplicate@example.org";
        students.Cell("D4").Value = "missing-id@example.org";
        using var studentStream = new MemoryStream();
        studentBook.SaveAs(studentStream);
        studentStream.Position = 0;
        var studentFile = new FormFile(studentStream, 0, studentStream.Length, "file", "students.xlsx");
        var imported = Assert.IsType<OkObjectResult>(await controller.ImportStudents(first, studentFile, sender.Object,
            Options.Create(new SmtpOptions()), new ConfigurationBuilder().Build(), default));
        var report = JsonSerializer.SerializeToElement(imported.Value);
        Assert.Equal(1, report.GetProperty("created").GetInt32());
        Assert.Equal(2, report.GetProperty("errors").GetArrayLength());
        var student = await users.FindByEmailAsync("student@example.org");
        Assert.NotNull(student);
        Assert.Equal("00123", student.StudentNo);
        Assert.Equal("", student.FirstName);
        var change = new EditMemberRequest("First", "Last", "updated@example.org", null);
        Assert.IsType<NotFoundResult>(await controller.UpdateStudent(other, student.Id, change, default));
        Assert.IsType<NoContentResult>(await controller.UpdateStudent(first, student.Id, change, default));
        Assert.Equal("00123", student.StudentNo);
        Assert.IsType<ConflictObjectResult>(await controller.AddMember(other, new(change.Email, Roles.Role_Student, "DIFFERENT"), default));
        Assert.IsType<NoContentResult>(await controller.AddMember(other, new(change.Email, Roles.Role_Student, "00123"), default));
        Assert.IsType<ConflictObjectResult>(await controller.UpdateStudent(first, student.Id, change, default));
        Assert.IsType<NotFoundResult>(await controller.RemoveStudents(other, new([student.Id, tutor.Id]), default));
        Assert.IsType<NoContentResult>(await controller.RemoveStudents(first, new([student.Id, tutor.Id]), default));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == student.Id && r.CollegeId == other && r.Role == Roles.Role_Student));
        Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == tutor.Id && r.CollegeId == other && r.Role == Roles.Role_Tutor));
        sender.VerifyNoOtherCalls();
    }
}
