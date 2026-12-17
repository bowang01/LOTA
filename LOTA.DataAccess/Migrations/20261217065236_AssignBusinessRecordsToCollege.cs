using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LOTA.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AssignBusinessRecordsToCollege : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "TrimesterCourse",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "Trimester",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "StudentLOScore",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "StudentCourse",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "StudentAssessmentScore",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "QualificationType",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "Qualification",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "LearningOutcome",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "Course",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "AssessmentType",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "AssessmentLearningOutcome",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollegeId",
                table: "Assessment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("""
                DECLARE @collegeId uniqueidentifier = (SELECT [Id] FROM [Colleges] WHERE [Code] = N'IT' AND [Name] = N'it school');
                IF @collegeId IS NULL THROW 50001, 'The IT college must exist before business ownership migration.', 1;
                UPDATE [Assessment] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [AssessmentType] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [AssessmentLearningOutcome] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [Course] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [LearningOutcome] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [Qualification] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [QualificationType] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [StudentCourse] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [StudentAssessmentScore] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [StudentLOScore] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [Trimester] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                UPDATE [TrimesterCourse] SET [CollegeId] = @collegeId WHERE [CollegeId] IS NULL;
                """);
            migrationBuilder.CreateIndex(
                name: "IX_TrimesterCourse_CollegeId",
                table: "TrimesterCourse",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Trimester_CollegeId",
                table: "Trimester",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentLOScore_CollegeId",
                table: "StudentLOScore",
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
                name: "IX_LearningOutcome_CollegeId",
                table: "LearningOutcome",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Course_CollegeId",
                table: "Course",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentType_CollegeId",
                table: "AssessmentType",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentLearningOutcome_CollegeId",
                table: "AssessmentLearningOutcome",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessment_CollegeId",
                table: "Assessment",
                column: "CollegeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assessment_Colleges_CollegeId",
                table: "Assessment",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AssessmentLearningOutcome_Colleges_CollegeId",
                table: "AssessmentLearningOutcome",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AssessmentType_Colleges_CollegeId",
                table: "AssessmentType",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Course_Colleges_CollegeId",
                table: "Course",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LearningOutcome_Colleges_CollegeId",
                table: "LearningOutcome",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Qualification_Colleges_CollegeId",
                table: "Qualification",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_QualificationType_Colleges_CollegeId",
                table: "QualificationType",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentAssessmentScore_Colleges_CollegeId",
                table: "StudentAssessmentScore",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentCourse_Colleges_CollegeId",
                table: "StudentCourse",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentLOScore_Colleges_CollegeId",
                table: "StudentLOScore",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Trimester_Colleges_CollegeId",
                table: "Trimester",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TrimesterCourse_Colleges_CollegeId",
                table: "TrimesterCourse",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assessment_Colleges_CollegeId",
                table: "Assessment");

            migrationBuilder.DropForeignKey(
                name: "FK_AssessmentLearningOutcome_Colleges_CollegeId",
                table: "AssessmentLearningOutcome");

            migrationBuilder.DropForeignKey(
                name: "FK_AssessmentType_Colleges_CollegeId",
                table: "AssessmentType");

            migrationBuilder.DropForeignKey(
                name: "FK_Course_Colleges_CollegeId",
                table: "Course");

            migrationBuilder.DropForeignKey(
                name: "FK_LearningOutcome_Colleges_CollegeId",
                table: "LearningOutcome");

            migrationBuilder.DropForeignKey(
                name: "FK_Qualification_Colleges_CollegeId",
                table: "Qualification");

            migrationBuilder.DropForeignKey(
                name: "FK_QualificationType_Colleges_CollegeId",
                table: "QualificationType");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentAssessmentScore_Colleges_CollegeId",
                table: "StudentAssessmentScore");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentCourse_Colleges_CollegeId",
                table: "StudentCourse");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentLOScore_Colleges_CollegeId",
                table: "StudentLOScore");

            migrationBuilder.DropForeignKey(
                name: "FK_Trimester_Colleges_CollegeId",
                table: "Trimester");

            migrationBuilder.DropForeignKey(
                name: "FK_TrimesterCourse_Colleges_CollegeId",
                table: "TrimesterCourse");

            migrationBuilder.DropIndex(
                name: "IX_TrimesterCourse_CollegeId",
                table: "TrimesterCourse");

            migrationBuilder.DropIndex(
                name: "IX_Trimester_CollegeId",
                table: "Trimester");

            migrationBuilder.DropIndex(
                name: "IX_StudentLOScore_CollegeId",
                table: "StudentLOScore");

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
                name: "IX_LearningOutcome_CollegeId",
                table: "LearningOutcome");

            migrationBuilder.DropIndex(
                name: "IX_Course_CollegeId",
                table: "Course");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentType_CollegeId",
                table: "AssessmentType");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentLearningOutcome_CollegeId",
                table: "AssessmentLearningOutcome");

            migrationBuilder.DropIndex(
                name: "IX_Assessment_CollegeId",
                table: "Assessment");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "TrimesterCourse");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Trimester");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "StudentLOScore");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "StudentCourse");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "StudentAssessmentScore");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "QualificationType");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Qualification");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "LearningOutcome");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Course");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "AssessmentType");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "AssessmentLearningOutcome");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Assessment");
        }
    }
}
