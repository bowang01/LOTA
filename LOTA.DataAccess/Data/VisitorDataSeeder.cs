using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LOTA.DataAccess.Data;

public static class VisitorDataSeeder
{
    public const string Password = "VisitorDemo!2026";

    private static readonly (string Name, string Outcome1, string Outcome2)[] Courses =
    [
        ("Introduction to Computing", "Explain computing concepts", "Use digital tools effectively"),
        ("Web Development", "Build an accessible web page", "Validate form input"),
        ("Database Fundamentals", "Design a relational schema", "Write SQL queries"),
        ("Software Testing", "Design test cases", "Evaluate test results"),
        ("Programming Fundamentals", "Implement control flow", "Debug a program"),
        ("Cloud Operations", "Deploy a service", "Read operational metrics"),
        ("Data Visualisation", "Choose suitable charts", "Communicate findings"),
        ("Applied Statistics", "Summarise a dataset", "Interpret uncertainty"),
        ("User Experience Design", "Plan user interviews", "Evaluate a prototype"),
        ("Digital Accessibility", "Audit keyboard access", "Improve form labels"),
        ("Interactive Prototyping", "Build a prototype", "Document design choices"),
        ("Legacy Digital Media", "Prepare media assets", "Compare file formats")
    ];

    private enum Result { Passed, BelowThreshold, Pending, Absent, Retake, Unmarked, RepeatFailure }

    // Keep a fixed academic calendar so the demo always opens on a populated trimester.
    private const int AcademicYear = 2026;
    private static readonly int[] OutcomeCounts = [2, 3, 1, 4, 5, 2, 3, 1, 2, 4, 5, 1];

    public static async Task SeedAsync(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        if (await db.Colleges.AnyAsync() || await db.Users.AnyAsync())
            throw new InvalidOperationException("Visitor seed requires an empty schema.");
        var college = new College { Id = Guid.NewGuid(), Code = "IT", Name = "Demo College" };
        db.Colleges.Add(college);
        await db.SaveChangesAsync();

        await AddMemberAsync("admin", "Demo", "Admin", "Admin");
        var tutors = new List<string> { await AddMemberAsync("tutor", "Demo", "Tutor", "Tutor", "DEMO-T01") };
        var students = new List<string> { await AddMemberAsync("student", "Demo", "Student", "Student", "DEMO-S01") };
        foreach (var (first, last, number) in new[] { ("Mira", "Stone", 2), ("Rowan", "Reed", 3), ("Talia", "Brook", 4) })
            tutors.Add(await AddMemberAsync($"tutor{number}", first, last, "Tutor", $"DEMO-T{number:D2}", active: number != 4));

        string[] firstNames = ["Ari", "Blair", "Casey", "Dara", "Ellis", "Frankie", "Harper", "Jules", "Kai", "Linden", "Micah", "Noa"];
        for (var i = 2; i <= 24; i++)
        {
            var lastName = i <= 13 ? "River" : "Vale";
            students.Add(await AddMemberAsync($"student{i}", firstNames[(i - 2) % firstNames.Length], lastName,
                "Student", $"DEMO-S{i:D2}", active: i < 23));
        }

        db.QualificationType.Add(new QualificationType { Id = "demo-qualification-type", CollegeId = college.Id, QualificationTypeName = "Demo Programme" });
        foreach (var (key, name, level, active) in new[]
        {
            ("computing", "Certificate in Computing", 4, true),
            ("data", "Diploma in Applied Data", 5, true),
            ("design", "Diploma in Digital Design", 5, true),
            ("legacy", "Certificate in Legacy Media", 4, false)
        })
            db.Qualification.Add(new Qualification { Id = "demo-" + key, CollegeId = college.Id, QualificationName = name,
                QualificationTypeId = "demo-qualification-type", Level = level, IsActive = active });

        var terms = new[] { (AcademicYear - 1, 3), (AcademicYear, 1), (AcademicYear, 2), (AcademicYear, 3), (AcademicYear - 2, 3) };
        for (var i = 0; i < terms.Length; i++)
            db.Trimester.Add(new Trimester { Id = $"demo-term-{i}", CollegeId = college.Id,
                AcademicYear = terms[i].Item1, TrimesterNumber = terms[i].Item2, IsActive = terms[i].Item1 == AcademicYear });

        string[] types = ["Knowledge Check", "Practical Project", "Portfolio"];
        for (var i = 0; i < types.Length; i++)
            db.AssessmentType.Add(new AssessmentType { Id = $"demo-type-{i}", CollegeId = college.Id, AssessmentTypeName = types[i] });

        for (var i = 0; i < Courses.Length; i++)
        {
            var (name, firstOutcome, secondOutcome) = Courses[i];
            var code = $"DEMO{101 + i}";
            var qualification = i switch { < 6 => "computing", < 8 => "data", < 11 => "design", _ => "legacy" };
            db.Course.Add(new Course { Id = code, CollegeId = college.Id, CourseCode = code, CourseName = name,
                Description = $"{firstOutcome}. {secondOutcome}.", QualificationId = "demo-" + qualification,
                IsActive = i != 11, ExpectedAssessmentCount = 3 });
            string[] descriptions = [firstOutcome, secondOutcome, "Apply the method to a practical scenario",
                "Evaluate the quality of the result", "Explain and justify the approach"];
            for (var lo = 1; lo <= OutcomeCounts[i]; lo++)
                db.LearningOutcome.Add(new LearningOutcome { Id = $"{code}-lo{lo}", CollegeId = college.Id,
                    CourseId = code, LOName = $"LO{lo}", Description = descriptions[lo - 1] });
        }

        var offerings = new (int Course, int Term, int? Tutor, Result StudentResult, int Assessments)[]
        {
            (0, 1, 0, Result.Passed, 3), (1, 1, 0, Result.Retake, 3), (2, 2, 0, Result.Absent, 3),
            (3, 2, 0, Result.Pending, 2), (4, 3, 0, Result.RepeatFailure, 3),
            (0, 2, 1, Result.Pending, 3), (1, 3, 1, Result.Pending, 3), (5, 3, 1, Result.Pending, 2),
            (6, 1, 2, Result.Pending, 3), (7, 2, 2, Result.BelowThreshold, 3), (8, 2, 2, Result.Pending, 3),
            (9, 3, 0, Result.Unmarked, 3), (10, 3, null, Result.Unmarked, 0), (11, 0, 3, Result.Pending, 3),
            (0, 4, 3, Result.Pending, 3)
        };
        for (var i = 0; i < offerings.Length; i++)
        {
            var (course, term, tutor, studentResult, assessmentCount) = offerings[i];
            var code = $"DEMO{101 + course}";
            var offering = $"{code}-term-{term}";
            var trimester = $"demo-term-{term}";
            var active = terms[term].Item1 == AcademicYear;
            var outcomeCount = OutcomeCounts[course];
            var maxima = Enumerable.Range(0, outcomeCount).Select(lo => 100 / outcomeCount + (lo < 100 % outcomeCount ? 1 : 0)).ToArray();
            db.TrimesterCourse.Add(new TrimesterCourse { Id = offering, CollegeId = college.Id, CourseId = code,
                TrimesterId = trimester, TutorId = tutor is int tutorIndex ? tutors[tutorIndex] : null,
                IsActive = active, ExpectedAssessmentCount = 3 });

            var roster = Enumerable.Range(0, 8).Select(n => 1 + (i * 3 + n) % 21).ToList();
            if (i < 5 || course == 7) roster.Insert(0, 0);
            if (assessmentCount == 0) roster.Clear();
            foreach (var index in roster)
                db.StudentCourse.Add(new StudentCourse { Id = $"{offering}-s{index}", CollegeId = college.Id,
                    StudentId = students[index], CourseOfferingId = offering, TrimesterId = trimester, IsActive = active });

            for (var a = 0; a < assessmentCount; a++)
            {
                var assessment = $"{offering}-a{a + 1}";
                db.Assessment.Add(new Assessment { Id = assessment, CollegeId = college.Id,
                    AssessmentName = types[a], AssessmentTypeId = $"demo-type-{a}", CourseOfferingId = offering,
                    TrimesterId = trimester, Weight = a == 0 ? 20 : 40, Score = 100, IsActive = active });
                for (var lo = 0; lo < maxima.Length; lo++)
                    db.AssessmentLearningOutcome.Add(new AssessmentLearningOutcome { Id = $"{assessment}-lo{lo + 1}",
                        CollegeId = college.Id, AssessmentId = assessment, LOId = $"{code}-lo{lo + 1}", Score = maxima[lo] });
                foreach (var index in roster)
                {
                    var result = index == 0 || studentResult == Result.Unmarked ? studentResult : (Result)((index + i) % 5);
                    AddScore(assessment, a, index, result, maxima);
                }
            }
        }
        await db.SaveChangesAsync();

        async Task<string> AddMemberAsync(string emailPrefix, string firstName, string lastName, string role,
            string? number = null, bool active = true)
        {
            var email = $"{emailPrefix}@visitor.lota.test";
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true,
                FirstName = firstName, LastName = lastName, IsActive = active,
                StudentNo = role == "Student" ? number : null, TutorNo = role == "Tutor" ? number : null };
            var result = emailPrefix is "admin" or "tutor" or "student"
                ? await users.CreateAsync(user, Password) : await users.CreateAsync(user);
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
            db.CollegeMemberships.Add(new CollegeMembership { CollegeId = college.Id, UserId = user.Id, IsActive = active });
            db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = college.Id, UserId = user.Id, Role = role });
            return user.Id;
        }

        void AddScore(string assessment, int assessmentIndex, int studentIndex, Result result, int[] maxima)
        {
            if (result == Result.Unmarked || result == Result.Pending && assessmentIndex > 0) return;
            var scoreId = $"{assessment}-s{studentIndex}";
            var absent = result == Result.Absent && assessmentIndex == 1;
            var retake = result == Result.Retake && assessmentIndex == 0 && maxima.Length > 1;
            var firstOutcomeFailed = retake || result == Result.RepeatFailure && assessmentIndex < 2;
            var marks = maxima.Select((maximum, lo) =>
            {
                var percent = result == Result.BelowThreshold ? 38 : lo == 0 && firstOutcomeFailed
                    ? 38 : 72 + (studentIndex + assessmentIndex + lo * 3) % 16;
                return decimal.Round(maximum * percent / 100m, 2);
            }).ToArray();
            db.StudentAssessmentScore.Add(new StudentAssessmentScore { Id = scoreId, CollegeId = college.Id,
                StudentId = students[studentIndex], AssessmentId = assessment, TotalScore = absent ? 0 : marks.Sum(),
                Status = absent ? "NotAttended" : null });
            if (absent) return;

            for (var lo = 0; lo < marks.Length; lo++)
                db.StudentLOScore.Add(new StudentLOScore { Id = $"{scoreId}-lo{lo + 1}", CollegeId = college.Id,
                    StudentAssessmentScoreId = scoreId, AssessmentLearningOutcomeId = $"{assessment}-lo{lo + 1}",
                    Score = marks[lo], IsActive = !retake || lo != 0 });
            if (retake)
                db.StudentLOScore.Add(new StudentLOScore { Id = scoreId + "-retake", CollegeId = college.Id,
                    StudentAssessmentScoreId = scoreId, AssessmentLearningOutcomeId = assessment + "-lo1", Score = maxima[0] * .7m,
                    IsRetake = true, RetakeDate = new DateTime(AcademicYear, 6, 15, 0, 0, 0, DateTimeKind.Utc) });
        }
    }
}
