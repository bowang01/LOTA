using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LOTA.DataAccess.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261218010000_ExpectedAssessmentCount")]
public sealed class ExpectedAssessmentCount : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "Course", "TrimesterCourse" })
            migrationBuilder.AddColumn<int>("ExpectedAssessmentCount", table, nullable: false, defaultValue: 1);

        migrationBuilder.Sql("""
            UPDATE o SET ExpectedAssessmentCount = counts.Total
            FROM TrimesterCourse o JOIN (
                SELECT CollegeId, CourseOfferingId, COUNT(*) Total
                FROM Assessment GROUP BY CollegeId, CourseOfferingId
            ) counts ON counts.CollegeId = o.CollegeId AND counts.CourseOfferingId = o.Id;

            UPDATE c SET ExpectedAssessmentCount = counts.Total
            FROM Course c JOIN (
                SELECT CollegeId, CourseId, MAX(ExpectedAssessmentCount) Total
                FROM TrimesterCourse GROUP BY CollegeId, CourseId
            ) counts ON counts.CollegeId = c.CollegeId AND counts.CourseId = c.Id;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("ExpectedAssessmentCount", "TrimesterCourse");
        migrationBuilder.DropColumn("ExpectedAssessmentCount", "Course");
    }
}
