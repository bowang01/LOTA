using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LOTA.Model
{
    public partial class StudentCourse
    {
        [Key]
        public string Id { get; set; }

        // FKs
        public string StudentId { get; set; }
        [ForeignKey("StudentId")]
        public ApplicationUser Student { get; set; }

        public string CourseOfferingId { get; set; }
        [ForeignKey("CourseOfferingId")]
        public TrimesterCourse TrimesterCourse { get; set; }

        public string TrimesterId { get; set; }
        [ForeignKey("TrimesterId")]
        public Trimester Trimester { get; set; }

        // Properties
        public bool? IsActive { get; set; } = true;
        public DateTime? RegistrationDate { get; set; }
        public DateTime? CreatedDate { get; set; }
        public DateTime? UpdatedDate { get; set; }
    }
}
