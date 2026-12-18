using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;
using ClosedXML.Excel;
using ExcelDataReader;
using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

public sealed record CourseOutcomeInput(string? Id, [Required, MaxLength(50)] string LOName, [Required, MaxLength(255)] string Description);
public sealed record IdSelection([Required, MinLength(1)] string[] Ids);
public sealed record OfferingBatch([Required, MinLength(1)] List<CollegeOfferingRequest> Items);

internal static class CourseCatalog
{
    internal static async Task<object> List(IQueryable<Course> source, Guid collegeId, CancellationToken ct)
        => await source.AsNoTracking().Where(c => c.CollegeId == collegeId).OrderBy(c => c.CourseCode)
            .Select(c => new { c.Id, c.ExpectedAssessmentCount, c.CourseCode, c.CourseName, c.Description, c.IsActive,
                QualificationId = c.Qualification != null && c.Qualification.CollegeId == collegeId ? c.QualificationId : null,
                QualificationName = c.Qualification != null && c.Qualification.CollegeId == collegeId ? c.Qualification.QualificationName : null,
                Level = c.Qualification != null && c.Qualification.CollegeId == collegeId ? c.Qualification.Level : 0,
                Outcomes = c.LearningOutcomes.Where(lo => lo.CollegeId == collegeId).OrderBy(lo => lo.LOName)
                    .Select(lo => new { lo.Id, lo.LOName, lo.Description }).ToList()
            }).ToListAsync(ct);

    internal static async Task<string?> SetOutcomes(ApplicationDbContext db, Guid collegeId, string courseId,
        List<CourseOutcomeInput> inputs, CancellationToken ct)
    {
        if (inputs.Any(x => x == null || string.IsNullOrWhiteSpace(x.LOName) || string.IsNullOrWhiteSpace(x.Description))
            || inputs.Select(x => x.LOName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != inputs.Count)
            return "Provide a distinct name and description for every learning outcome.";
        var existing = await db.LearningOutcome.Where(lo => lo.CollegeId == collegeId && lo.CourseId == courseId)
            .ToDictionaryAsync(lo => lo.Id, ct);
        var retained = inputs.Where(x => x.Id != null).Select(x => x.Id!).ToArray();
        if (retained.Distinct().Count() != retained.Length || retained.Any(id => !existing.ContainsKey(id)))
            return "The outcome list is out of date. Reload the course.";
        var removed = existing.Keys.Except(retained).ToArray();
        if (removed.Length > 0 && await db.AssessmentLearningOutcome.AnyAsync(m => removed.Contains(m.LOId!), ct))
            return "A learning outcome used in an assessment cannot be removed.";
        db.LearningOutcome.RemoveRange(removed.Select(id => existing[id]));
        foreach (var input in inputs)
        {
            var outcome = input.Id == null ? new LearningOutcome { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
                CourseId = courseId, CreatedDate = DateTime.UtcNow } : existing[input.Id];
            outcome.LOName = input.LOName.Trim();
            outcome.Description = input.Description.Trim();
            outcome.UpdatedDate = DateTime.UtcNow;
            if (input.Id == null) db.LearningOutcome.Add(outcome);
        }
        return null;
    }
}

internal static class CourseSheet
{
    internal static FileContentResult Template(bool courses)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(courses ? "Courses" : "Students");
        sheet.Cell(1, 1).Value = courses ? "CourseName" : "StudentId";
        sheet.Cell(1, 2).Value = courses ? "CourseCode" : "Email";
        sheet.Columns(1, 2).Style.NumberFormat.Format = "@";
        if (courses) sheet.Cell(1, 3).Value = "NumberOfAssessments";
        sheet.Columns(1, courses ? 3 : 2).Width = 35;
        sheet.Row(1).Style.Font.Bold = true;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new FileContentResult(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
            { FileDownloadName = courses ? "CourseImportTemplate.xlsx" : "CourseStudents.xlsx" };
    }

    internal static List<(int Row, string First, string Second, string Count)> Read(IFormFile file, bool courses)
    {
        if (file.Length is 0 or > 5_000_000 || Path.GetExtension(file.FileName).ToLowerInvariant() is not (".xls" or ".xlsx"))
            throw new InvalidDataException("Select an Excel file up to 5 MB.");
        var rows = new List<(int, string, string, string)>();
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            using var stream = file.OpenReadStream();
            using var reader = ExcelReaderFactory.CreateReader(stream);
            if (!reader.Read()) throw new InvalidDataException("The first worksheet is empty.");
            string Cell(int column) => reader.GetValue(column)?.ToString()?.Trim() ?? "";
            var headers = Enumerable.Range(0, reader.FieldCount).Select(i => Cell(i).Replace(" ", "")).ToList();
            var first = headers.FindIndex(h => h.Equals(courses ? "CourseName" : "StudentId", StringComparison.OrdinalIgnoreCase));
            var second = headers.FindIndex(h => h.Equals(courses ? "CourseCode" : "Email", StringComparison.OrdinalIgnoreCase));
            if (first < 0 || second < 0) throw new InvalidDataException(courses ? "Expected CourseName and CourseCode." : "Expected StudentId and Email.");
            var count = headers.FindIndex(h => h.Equals("NumberOfAssessments", StringComparison.OrdinalIgnoreCase));
            if (courses && count < 0) throw new InvalidDataException("Expected NumberOfAssessments. Download the current course template.");
            while (reader.Read())
            {
                var a = Cell(first);
                var b = Cell(second);
                if (a.Length + b.Length == 0) continue;
                if (rows.Count >= 1000) throw new InvalidDataException("Upload at most 1,000 rows.");
                rows.Add((reader.Depth + 1, a, b, courses ? Cell(count) : ""));
            }
        }
        catch (Exception e) when (e is not InvalidDataException and not OperationCanceledException)
        {
            throw new InvalidDataException("Unable to read this Excel workbook.", e);
        }
        if (rows.Count == 0) throw new InvalidDataException("No data rows found.");
        return rows;
    }
}

public sealed partial class CollegeWorkspaceController
{
    [HttpGet("courses/template")]
    public IActionResult CourseTemplate(Guid collegeId) => CourseSheet.Template(true);

    [HttpPost("courses/import")]
    [ValidateAntiForgeryToken, RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> ImportCourses(Guid collegeId, [FromForm] string qualificationId, IFormFile file, CancellationToken ct)
    {
        List<(int Row, string First, string Second, string Count)> rows;
        try { rows = CourseSheet.Read(file, true); }
        catch (InvalidDataException e) { return BadRequest(new { message = e.Message }); }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Qualification.AnyAsync(q => q.Id == qualificationId && q.CollegeId == collegeId && q.IsActive, ct)) return NotFound();
        var codes = (await db.Course.Where(c => c.CollegeId == collegeId).Select(c => c.CourseCode).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        foreach (var (row, name, code, planned) in rows)
        {
            if (name.Length is 0 or > 100 || code.Length is 0 or > 50) errors.Add($"Row {row}: Check course name and code.");
            else if (!int.TryParse(planned, out var count) || count < 1) errors.Add($"Row {row}: Enter a positive whole number of assessments.");
            else if (!codes.Add(code)) errors.Add($"Row {row}: Course code already exists.");
            else db.Course.Add(new Course { Id = Guid.NewGuid().ToString(), CollegeId = collegeId, CourseName = name,
                ExpectedAssessmentCount = count, CourseCode = code, Description = "", QualificationId = qualificationId, IsActive = true,
                CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { created = rows.Count - errors.Count, errors });
    }

    [HttpPost("courses/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCourses(Guid collegeId, IdSelection selection, CancellationToken ct)
    {
        var ids = selection.Ids.Distinct().ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var courses = db.Course.Where(c => c.CollegeId == collegeId && ids.Contains(c.Id));
        if (await courses.CountAsync(ct) != ids.Length) return NotFound();
        var outcomes = db.LearningOutcome.Where(lo => ids.Contains(lo.CourseId));
        if (await db.TrimesterCourse.AnyAsync(o => ids.Contains(o.CourseId), ct)
            || await outcomes.AnyAsync(lo => lo.CollegeId != collegeId || lo.AssessmentLearningOutcomes.Any(), ct))
            return Conflict(new { message = "Remove linked offerings and assessment mappings first. No courses were deleted." });
        await outcomes.Where(lo => lo.CollegeId == collegeId).ExecuteDeleteAsync(ct);
        await courses.ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("offerings/batch")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOfferings(Guid collegeId, OfferingBatch batch, CancellationToken ct)
    {
        if (batch.Items.Any(x => x == null) || batch.Items.Select(x => x.CourseId).Distinct().Count() != batch.Items.Count
            || batch.Items.Select(x => x.TrimesterId).Distinct().Count() != 1)
            return BadRequest(new { message = "Choose distinct courses in one trimester." });
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        foreach (var item in batch.Items)
        {
            var invalid = await ValidateOffering(collegeId, item, null, ct);
            if (invalid != null) return invalid;
        }
        foreach (var item in batch.Items)
            db.TrimesterCourse.Add(new TrimesterCourse { Id = Guid.NewGuid().ToString(), CollegeId = collegeId,
                ExpectedAssessmentCount = await PlannedCount(collegeId, item.CourseId, ct),
                CourseId = item.CourseId, TrimesterId = item.TrimesterId, TutorId = string.IsNullOrWhiteSpace(item.TutorId) ? null : item.TutorId,
                RegistrationDate = DateTime.UtcNow, CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow, IsActive = true });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpDelete("offerings/{offeringId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOffering(Guid collegeId, string offeringId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var offering = db.TrimesterCourse.Where(o => o.Id == offeringId && o.CollegeId == collegeId && o.Trimester.CollegeId == collegeId && o.Course.CollegeId == collegeId);
        if (!await offering.AnyAsync(ct)) return NotFound();
        var error = await DeleteOfferingData(collegeId, offering, [], ct);
        if (error != null) return error;
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
