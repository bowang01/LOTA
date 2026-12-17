using System.ComponentModel.DataAnnotations;

namespace LOTA.Model;

public sealed class College
{
    public Guid Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string Code { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public ICollection<CollegeMembership> Memberships { get; set; } = new List<CollegeMembership>();
}

public sealed class CollegeMembership
{
    public Guid CollegeId { get; set; }
    public College College { get; set; } = null!;
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public ICollection<CollegeMembershipRole> Roles { get; set; } = new List<CollegeMembershipRole>();
}

public sealed class CollegeMembershipRole
{
    public Guid CollegeId { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    [MaxLength(32)] public string Role { get; set; } = string.Empty;
    public CollegeMembership Membership { get; set; } = null!;
}
