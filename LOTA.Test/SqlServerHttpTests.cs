using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LOTA.Test;

// Opt in with LOTA_TEST_SQL_PASSWORD. Only a newly generated local test database is touched.
public sealed class SqlServerHttpTests
{
    [SqlServerFact]
    public async Task RealHttpAndSqlServerEnforceCollegeAndGradingRules()
    {
        var password = Environment.GetEnvironmentVariable("LOTA_TEST_SQL_PASSWORD");
        Assert.False(string.IsNullOrEmpty(password));
        var database = "LOTA_Test_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder { DataSource = "127.0.0.1,1433", InitialCatalog = database,
            UserID = "sa", Password = password, TrustServerCertificate = true, MultipleActiveResultSets = true }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
        await using var db = new ApplicationDbContext(options);
        Process? server = null;
        try
        {
            await db.Database.MigrateAsync();
            var a = Guid.NewGuid(); var b = Guid.NewGuid();
            db.Colleges.AddRange(new College { Id = a, Code = "AA", Name = "Alpha", IsActive = true },
                new College { Id = b, Code = "BB", Name = "Beta", IsActive = true });
            var admin = User("admin", "admin@example.test");
            var student = User("student", "student@example.test");
            var other = User("other", "other@example.test");
            db.Users.AddRange(admin, student, other);
            db.CollegeMemberships.AddRange(new CollegeMembership { CollegeId = a, UserId = admin.Id },
                new CollegeMembership { CollegeId = a, UserId = student.Id },
                new CollegeMembership { CollegeId = b, UserId = admin.Id },
                new CollegeMembership { CollegeId = b, UserId = other.Id });
            db.CollegeMembershipRoles.AddRange(new CollegeMembershipRole { CollegeId = a, UserId = admin.Id, Role = "Admin" },
                new CollegeMembershipRole { CollegeId = a, UserId = student.Id, Role = "Student" },
                new CollegeMembershipRole { CollegeId = b, UserId = admin.Id, Role = "Student" },
                new CollegeMembershipRole { CollegeId = b, UserId = other.Id, Role = "Student" });
            db.Course.AddRange(new Course { Id = "ca", CollegeId = a, CourseCode = "TEST", CourseName = "Alpha course", Description = "", ExpectedAssessmentCount = 3 },
                new Course { Id = "cb", CollegeId = b, CourseCode = "TEST", CourseName = "Beta course", Description = "" });
            db.Trimester.Add(new Trimester { Id = "term", CollegeId = a, AcademicYear = 2026, TrimesterNumber = 1 });
            db.TrimesterCourse.Add(new TrimesterCourse { Id = "offering", CollegeId = a, CourseId = "ca", TrimesterId = "term", ExpectedAssessmentCount = 3 });
            db.StudentCourse.Add(new StudentCourse { Id = "enrol", CollegeId = a, StudentId = student.Id, CourseOfferingId = "offering", TrimesterId = "term" });
            db.LearningOutcome.Add(new LearningOutcome { Id = "lo", CollegeId = a, CourseId = "ca", LOName = "LO", Description = "Outcome" });
            db.AssessmentType.Add(new AssessmentType { Id = "type", CollegeId = a, AssessmentTypeName = "Test" });
            for (int i = 1; i <= 3; i++)
            {
                db.Assessment.Add(new Assessment { Id = "a" + i, CollegeId = a, CourseOfferingId = "offering", TrimesterId = "term",
                    AssessmentTypeId = "type", AssessmentName = "Assessment " + i, Score = 100, Weight = 30, IsActive = true });
                db.AssessmentLearningOutcome.Add(new AssessmentLearningOutcome { Id = "m" + i, CollegeId = a, AssessmentId = "a" + i, LOId = "lo", Score = 100 });
            }
            await db.SaveChangesAsync();
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
            var webRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../LOTAWeb"));
            var dll = Path.Combine(webRoot, "bin", "Debug", "net8.0", "LOTAWeb.dll");
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = webRoot, UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add(dll);
            start.Environment["ConnectionStrings__DefaultConnection"] = connection;
            start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["Visitor__Enabled"] = "true";
            start.Environment["ADMIN_EMAIL"] = "root@example.test";
            start.Environment["ADMIN_PASSWORD"] = "TestOnly!234";
            start.Environment["Admin_Email"] = "root@example.test";
            start.Environment["Admin_Password"] = "TestOnly!234";
            server = Process.Start(start)!;
            using var client = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
                { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            for (var i = 0; ; i++)
            {
                try { if ((await client.GetAsync("/api/auth/csrf")).IsSuccessStatusCode) break; }
                catch (HttpRequestException) when (i < 40) { }
                if (i >= 40 || server.HasExited) throw new Exception("Test server did not start.");
                await Task.Delay(500);
            }
            await Login(client, "admin@example.test");
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/colleges/{a}/workspace/courses")).StatusCode);
            await CheckVisitorIsolation(client, a);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/colleges/{b}/workspace/courses")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/colleges/{a}/workspace/courses/cb",
                new { name = "Cross", code = "TEST", qualificationId = "none", expectedAssessmentCount = 1 })).StatusCode);
            Assert.Equal("Beta course", await db.Course.Where(c => c.Id == "cb").Select(c => c.CourseName).SingleAsync());
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(
                $"/api/colleges/{a}/assessments/a1/scores/batch",
                new { rows = new[] { new { studentId = "student", scores = new[] { new { mappingId = "m1", score = 40 } } },
                    new { studentId = "other", scores = new[] { new { mappingId = "m1", score = 50 } } } } })).StatusCode);
            Assert.False(await db.StudentAssessmentScore.AnyAsync(s => s.StudentId == "student" && s.AssessmentId == "a1"));
            db.StudentCourse.Add(new StudentCourse { Id = "bad-enrol", CollegeId = b, StudentId = other.Id, CourseOfferingId = "offering", TrimesterId = "term" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            var retake = $"/api/colleges/{a}/offerings/offering/results/students/student/retakes";
            async Task<HttpResponseMessage> Retake(decimal score) => await client.PostAsJsonAsync(retake,
                new { outcomeId = "lo", scores = new[] { new { mappingId = "m1", score } } });
            Assert.Equal(HttpStatusCode.Conflict, (await Retake(70)).StatusCode);
            async Task<HttpResponseMessage> Score(int assessment, decimal score) => await client.PutAsJsonAsync(
                $"/api/colleges/{a}/assessments/a{assessment}/scores/students/student",
                new { scores = new[] { new { mappingId = "m" + assessment, score } } });
            Assert.Equal(HttpStatusCode.NoContent, (await Score(1, 40)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Score(3, 80)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Retake(70)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(
                $"/api/colleges/{a}/assessments/a2/scores/students/student/attendance", new { notAttended = true })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Retake(70)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Retake(90)).StatusCode);
            db.ChangeTracker.Clear();
            Assert.Equal(90, await db.StudentLOScore.Where(s => s.IsActive && s.AssessmentLearningOutcomeId == "m1").Select(s => s.Score).SingleAsync());
            Assert.Equal(40, await db.StudentAssessmentScore.Where(s => s.AssessmentId == "a1").Select(s => s.TotalScore).SingleAsync());
            using var studentClient = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = client.BaseAddress };
            await Login(studentClient, "student@example.test");
            var result = await studentClient.GetStringAsync($"/api/colleges/{a}/student/results");
            Assert.Contains("NotAttended", result);
            Assert.Contains("\"score\": 90", result);
            Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync($"/api/colleges/{a}/workspace/courses")).StatusCode);
            using var super = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = client.BaseAddress };
            await Login(super, "root@example.test");
            Assert.Equal(HttpStatusCode.OK, (await super.GetAsync("/api/school/colleges")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await super.GetAsync($"/api/colleges/{a}/workspace/courses")).StatusCode);
            var browser = new ProcessStartInfo("node") { WorkingDirectory = Path.GetFullPath(Path.Combine(webRoot, "../frontend")), UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            browser.ArgumentList.Add("tests/live-results.mjs");
            browser.Environment["LOTA_TEST_SERVER"] = client.BaseAddress!.ToString().TrimEnd('/');
            using var browserProcess = Process.Start(browser)!;
            var browserError = browserProcess.StandardError.ReadToEndAsync();
            await browserProcess.WaitForExitAsync();
            Assert.True(browserProcess.ExitCode == 0, await browserError);
            db.CollegeMembershipRoles.Remove(await db.CollegeMembershipRoles.SingleAsync(r => r.CollegeId == a && r.UserId == admin.Id && r.Role == "Admin"));
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/colleges/{a}/workspace/courses")).StatusCode);
            var college = await db.Colleges.SingleAsync(c => c.Id == a);
            college.IsActive = false;
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync($"/api/colleges/{a}/student/results")).StatusCode);

            // Expire the visitor seed in this test catalog and let startup restore it.
            await db.Database.ExecuteSqlRawAsync("""
                UPDATE [lota_visitor].[Colleges] SET [Name] = N'Changed by a visitor';
                UPDATE [lota_visitor].[SeedState] SET [SeedDate] = '2000-01-01';
                """);
            server.Kill(true);
            await server.WaitForExitAsync();
            server.Dispose();
            server = Process.Start(start)!;
            await CheckVisitorIsolation(client, a);
            Assert.False(await db.Colleges.Where(c => c.Id == a).Select(c => c.IsActive).SingleAsync());
            Assert.Equal("Alpha course", await db.Course.Where(c => c.Id == "ca").Select(c => c.CourseName).SingleAsync());
            Assert.True(await db.Users.AnyAsync(u => u.Id == "admin"));
        }
        finally
        {
            if (server is { HasExited: false }) { server.Kill(true); await server.WaitForExitAsync(); }
            server?.Dispose();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static async Task CheckVisitorIsolation(HttpClient regular, Guid regularCollege)
    {
        using var visitor = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
            { BaseAddress = regular.BaseAddress };
        var csrfPath = "/visitor/api/auth/csrf";
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var response = await visitor.GetAsync(csrfPath);
                if (response.IsSuccessStatusCode) break;
                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            }
            catch (HttpRequestException) when (attempt < 60) { }
            Assert.True(attempt < 60, "Visitor schema did not become ready.");
            await Task.Delay(500);
        }

        var csrf = await visitor.GetFromJsonAsync<JsonElement>(csrfPath);
        visitor.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostAsJsonAsync("/visitor/api/auth/login",
            new { email = "admin@example.test", password = "TestOnly!234" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsJsonAsync("/visitor/api/auth/login",
            new { email = "admin@visitor.lota.test", password = VisitorDataSeeder.Password })).StatusCode);
        var colleges = await visitor.GetFromJsonAsync<JsonElement>("/visitor/api/colleges");
        var demo = Assert.Single(colleges.EnumerateArray());
        Assert.Equal("Demo College", demo.GetProperty("name").GetString());
        var demoCollege = demo.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/visitor/api/colleges/{demoCollege}/workspace/courses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await visitor.GetAsync($"/visitor/api/colleges/{regularCollege}/workspace/courses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await regular.GetAsync("/visitor/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await regular.GetAsync($"/api/colleges/{demoCollege}/workspace/courses")).StatusCode);
    }

    private static ApplicationUser User(string id, string email)
    {
        var user = new ApplicationUser { Id = id, UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
            NormalizedEmail = email.ToUpperInvariant(), EmailConfirmed = true, FirstName = id, LastName = "Test", SecurityStamp = Guid.NewGuid().ToString() };
        user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, "TestOnly!234");
        return user;
    }

    private static async Task Login(HttpClient client, string email)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "TestOnly!234", rememberMe = false });
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LOTA_TEST_SQL_PASSWORD")))
            Skip = "Set LOTA_TEST_SQL_PASSWORD to run the isolated SQL Server HTTP integration test.";
    }
}
