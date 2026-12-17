using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LOTA.DataAccess.Migrations;

// SQL Server constraints are explicit here because the existing EF model uses scalar primary keys.
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261217083000_EnforceCollegeOwnership")]
public sealed class EnforceCollegeOwnership : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE [Assessment] WITH CHECK ADD CONSTRAINT [CK_Assessment_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [AssessmentType] WITH CHECK ADD CONSTRAINT [CK_AssessmentType_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [AssessmentLearningOutcome] WITH CHECK ADD CONSTRAINT [CK_AssessmentLearningOutcome_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [Course] WITH CHECK ADD CONSTRAINT [CK_Course_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [LearningOutcome] WITH CHECK ADD CONSTRAINT [CK_LearningOutcome_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [Qualification] WITH CHECK ADD CONSTRAINT [CK_Qualification_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [QualificationType] WITH CHECK ADD CONSTRAINT [CK_QualificationType_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [StudentCourse] WITH CHECK ADD CONSTRAINT [CK_StudentCourse_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [StudentAssessmentScore] WITH CHECK ADD CONSTRAINT [CK_StudentAssessmentScore_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [StudentLOScore] WITH CHECK ADD CONSTRAINT [CK_StudentLOScore_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [Trimester] WITH CHECK ADD CONSTRAINT [CK_Trimester_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);
            ALTER TABLE [TrimesterCourse] WITH CHECK ADD CONSTRAINT [CK_TrimesterCourse_CollegeRequired] CHECK ([CollegeId] IS NOT NULL);

            ALTER TABLE [QualificationType] ADD CONSTRAINT [UQ_QualificationType_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [Qualification] ADD CONSTRAINT [UQ_Qualification_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [Course] ADD CONSTRAINT [UQ_Course_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [Trimester] ADD CONSTRAINT [UQ_Trimester_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [TrimesterCourse] ADD CONSTRAINT [UQ_Offering_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [TrimesterCourse] ADD CONSTRAINT [UQ_Offering_College_Id_Trimester] UNIQUE ([CollegeId], [Id], [TrimesterId]);
            ALTER TABLE [AssessmentType] ADD CONSTRAINT [UQ_AssessmentType_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [Assessment] ADD CONSTRAINT [UQ_Assessment_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [LearningOutcome] ADD CONSTRAINT [UQ_LearningOutcome_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [AssessmentLearningOutcome] ADD CONSTRAINT [UQ_AssessmentLO_College_Id] UNIQUE ([CollegeId], [Id]);
            ALTER TABLE [StudentAssessmentScore] ADD CONSTRAINT [UQ_StudentAssessment_College_Id] UNIQUE ([CollegeId], [Id]);

            ALTER TABLE [Qualification] WITH CHECK ADD CONSTRAINT [FK_Qualification_Type_College] FOREIGN KEY ([CollegeId], [QualificationTypeId]) REFERENCES [QualificationType] ([CollegeId], [Id]);
            ALTER TABLE [Course] WITH CHECK ADD CONSTRAINT [FK_Course_Qualification_College] FOREIGN KEY ([CollegeId], [QualificationId]) REFERENCES [Qualification] ([CollegeId], [Id]);
            ALTER TABLE [LearningOutcome] WITH CHECK ADD CONSTRAINT [FK_LearningOutcome_Course_College] FOREIGN KEY ([CollegeId], [CourseId]) REFERENCES [Course] ([CollegeId], [Id]);
            ALTER TABLE [TrimesterCourse] WITH CHECK ADD CONSTRAINT [FK_Offering_Course_College] FOREIGN KEY ([CollegeId], [CourseId]) REFERENCES [Course] ([CollegeId], [Id]);
            ALTER TABLE [TrimesterCourse] WITH CHECK ADD CONSTRAINT [FK_Offering_Trimester_College] FOREIGN KEY ([CollegeId], [TrimesterId]) REFERENCES [Trimester] ([CollegeId], [Id]);
            ALTER TABLE [TrimesterCourse] WITH CHECK ADD CONSTRAINT [FK_Offering_Tutor_Membership] FOREIGN KEY ([CollegeId], [TutorId]) REFERENCES [CollegeMemberships] ([CollegeId], [UserId]);
            ALTER TABLE [Assessment] WITH CHECK ADD CONSTRAINT [FK_Assessment_Type_College] FOREIGN KEY ([CollegeId], [AssessmentTypeId]) REFERENCES [AssessmentType] ([CollegeId], [Id]);
            ALTER TABLE [Assessment] WITH CHECK ADD CONSTRAINT [FK_Assessment_Trimester_College] FOREIGN KEY ([CollegeId], [TrimesterId]) REFERENCES [Trimester] ([CollegeId], [Id]);
            ALTER TABLE [Assessment] WITH CHECK ADD CONSTRAINT [FK_Assessment_Offering_Trimester] FOREIGN KEY ([CollegeId], [CourseOfferingId], [TrimesterId]) REFERENCES [TrimesterCourse] ([CollegeId], [Id], [TrimesterId]);
            ALTER TABLE [AssessmentLearningOutcome] WITH CHECK ADD CONSTRAINT [FK_AssessmentLO_Assessment_College] FOREIGN KEY ([CollegeId], [AssessmentId]) REFERENCES [Assessment] ([CollegeId], [Id]);
            ALTER TABLE [AssessmentLearningOutcome] WITH CHECK ADD CONSTRAINT [FK_AssessmentLO_Outcome_College] FOREIGN KEY ([CollegeId], [LOId]) REFERENCES [LearningOutcome] ([CollegeId], [Id]);
            ALTER TABLE [StudentCourse] WITH CHECK ADD CONSTRAINT [FK_Enrolment_Offering_Trimester] FOREIGN KEY ([CollegeId], [CourseOfferingId], [TrimesterId]) REFERENCES [TrimesterCourse] ([CollegeId], [Id], [TrimesterId]);
            ALTER TABLE [StudentCourse] WITH CHECK ADD CONSTRAINT [FK_Enrolment_Student_Membership] FOREIGN KEY ([CollegeId], [StudentId]) REFERENCES [CollegeMemberships] ([CollegeId], [UserId]);
            ALTER TABLE [StudentAssessmentScore] WITH CHECK ADD CONSTRAINT [FK_StudentAssessment_Assessment_College] FOREIGN KEY ([CollegeId], [AssessmentId]) REFERENCES [Assessment] ([CollegeId], [Id]);
            ALTER TABLE [StudentAssessmentScore] WITH CHECK ADD CONSTRAINT [FK_StudentAssessment_Student_Membership] FOREIGN KEY ([CollegeId], [StudentId]) REFERENCES [CollegeMemberships] ([CollegeId], [UserId]);
            ALTER TABLE [StudentLOScore] WITH CHECK ADD CONSTRAINT [FK_StudentLO_StudentAssessment_College] FOREIGN KEY ([CollegeId], [StudentAssessmentScoreId]) REFERENCES [StudentAssessmentScore] ([CollegeId], [Id]);
            ALTER TABLE [StudentLOScore] WITH CHECK ADD CONSTRAINT [FK_StudentLO_AssessmentLO_College] FOREIGN KEY ([CollegeId], [AssessmentLearningOutcomeId]) REFERENCES [AssessmentLearningOutcome] ([CollegeId], [Id]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE [StudentLOScore] DROP CONSTRAINT [FK_StudentLO_AssessmentLO_College], [FK_StudentLO_StudentAssessment_College];
            ALTER TABLE [StudentAssessmentScore] DROP CONSTRAINT [FK_StudentAssessment_Student_Membership], [FK_StudentAssessment_Assessment_College];
            ALTER TABLE [StudentCourse] DROP CONSTRAINT [FK_Enrolment_Student_Membership], [FK_Enrolment_Offering_Trimester];
            ALTER TABLE [AssessmentLearningOutcome] DROP CONSTRAINT [FK_AssessmentLO_Outcome_College], [FK_AssessmentLO_Assessment_College];
            ALTER TABLE [Assessment] DROP CONSTRAINT [FK_Assessment_Offering_Trimester], [FK_Assessment_Trimester_College], [FK_Assessment_Type_College];
            ALTER TABLE [TrimesterCourse] DROP CONSTRAINT [FK_Offering_Tutor_Membership], [FK_Offering_Trimester_College], [FK_Offering_Course_College];
            ALTER TABLE [LearningOutcome] DROP CONSTRAINT [FK_LearningOutcome_Course_College];
            ALTER TABLE [Course] DROP CONSTRAINT [FK_Course_Qualification_College];
            ALTER TABLE [Qualification] DROP CONSTRAINT [FK_Qualification_Type_College];
            ALTER TABLE [StudentAssessmentScore] DROP CONSTRAINT [UQ_StudentAssessment_College_Id];
            ALTER TABLE [AssessmentLearningOutcome] DROP CONSTRAINT [UQ_AssessmentLO_College_Id];
            ALTER TABLE [LearningOutcome] DROP CONSTRAINT [UQ_LearningOutcome_College_Id];
            ALTER TABLE [Assessment] DROP CONSTRAINT [UQ_Assessment_College_Id];
            ALTER TABLE [AssessmentType] DROP CONSTRAINT [UQ_AssessmentType_College_Id];
            ALTER TABLE [TrimesterCourse] DROP CONSTRAINT [UQ_Offering_College_Id_Trimester], [UQ_Offering_College_Id];
            ALTER TABLE [Trimester] DROP CONSTRAINT [UQ_Trimester_College_Id];
            ALTER TABLE [Course] DROP CONSTRAINT [UQ_Course_College_Id];
            ALTER TABLE [Qualification] DROP CONSTRAINT [UQ_Qualification_College_Id];
            ALTER TABLE [QualificationType] DROP CONSTRAINT [UQ_QualificationType_College_Id];
            ALTER TABLE [Assessment] DROP CONSTRAINT [CK_Assessment_CollegeRequired];
            ALTER TABLE [AssessmentType] DROP CONSTRAINT [CK_AssessmentType_CollegeRequired];
            ALTER TABLE [AssessmentLearningOutcome] DROP CONSTRAINT [CK_AssessmentLearningOutcome_CollegeRequired];
            ALTER TABLE [Course] DROP CONSTRAINT [CK_Course_CollegeRequired];
            ALTER TABLE [LearningOutcome] DROP CONSTRAINT [CK_LearningOutcome_CollegeRequired];
            ALTER TABLE [Qualification] DROP CONSTRAINT [CK_Qualification_CollegeRequired];
            ALTER TABLE [QualificationType] DROP CONSTRAINT [CK_QualificationType_CollegeRequired];
            ALTER TABLE [StudentCourse] DROP CONSTRAINT [CK_StudentCourse_CollegeRequired];
            ALTER TABLE [StudentAssessmentScore] DROP CONSTRAINT [CK_StudentAssessmentScore_CollegeRequired];
            ALTER TABLE [StudentLOScore] DROP CONSTRAINT [CK_StudentLOScore_CollegeRequired];
            ALTER TABLE [Trimester] DROP CONSTRAINT [CK_Trimester_CollegeRequired];
            ALTER TABLE [TrimesterCourse] DROP CONSTRAINT [CK_TrimesterCourse_CollegeRequired];
            """);
    }
}
