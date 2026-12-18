using Microsoft.EntityFrameworkCore;

namespace LOTA.DataAccess.Data;

public sealed record CollegeAccess(Guid Id, string Code, string Name, IReadOnlyList<string> Roles);

public sealed class CollegeAccessService(ApplicationDbContext db)
{
    public async Task<IReadOnlyList<CollegeAccess>> GetMembershipsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var memberships = await db.BusinessMemberships.AsNoTracking()
            .Where(m => m.UserId == userId && m.IsActive && m.College.IsActive && m.User.IsActive)
            .Select(m => new { m.CollegeId, m.College.Code, m.College.Name, Roles = m.Roles.Select(r => r.Role).ToList() })
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);
        return memberships.Select(m => new CollegeAccess(m.CollegeId, m.Code, m.Name, m.Roles)).ToList();
    }

    public async Task<CollegeAccess?> GetAccessAsync(string userId, Guid collegeId, CancellationToken cancellationToken = default)
    {
        var membership = await db.BusinessMemberships.AsNoTracking()
            .Where(m => m.UserId == userId && m.CollegeId == collegeId && m.IsActive && m.College.IsActive && m.User.IsActive)
            .Select(m => new { m.CollegeId, m.College.Code, m.College.Name, Roles = m.Roles.Select(r => r.Role).ToList() })
            .SingleOrDefaultAsync(cancellationToken);
        return membership is null ? null : new CollegeAccess(membership.CollegeId, membership.Code, membership.Name, membership.Roles);
    }
}
