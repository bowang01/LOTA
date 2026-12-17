using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LOTA.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddCollegeUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrimesterCourse_CollegeId",
                table: "TrimesterCourse");

            migrationBuilder.DropIndex(
                name: "IX_Trimester_CollegeId",
                table: "Trimester");

            migrationBuilder.DropIndex(
                name: "IX_StudentCourse_CollegeId",
                table: "StudentCourse");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessmentScore_CollegeId",
                table: "StudentAssessmentScore");

            migrationBuilder.DropIndex(
                name: "IX_QualificationType_CollegeId",
                table: "QualificationType");

            migrationBuilder.DropIndex(
                name: "IX_Qualification_CollegeId",
                table: "Qualification");

            migrationBuilder.DropIndex(
                name: "IX_Course_CollegeId",
                table: "Course");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentType_CollegeId",
                table: "AssessmentType");

            migrationBuilder.CreateIndex(
                name: "IX_TrimesterCourse_CollegeId_CourseId_TrimesterId",
                table: "TrimesterCourse",
                columns: new[] { "CollegeId", "CourseId", "TrimesterId" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Trimester_CollegeId_AcademicYear_TrimesterNumber",
                table: "Trimester",
                columns: new[] { "CollegeId", "AcademicYear", "TrimesterNumber" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourse_CollegeId_CourseOfferingId_StudentId",
                table: "StudentCourse",
                columns: new[] { "CollegeId", "CourseOfferingId", "StudentId" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessmentScore_CollegeId_AssessmentId_StudentId",
                table: "StudentAssessmentScore",
                columns: new[] { "CollegeId", "AssessmentId", "StudentId" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QualificationType_CollegeId_QualificationTypeName",
                table: "QualificationType",
                columns: new[] { "CollegeId", "QualificationTypeName" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Qualification_CollegeId_QualificationName",
                table: "Qualification",
                columns: new[] { "CollegeId", "QualificationName" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Course_CollegeId_CourseCode",
                table: "Course",
                columns: new[] { "CollegeId", "CourseCode" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentType_CollegeId_AssessmentTypeName",
                table: "AssessmentType",
                columns: new[] { "CollegeId", "AssessmentTypeName" },
                unique: true,
                filter: "[CollegeId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrimesterCourse_CollegeId_CourseId_TrimesterId",
                table: "TrimesterCourse");

            migrationBuilder.DropIndex(
                name: "IX_Trimester_CollegeId_AcademicYear_TrimesterNumber",
                table: "Trimester");

            migrationBuilder.DropIndex(
                name: "IX_StudentCourse_CollegeId_CourseOfferingId_StudentId",
                table: "StudentCourse");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessmentScore_CollegeId_AssessmentId_StudentId",
                table: "StudentAssessmentScore");

            migrationBuilder.DropIndex(
                name: "IX_QualificationType_CollegeId_QualificationTypeName",
                table: "QualificationType");

            migrationBuilder.DropIndex(
                name: "IX_Qualification_CollegeId_QualificationName",
                table: "Qualification");

            migrationBuilder.DropIndex(
                name: "IX_Course_CollegeId_CourseCode",
                table: "Course");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentType_CollegeId_AssessmentTypeName",
                table: "AssessmentType");

            migrationBuilder.CreateIndex(
                name: "IX_TrimesterCourse_CollegeId",
                table: "TrimesterCourse",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Trimester_CollegeId",
                table: "Trimester",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourse_CollegeId",
                table: "StudentCourse",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessmentScore_CollegeId",
                table: "StudentAssessmentScore",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_QualificationType_CollegeId",
                table: "QualificationType",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Qualification_CollegeId",
                table: "Qualification",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Course_CollegeId",
                table: "Course",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentType_CollegeId",
                table: "AssessmentType",
                column: "CollegeId");
        }
    }
}
