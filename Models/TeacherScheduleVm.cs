using CollegeMS.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CollegeMS.Models;

public class TeacherAssignedSubjectItem
{
    public int SubjectId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int CreditHours { get; set; }
    public string CourseName { get; set; } = "";
    public string SemesterName { get; set; } = "";
    public List<string> Sections { get; set; } = new();
    public int WeeklyClassesCount { get; set; }
    public List<string> ScheduleSlots { get; set; } = new();
}

public class TeacherScheduleDayGroup
{
    public DayOfWeek Day { get; set; }
    public bool IsToday { get; set; }
    public List<Timetable> Classes { get; set; } = new();
}

public class TeacherScheduleVm
{
    public Teacher Teacher { get; set; } = null!;
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "Subjects";
    public string BackUrl { get; set; } = "";
    public List<TeacherAssignedSubjectItem> Subjects { get; set; } = new();
    public List<TeacherScheduleDayGroup> Days { get; set; } = new();
    public DayOfWeek SelectedDay { get; set; }
    public int TotalSubjects => Subjects.Count;
    public int TotalWeeklyClasses => Days.Sum(d => d.Classes.Count);
    public int TotalCreditHours => Subjects.Sum(s => s.CreditHours);
    public List<SelectListItem> AllTeachers { get; set; } = new();
    public List<string> TeachingDepartments { get; set; } = new();
    public bool CanManage { get; set; } = true;
}
