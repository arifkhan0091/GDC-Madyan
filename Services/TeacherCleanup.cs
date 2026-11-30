using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public static class TeacherCleanup
{
    /// <summary>
    /// After a teacher is deleted from a Teachers list: remove the login account too (so the person disappears
    /// from Users &amp; Roles) and un-link the teacher from any department head position.
    /// Does nothing unless the teacher is actually marked deleted.
    /// </summary>
    public static async Task RemoveAccountAsync(AppDbContext db, UserManager<ApplicationUser> um, int teacherId)
    {
        var t = await db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == teacherId);
        if (t == null || !t.IsDeleted) return;
        foreach (var d in await db.Departments.Where(d => d.HodTeacherId == teacherId).ToListAsync()) d.HodTeacherId = null;
        var uid = t.UserId;
        t.UserId = null;
        await db.SaveChangesAsync();
        if (uid == null) return;
        var u = await um.FindByIdAsync(uid);
        if (u != null && !await um.IsInRoleAsync(u, Roles.Admin)) await um.DeleteAsync(u);
    }
}
