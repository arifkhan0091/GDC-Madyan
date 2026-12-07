using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CollegeMS.Controllers;

public class CrudField
{
    public string Name { get; set; } = "";
    public string Label { get; set; } = "";
    public string Kind { get; set; } = "text";
    public string? Value { get; set; }
    public bool Required { get; set; }
    public bool IsFk { get; set; }
    public List<SelectListItem> Options { get; set; } = new();
    public string? Current { get; set; }
}
public class CrudRow
{
    public int Id { get; set; }
    public List<string> Cells { get; set; } = new();
    public string? StudentStatus { get; set; }
    public string? Image { get; set; }
    public bool CanEditRow { get; set; } = true;
    public bool CanDeleteRow { get; set; } = true;
    public DateTime? DeletedAt { get; set; }
    public int? ExpiresInDays { get; set; }
}
public class CrudFilter { public string Name { get; set; } = ""; public string Label { get; set; } = ""; public List<SelectListItem> Options { get; set; } = new(); }
public record RowAction(string Label, string Action, string Icon = "bi-gear", string Css = "btn-outline-secondary", bool Post = false, string? Confirm = null, string? WhenKey = null, string? WhenValue = null, string? Controller = null, string IdParam = "id");
public class CrudIndexVm
{
    public string Title { get; set; } = ""; public string Area { get; set; } = ""; public string Controller { get; set; } = "";
    public List<string> ColumnNames { get; set; } = new(); public List<string> ColumnKeys { get; set; } = new();
    public List<CrudRow> Rows { get; set; } = new(); public List<CrudFilter> Filters { get; set; } = new();
    public string? Q { get; set; } public int Page { get; set; } public int Pages { get; set; } public int LoadedPages { get; set; } = 1; public int Total { get; set; } public int PageSize { get; set; } = 15;
    public int RecycleBinCount { get; set; }
    public bool ShowRecycleBinRetention { get; set; }
    public string SearchPlaceholder { get; set; } = "Type to search...";
    public string? Sort { get; set; } public string Dir { get; set; } = "desc";
    public bool HasDateFilter { get; set; }
    public string? DateFilter { get; set; }
    public bool CanCreate { get; set; } = true;
    public bool CanEdit { get; set; } = true;
    public bool CanDelete { get; set; } = true;
    public List<RowAction> RowActions { get; set; } = new(); public List<RowAction> ToolbarActions { get; set; } = new();
    public Dictionary<string, string?> Query { get; set; } = new();
    public Student360Vm? FocusedStudentProfile { get; set; }
}
public class CrudFormVm
{
    public string Title { get; set; } = ""; public string Area { get; set; } = ""; public string Controller { get; set; } = "";
    public int Id { get; set; } public List<CrudField> Fields { get; set; } = new(); public bool HasFile { get; set; }
    public string? Intro { get; set; }
    public string? ReturnUrl { get; set; }
}
public class CrudDetailsVm { public string Title { get; set; } = ""; public string Area { get; set; } = ""; public string Controller { get; set; } = ""; public int Id { get; set; } public List<(string, string)> Items { get; set; } = new(); public string? Image { get; set; } public bool CanEdit { get; set; } public string? ReturnUrl { get; set; } }
public class StudentStatusVm
{
    public int Id { get; set; }
    public string Area { get; set; } = "";
    public string Controller { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? RollNo { get; set; }
    public string? RegistrationNo { get; set; }
    public PersonStatus Status { get; set; }
    public string? Reason { get; set; }
    public string? ReturnUrl { get; set; }
}

/// <summary>Reusable CRUD (list/search/filter/sort/page/export/create/edit/delete) driven by EF Core metadata.</summary>
public abstract class CrudController<T> : Controller where T : BaseEntity, new()
{
    protected T1 Svc<T1>() where T1 : notnull => HttpContext.RequestServices.GetRequiredService<T1>();
    protected AppDbContext Db => Svc<AppDbContext>();
    protected AuditService Audit => Svc<AuditService>();
    protected FileService Files => Svc<FileService>();
    protected ReportService Reports => Svc<ReportService>();

    // ---- configuration ----
    protected abstract string Title { get; }
    protected virtual string SearchPlaceholder => $"Search {Title.ToLowerInvariant()}...";
    protected virtual string[]? ListProps => null;
    protected virtual string[]? ExcludeFilters => null;
    protected virtual Task<string[]?> ExcludeFiltersAsync() => Task.FromResult(ExcludeFilters);
    protected virtual Task<List<SelectListItem>> FormOptionsAsync(string name, Type principal) => OptionsFor(principal);
    protected virtual bool CanCreate => true;
    protected virtual bool CanEdit => true;
    protected virtual bool CanDelete => true;
    protected virtual bool ShowRecycleBinRetention => false;
    protected virtual bool CanChangeStudentStatus => false;
    protected virtual bool CanEditEntity(T e) => CanEdit;
    protected virtual bool CanDeleteEntity(T e) => CanDelete;
    protected virtual List<RowAction> RowActions => new();
    protected virtual List<RowAction> ToolbarActions => new();
    protected virtual int PageSize => typeof(T) == typeof(Student) ? 20 : 15;
    protected virtual string DefaultSort => "Id";
    protected virtual Task<IQueryable<T>> ScopeAsync(IQueryable<T> q) => Task.FromResult(q);
    protected virtual Task<List<CrudFilter>> ExtraFiltersAsync() => Task.FromResult(new List<CrudFilter>());
    protected virtual Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal) => OptionsFor(principal);
    protected virtual bool HasDateFilter => false;
    protected virtual DateOnly? DefaultDateFilter => null;
    protected virtual IQueryable<T> ApplyDateFilter(IQueryable<T> q, DateOnly date) => q;
    protected virtual Task<string?> ValidateAsync(T e, bool isNew) => Task.FromResult<string?>(null);
    protected virtual Task BeforeSaveAsync(T e, bool isNew) => Task.CompletedTask;
    protected virtual Task AfterSaveAsync(T e, bool isNew) => Task.CompletedTask;
    protected virtual Task AfterRestoreAsync(T e) => Task.CompletedTask;
    protected virtual Task<(bool handled, string? error)> PermanentDeleteEntityAsync(T e) => Task.FromResult<(bool, string?)>((false, null));
    protected virtual async Task AfterSaveBatchAsync(List<T> saved, bool isNew)
    {
        foreach (var item in saved) await AfterSaveAsync(item, isNew);
    }
    protected virtual Task OnCreatedDefaults(T e) => Task.CompletedTask;
    /// <summary>
    /// Name of an enum property (e.g. "Day") that should be shown as multi-select checkboxes on the CREATE form.
    /// One record is created per selected value (all other fields are copied). Edit keeps the normal single dropdown.
    /// </summary>
    protected virtual string? MultiSelectEnumField => null;
    protected string AreaName => (string?)RouteData.Values["area"] ?? "";
    protected string ControllerName => (string?)RouteData.Values["controller"] ?? "";
    protected IActionResult BackToIndexWithState()
    {
        var returnUrl = Request.HasFormContentType ? Request.Form["returnUrl"].ToString() : "";
        if (string.IsNullOrWhiteSpace(returnUrl)) returnUrl = Request.Query["returnUrl"].ToString();
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        var state = new RouteValueDictionary();
        foreach (var key in new[] { "q", "sort", "dir", "page", "loadedPages", "deleted", "date", "state", "focusedStudentId" })
        {
            var value = Request.Query[key].ToString();
            if (string.IsNullOrWhiteSpace(value) && Request.HasFormContentType) value = Request.Form[key].ToString();
            if (!string.IsNullOrWhiteSpace(value)) state[key] = value;
        }
        foreach (var key in Request.Query.Keys.Where(k => k is not ("q" or "sort" or "dir" or "page" or "loadedPages" or "deleted" or "date" or "state" or "focusedStudentId" or "returnUrl")))
            if (!string.IsNullOrWhiteSpace(Request.Query[key])) state[key] = Request.Query[key].ToString();
        if (Request.HasFormContentType)
        {
            foreach (var key in new[] { "DepartmentId", "SemesterId", "AcademicSessionId", "CourseId", "Status", "SubjectId", "TeacherId", "ExaminationId" })
                if (!state.ContainsKey(key) && !string.IsNullOrWhiteSpace(Request.Form[key]))
                    state[key] = Request.Form[key].ToString();
        }
        return RedirectToAction(nameof(Index), state);
    }

    // ---- metadata ----
    private Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => Db.Model.FindEntityType(typeof(T))!;
    private static bool IsScalar(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t.IsEnum || t == typeof(string) || t == typeof(int) || t == typeof(decimal) || t == typeof(double) || t == typeof(bool)
            || t == typeof(DateOnly) || t == typeof(TimeOnly) || t == typeof(DateTime) || t == typeof(long);
    }
    protected List<PropertyInfo> FormProps() => typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.CanWrite && IsScalar(p.PropertyType) && p.GetCustomAttribute<ScaffoldColumnAttribute>()?.Scaffold != false && p.Name is not ("Id" or "DeletedAt")).ToList();
    protected List<PropertyInfo> AllProps() => typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.CanWrite && IsScalar(p.PropertyType) && !p.IsDefined(typeof(System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute)) && p.Name is not ("Id" or "CreatedAt" or "UpdatedAt" or "IsDeleted" or "DeletedAt") && !(p.Name.EndsWith("Id") && p.Name is "UserId" or "CreatedByUserId")).ToList();
    private Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IForeignKey> Fks() =>
        EntityType.GetForeignKeys().Where(f => typeof(BaseEntity).IsAssignableFrom(f.PrincipalEntityType.ClrType) && f.Properties.Count == 1)
            .ToDictionary(f => f.Properties[0].Name);
    private static string LabelOf(PropertyInfo p) => p.GetCustomAttribute<DisplayAttribute>()?.Name ?? Humanize(p.Name.EndsWith("Id") && p.Name.Length > 2 ? p.Name[..^2] : p.Name);
    private static string EnumLabel(Type enumType, string name) => enumType.GetField(name)?.GetCustomAttribute<DisplayAttribute>()?.Name ?? Humanize(name);
    private static string Humanize(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ");
    private static bool IsFile(PropertyInfo p) => p.GetCustomAttribute<DataTypeAttribute>()?.DataType == DataType.Upload;

    private async Task<List<SelectListItem>> OptionsFor(Type principal)
    {
        var m = typeof(CrudController<T>).GetMethod(nameof(OptionsGeneric), BindingFlags.NonPublic | BindingFlags.Instance)!.MakeGenericMethod(principal);
        return await (Task<List<SelectListItem>>)m.Invoke(this, null)!;
    }
    private async Task<List<SelectListItem>> OptionsGeneric<TP>() where TP : class
    {
        IQueryable<TP> q = Db.Set<TP>();
        var et = Db.Model.FindEntityType(typeof(TP))!;
        foreach (var nav in et.GetNavigations().Where(n => !n.IsCollection && typeof(BaseEntity).IsAssignableFrom(n.TargetEntityType.ClrType)))
            q = q.Include(nav.Name);
        if (typeof(TP) == typeof(StudentFee))
            q = (IQueryable<TP>)((IQueryable<StudentFee>)q).Include(x => x.Payments).Where(x => x.Status != FeeStatus.Paid);

        if (string.Equals(AreaName, "Student", StringComparison.OrdinalIgnoreCase))
        {
            var me = await Svc<CurrentPerson>().StudentAsync();
            var myId = me?.Id ?? -1;
            var myCourseId = me?.CourseId ?? -1;
            if (typeof(TP) == typeof(Student))
                q = (IQueryable<TP>)((IQueryable<Student>)q).Where(x => x.Id == myId);
            else if (typeof(TP) == typeof(StudentFee))
                q = (IQueryable<TP>)((IQueryable<StudentFee>)q).Where(x => x.StudentId == myId);
            else if (typeof(TP) == typeof(Subject))
                q = (IQueryable<TP>)((IQueryable<Subject>)q).Where(x => x.CourseId == myCourseId || Db.Marks.Any(m => m.StudentId == myId && m.SubjectId == x.Id) || Db.Attendances.Any(a => a.StudentId == myId && a.SubjectId == x.Id));
            else if (typeof(TP) == typeof(Examination))
                q = (IQueryable<TP>)((IQueryable<Examination>)q).Where(x => x.CourseId == null || x.CourseId == myCourseId || Db.Marks.Any(m => m.StudentId == myId && m.ExaminationId == x.Id) || Db.Results.Any(r => r.StudentId == myId && r.ExaminationId == x.Id));
        }

        var list = await q.Take(3000).ToListAsync();
        var key = et.FindPrimaryKey()!.Properties[0].PropertyInfo!;
        return list.Select(x => new SelectListItem((x as IHasLabel)?.Label ?? x.ToString()!, key.GetValue(x)!.ToString()))
            .OrderBy(x => x.Text).ToList();
    }

    private IQueryable<T> WithIncludes(IQueryable<T> q)
    {
        foreach (var fk in Fks().Values)
            if (fk.DependentToPrincipal != null) q = q.Include(fk.DependentToPrincipal.Name);
        return q;
    }

    protected virtual string DisplayCell(PropertyInfo p, T e, Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IForeignKey> fks)
    {
        var val = p.GetValue(e);
        if (fks.TryGetValue(p.Name, out var fk) && fk.DependentToPrincipal != null)
        {
            var nav = typeof(T).GetProperty(fk.DependentToPrincipal.Name)!.GetValue(e);
            if (nav is BaseEntity be && be.IsDeleted) return "-";
            return (nav as IHasLabel)?.Label ?? "-";
        }
        return FormatValue(val, p.PropertyType, true);
    }
    private static string FormatValue(object? val, Type type, bool forDisplay)
    {
        if (val == null) return forDisplay ? "-" : "";
        return val switch
        {
            Enum en => forDisplay ? EnumLabel(en.GetType(), en.ToString()) : en.ToString(),
            bool b => forDisplay ? (b ? "Yes" : "No") : (b ? "true" : "false"),
            DateOnly d => d.ToString(forDisplay ? "dd MMM yyyy" : "yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToLocalTime().ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture),
            decimal m => forDisplay ? m.ToString("N2", CultureInfo.InvariantCulture) : m.ToString(CultureInfo.InvariantCulture),
            double dd => dd.ToString(CultureInfo.InvariantCulture),
            string s => s,
            _ => Convert.ToString(val, CultureInfo.InvariantCulture) ?? ""
        };
    }

    // ---- list ----
    public virtual async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        var loadedPages = int.TryParse(Request.Query["loadedPages"].ToString(), out var parsedLp) ? parsedLp : 1;
        var fks = Fks();
        var props = FormProps();
        var allProps = AllProps();
        var listProps = (ListProps != null ? ListProps.Select(n => allProps.First(p => p.Name == n)) : allProps.Where(p => !IsFile(p) && p.GetCustomAttribute<DataTypeAttribute>()?.DataType != DataType.MultilineText).Take(8)).ToList();

        IQueryable<T> query = await ScopeAsync(WithIncludes(Db.Set<T>().IgnoreQueryFilters().AsNoTracking()));
        var recycleBinCount = await query.CountAsync(e => e.IsDeleted);
        query = query.Where(e => e.IsDeleted == deleted);
        var filters = new List<CrudFilter>();
        var qs = new Dictionary<string, string?> { ["q"] = q, ["sort"] = sort, ["dir"] = dir, ["page"] = page.ToString(CultureInfo.InvariantCulture), ["loadedPages"] = loadedPages > 1 ? loadedPages.ToString(CultureInfo.InvariantCulture) : null, ["deleted"] = deleted ? "true" : null };

        var excludedFilters = await ExcludeFiltersAsync();
        foreach (var (name, fk) in fks)
        {
            if (string.Equals(AreaName, "Student", StringComparison.OrdinalIgnoreCase) && name == "StudentId")
                continue;
            if (string.Equals(name, "SectionId", StringComparison.OrdinalIgnoreCase))
                continue;
            var raw = Request.Query[name].ToString();
            qs[name] = raw;
            if (int.TryParse(raw, out var id))
            {
                if (typeof(T) == typeof(Student) && name == "SemesterId")
                {
                    query = (IQueryable<T>)(object)((IQueryable<Student>)(object)query).Where(s =>
                        s.SemesterId == id
                        || Db.Enrollments.Any(en => en.StudentId == s.Id && en.Subject != null && en.Subject.SemesterId == id)
                        || Db.Marks.Any(m => m.StudentId == s.Id && ((m.Subject != null && m.Subject.SemesterId == id) || (m.Examination != null && m.Examination.SemesterId == id)))
                        || Db.Results.Any(r => r.StudentId == s.Id && r.Examination != null && r.Examination.SemesterId == id));
                }
                else
                {
                    var p = Expression.Parameter(typeof(T), "e");
                    var body = Expression.Equal(Expression.Convert(Expression.Property(p, name), typeof(int?)), Expression.Constant((int?)id, typeof(int?)));
                    query = query.Where(Expression.Lambda<Func<T, bool>>(body, p));
                }
            }
            if (excludedFilters != null && excludedFilters.Contains(name, StringComparer.OrdinalIgnoreCase))
                continue;
            var prop = typeof(T).GetProperty(name)!;
            var f = new CrudFilter { Name = name, Label = LabelOf(prop), Options = await FilterOptionsAsync(name, fk.PrincipalEntityType.ClrType) };
            filters.Add(f);
        }
        foreach (var ep in allProps.Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType).IsEnum && (p.Name.EndsWith("Status") || p.Name == "Audience")))
        {
            if (excludedFilters != null && excludedFilters.Contains(ep.Name, StringComparer.OrdinalIgnoreCase))
                continue;
            var raw = Request.Query[ep.Name].ToString();
            var et = Nullable.GetUnderlyingType(ep.PropertyType) ?? ep.PropertyType;
            filters.Add(new CrudFilter { Name = ep.Name, Label = LabelOf(ep), Options = Enum.GetNames(et).Select(n => new SelectListItem(EnumLabel(et, n), n)).ToList() });
            qs[ep.Name] = raw;
            if (Enum.TryParse(et, raw, out var ev))
            {
                var p = Expression.Parameter(typeof(T), "e");
                var body = Expression.Equal(Expression.Convert(Expression.Property(p, ep.Name), et), Expression.Constant(ev, et));
                query = query.Where(Expression.Lambda<Func<T, bool>>(body, p));
            }
        }
        foreach (var extra in await ExtraFiltersAsync())
        {
            filters.Add(extra);
            var raw = Request.Query[extra.Name].ToString();
            qs[extra.Name] = string.IsNullOrWhiteSpace(raw) ? null : raw;
        }

        string? dateFilter = null;
        if (HasDateFilter)
        {
            dateFilter = Request.Query["date"].ToString();
            if (string.IsNullOrWhiteSpace(dateFilter) && DefaultDateFilter.HasValue)
                dateFilter = DefaultDateFilter.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            qs["date"] = dateFilter;
            if (!DateOnly.TryParse(dateFilter, CultureInfo.InvariantCulture, DateTimeStyles.None, out var selectedDate))
            {
                selectedDate = DefaultDateFilter ?? DateOnly.FromDateTime(DateTime.Today);
                dateFilter = selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                qs["date"] = dateFilter;
            }
            query = ApplyDateFilter(query, selectedDate);
        }

        if (typeof(T) == typeof(Student) && int.TryParse(Request.Query["focusedStudentId"].ToString(), out var focusedSid) && focusedSid > 0)
        {
            qs["focusedStudentId"] = focusedSid.ToString(CultureInfo.InvariantCulture);
            query = query.Where(e => e.Id == focusedSid);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            if (typeof(T) == typeof(Student) && qs.ContainsKey("focusedStudentId"))
            {
                // Already narrowed to the specific selected student by ID
            }
            else
            {
            var param = Expression.Parameter(typeof(T), "e");
            var ilike = typeof(NpgsqlDbFunctionsExtensions).GetMethod("ILike", new[] { typeof(DbFunctions), typeof(string), typeof(string) })!;
            Expression? any = null;
            var pattern = Expression.Constant($"%{q.Trim()}%");
            foreach (var sp in allProps.Where(p => p.PropertyType == typeof(string) && !IsFile(p)))
            {
                var call = Expression.Call(ilike, Expression.Constant(EF.Functions), Expression.Property(param, sp), pattern);
                any = any == null ? call : Expression.OrElse(any, call);
            }
            var isStudentArea = string.Equals(AreaName, "Student", StringComparison.OrdinalIgnoreCase);
            var searchableNavProps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Name", "Code", "Title", "Author", "FullName", "RollNo", "RegistrationNo", "InvoiceNo", "ReceiptNo", "ApplicationNo"
            };
            foreach (var fk in fks.Values)
            {
                if (fk.DependentToPrincipal == null) continue;
                if (isStudentArea && fk.PrincipalEntityType.ClrType == typeof(Student)) continue;
                var navExpr = Expression.Property(param, fk.DependentToPrincipal.Name);
                foreach (var np in fk.PrincipalEntityType.ClrType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.PropertyType == typeof(string) && searchableNavProps.Contains(p.Name)))
                {
                    var call = Expression.Call(ilike, Expression.Constant(EF.Functions), Expression.Property(navExpr, np), pattern);
                    any = any == null ? call : Expression.OrElse(any, call);
                }
            }
            if (any != null) query = query.Where(Expression.Lambda<Func<T, bool>>(any, param));
            }
        }

        var total = await query.CountAsync();

        var sortName = allProps.Any(p => p.Name == sort) || sort == "Id" || sort == "CreatedAt" ? sort! : DefaultSort;
        var sortProp = typeof(T).GetProperty(sortName)!;
        var sp2 = Expression.Parameter(typeof(T), "e");
        var keySel = Expression.Lambda(Expression.Property(sp2, sortProp), sp2);
        var methodName = dir == "asc" || (dir != "desc" && sortName != "Id" && sortName != "CreatedAt" && string.IsNullOrEmpty(dir)) ? "OrderBy" : "OrderByDescending";
        if (typeof(T) == typeof(Student) && sortName == nameof(Student.RollNo))
        {
            // Regular students first, semester-repeat "(SR)" rows next, and
            // imported/migrated "(mig)" rows last, regardless of RollNo value.
            var students = (IQueryable<Student>)(object)query;
            students = methodName == "OrderBy"
                ? students.OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0)).ThenBy(s => s.RollNo).ThenBy(s => s.FullName)
                : students.OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0)).ThenByDescending(s => s.RollNo).ThenBy(s => s.FullName);
            query = (IQueryable<T>)(object)students;
        }
        else
        {
            query = (IQueryable<T>)typeof(Queryable).GetMethods().First(m => m.Name == methodName && m.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(T), sortProp.PropertyType).Invoke(null, new object[] { query, keySel })!;
        }

        if (export is "xlsx" or "pdf")
        {
            var all = await query.Take(10000).ToListAsync();
            var table = new ReportTable { Title = Title, Columns = listProps.Select(LabelOf).ToList() };
            foreach (var e in all) table.Rows.Add(listProps.Select(p => DisplayCell(p, e, fks)).ToArray());
            table.Summary.Add(("Total records", all.Count.ToString()));
            return export == "xlsx"
                ? File(Reports.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{ControllerName}-{DateTime.Now:yyyyMMdd}.xlsx")
                : File(Reports.ToPdf(table), "application/pdf", $"{ControllerName}-{DateTime.Now:yyyyMMdd}.pdf");
        }

        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pages);
        loadedPages = Math.Clamp(loadedPages, 1, pages);
        var effectiveLoaded = page == 1 && loadedPages > 1 ? loadedPages : 1;
        qs["loadedPages"] = effectiveLoaded > 1 ? effectiveLoaded.ToString(CultureInfo.InvariantCulture) : null;
        var items = effectiveLoaded > 1
            ? await query.Take(effectiveLoaded * PageSize).ToListAsync()
            : await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new CrudIndexVm
        {
            Title = Title, SearchPlaceholder = SearchPlaceholder, Area = AreaName, Controller = ControllerName, Q = q, Page = page, Pages = pages, LoadedPages = effectiveLoaded, Total = total, PageSize = PageSize,
            RecycleBinCount = recycleBinCount, ShowRecycleBinRetention = ShowRecycleBinRetention,
            Sort = sortName, Dir = methodName == "OrderBy" ? "asc" : "desc", Filters = filters, Query = qs,
            HasDateFilter = HasDateFilter, DateFilter = dateFilter,
            CanCreate = CanCreate, CanEdit = CanEdit, CanDelete = CanDelete, RowActions = RowActions, ToolbarActions = ToolbarActions,
            ColumnNames = listProps.Select(LabelOf).ToList(), ColumnKeys = listProps.Select(p => p.Name).ToList()
        };
        var imgProp = props.FirstOrDefault(p => IsFile(p) && p.Name is "Photo" or "ImageUrl");
        foreach (var e in items)
        {
            DateTime? deletedAt = e.IsDeleted ? (e.DeletedAt ?? e.UpdatedAt ?? e.CreatedAt) : null;
            int? expiresInDays = (e.IsDeleted && ShowRecycleBinRetention && deletedAt.HasValue)
                ? Math.Max(0, Services.RecycleBinService.RetentionDays - (int)Math.Floor((DateTime.UtcNow - deletedAt.Value).TotalDays))
                : null;
            vm.Rows.Add(new CrudRow
            {
                Id = e.Id,
                Cells = listProps.Select(p => DisplayCell(p, e, fks)).ToList(),
                StudentStatus = e is Student student ? student.Status.ToString() : null,
                Image = imgProp?.GetValue(e) as string,
                CanEditRow = CanEditEntity(e),
                CanDeleteRow = CanDeleteEntity(e),
                DeletedAt = deletedAt,
                ExpiresInDays = expiresInDays
            });
        }

        if (typeof(T) == typeof(Student) && items.Count == 1 && (!string.IsNullOrWhiteSpace(q) || qs.ContainsKey("focusedStudentId")))
        {
            vm.FocusedStudentProfile = await Svc<AdmissionService>().BuildStudent360Async(items[0].Id, AreaName, CanEdit);
        }

        return View("~/Views/Shared/Crud/Index.cshtml", vm);
    }

    // ---- details ----
    public virtual async Task<IActionResult> Details(int id)
    {
        var e = await (await ScopeAsync(WithIncludes(Db.Set<T>().AsNoTracking()))).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        var fks = Fks();
        var vm = new CrudDetailsVm { Title = Title, Area = AreaName, Controller = ControllerName, Id = id, CanEdit = CanEditEntity(e) };
        foreach (var p in AllProps().Where(p => !IsFile(p))) vm.Items.Add((LabelOf(p), DisplayCell(p, e, fks)));
        vm.Image = FormProps().FirstOrDefault(p => IsFile(p) && p.Name is "Photo" or "ImageUrl")?.GetValue(e) as string;
        return View("~/Views/Shared/Crud/Details.cshtml", vm);
    }

    [HttpGet]
    public virtual async Task<IActionResult> UpdateStatus(int id, string? returnUrl = null)
    {
        if (!CanChangeStudentStatus || typeof(T) != typeof(Student)) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>())).FirstOrDefaultAsync(x => x.Id == id);
        if (e is not Student s) return NotFound();
        return View("~/Views/Shared/Crud/StudentStatus.cshtml", new StudentStatusVm
        {
            Id = s.Id, Area = AreaName, Controller = ControllerName, FullName = s.FullName,
            RollNo = s.RollNo, RegistrationNo = s.RegistrationNo, Status = s.Status,
            ReturnUrl = returnUrl
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> UpdateStatus(int id, PersonStatus status, string? reason, string? returnUrl = null)
    {
        if (!CanChangeStudentStatus || typeof(T) != typeof(Student)) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>())).FirstOrDefaultAsync(x => x.Id == id);
        if (e is not Student s) return NotFound();
        var oldStatus = s.Status;

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "A mandatory reason must be provided when updating student account status.";
            return RedirectToAction(nameof(UpdateStatus), new { id, returnUrl });
        }

        var cleanReason = reason.Trim();

        // If status didn't change, do not send email or create duplicate history
        if (oldStatus == status)
        {
            TempData["Info"] = $"Student status remains unchanged as {status}.";
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return BackToIndexWithState();
        }

        s.Status = status;
        if (s.UserId != null)
        {
            var um = Svc<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(s.UserId);
            if (u != null)
            {
                u.IsActive = status == PersonStatus.Active;
                await um.UpdateAsync(u);
                await um.UpdateSecurityStampAsync(u);
            }
        }
        await Db.SaveChangesAsync();

        // Capture actor info
        var actorUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "system";
        var actorName = User.Identity?.Name ?? "Administrator";
        var actorRole = User.IsInRole(Roles.Admin) ? Roles.Admin
                      : (User.IsInRole(Roles.HOD) ? Roles.HOD
                      : (User.IsInRole(Roles.Teacher) ? Roles.Teacher : "Staff"));

        // Audit Log
        await Audit.LogAsync("UpdateStatus", "Student", $"{s.RollNo ?? s.RegistrationNo} - {s.FullName}: {oldStatus} -> {status}. Reason: {cleanReason}");

        // Record status change history
        var history = new StudentStatusHistory
        {
            StudentId = s.Id,
            FromStatus = oldStatus,
            ToStatus = status,
            Reason = cleanReason,
            ChangedByUserId = actorUserId,
            ChangedByName = actorName,
            ChangedByRole = actorRole,
            ChangedAt = DateTime.UtcNow,
            EmailDeliveryStatus = "NotApplicable"
        };

        // Send email notification to student if valid registered email exists
        if (!string.IsNullOrWhiteSpace(s.Email) && s.Email.Contains('@'))
        {
            var emailService = Svc<EmailService>();
            if (emailService != null && emailService.IsConfigured)
            {
                var nextSteps = status switch
                {
                    PersonStatus.Active => "Your student portal account is now active. You may log in normally using your credentials.",
                    PersonStatus.Inactive => $"Your account has been marked as Inactive by {actorName}, {actorRole}, for the following reason: {cleanReason}.\n\nPlease visit Government Degree College Madyan and contact the college administration for clarification and further instructions.",
                    PersonStatus.Suspended => $"Your account has been marked as Suspended by {actorName}, {actorRole}, for the following reason: {cleanReason}.\n\nPlease visit Government Degree College Madyan and contact the college administration for clarification and further instructions.",
                    PersonStatus.StruckOff => $"Your account has been marked as Struck Off by {actorName}, {actorRole}, for the following reason: {cleanReason}.\n\nPlease visit Government Degree College Madyan immediately to resolve your attendance/enrollment status.",
                    _ => $"Your student account status has been changed to {status} by {actorName}, {actorRole}. Please contact the college administration if you have questions."
                };

                var emailSubject = $"Important: Student Account Status Changed to {status} — GDC Madyan";
                var emailBody = $"Dear {s.FullName},\n\nThis is an official notification regarding your student record at Government Degree College Madyan, Swat.\n\n" +
                                $"Student Name: {s.FullName}\n" +
                                $"Student ID / Reg No: {s.RegistrationNo ?? s.StudentUniqueId ?? s.RollNo ?? "N/A"}\n" +
                                $"Previous Status: {oldStatus}\n" +
                                $"New Status: {status}\n" +
                                $"Reason for Change: {cleanReason}\n" +
                                $"Updated By: {actorName} ({actorRole})\n" +
                                $"Date & Time: {DateTime.Now:dd MMM yyyy, hh:mm tt}\n\n" +
                                $"Instructions / Next Steps:\n{nextSteps}\n\n" +
                                $"Regards,\nCollege Administration\nGovernment Degree College Madyan, Swat";

                var (sent, note) = await emailService.SendEmailAsync(s.Email, s.FullName, emailSubject, emailBody);
                history.EmailDeliveryStatus = sent ? "Sent" : "Failed";
                history.EmailDeliveryNote = sent ? null : note;
            }
            else
            {
                history.EmailDeliveryStatus = "Failed";
                history.EmailDeliveryNote = "Email service (SMTP) is not configured.";
            }
        }
        else
        {
            history.EmailDeliveryStatus = "NoEmail";
            history.EmailDeliveryNote = "No valid email address registered for student.";
        }

        Db.StudentStatusHistories.Add(history);
        await Db.SaveChangesAsync();

        TempData["Success"] = $"Student status for {s.FullName} updated to {status} and recorded in history.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return BackToIndexWithState();
    }

    // ---- create / edit ----
    public virtual async Task<IActionResult> Create()
    {
        var e = new T();
        await OnCreatedDefaults(e);
        foreach (var kv in Request.Query)   // allow prefilled values e.g. ?StudentId=3
        {
            var p = typeof(T).GetProperty(kv.Key);
            if (p != null && p.CanWrite && IsScalar(p.PropertyType)) TrySet(p, e, kv.Value.ToString());
        }
        return View("~/Views/Shared/Crud/Form.cshtml", await BuildForm(e, 0));
    }

    public virtual async Task<IActionResult> Edit(int id)
    {
        if (!CanEdit) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>())).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        if (!CanEditEntity(e)) { TempData["Error"] = "Only the author who created this record can edit it."; return RedirectToAction(nameof(Index)); }
        return View("~/Views/Shared/Crud/Form.cshtml", await BuildForm(e, id));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual Task<IActionResult> Create(IFormCollection _) => Save(0);

    [HttpPost, ValidateAntiForgeryToken]
    public virtual Task<IActionResult> Edit(int id, IFormCollection _) => Save(id);

    private async Task<IActionResult> Save(int id)
    {
        if (id == 0 && !CanCreate) return Forbid();
        if (id != 0 && !CanEdit) return Forbid();
        var isNew = id == 0;
        T? e = isNew ? new T() : await (await ScopeAsync(Db.Set<T>())).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        if (!isNew && !CanEditEntity(e)) { TempData["Error"] = "Only the author who created this record can edit it."; return RedirectToAction(nameof(Index)); }

        var props = FormProps();
        var names = props.Where(p => !IsFile(p)).Select(p => p.Name).ToHashSet();
        await TryUpdateModelAsync(e, "", m => m.PropertyName != null && names.Contains(m.PropertyName));

        var fks = Fks();
        foreach (var p in props.Where(p => fks.ContainsKey(p.Name) && Nullable.GetUnderlyingType(p.PropertyType) == null))
            if (ModelState.TryGetValue(p.Name, out var st) && st.Errors.Count > 0 && string.IsNullOrEmpty(Request.Form[p.Name]))
            {
                ModelState.Remove(p.Name);
                if (!(typeof(T) == typeof(Course) && p.Name == "DepartmentId" && !string.IsNullOrWhiteSpace(Request.Form["NewDepartmentName"])))
                    ModelState.AddModelError(p.Name, $"Please select {LabelOf(p).ToLower()}.");
            }

        // file uploads
        foreach (var p in props.Where(IsFile))
        {
            var file = Request.Form.Files[p.Name];
            if (file is { Length: > 0 })
            {
                var imagesOnly = p.Name is "Photo" or "ImageUrl";
                var (url, err) = await Files.SaveAsync(file, typeof(T).Name.ToLower(), imagesOnly, recordMedia: false);
                if (err != null) ModelState.AddModelError(p.Name, err); else p.SetValue(e, url);
            }
            else if (Request.Form[p.Name + "_remove"] == "true") p.SetValue(e, null);
        }

        // ---- multi-select (e.g. several weekdays at once) : one record per selected value ----
        var targets = new List<T> { e };
        var multiProp = isNew && MultiSelectEnumField != null ? typeof(T).GetProperty(MultiSelectEnumField) : null;
        if (multiProp != null && multiProp.PropertyType.IsEnum)
        {
            var picked = Request.Form[multiProp.Name].SelectMany(v => (v ?? "").Split(',')).Select(v => v.Trim()).Where(v => v.Length > 0)
                .Distinct().Where(v => Enum.TryParse(multiProp.PropertyType, v, true, out var pv) && Enum.IsDefined(multiProp.PropertyType, pv!)).ToList();
            ModelState.Remove(multiProp.Name);
            if (picked.Count == 0)
                ModelState.AddModelError(multiProp.Name, $"Please select at least one {LabelOf(multiProp).ToLower()}.");
            else
            {
                multiProp.SetValue(e, Enum.Parse(multiProp.PropertyType, picked[0], true));
                var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;
                foreach (var extra in picked.Skip(1))
                {
                    var c = (T)clone.Invoke(e, null)!;
                    multiProp.SetValue(c, Enum.Parse(multiProp.PropertyType, extra, true));
                    targets.Add(c);
                }
            }
        }

        string? custom = null;
        if (ModelState.IsValid)
            foreach (var t in targets)
            {
                var err = await ValidateAsync(t, isNew);
                if (err == null) continue;
                custom = targets.Count > 1 && multiProp != null ? $"{EnumLabel(multiProp.PropertyType, multiProp.GetValue(t)!.ToString()!)}: {err} Nothing was saved." : err;
                break;
            }
        if (custom != null) ModelState.AddModelError("", custom);

        if (!ModelState.IsValid)
            return View("~/Views/Shared/Crud/Form.cshtml", await BuildForm(e, id, true));

        try
        {
            foreach (var t in targets)
            {
                await BeforeSaveAsync(t, isNew);
                if (isNew) Db.Set<T>().Add(t);
            }
            await Db.SaveChangesAsync();
            await AfterSaveBatchAsync(targets, isNew);
            foreach (var t in targets)
            {
                await Audit.LogAsync(isNew ? "Create" : "Update", typeof(T).Name, $"{Title} #{t.Id}" + (t is IHasLabel l ? $" ({l.Label})" : ""));
            }
            TempData["Success"] = targets.Count > 1
                ? $"{targets.Count} {Title.TrimEnd('s').ToLower()} entries saved ({string.Join(", ", targets.Select(t => EnumLabel(multiProp!.PropertyType, multiProp.GetValue(t)!.ToString()!)))})."
                : $"{Title.TrimEnd('s')} saved successfully.";
            return BackToIndexWithState();
        }
        catch (DbUpdateException ex)
        {
            ModelState.AddModelError("", DbErrorMessage(ex));
            if (isNew) foreach (var t in targets) Db.Entry(t).State = EntityState.Detached;
            return View("~/Views/Shared/Crud/Form.cshtml", await BuildForm(e, id, true));
        }
    }

    protected static string DbErrorMessage(DbUpdateException ex) => ex.InnerException is PostgresException pg
        ? pg.SqlState switch
        {
            "23505" => "A record with the same unique value already exists (duplicate).",
            "23503" => "This record is linked to other data and cannot be saved/removed.",
            "23502" => "A required value is missing.",
            _ => "Database error: " + pg.MessageText
        }
        : "Database error while saving. Please check your data.";

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> Delete(int id)
    {
        if (!CanDelete) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>())).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        if (!CanDeleteEntity(e)) { TempData["Error"] = "Only the author who created this record can delete it."; return BackToIndexWithState(); }
        try
        {
            e.IsDeleted = true;
            e.DeletedAt = DateTime.UtcNow;
            await Db.SaveChangesAsync();
            await Audit.LogAsync("Delete", typeof(T).Name, $"{Title} #{id}" + (e is IHasLabel l ? $" ({l.Label})" : ""));
            TempData["Success"] = "Record moved to Recycle Bin.";
        }
        catch (DbUpdateException ex) { TempData["Error"] = DbErrorMessage(ex); }
        return BackToIndexWithState();
    }

    /// <summary>Called after several records were deleted together (override to clean up related data, e.g. login accounts).</summary>
    protected virtual Task AfterBulkDeleteAsync(List<T> deleted) => Task.CompletedTask;

    /// <summary>Deletes all the selected records at once (Ctrl+click / Shift+click selection on the list screens).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> BulkDelete(int[] ids)
    {
        if (!CanDelete) return Forbid();
        ids = (ids ?? Array.Empty<int>()).Distinct().ToArray();
        if (ids.Length == 0) { TempData["Error"] = "Select at least one record first (Ctrl+click on rows)."; return BackToIndexWithState(); }
        var items = await (await ScopeAsync(Db.Set<T>())).Where(x => ids.Contains(x.Id)).ToListAsync();
        var allowed = items.Where(CanDeleteEntity).ToList();
        try
        {
            var now = DateTime.UtcNow;
            foreach (var e in allowed) { e.IsDeleted = true; e.DeletedAt = now; }
            await Db.SaveChangesAsync();
            await AfterBulkDeleteAsync(allowed);
            await Audit.LogAsync("BulkDelete", typeof(T).Name, $"{Title}: {allowed.Count} records deleted (ids {string.Join(", ", allowed.Select(a => a.Id))})");
            TempData["Success"] = $"{allowed.Count} record(s) moved to Recycle Bin.";
            var skipped = ids.Length - allowed.Count;
            if (skipped > 0) TempData["Error"] = $"{skipped} selected record(s) could not be deleted (not allowed or not found).";
        }
        catch (DbUpdateException ex) { TempData["Error"] = DbErrorMessage(ex); }
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> BulkRestore(int[] ids)
    {
        if (!CanDelete) return Forbid();
        ids = (ids ?? Array.Empty<int>()).Distinct().ToArray();
        if (ids.Length == 0) { TempData["Error"] = "Select at least one record first."; return BackToIndexWithState(); }
        var items = await (await ScopeAsync(Db.Set<T>().IgnoreQueryFilters())).Where(x => ids.Contains(x.Id) && x.IsDeleted).ToListAsync();
        var allowed = items.Where(CanDeleteEntity).ToList();
        if (allowed.Count == 0) { TempData["Error"] = "No restorable records found."; return BackToIndexWithState(); }
        foreach (var e in allowed) { e.IsDeleted = false; e.DeletedAt = null; }
        await Db.SaveChangesAsync();
        foreach (var e in allowed) await AfterRestoreAsync(e);
        await Audit.LogAsync("BulkRestore", typeof(T).Name, $"{Title}: {allowed.Count} record(s) restored (ids {string.Join(", ", allowed.Select(a => a.Id))})");
        TempData["Success"] = $"{allowed.Count} record(s) restored.";
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> BulkPermanentDelete(int[] ids)
    {
        if (!CanDelete) return Forbid();
        ids = (ids ?? Array.Empty<int>()).Distinct().ToArray();
        if (ids.Length == 0) { TempData["Error"] = "Select at least one record first."; return BackToIndexWithState(); }
        var items = await (await ScopeAsync(Db.Set<T>().IgnoreQueryFilters())).Where(x => ids.Contains(x.Id) && x.IsDeleted).ToListAsync();
        int okCount = 0;
        var errors = new List<string>();
        foreach (var e in items.Where(CanDeleteEntity))
        {
            var (handled, err) = await PermanentDeleteEntityAsync(e);
            if (handled)
            {
                if (string.IsNullOrWhiteSpace(err)) okCount++;
                else errors.Add(err);
                continue;
            }
            try
            {
                Db.Set<T>().Remove(e);
                await Db.SaveChangesAsync();
                okCount++;
            }
            catch (DbUpdateException ex) { errors.Add(DbErrorMessage(ex)); }
        }
        if (okCount > 0)
        {
            await Audit.LogAsync("BulkPermanentDelete", typeof(T).Name, $"{Title}: {okCount} record(s) permanently deleted");
            TempData["Success"] = $"{okCount} record(s) permanently deleted.";
        }
        if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors.Distinct());
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> Restore(int id)
    {
        if (!CanDelete) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>().IgnoreQueryFilters())).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null || !e.IsDeleted) return NotFound();
        e.IsDeleted = false;
        e.DeletedAt = null;
        await Db.SaveChangesAsync();
        await AfterRestoreAsync(e);
        await Audit.LogAsync("Restore", typeof(T).Name, $"{Title} #{id}" + (e is IHasLabel l ? $" ({l.Label})" : ""));
        TempData["Success"] = "Record restored successfully.";
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> PermanentDelete(int id)
    {
        if (!CanDelete) return Forbid();
        var e = await (await ScopeAsync(Db.Set<T>().IgnoreQueryFilters())).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null || !e.IsDeleted) return NotFound();
        if (!CanDeleteEntity(e)) { TempData["Error"] = "You do not have permission to permanently delete this record."; return BackToIndexWithState(); }

        var (handled, error) = await PermanentDeleteEntityAsync(e);
        if (handled)
        {
            if (string.IsNullOrWhiteSpace(error))
            {
                await Audit.LogAsync("PermanentDelete", typeof(T).Name, $"{Title} #{id}");
                TempData["Success"] = "Record permanently deleted from the database.";
            }
            else
            {
                TempData["Error"] = error;
            }
            return BackToIndexWithState();
        }

        try
        {
            Db.Set<T>().Remove(e);
            await Db.SaveChangesAsync();
            await Audit.LogAsync("PermanentDelete", typeof(T).Name, $"{Title} #{id}");
            TempData["Success"] = "Record permanently deleted from the database.";
        }
        catch (DbUpdateException ex) { TempData["Error"] = DbErrorMessage(ex); }
        return BackToIndexWithState();
    }

    protected virtual object? GroupKey(T e) => null;

    [HttpPost, ValidateAntiForgeryToken] public virtual Task<IActionResult> Up(int id) => Move(id, "up");
    [HttpPost, ValidateAntiForgeryToken] public virtual Task<IActionResult> Down(int id) => Move(id, "down");

    private async Task<IActionResult> Move(int id, string dir)
    {
        var sp = typeof(T).GetProperty("SortOrder");
        if (sp == null || !CanEdit) return NotFound();
        var all = (await (await ScopeAsync(Db.Set<T>())).ToListAsync()).OrderBy(x => (int)sp.GetValue(x)!).ThenBy(x => x.Id).ToList();
        var target = all.FirstOrDefault(x => x.Id == id);
        if (target == null) return NotFound();
        var group = all.Where(x => Equals(GroupKey(x), GroupKey(target))).ToList();
        var i = group.IndexOf(target);
        var j = dir == "up" ? i - 1 : i + 1;
        if (j >= 0 && j < group.Count) { group.RemoveAt(i); group.Insert(j, target); }
        for (int k = 0; k < group.Count; k++) sp.SetValue(group[k], k + 1);
        await Db.SaveChangesAsync();
        await AfterSaveAsync(target, false);
        return BackToIndexWithState();
    }

    // ---- helpers ----
    private void TrySet(PropertyInfo p, T e, string raw)
    {
        try
        {
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            object? v = t.IsEnum ? Enum.Parse(t, raw) : t == typeof(DateOnly) ? DateOnly.Parse(raw) : t == typeof(TimeOnly) ? TimeOnly.Parse(raw) : Convert.ChangeType(raw, t, CultureInfo.InvariantCulture);
            p.SetValue(e, v);
        }
        catch { }
    }

    protected async Task<CrudFormVm> BuildForm(T e, int id, bool posted = false)
    {
        var fks = Fks();
        var retUrl = Request.Query["returnUrl"].ToString();
        if (string.IsNullOrWhiteSpace(retUrl) && Request.HasFormContentType) retUrl = Request.Form["returnUrl"].ToString();
        var vm = new CrudFormVm { Title = (id == 0 ? "Add " : "Edit ") + Title.TrimEnd('s'), Area = AreaName, Controller = ControllerName, Id = id, ReturnUrl = retUrl };
        foreach (var p in FormProps())
        {
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            var nullable = Nullable.GetUnderlyingType(p.PropertyType) != null || (p.PropertyType == typeof(string) && !p.IsDefined(typeof(RequiredAttribute)));
            var f = new CrudField { Name = p.Name, Label = LabelOf(p), Required = p.IsDefined(typeof(RequiredAttribute)) || (!nullable && (fks.ContainsKey(p.Name))), IsFk = fks.ContainsKey(p.Name) };
            var val = p.GetValue(e);
            if (posted && Request.HasFormContentType && Request.Form.ContainsKey(p.Name) && !IsFile(p)) f.Value = Request.Form[p.Name].ToString();
            else f.Value = FormatValue(val, t, false);
            if (t == typeof(bool) && posted) f.Value = Request.Form[p.Name].ToString().Contains("true") ? "true" : "false";
            if (IsFile(p)) { f.Kind = "file"; f.Current = val as string; f.Value = null; vm.HasFile = true; }
            else if (f.IsFk) { f.Kind = "select"; f.Options = await FormOptionsAsync(p.Name, fks[p.Name].PrincipalEntityType.ClrType); if (id != 0 && p.Name == "ParentId") f.Options.RemoveAll(o => o.Value == id.ToString()); }
            else if (id == 0 && t.IsEnum && p.Name == MultiSelectEnumField)
            {
                f.Kind = "multienum"; f.Required = true;
                var names = Enum.GetNames(t).ToList();
                if (t == typeof(DayOfWeek)) names = names.OrderBy(n => ((int)Enum.Parse<DayOfWeek>(n) + 6) % 7).ToList();   // Monday first
                f.Options = names.Select(n => new SelectListItem(EnumLabel(t, n), n)).ToList();
            }
            else if (t.IsEnum)
            {
                f.Kind = "select";
                var enumNames = Enum.GetNames(t).ToList();
                f.Options = enumNames.Select(n => new SelectListItem(EnumLabel(t, n), n)).ToList();
                f.Required = true;
            }
            else if (t == typeof(bool)) f.Kind = "bool";
            else if (t == typeof(DateOnly)) f.Kind = "date";
            else if (t == typeof(TimeOnly)) f.Kind = "time";
            else if (t == typeof(int) || t == typeof(long)) f.Kind = "number";
            else if (t == typeof(decimal) || t == typeof(double)) f.Kind = "decimal";
            else if (p.GetCustomAttribute<DataTypeAttribute>()?.DataType == DataType.Password) { f.Kind = "password"; f.Value = ""; }
            else if (p.GetCustomAttribute<DataTypeAttribute>()?.DataType == DataType.MultilineText) f.Kind = "textarea";
            else if (p.IsDefined(typeof(EmailAddressAttribute))) f.Kind = "email";
            vm.Fields.Add(f);
        }
        return vm;
    }
}
