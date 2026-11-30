using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

public class ComplaintIndexVm
{
    public string Area { get; set; } = "Admin";
    public string Tab { get; set; } = "my"; // "my" or "incoming"
    public List<Complaint> MyComplaints { get; set; } = new();
    public List<Complaint> IncomingComplaints { get; set; } = new();
    public int OpenIncomingCount { get; set; }
    public bool CanReceiveComplaints { get; set; }
}

public class ComplaintCreateVm
{
    public string Area { get; set; } = "Admin";
    public string SubmitterRole { get; set; } = "";
    public List<ComplaintAuthority> AllowedAuthorities { get; set; } = new();
    public string Subject { get; set; } = "";
    public string Category { get; set; } = "General";
    public ComplaintAuthority TargetAuthority { get; set; } = ComplaintAuthority.Administration;
    public string Description { get; set; } = "";
    public int? TargetDepartmentId { get; set; }
    public int? TargetTeacherId { get; set; }
    public List<Department> Departments { get; set; } = new();
    public List<Teacher> Teachers { get; set; } = new();
}

public class ComplaintDetailsVm
{
    public string Area { get; set; } = "Admin";
    public Complaint Complaint { get; set; } = null!;
    public bool CanReply { get; set; }
    public bool IsSubmitter { get; set; }
}

public abstract class ComplaintsBase : Controller
{
    protected AppDbContext Db => HttpContext.RequestServices.GetRequiredService<AppDbContext>();
    protected UserManager<ApplicationUser> UserManager => HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
    protected CurrentPerson CurrentPerson => HttpContext.RequestServices.GetRequiredService<CurrentPerson>();
    protected AuditService Audit => HttpContext.RequestServices.GetRequiredService<AuditService>();

    protected string AreaName => ControllerContext.RouteData.Values["area"]?.ToString() ?? "Admin";

    private async Task<(string UserId, string DisplayName, string PrimaryRole, int? DeptId, int? TeacherId)> ResolveUserAsync()
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var name = User.Identity?.Name ?? "User";
        var role = AreaName;
        int? deptId = null;
        int? teacherId = null;

        var student = await CurrentPerson.StudentAsync();
        if (student != null)
        {
            name = student.FullName;
            deptId = student.DepartmentId;
            role = "Student";
            return (uid, name, role, deptId, null);
        }

        var teacher = await CurrentPerson.TeacherAsync();
        if (teacher != null)
        {
            name = teacher.FullName;
            deptId = teacher.DepartmentId;
            teacherId = teacher.Id;
            role = User.IsInRole(Roles.HOD) && AreaName == "HOD" ? "HOD" : "Teacher";
            return (uid, name, role, deptId, teacherId);
        }

        var appUser = await UserManager.GetUserAsync(User);
        if (appUser != null && !string.IsNullOrWhiteSpace(appUser.FullName))
            name = appUser.FullName;

        if (User.IsInRole(Roles.Admin)) role = "Admin";
        else if (User.IsInRole(Roles.Accountant)) role = "Accountant";
        else if (User.IsInRole(Roles.HOD)) role = "HOD";

        return (uid, name, role, deptId, teacherId);
    }

    public async Task<IActionResult> Index(string? tab)
    {
        var user = await ResolveUserAsync();
        var vm = new ComplaintIndexVm
        {
            Area = AreaName,
            CanReceiveComplaints = AreaName != "Student"
        };

        // 1. My Complaints
        vm.MyComplaints = await Db.Complaints
            .Include(c => c.TargetDepartment)
            .Include(c => c.TargetTeacher)
            .Where(c => c.SubmitterUserId == user.UserId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        // 2. Incoming Complaints (if recipient role)
        if (vm.CanReceiveComplaints)
        {
            var q = Db.Complaints
                .Include(c => c.TargetDepartment)
                .Include(c => c.TargetTeacher)
                .AsQueryable();

            if (AreaName == "Admin" || User.IsInRole(Roles.Admin))
            {
                q = q.Where(c => c.TargetAuthority == ComplaintAuthority.Administration);
            }
            else if (AreaName == "HOD" || User.IsInRole(Roles.HOD))
            {
                var deptId = user.DeptId ?? await CollegeMS.HodArea.HodScope.DeptId(HttpContext);
                q = q.Where(c => c.TargetAuthority == ComplaintAuthority.HOD && (c.TargetDepartmentId == null || c.TargetDepartmentId == deptId || c.SubmitterDepartmentId == deptId));
            }
            else if (AreaName == "Teacher")
            {
                q = q.Where(c => c.TargetAuthority == ComplaintAuthority.Teacher && (c.TargetTeacherId == null || c.TargetTeacherId == user.TeacherId));
            }
            else if (AreaName == "Accountant")
            {
                q = q.Where(c => c.TargetAuthority == ComplaintAuthority.Accountant);
            }
            else
            {
                q = q.Where(_ => false);
            }

            vm.IncomingComplaints = await q.OrderByDescending(c => c.CreatedAt).ToListAsync();
            vm.OpenIncomingCount = vm.IncomingComplaints.Count(c => c.Status == ComplaintStatus.Open || c.Status == ComplaintStatus.InProgress);
        }

        // Default tab selection
        if (string.IsNullOrEmpty(tab))
            vm.Tab = (vm.CanReceiveComplaints && vm.OpenIncomingCount > 0) ? "incoming" : (vm.MyComplaints.Count > 0 ? "my" : (vm.CanReceiveComplaints ? "incoming" : "my"));
        else
            vm.Tab = tab;

        return View("~/Views/Shared/Complaints/Index.cshtml", vm);
    }

    private List<ComplaintAuthority> GetAllowedAuthorities(string primaryRole)
    {
        var list = new List<ComplaintAuthority>();
        bool isAdmin = AreaName == "Admin" || string.Equals(primaryRole, "Admin", StringComparison.OrdinalIgnoreCase);
        bool isHod = AreaName == "HOD" || string.Equals(primaryRole, "HOD", StringComparison.OrdinalIgnoreCase);
        bool isTeacher = AreaName == "Teacher" || string.Equals(primaryRole, "Teacher", StringComparison.OrdinalIgnoreCase);
        bool isAccountant = AreaName == "Accountant" || string.Equals(primaryRole, "Accountant", StringComparison.OrdinalIgnoreCase);

        if (!isAdmin) list.Add(ComplaintAuthority.Administration);
        if (!isHod) list.Add(ComplaintAuthority.HOD);
        if (!isTeacher) list.Add(ComplaintAuthority.Teacher);
        if (!isAccountant) list.Add(ComplaintAuthority.Accountant);
        return list;
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var user = await ResolveUserAsync();
        var allowed = GetAllowedAuthorities(user.PrimaryRole);
        var defaultTarget = allowed.FirstOrDefault();
        var vm = new ComplaintCreateVm
        {
            Area = AreaName,
            SubmitterRole = user.PrimaryRole,
            AllowedAuthorities = allowed,
            TargetAuthority = defaultTarget,
            Departments = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(),
            Teachers = await Db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active && t.Id != user.TeacherId).OrderBy(t => t.FullName).ToListAsync()
        };
        return View("~/Views/Shared/Complaints/Create.cshtml", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ComplaintCreateVm model)
    {
        var user = await ResolveUserAsync();
        var allowed = GetAllowedAuthorities(user.PrimaryRole);
        if (!allowed.Contains(model.TargetAuthority))
        {
            TempData["Error"] = "You cannot submit a complaint addressed to your own role.";
            model.Area = AreaName;
            model.SubmitterRole = user.PrimaryRole;
            model.AllowedAuthorities = allowed;
            model.Departments = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
            model.Teachers = await Db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active && t.Id != user.TeacherId).OrderBy(t => t.FullName).ToListAsync();
            return View("~/Views/Shared/Complaints/Create.cshtml", model);
        }

        if (string.IsNullOrWhiteSpace(model.Subject) || string.IsNullOrWhiteSpace(model.Description))
        {
            TempData["Error"] = "Subject and Description are required.";
            model.Area = AreaName;
            model.SubmitterRole = user.PrimaryRole;
            model.AllowedAuthorities = allowed;
            model.Departments = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
            model.Teachers = await Db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active && t.Id != user.TeacherId).OrderBy(t => t.FullName).ToListAsync();
            return View("~/Views/Shared/Complaints/Create.cshtml", model);
        }

        var ticket = $"CMP-{DateTime.UtcNow:yyMMdd}-{Random.Shared.Next(1000, 9999)}";

        var complaint = new Complaint
        {
            TicketNo = ticket,
            Subject = model.Subject.Trim(),
            Category = string.IsNullOrWhiteSpace(model.Category) ? "General" : model.Category.Trim(),
            TargetAuthority = model.TargetAuthority,
            Description = model.Description.Trim(),
            Status = ComplaintStatus.Open,
            SubmitterUserId = user.UserId,
            SubmitterName = user.DisplayName,
            SubmitterRole = user.PrimaryRole,
            SubmitterDepartmentId = user.DeptId,
            TargetDepartmentId = model.TargetDepartmentId,
            TargetTeacherId = model.TargetTeacherId
        };

        Db.Complaints.Add(complaint);
        await Db.SaveChangesAsync();

        // Dispatch notification to target recipient authority
        try
        {
            switch (complaint.TargetAuthority)
            {
                case ComplaintAuthority.Administration:
                    Db.Notifications.Add(new Notification
                    {
                        Role = Roles.Admin,
                        Title = $"New Complaint: {complaint.TicketNo}",
                        Message = $"{complaint.SubmitterName} ({complaint.SubmitterRole}) submitted a complaint: {complaint.Subject}",
                        Url = "/Admin/Complaints/Details/" + complaint.Id
                    });
                    break;
                case ComplaintAuthority.HOD:
                    Db.Notifications.Add(new Notification
                    {
                        Role = Roles.HOD,
                        Title = $"New Department Complaint: {complaint.TicketNo}",
                        Message = $"{complaint.SubmitterName} ({complaint.SubmitterRole}) submitted a complaint: {complaint.Subject}",
                        Url = "/HOD/Complaints/Details/" + complaint.Id
                    });
                    break;
                case ComplaintAuthority.Teacher:
                    if (complaint.TargetTeacherId.HasValue)
                    {
                        var tUserId = await Db.Teachers.Where(t => t.Id == complaint.TargetTeacherId.Value).Select(t => t.UserId).FirstOrDefaultAsync();
                        if (!string.IsNullOrEmpty(tUserId))
                        {
                            Db.Notifications.Add(new Notification
                            {
                                UserId = tUserId,
                                Title = $"Student Complaint: {complaint.TicketNo}",
                                Message = $"{complaint.SubmitterName} submitted a complaint: {complaint.Subject}",
                                Url = "/Teacher/Complaints/Details/" + complaint.Id
                            });
                        }
                    }
                    else
                    {
                        Db.Notifications.Add(new Notification
                        {
                            Role = Roles.Teacher,
                            Title = $"New Teacher Complaint: {complaint.TicketNo}",
                            Message = $"{complaint.SubmitterName} submitted a complaint: {complaint.Subject}",
                            Url = "/Teacher/Complaints/Details/" + complaint.Id
                        });
                    }
                    break;
                case ComplaintAuthority.Accountant:
                    Db.Notifications.Add(new Notification
                    {
                        Role = Roles.Accountant,
                        Title = $"Finance Complaint: {complaint.TicketNo}",
                        Message = $"{complaint.SubmitterName} submitted a fee/finance complaint: {complaint.Subject}",
                        Url = "/Accountant/Complaints/Details/" + complaint.Id
                    });
                    break;
            }
            await Db.SaveChangesAsync();
        }
        catch { }

        await Audit.LogAsync("CreateComplaint", "Complaint", $"Ticket {ticket} submitted to {model.TargetAuthority} by {user.DisplayName}");
        TempData["Success"] = $"Your complaint has been submitted under Ticket #{ticket}. You will receive a notification when an official response is posted.";
        return RedirectToAction(nameof(Index), new { tab = "my" });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await ResolveUserAsync();
        var complaint = await Db.Complaints
            .Include(c => c.TargetDepartment)
            .Include(c => c.TargetTeacher)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (complaint == null) return NotFound();

        var isSubmitter = complaint.SubmitterUserId == user.UserId;
        var canReply = false;

        if (AreaName == "Admin" || User.IsInRole(Roles.Admin))
            canReply = complaint.TargetAuthority == ComplaintAuthority.Administration || User.IsInRole(Roles.Admin);
        else if (AreaName == "HOD" || User.IsInRole(Roles.HOD))
            canReply = complaint.TargetAuthority == ComplaintAuthority.HOD;
        else if (AreaName == "Teacher")
            canReply = complaint.TargetAuthority == ComplaintAuthority.Teacher && (!complaint.TargetTeacherId.HasValue || complaint.TargetTeacherId == user.TeacherId);
        else if (AreaName == "Accountant")
            canReply = complaint.TargetAuthority == ComplaintAuthority.Accountant;

        // Permissions check: user must be submitter or authorized recipient
        if (!isSubmitter && !canReply)
        {
            TempData["Error"] = "You do not have permission to view this complaint.";
            return RedirectToAction(nameof(Index));
        }

        var vm = new ComplaintDetailsVm
        {
            Area = AreaName,
            Complaint = complaint,
            CanReply = canReply,
            IsSubmitter = isSubmitter
        };

        return View("~/Views/Shared/Complaints/Details.cshtml", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string response, ComplaintStatus status)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            TempData["Error"] = "Response text cannot be empty.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var user = await ResolveUserAsync();
        var complaint = await Db.Complaints.FirstOrDefaultAsync(c => c.Id == id);
        if (complaint == null) return NotFound();

        complaint.Response = response.Trim();
        complaint.RespondedByName = $"{user.DisplayName} ({user.PrimaryRole})";
        complaint.RespondedByUserId = user.UserId;
        complaint.RespondedAt = DateTime.UtcNow;
        complaint.Status = status;
        complaint.UpdatedAt = DateTime.UtcNow;

        await Db.SaveChangesAsync();

        // Notify submitter of response
        if (!string.IsNullOrEmpty(complaint.SubmitterUserId))
        {
            try
            {
                var targetArea = complaint.SubmitterRole;
                if (targetArea != "Admin" && targetArea != "HOD" && targetArea != "Teacher" && targetArea != "Student" && targetArea != "Accountant")
                    targetArea = "Student";

                Db.Notifications.Add(new Notification
                {
                    UserId = complaint.SubmitterUserId,
                    Title = $"Complaint Answered: {complaint.TicketNo}",
                    Message = $"Your complaint '{complaint.Subject}' received an official response from {complaint.RespondedByName}. Status: {complaint.Status}.",
                    Url = $"/{targetArea}/Complaints/Details/{complaint.Id}"
                });
                await Db.SaveChangesAsync();
            }
            catch { }
        }

        await Audit.LogAsync("ReplyComplaint", "Complaint", $"Ticket {complaint.TicketNo} answered by {user.DisplayName} with status {status}");
        TempData["Success"] = "Response has been saved and dispatched to the submitter.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
