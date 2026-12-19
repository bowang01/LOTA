using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using ExcelDataReader;
using LOTA.Model;
using LOTA.Utility;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LOTAWeb.Controllers.Api;

public sealed partial class CollegeWorkspaceController
{
    [HttpPut("tutors/{userId}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> UpdateTutor(Guid collegeId, string userId, EditMemberRequest request, CancellationToken ct)
        => UpdateMember(collegeId, userId, Roles.Role_Tutor, request, ct);

    [HttpPut("students/{userId}")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> UpdateStudent(Guid collegeId, string userId, EditMemberRequest request, CancellationToken ct)
        => UpdateMember(collegeId, userId, Roles.Role_Student, request, ct);

    private async Task<IActionResult> UpdateMember(Guid collegeId, string userId, string memberRole, EditMemberRequest request, CancellationToken ct)
    {
        if (memberRole == Roles.Role_Tutor && (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)))
            return BadRequest(new { message = "Enter both names." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.BusinessMemberships.Where(m => m.CollegeId == collegeId && m.UserId == userId
            && m.IsActive && m.User.IsActive && m.Roles.Any(r => r.Role == memberRole))
            .Select(m => m.User).SingleOrDefaultAsync(ct);
        if (user == null) return NotFound();
        if (await db.CollegeMemberships.AnyAsync(m => m.UserId == userId && m.CollegeId != collegeId, ct)
            || await db.CollegeMembershipRoles.AnyAsync(r => r.UserId == userId && r.Role != memberRole, ct)
            || await db.UserRoles.AnyAsync(ur => ur.UserId == userId && db.Roles.Any(role => role.Id == ur.RoleId && role.Name != memberRole), ct))
            return Conflict(new { message = "Shared accounts cannot be edited by a college administrator." });

        var email = request.Email.Trim();
        var existing = await users.FindByEmailAsync(email);
        if (existing != null && existing.Id != userId) return Conflict(new { message = "Email is already in use." });
        var emailChanged = user.Email != email;
        user.FirstName = request.FirstName?.Trim() ?? "";
        user.LastName = request.LastName?.Trim() ?? "";
        user.UserName = user.Email = email;
        if (emailChanged && memberRole == Roles.Role_Tutor) user.TutorNo = email;
        if (!string.IsNullOrEmpty(request.Password))
        {
            user.MustChangePassword = true;
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var reset = await users.ResetPasswordAsync(user, token, request.Password);
            if (!reset.Succeeded) return BadRequest(new { message = string.Join(" ", reset.Errors.Select(e => e.Description)) });
        }
        var result = emailChanged ? await users.UpdateSecurityStampAsync(user) : await users.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("tutors/remove")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveTutors(Guid collegeId, RemoveMembersRequest request, CancellationToken ct)
        => RemoveMembers(collegeId, Roles.Role_Tutor, request, ct);

    [HttpPost("students/remove")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveStudents(Guid collegeId, RemoveMembersRequest request, CancellationToken ct)
        => RemoveMembers(collegeId, Roles.Role_Student, request, ct);

    private async Task<IActionResult> RemoveMembers(Guid collegeId, string memberRole, RemoveMembersRequest request, CancellationToken ct)
    {
        var ids = request.Ids.Distinct().ToArray();
        if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace)) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var roles = await db.CollegeMembershipRoles.Where(r => r.CollegeId == collegeId && r.Role == memberRole
            && ids.Contains(r.UserId)).ToListAsync(ct);
        if (roles.Count != ids.Length) return NotFound();
        if (memberRole == Roles.Role_Student && await db.StudentCourse.AnyAsync(e => e.CollegeId == collegeId
            && e.IsActive == true && ids.Contains(e.StudentId), ct))
            return Conflict(new { message = "Remove active enrolments first. No students were removed." });
        if (memberRole == Roles.Role_Tutor && await db.TrimesterCourse.AnyAsync(o => o.CollegeId == collegeId && o.IsActive == true
            && o.TutorId != null && ids.Contains(o.TutorId), ct))
            return Conflict(new { message = "Reassign active course offerings first. No tutors were removed." });
        db.CollegeMembershipRoles.RemoveRange(roles);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private static readonly string[] TutorHeaders = ["Surname", "FirstName", "Email"];
    private static readonly string[] StudentHeaders = ["StudentID", "FirstName", "SurName", "Email"];

    [HttpGet("tutors/template")]
    public IActionResult TutorTemplate(Guid collegeId) => MemberTemplate("Tutor", TutorHeaders);

    [HttpGet("students/template")]
    public IActionResult StudentTemplate(Guid collegeId) => MemberTemplate("Student", StudentHeaders);

    private IActionResult MemberTemplate(string member, string[] headers)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(member + " Template");
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        if (member == "Student") sheet.Column(1).Style.NumberFormat.Format = "@";
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns(1, headers.Length).Width = 30;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", member + "Template.xlsx");
    }

    [HttpPost("tutors/import")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    public Task<IActionResult> ImportTutors(Guid collegeId, IFormFile file, [FromServices] IEmailSender sender,
        [FromServices] IOptions<SmtpOptions> smtp, [FromServices] IConfiguration config, CancellationToken ct)
        => ImportMembers(collegeId, Roles.Role_Tutor, file, sender, smtp, config, ct);

    [HttpPost("students/import")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    public Task<IActionResult> ImportStudents(Guid collegeId, IFormFile file, [FromServices] IEmailSender sender,
        [FromServices] IOptions<SmtpOptions> smtp, [FromServices] IConfiguration config, CancellationToken ct)
        => ImportMembers(collegeId, Roles.Role_Student, file, sender, smtp, config, ct);

    private async Task<IActionResult> ImportMembers(Guid collegeId, string memberRole, IFormFile file,
        IEmailSender sender, IOptions<SmtpOptions> smtp, IConfiguration config, CancellationToken ct)
    {
        var student = memberRole == Roles.Role_Student;
        if (file.Length is 0 or > 5_000_000 || Path.GetExtension(file.FileName).ToLowerInvariant() is not (".xls" or ".xlsx"))
            return BadRequest(new { message = "Choose an .xls or .xlsx file up to 5 MB." });
        var errors = new List<string>();
        var rows = new List<(int Number, string Last, string First, string Email, string? StudentNo)>();
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            using var stream = file.OpenReadStream();
            using var reader = ExcelReaderFactory.CreateReader(stream);
            if (!reader.Read()) return BadRequest(new { message = "The first worksheet is empty." });
            string Cell(int column) => column < 0 ? "" : reader.GetValue(column)?.ToString()?.Trim() ?? "";
            var headers = Enumerable.Range(0, reader.FieldCount).Select(Cell).ToList();
            int Column(string name) => headers.FindIndex(h => h.Replace(" ", "").Equals(name, StringComparison.OrdinalIgnoreCase));
            var surname = Column("Surname");
            var firstName = Column("FirstName");
            var email = Column("Email");
            var studentId = student ? Column("StudentID") : -1;
            if (email < 0 || (student ? studentId < 0 : surname < 0 || firstName < 0))
                return BadRequest(new { message = student ? "Required columns: StudentID, Email." : "Required columns: Surname, FirstName, Email." });
            var number = 1;
            while (reader.Read())
            {
                ct.ThrowIfCancellationRequested();
                number++;
                var last = Cell(surname);
                var first = Cell(firstName);
                var address = Cell(email);
                var id = Cell(studentId);
                if (last.Length + first.Length + address.Length + id.Length == 0) continue;
                if (rows.Count + errors.Count >= 1000) return BadRequest(new { message = "Upload at most 1,000 records at a time." });
                if (student && id.Length is 0 or > 255)
                    errors.Add($"Row {number}: Enter a student ID up to 255 characters.");
                else if (address.Length > 256 || !new EmailAddressAttribute().IsValid(address))
                    errors.Add($"Row {number}: Enter a valid email.");
                else if (first.Length > 50 || last.Length > 50 || (!student && (first.Length == 0 || last.Length == 0)))
                    errors.Add($"Row {number}: Check names (up to 50 characters each).");
                else rows.Add((number, last, first, address, student ? id : null));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return BadRequest(new { message = "Unable to read the workbook. Check the file and remove password protection." });
        }
        if (rows.Count + errors.Count == 0) return BadRequest(new { message = "No rows found." });

        var origin = config["FrontendOrigin"]?.TrimEnd('/');
        var mailReady = sender is not VisitorEmailSender
            && !string.IsNullOrWhiteSpace(smtp.Value.Host) && !string.IsNullOrWhiteSpace(smtp.Value.UserName)
            && !string.IsNullOrWhiteSpace(origin);
        var warnings = new List<string>();
        var created = 0;
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "a1!";
            try
            {
                var result = await CreateMember(collegeId, new(row.Email, row.First, row.Last, password, memberRole, row.StudentNo), ct);
                if (result is not ObjectResult { StatusCode: 201 })
                {
                    errors.Add($"Row {row.Number}: " + (result is ConflictObjectResult
                        ? student ? "Student ID or email already exists." : "Email already exists. Use Assign existing account."
                        : "Check the email and account details."));
                    continue;
                }
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                errors.Add($"Row {row.Number}: Could not save account.");
                continue;
            }
            created++;
            if (!mailReady) continue;
            try
            {
                var user = await users.FindByEmailAsync(row.Email);
                var code = await users.GeneratePasswordResetTokenAsync(user!);
                var link = origin + "/Identity/Account/ResetPassword?code=" + WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                await sender.SendEmailAsync(row.Email, $"Set up your LOTA {memberRole} account",
                    $"<a href=\"{System.Net.WebUtility.HtmlEncode(link)}\">Set your LOTA password</a>");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                warnings.Add($"Row {row.Number}: Account created but invitation failed. Use Forgot your password or set a temporary password in Edit.");
            }
        }
        if (!mailReady && created > 0) warnings.Add("Email delivery is not configured. Set a temporary password in Edit for each new account.");
        return Ok(new { created, errors, warnings });
    }
}

public sealed record EditMemberRequest([MaxLength(50)] string? FirstName, [MaxLength(50)] string? LastName,
    [Required, EmailAddress, MaxLength(256)] string Email, string? Password);
public sealed record RemoveMembersRequest([Required] string[] Ids);
