using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LOTA.DataAccess.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : this((DbContextOptions)options)
        {
        }

        protected ApplicationDbContext(DbContextOptions options)
            : base(options)
        {
        }

        protected virtual bool IncludeLegacySeedData => true;
        public DbSet<Assessment> Assessment { get; set; }
        public DbSet<AssessmentType> AssessmentType { get; set; }
        public DbSet<AssessmentLearningOutcome> AssessmentLearningOutcome { get; set; }
        public DbSet<Course> Course { get; set; }
        public DbSet<LearningOutcome> LearningOutcome { get; set; }
        public DbSet<Qualification> Qualification { get; set; }
        public DbSet<QualificationType> QualificationType { get; set; }
        public DbSet<StudentCourse> StudentCourse { get; set; }
        public DbSet<StudentAssessmentScore> StudentAssessmentScore { get; set; }
        public DbSet<StudentLOScore> StudentLOScore { get; set; }
        public DbSet<Trimester> Trimester { get; set; }
        public DbSet<TrimesterCourse> TrimesterCourse { get; set; }
        public DbSet<College> Colleges { get; set; }
        public DbSet<CollegeMembership> CollegeMemberships { get; set; }
        public DbSet<CollegeMembershipRole> CollegeMembershipRoles { get; set; }

        // Legacy data can contain college assignments for a school administrator.
        // Resolve the current Identity role from the database, including for directory reads.
        public IQueryable<string> SuperAdminUserIds =>
            from assignment in UserRoles
            join role in Roles on assignment.RoleId equals role.Id
            where role.NormalizedName == "SUPERADMIN"
            select assignment.UserId;

        public IQueryable<CollegeMembership> BusinessMemberships =>
            CollegeMemberships.Where(m => !SuperAdminUserIds.Contains(m.UserId));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {

            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<College>().HasIndex(c => c.Code).IsUnique();
            modelBuilder.Entity<CollegeMembership>().HasKey(m => new { m.CollegeId, m.UserId });
            modelBuilder.Entity<CollegeMembership>().HasOne(m => m.College).WithMany(c => c.Memberships)
                .HasForeignKey(m => m.CollegeId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CollegeMembership>().HasOne(m => m.User).WithMany()
                .HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CollegeMembershipRole>().HasKey(r => new { r.CollegeId, r.UserId, r.Role });
            modelBuilder.Entity<CollegeMembershipRole>().HasOne(r => r.Membership).WithMany(m => m.Roles)
                .HasForeignKey(r => new { r.CollegeId, r.UserId }).OnDelete(DeleteBehavior.Cascade);

            foreach (var type in new[] { typeof(Assessment), typeof(AssessmentType), typeof(AssessmentLearningOutcome),
                typeof(Course), typeof(LearningOutcome), typeof(Qualification), typeof(QualificationType),
                typeof(StudentCourse), typeof(StudentAssessmentScore), typeof(StudentLOScore), typeof(Trimester), typeof(TrimesterCourse) })
            {
                modelBuilder.Entity(type).HasOne(typeof(College)).WithMany().HasForeignKey(nameof(ICollegeOwned.CollegeId)).OnDelete(DeleteBehavior.Restrict);
            }
            modelBuilder.Entity<Course>().HasIndex(x => new { x.CollegeId, x.CourseCode }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<Qualification>().HasIndex(x => new { x.CollegeId, x.QualificationName }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<QualificationType>().HasIndex(x => new { x.CollegeId, x.QualificationTypeName }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<AssessmentType>().HasIndex(x => new { x.CollegeId, x.AssessmentTypeName }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<Trimester>().HasIndex(x => new { x.CollegeId, x.AcademicYear, x.TrimesterNumber }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<TrimesterCourse>().HasIndex(x => new { x.CollegeId, x.CourseId, x.TrimesterId }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<StudentCourse>().HasIndex(x => new { x.CollegeId, x.CourseOfferingId, x.StudentId }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");
            modelBuilder.Entity<StudentAssessmentScore>().HasIndex(x => new { x.CollegeId, x.AssessmentId, x.StudentId }).IsUnique().HasFilter("[CollegeId] IS NOT NULL");

            modelBuilder.Entity<StudentCourse>()
                .HasOne(sc => sc.TrimesterCourse)
                .WithMany(c => c.StudentCourses)
                .HasForeignKey(sc => sc.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);  

            modelBuilder.Entity<StudentCourse>()
                .HasOne(sc => sc.Student)
                .WithMany(s => s.StudentCourses)
                .HasForeignKey(sc => sc.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            /*modelBuilder.Entity<StudentAssessmentScore>()
                .HasOne(ss => ss.Assessment)
                .WithMany(a => a.StudentScores)
                .HasForeignKey(ss => ss.AssessmentId)
                .OnDelete(DeleteBehavior.Restrict); */

            modelBuilder.Entity<Assessment>()
                .HasOne(a => a.TrimesterCourse)
                .WithMany(tc => tc.Assessments)
                .HasForeignKey(a => a.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentAssessmentScore>()
                .HasOne(ss => ss.Student)
                .WithMany(s => s.StudentScores)
                .HasForeignKey(ss => ss.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentAssessmentScore>()
                .HasMany(s => s.StudentLOScores)
                .WithOne(sc => sc.StudentAssessmentScore)
                .HasForeignKey(sc => sc.StudentAssessmentScoreId)
                .OnDelete(DeleteBehavior.Cascade);

            // Qualification and Course relationship
            modelBuilder.Entity<Course>()
                .HasOne(c => c.Qualification)
                .WithMany(q => q.Courses)
                .HasForeignKey(c => c.QualificationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TrimesterCourse>()
               .HasOne(c => c.Tutor)
               .WithMany(q => q.TrimesterCourse)
               .HasForeignKey(c => c.TutorId)
               .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Qualification>()
                .HasOne(c => c.QualificationType)
                .WithMany(q => q.Qualifications)
                .HasForeignKey(c => c.QualificationTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Assessment>()
                .HasMany(a => a.AssessmentLearningOutcomes)
                .WithOne(lo => lo.Assessment)
                .HasForeignKey(lo => lo.AssessmentId)
                .OnDelete(DeleteBehavior.Restrict);



            if (!IncludeLegacySeedData) return;

            modelBuilder.Entity<ApplicationUser>().HasData(
               new ApplicationUser
               {
                   Id = "TUTOR-001",
                   UserName = "tutor1@lota.com",
                   NormalizedUserName = "TUTOR1@LOTA.COM",
                   Email = "tutor1@lota.com",
                   NormalizedEmail = "TUTOR1@LOTA.COM",
                   EmailConfirmed = true,
                   FirstName = "John",
                   LastName = "Smith",
                   TutorNo = "tutor1@lota.com",
                   IsActive = true,
                   SecurityStamp = Guid.NewGuid().ToString()
               },
               new ApplicationUser
               {
                   Id = "STUDENT-001",
                   UserName = "student1@lota.com",
                   NormalizedUserName = "STUDENT1@LOTA.COM",
                   Email = "student1@lota.com",
                   NormalizedEmail = "STUDENT1@LOTA.COM",
                   EmailConfirmed = true,
                   FirstName = "Alice",
                   LastName = "Brown",
                   StudentNo= "STUDENT-001",
                   IsActive = true,
                   SecurityStamp = Guid.NewGuid().ToString()
               }
           );

            // qualificationType
            modelBuilder.Entity<QualificationType>().HasData(
                new QualificationType
                {
                    Id = "001",
                    QualificationTypeName = "Bachelor",
                },
                new QualificationType
                {
                    Id = "002",
                    QualificationTypeName = "Diploma",
                }
                ,
                new QualificationType
                {
                    Id = "003",
                    QualificationTypeName = "Certificate",
                }
                ,
                new QualificationType
                {
                    Id = "004",
                    QualificationTypeName = "Master",
                }
                ,
                new QualificationType
                {
                    Id = "005",
                    QualificationTypeName = "PhD",
                }
                ,
                new QualificationType
                {
                    Id = "006",
                    QualificationTypeName = "Graduate Diploma",
                }
                ,
                new QualificationType
                {
                    Id = "007",
                    QualificationTypeName = "Postgraduate Diploma",
                }
                ,
                new QualificationType
                {
                    Id = "008",
                    QualificationTypeName = "Postgraduate Certificate",
                }
            );
            // qualification
            modelBuilder.Entity<Qualification>().HasData(
                new Qualification
                {
                    Id = "Qualification-001",
                    QualificationName = "Bachelor of Information Technolog",
                    QualificationTypeId = "001",
                    Level=7,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                },
                new Qualification
                {
                    Id = "Qualification-002",
                    QualificationName = "Diploma in IT Technical Support",
                    QualificationTypeId = "002",
                    Level = 5,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );

            // course
            modelBuilder.Entity<Course>().HasData(
                new Course
                {
                    Id = "COURSE-001",
                    CourseName = "Software Engineering",
                    CourseCode = "SE101",
                    Description = "Introduction to software development processes and methodologies.",
                    QualificationId= "Qualification-001",
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }, 
                new Course
                {
                    Id = "COURSE-002",
                    CourseName = "Software Testing",
                    CourseCode = "ST102",
                    Description = "Introduction to software Testing processes and methodologies.",
                    QualificationId = "Qualification-002",
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );

            // trimester
            modelBuilder.Entity<Trimester>().HasData(
                new Trimester
                {
                    Id = "Trimester-001",
                    AcademicYear = 2024,
                    TrimesterNumber = 1,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                },
                new Trimester
                {
                    Id = "Trimester-002",
                    AcademicYear = 2024,
                    TrimesterNumber = 2,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                },
                 new Trimester
                 {
                     Id = "Trimester-003",
                     AcademicYear = 2025,
                     TrimesterNumber = 1,
                     IsActive = true,
                     CreatedDate = DateTime.Now
                 },
                new Trimester
                {
                    Id = "Trimester-004",
                    AcademicYear = 2025,
                    TrimesterNumber = 2,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );

            // trimester and courses
            modelBuilder.Entity<TrimesterCourse>().HasData(
                new TrimesterCourse
                {
                    Id = "TC001",
                    TutorId = "TUTOR-001",
                    CourseId = "COURSE-001",
                    TrimesterId = "Trimester-001",
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );


            // Learning Outcome
            modelBuilder.Entity<LearningOutcome>().HasData(
                new LearningOutcome
                {
                    Id = "LO-001",
                    LOName = "LO1",
                    Description = "Understand and document software requirements effectively.",
                    CourseId = "COURSE-001",
                    CreatedDate = DateTime.Now
                },
                new LearningOutcome
                {
                    Id = "LO-002",
                    LOName = "LO2",
                    Description = "Apply design principles to create robust software architectures.",
                    CourseId = "COURSE-001",
                    CreatedDate = DateTime.Now
                }
            );
            // assignmenttype
            modelBuilder.Entity<AssessmentType>().HasData(
                new AssessmentType
                {
                    Id = "001",
                    AssessmentTypeName = "Assignment",
                },
                new AssessmentType
                {
                    Id = "002",
                    AssessmentTypeName = "Exam",
                },
                new AssessmentType
                {
                    Id = "003",
                    AssessmentTypeName = "Test",
                },
                new AssessmentType
                {
                    Id = "004",
                    AssessmentTypeName = "Project",
                },
                new AssessmentType
                {
                    Id = "005",
                    AssessmentTypeName = "Presentation",
                }
            );

            // assignment
            modelBuilder.Entity<Assessment>().HasData(
                new Assessment
                {
                    Id = "ASSIGN-001",
                    AssessmentName = "Project Proposal",
                    AssessmentTypeId = "001",
                    Weight = 30,
                    Score = 100,
                    CourseOfferingId = "TC001",
                    TrimesterId = "Trimester-001",
                    CreatedBy = "TUTOR-001",
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );

            // assignment and learning outcome
            modelBuilder.Entity<AssessmentLearningOutcome>().HasData(
                new AssessmentLearningOutcome
                {
                    Id= "ALO1001",
                    AssessmentId = "ASSIGN-001",
                    LOId = "LO-001",
                    Score = 60
                },
                new AssessmentLearningOutcome
                {
                    Id= "ALO1002",
                    AssessmentId = "ASSIGN-001",
                    LOId = "LO-002",
                    Score = 40
                }
            );

          

            // student course
            modelBuilder.Entity<StudentCourse>().HasData(
                new StudentCourse
                {
                    Id = "STCOURSE-001",
                    StudentId = "STUDENT-001",
                    CourseOfferingId = "TC001",
                    TrimesterId="Trimester-001",
                    IsActive = true,
                    RegistrationDate = DateTime.Now,
                    CreatedDate = DateTime.Now
                }
            );

            // student assessment score
            modelBuilder.Entity<StudentAssessmentScore>().HasData(
                new StudentAssessmentScore
                {
                    Id = "SCORE-001",
                    StudentId = "STUDENT-001",
                    AssessmentId = "ASSIGN-001",
                    TotalScore = 100,
                    IsActive = true,
                    CreatedDate = DateTime.Now
                }
            );

            // student LO score
            modelBuilder.Entity<StudentLOScore>().HasData(
                new StudentLOScore
                {
                    Id = "LOSCORE-001",
                    StudentAssessmentScoreId = "SCORE-001",
                    AssessmentLearningOutcomeId = "ALO1001",
                    Score = 50,
                    IsActive = true,
                    IsRetake = false,
                    CreatedDate = DateTime.Now
                },
                 new StudentLOScore
                 {
                     Id = "LOSCORE-002",
                     StudentAssessmentScoreId = "SCORE-001",
                     AssessmentLearningOutcomeId = "ALO1002",
                     Score = 50,
                     IsActive = true,
                     IsRetake = false,
                     CreatedDate = DateTime.Now
                 }
            );

        }
    }
}
