namespace LOTA.Model;

// Nullable during the legacy migration; unassigned records must never be treated as belonging to a college.
public interface ICollegeOwned { Guid? CollegeId { get; set; } }

public partial class Assessment : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class AssessmentType : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class AssessmentLearningOutcome : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class Course : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class LearningOutcome : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class Qualification : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class QualificationType : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class StudentCourse : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class StudentAssessmentScore : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class StudentLOScore : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class Trimester : ICollegeOwned { public Guid? CollegeId { get; set; } }
public partial class TrimesterCourse : ICollegeOwned { public Guid? CollegeId { get; set; } }
