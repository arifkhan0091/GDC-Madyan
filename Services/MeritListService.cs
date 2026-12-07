using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CollegeMS.Services;

public class MeritListService
{
    private readonly AppDbContext _db;
    private readonly AdmissionIdHelper _ids;
    private readonly NumberService _numbers;
    private readonly AdmissionNotificationService _notif;
    private readonly SiteService _site;

    public MeritListService(
        AppDbContext db,
        AdmissionIdHelper ids,
        NumberService numbers,
        AdmissionNotificationService notif,
        SiteService site)
    {
        _db = db;
        _ids = ids;
        _numbers = numbers;
        _notif = notif;
        _site = site;
    }

    public async Task<(bool Ok, string Message, MeritListRound? Round)> GenerateDraftAsync(
        int cycleId,
        int courseId,
        int roundNumber,
        DateOnly feeDeadline,
        string adminUserId,
        string adminName)
    {
        var cycle = await _db.AdmissionSessionCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cycleId);
        var course = await _db.Courses.AsNoTracking().Include(c => c.Department).FirstOrDefaultAsync(c => c.Id == courseId);
        if (cycle == null || course == null)
            return (false, "Invalid Admission Session or Program selected.", null);

        var sesProg = await _db.AdmissionSessionPrograms.AsNoTracking()
            .FirstOrDefaultAsync(p => p.AdmissionSessionCycleId == cycleId && p.CourseId == courseId);
        int totalSeats = sesProg?.TotalSeats ?? 30;

        var enrolledIds = await _db.Admissions.AsNoTracking()
            .Where(a => a.AdmissionSessionCycleId == cycleId && a.CourseId == courseId && (a.Status == AdmissionStatus.Enrolled || a.StudentId != null))
            .Select(a => a.Id)
            .ToListAsync();
        int enrolledCount = enrolledIds.Count;
        if (cycle.AcademicSessionId.HasValue)
        {
            var stuCount = await _db.Students.AsNoTracking()
                .CountAsync(s => s.AcademicSessionId == cycle.AcademicSessionId.Value && s.CourseId == courseId && s.Status == PersonStatus.Active);
            enrolledCount = Math.Max(enrolledCount, stuCount);
        }

        var alreadySelectedAdmissionIds = await _db.MeritListEntries.AsNoTracking()
            .Where(e => e.MeritListRound != null
                        && e.MeritListRound.AdmissionSessionCycleId == cycleId
                        && e.MeritListRound.CourseId == courseId
                        && e.MeritListRound.Status == MeritRoundStatus.Published
                        && (e.SelectionStatus == MeritEntryStatus.Selected
                            || e.SelectionStatus == MeritEntryStatus.OfferAccepted
                            || e.SelectionStatus == MeritEntryStatus.FeePending
                            || e.SelectionStatus == MeritEntryStatus.Enrolled))
            .Select(e => e.AdmissionId)
            .ToHashSetAsync();

        var activeOffers = await _db.AdmissionOffers.AsNoTracking()
            .Where(o => o.MeritListRound != null
                        && o.MeritListRound.AdmissionSessionCycleId == cycleId
                        && o.CourseId == courseId
                        && (o.Status == AdmissionOfferStatus.Pending
                            || o.Status == AdmissionOfferStatus.Accepted
                            || o.Status == AdmissionOfferStatus.FeePaid))
            .ToListAsync();

        int remainingTotalSeats = Math.Max(0, totalSeats - enrolledCount - activeOffers.Count);

        var criterion = await _db.MeritCriteria.AsNoTracking()
            .FirstOrDefaultAsync(m => m.AdmissionSessionCycleId == cycleId && m.CourseId == courseId)
            ?? await _db.MeritCriteria.AsNoTracking()
                .FirstOrDefaultAsync(m => m.AdmissionSessionCycleId == cycleId && m.CourseId == null)
            ?? new MeritCriterion { AdmissionSessionCycleId = cycleId };

        var quotas = await _db.SeatQuotas.AsNoTracking()
            .Include(q => q.AdmissionCategory)
            .Where(q => q.AdmissionSessionCycleId == cycleId && q.CourseId == courseId && q.AdmissionCategory != null && q.AdmissionCategory.IsActive)
            .ToListAsync();

        var visibleQuotaIds = quotas
            .Where(q => q.IsVisible && !IsHiddenInRound(q.HiddenInRoundsCsv, roundNumber))
            .Select(q => q.AdmissionCategoryId)
            .ToHashSet();

        var candQ = _db.Admissions
            .Include(a => a.AdmissionCategory)
            .Where(a => a.AdmissionSessionCycleId == cycleId
                        && a.CourseId == courseId
                        && a.Status != AdmissionStatus.Rejected
                        && a.Status != AdmissionStatus.Enrolled
                        && a.StudentId == null
                        && a.MeritLifecycleStatus != MeritEntryStatus.AdmissionCancelled);

        if (criterion.RequireVerifiedStatus)
            candQ = candQ.Where(a => a.VerificationStatus == ApplicationVerificationStatus.Verified || a.Status == AdmissionStatus.Approved);

        var candidates = await candQ.ToListAsync();
        var eligible = new List<(Admission Adm, decimal MatricPct, decimal InterPct, decimal MatricPart, decimal InterPart, decimal CompositeScore)>();
        var allowedDistricts = (criterion.EligibleDistricts ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var a in candidates)
        {
            if (alreadySelectedAdmissionIds.Contains(a.Id)) continue;
            decimal interPct = a.InterPercentage ?? a.PreviousPercentage;
            decimal matricPct = a.MatricPercentage ?? interPct;

            if (interPct < criterion.MinInterPercentage) continue;
            if (a.MatricPercentage.HasValue && matricPct < criterion.MinMatricPercentage) continue;
            if (allowedDistricts.Count > 0 && (string.IsNullOrWhiteSpace(a.District) || !allowedDistricts.Contains(a.District.Trim())))
                continue;

            decimal matricPart = Math.Round(matricPct * criterion.MatricWeightagePercent / 100m, 2);
            decimal interPart = Math.Round(interPct * criterion.InterWeightagePercent / 100m, 2);
            decimal score = Math.Round(matricPart + interPart, 2);
            eligible.Add((a, matricPct, interPct, matricPart, interPart, score));
        }

        if (eligible.Count == 0)
            return (false, $"No eligible verified applicants found for {course.Name} (Round {roundNumber}). Verify eligible applications first.", null);

        var ordered = eligible.OrderByDescending(x => x.CompositeScore)
            .ThenBy(x => GetTieSortKey(x.Adm, x.MatricPct, x.InterPct, criterion.TieBreaker1))
            .ThenBy(x => GetTieSortKey(x.Adm, x.MatricPct, x.InterPct, criterion.TieBreaker2))
            .ThenBy(x => GetTieSortKey(x.Adm, x.MatricPct, x.InterPct, criterion.TieBreaker3))
            .ThenBy(x => x.Adm.Id)
            .ToList();

        var enrolledByCat = await _db.Admissions.AsNoTracking()
            .Where(a => a.AdmissionSessionCycleId == cycleId && a.CourseId == courseId && (a.Status == AdmissionStatus.Enrolled || a.StudentId != null) && a.AdmissionCategoryId != null)
            .GroupBy(a => a.AdmissionCategoryId!.Value)
            .Select(g => new { g.Key, C = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.C);

        var remainingQuotaSeats = new Dictionary<int, int>();
        foreach (var q in quotas)
        {
            if (!visibleQuotaIds.Contains(q.AdmissionCategoryId))
            {
                remainingQuotaSeats[q.AdmissionCategoryId] = 0;
                continue;
            }
            int used = enrolledByCat.GetValueOrDefault(q.AdmissionCategoryId)
                     + activeOffers.Count(o => o.AdmissionCategoryId == q.AdmissionCategoryId);
            remainingQuotaSeats[q.AdmissionCategoryId] = Math.Max(0, q.AllocatedSeats - used);
        }

        var prevRounds = await _db.MeritListRounds
            .Where(r => r.AdmissionSessionCycleId == cycleId && r.CourseId == courseId && r.RoundNumber == roundNumber)
            .ToListAsync();
        foreach (var pr in prevRounds) pr.IsLatestForRound = false;
        var prevVer = prevRounds.Select(r => (int?)r.Version).Max() ?? 0;

        var round = new MeritListRound
        {
            AdmissionSessionCycleId = cycleId,
            CourseId = courseId,
            RoundNumber = roundNumber,
            Version = prevVer + 1,
            IsLatestForRound = true,
            RoundTitle = $"{course.Name} — {(roundNumber switch { 1 => "1st", 2 => "2nd", 3 => "3rd", 5 => "Waiting", _ => $"{roundNumber}th" })} Merit List ({cycle.Name})",
            TotalProgramSeats = totalSeats,
            PreviouslyEnrolledCount = enrolledCount,
            AvailableSeatsThisRound = remainingTotalSeats,
            FeeSubmissionDeadline = feeDeadline,
            OfferExpiryDate = feeDeadline,
            Status = MeritRoundStatus.Draft,
            GeneratedByName = adminName
        };
        _db.MeritListRounds.Add(round);
        await _db.SaveChangesAsync();

        int selectedCount = 0;
        int waitingCount = 0;
        int rank = 1;
        decimal cutoff = 0m;
        var openCatId = quotas.FirstOrDefault(q => q.AdmissionCategory!.Code == "OPEN")?.AdmissionCategoryId
                     ?? ordered[0].Adm.AdmissionCategoryId ?? 0;

        foreach (var item in ordered)
        {
            var catId = item.Adm.AdmissionCategoryId ?? openCatId;
            var status = MeritEntryStatus.Waiting;

            if (selectedCount < remainingTotalSeats)
            {
                if (remainingQuotaSeats.TryGetValue(catId, out var qLeft) && qLeft > 0)
                {
                    status = MeritEntryStatus.Selected;
                    remainingQuotaSeats[catId] = qLeft - 1;
                    selectedCount++;
                    cutoff = item.CompositeScore;
                }
                else if (remainingQuotaSeats.TryGetValue(openCatId, out var openLeft) && openLeft > 0 && visibleQuotaIds.Contains(catId))
                {
                    status = MeritEntryStatus.Selected;
                    remainingQuotaSeats[openCatId] = openLeft - 1;
                    selectedCount++;
                    cutoff = item.CompositeScore;
                }
                else if (quotas.Count == 0)
                {
                    status = MeritEntryStatus.Selected;
                    selectedCount++;
                    cutoff = item.CompositeScore;
                }
            }
            if (status == MeritEntryStatus.Waiting) waitingCount++;

            _db.MeritListEntries.Add(new MeritListEntry
            {
                MeritListRoundId = round.Id,
                AdmissionId = item.Adm.Id,
                ApplicationNo = item.Adm.ApplicationNo,
                AdmissionCategoryId = catId > 0 ? catId : item.Adm.AdmissionCategoryId,
                Rank = rank++,
                MatricScorePart = item.MatricPart,
                InterScorePart = item.InterPart,
                MeritPercentage = item.CompositeScore,
                SelectionStatus = status
            });
        }

        round.SelectedCount = selectedCount;
        round.WaitingCount = waitingCount;
        round.CutoffPercentage = cutoff;

        _db.MeritListHistories.Add(new MeritListHistory
        {
            MeritListRoundId = round.Id,
            Version = round.Version,
            Action = "GeneratedDraft",
            Notes = $"Generated Draft v{round.Version}: {eligible.Count} eligible, {selectedCount} selected, {waitingCount} waiting.",
            PerformedByUserId = adminUserId,
            PerformedByName = adminName
        });
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "MeritListRound",
            EntityId = round.Id,
            Action = "MeritDraftGenerated",
            UpdatedValue = $"{round.RoundTitle} v{round.Version} | Selected={selectedCount} | Cutoff={cutoff:0.00}%",
            PerformedByUserId = adminUserId,
            PerformedByName = adminName
        });

        await _db.SaveChangesAsync();
        return (true, $"Draft Merit List generated with {selectedCount} selected and {waitingCount} waiting list candidates. Review and approve before publishing.", round);
    }

    private static bool IsHiddenInRound(string? csv, int roundNumber)
    {
        if (string.IsNullOrWhiteSpace(csv)) return false;
        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(x => int.TryParse(x, out var rn) && rn == roundNumber);
    }

    private static decimal GetTieSortKey(Admission a, decimal matricPct, decimal interPct, TieBreakerRule rule) => rule switch
    {
        TieBreakerRule.InterPercentageDesc => -interPct,
        TieBreakerRule.MatricPercentageDesc => -matricPct,
        TieBreakerRule.DateOfBirthAsc => a.DateOfBirth.DayNumber,
        TieBreakerRule.AppliedEarlierAsc => a.Id,
        _ => -interPct
    };

    public async Task<(bool Ok, string Message)> UpdateEntryAsync(int entryId, MeritEntryStatus entryStatus, decimal? compositeScore, string? notes, string adminName)
    {
        var entry = await _db.MeritListEntries.Include(e => e.MeritListRound).Include(e => e.Admission).FirstOrDefaultAsync(e => e.Id == entryId);
        if (entry?.MeritListRound == null) return (false, "Merit list entry not found.");
        if (entry.MeritListRound.Status is MeritRoundStatus.Published or MeritRoundStatus.Cancelled)
            return (false, "Published or cancelled merit lists cannot be directly modified. Unpublish or generate a new version first.");

        var prev = $"{entry.SelectionStatus} ({entry.MeritPercentage:0.00})";
        entry.SelectionStatus = entryStatus;
        if (compositeScore.HasValue) entry.MeritPercentage = Math.Clamp(compositeScore.Value, 0m, 100m);
        entry.Remarks = notes?.Trim();
        entry.IsManuallyEdited = true;

        _db.MeritListHistories.Add(new MeritListHistory
        {
            MeritListRoundId = entry.MeritListRoundId,
            Version = entry.MeritListRound.Version,
            Action = "EntryManuallyEdited",
            Notes = $"{entry.ApplicationNo}: {prev} -> {entry.SelectionStatus} ({entry.MeritPercentage:0.00}). {notes}",
            PerformedByName = adminName
        });
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "MeritListEntry",
            EntityId = entry.Id,
            ApplicationNo = entry.ApplicationNo,
            TrackingId = entry.Admission?.TrackingId,
            Action = "MeritEntryEdited",
            PreviousValue = prev,
            UpdatedValue = $"{entry.SelectionStatus} ({entry.MeritPercentage:0.00})",
            PerformedByName = adminName
        });
        await _db.SaveChangesAsync();
        return (true, $"Entry {entry.ApplicationNo} updated cleanly.");
    }

    public async Task<(bool Ok, string Message)> ApproveRoundAsync(int roundId, string adminUserId, string adminName)
    {
        var r = await _db.MeritListRounds.FirstOrDefaultAsync(x => x.Id == roundId);
        if (r == null) return (false, "Merit round not found.");
        if (r.Status != MeritRoundStatus.Draft && r.Status != MeritRoundStatus.Unpublished)
            return (false, $"Only Draft or Unpublished rounds can be approved (current: {r.Status}).");

        r.Status = MeritRoundStatus.Approved;
        r.ApprovedByName = adminName;
        r.ApprovedAt = DateTime.UtcNow;
        _db.MeritListHistories.Add(new MeritListHistory { MeritListRoundId = r.Id, Version = r.Version, Action = "ApprovedByAdmin", PerformedByUserId = adminUserId, PerformedByName = adminName });
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog { EntityType = "MeritListRound", EntityId = r.Id, Action = "MeritListApproved", UpdatedValue = r.RoundTitle, PerformedByUserId = adminUserId, PerformedByName = adminName });
        await _db.SaveChangesAsync();
        return (true, "Merit list approved by Admin. Click Publish Merit List when ready to make it public.");
    }

    public async Task<(bool Ok, string Message)> PublishRoundAsync(int roundId, string adminUserId, string adminName)
    {
        var r = await _db.MeritListRounds
            .Include(x => x.Course!).ThenInclude(c => c.Department)
            .Include(x => x.AdmissionSessionCycle)
            .Include(x => x.Entries.OrderBy(e => e.Rank))
            .ThenInclude(e => e.Admission)
            .FirstOrDefaultAsync(x => x.Id == roundId);
        if (r == null) return (false, "Merit round not found.");
        if (r.Status == MeritRoundStatus.Cancelled) return (false, "Cancelled merit lists cannot be published.");

        r.Status = MeritRoundStatus.Published;
        r.PublishedByName = adminName;
        r.PublishedAt = DateTime.UtcNow;
        if (r.ApprovedAt == null) { r.ApprovedByName = adminName; r.ApprovedAt = DateTime.UtcNow; }

        var expiry = r.FeeSubmissionDeadline ?? r.OfferExpiryDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(10));

        var admFeeStruct = await _db.FeeStructures.AsNoTracking()
            .Where(fs => fs.AdmissionFeeHeadType == AdmissionFeeHeadType.AdmissionFee && (fs.CourseId == null || fs.CourseId == r.CourseId))
            .OrderByDescending(fs => fs.CourseId != null)
            .FirstOrDefaultAsync();

        int offersCreated = 0;
        var notifQueue = new List<(string Event, Admission Adm, string Subject, string Email, string Wa)>();

        foreach (var entry in r.Entries)
        {
            var adm = entry.Admission;
            if (adm == null) continue;

            adm.CurrentMeritRound = r.RoundNumber;
            adm.MeritScore = entry.MeritPercentage;

            if (entry.SelectionStatus == MeritEntryStatus.Selected)
            {
                adm.MeritLifecycleStatus = MeritEntryStatus.Selected;
                if (adm.Status != AdmissionStatus.Enrolled)
                    adm.Status = AdmissionStatus.Approved;

                var existingOffer = await _db.AdmissionOffers.FirstOrDefaultAsync(o => o.AdmissionId == adm.Id && o.MeritListRoundId == r.Id);
                if (existingOffer == null)
                {
                    existingOffer = new AdmissionOffer
                    {
                        OfferCode = await _ids.GenerateOfferCodeAsync(),
                        AdmissionId = adm.Id,
                        MeritListRoundId = r.Id,
                        MeritListEntryId = entry.Id,
                        CourseId = r.CourseId,
                        AdmissionCategoryId = entry.AdmissionCategoryId ?? adm.AdmissionCategoryId,
                        OfferDate = DateOnly.FromDateTime(DateTime.Today),
                        ExpiryDate = expiry,
                        Status = AdmissionOfferStatus.Pending
                    };
                    _db.AdmissionOffers.Add(existingOffer);
                    await _db.SaveChangesAsync();
                    offersCreated++;

                    if (admFeeStruct != null && !await _db.StudentFees.AnyAsync(f => f.AdmissionOfferId == existingOffer.Id))
                    {
                        var inv = new StudentFee
                        {
                            InvoiceNo = await _numbers.NextInvoiceNoAsync(),
                            StudentId = null,
                            AdmissionId = adm.Id,
                            AdmissionOfferId = existingOffer.Id,
                            AdmissionSessionCycleId = r.AdmissionSessionCycleId,
                            IsAdmissionInvoice = true,
                            FeeStructureId = admFeeStruct.Id,
                            Amount = admFeeStruct.Amount,
                            Discount = 0,
                            DueDate = expiry,
                            Status = admFeeStruct.Amount == 0 ? FeeStatus.Paid : FeeStatus.Unpaid,
                            Remarks = $"{r.RoundTitle} Offer {existingOffer.OfferCode}"
                        };
                        _db.StudentFees.Add(inv);
                        await _db.SaveChangesAsync();
                    }
                }

                notifQueue.Add(("SelectedInMeritList", adm,
                    $"Congratulations! Selected in {r.RoundTitle}",
                    $"Dear {adm.ApplicantName},\n\nYou have been SELECTED on Merit Rank #{entry.Rank} (Score: {entry.MeritPercentage:0.00}%) in {r.RoundTitle}.\nOffer Code: {existingOffer.OfferCode}\nFee Deadline: {expiry:dd MMM yyyy}\n\nVisit /Admissions/Track with Tracking ID {adm.TrackingId} to accept your offer & view your Admission Challan.\n\nRegards,\nAdmissions Office — GDC Madyan",
                    $"*GDC Madyan Merit List*\nCongratulations {adm.ApplicantName}! Selected Rank #{entry.Rank} in *{r.RoundTitle}*.\nOffer: *{existingOffer.OfferCode}*\nFee Due: {expiry:dd MMM yyyy}\nTrack & accept offer via /Admissions/Track ({adm.TrackingId})."));
            }
            else if (entry.SelectionStatus == MeritEntryStatus.Waiting)
            {
                adm.MeritLifecycleStatus = MeritEntryStatus.Waiting;
                notifQueue.Add(("WaitingListUpdate", adm,
                    $"Waiting List Update — {r.RoundTitle}",
                    $"Dear {adm.ApplicantName},\n\nYou are on the WAITING LIST (Rank #{entry.Rank}, Score: {entry.MeritPercentage:0.00}%) for {r.RoundTitle}.\n\nRegards,\nAdmissions Office — GDC Madyan",
                    $"*GDC Madyan Admissions*\nDear {adm.ApplicantName}, your application {adm.ApplicationNo} is on the *Waiting List* (Rank #{entry.Rank}) for {r.Course?.Name}."));
            }
        }

        _db.MeritListHistories.Add(new MeritListHistory
        {
            MeritListRoundId = r.Id,
            Version = r.Version,
            Action = "Published",
            Notes = $"Published publicly by {adminName}. {offersCreated} admission offer(s) created.",
            PerformedByUserId = adminUserId,
            PerformedByName = adminName
        });
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "MeritListRound",
            EntityId = r.Id,
            Action = "MeritListPublished",
            UpdatedValue = $"{r.RoundTitle} v{r.Version} published ({offersCreated} offers)",
            PerformedByUserId = adminUserId,
            PerformedByName = adminName
        });

        await _db.SaveChangesAsync();

        foreach (var n in notifQueue)
        {
            try { await _notif.DispatchAsync(n.Event, n.Adm, n.Subject, n.Email, n.Wa, r.Id); } catch { }
        }

        return (true, $"Merit list published publicly! {offersCreated} offer(s) and fee challan(s) generated, and applicant notifications dispatched.");
    }

    public async Task<(bool Ok, string Message)> UnpublishOrCancelAsync(int roundId, bool cancel, string reason, string adminName)
    {
        var r = await _db.MeritListRounds.FirstOrDefaultAsync(x => x.Id == roundId);
        if (r == null) return (false, "Merit list round not found.");

        r.Status = cancel ? MeritRoundStatus.Cancelled : MeritRoundStatus.Unpublished;
        if (cancel)
        {
            var offers = await _db.AdmissionOffers.Where(o => o.MeritListRoundId == roundId && o.Status == AdmissionOfferStatus.Pending).ToListAsync();
            foreach (var o in offers) { o.Status = AdmissionOfferStatus.Cancelled; o.CancelledAt = DateTime.UtcNow; o.CancelReason = reason; }
        }
        _db.MeritListHistories.Add(new MeritListHistory
        {
            MeritListRoundId = r.Id,
            Version = r.Version,
            Action = cancel ? "Cancelled" : "Unpublished",
            Notes = reason,
            PerformedByName = adminName
        });
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "MeritListRound",
            EntityId = r.Id,
            Action = cancel ? "MeritListCancelled" : "MeritListUnpublished",
            UpdatedValue = reason,
            PerformedByName = adminName
        });
        await _db.SaveChangesAsync();
        return (true, cancel ? "Merit list cancelled (history preserved)." : "Merit list unpublished from public portal.");
    }

    public async Task<byte[]> ExportPdfAsync(int roundId, bool privacySafePublic)
    {
        var r = await _db.MeritListRounds.AsNoTracking()
            .Include(x => x.Course!).ThenInclude(c => c.Department)
            .Include(x => x.AdmissionSessionCycle)
            .Include(x => x.Entries.OrderBy(e => e.Rank)).ThenInclude(e => e.Admission)
            .Include(x => x.Entries).ThenInclude(e => e.AdmissionCategory)
            .FirstAsync(x => x.Id == roundId);

        QuestPDF.Settings.License = LicenseType.Community;
        var college = _site.Get("CollegeName", "Government Degree College Madyan, Swat");

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.Header().Column(c =>
                {
                    c.Item().Text(college).Bold().FontSize(14).FontColor(Colors.Blue.Darken3);
                    c.Item().Text($"{r.RoundTitle} (v{r.Version}) — Fee Deadline: {r.FeeSubmissionDeadline:dd MMM yyyy}").Bold().FontSize(11);
                    c.Item().Text($"Department: {r.Course?.Department?.Name} | Status: {r.Status} | Total Seats: {r.TotalProgramSeats} | Offered: {r.AvailableSeatsThisRound}").FontSize(9);
                });
                page.Content().PaddingTop(10).Table(t =>
                {
                    t.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(36);
                        cols.RelativeColumn(1.4f);
                        cols.RelativeColumn(1.8f);
                        cols.RelativeColumn(1.6f);
                        if (!privacySafePublic) cols.RelativeColumn(1.3f);
                        cols.RelativeColumn(1.2f);
                        cols.ConstantColumn(60);
                        cols.ConstantColumn(60);
                        cols.RelativeColumn(1.1f);
                    });
                    t.Header(h =>
                    {
                        var headers = privacySafePublic
                            ? new[] { "Rank", "App ID", "Candidate Name", "Father Name", "Category", "Inter Pt", "Merit %", "Status" }
                            : new[] { "Rank", "App ID", "Candidate Name", "Father Name", "CNIC (Masked)", "Category", "Inter Pt", "Merit %", "Status" };
                        foreach (var hh in headers)
                            h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text(hh).FontColor(Colors.White).Bold().FontSize(8.5f);
                    });
                    foreach (var e in r.Entries)
                    {
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.Rank.ToString()).FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.ApplicationNo).FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.Admission?.ApplicantName ?? "-").FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.Admission?.FatherName ?? "-").FontSize(8.5f);
                        if (!privacySafePublic)
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(AdmissionIdHelper.MaskCnic(e.Admission?.Cnic)).FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.AdmissionCategory?.Name ?? "Open Merit").FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.InterScorePart.ToString("0.00")).FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.MeritPercentage.ToString("0.00") + "%").Bold().FontSize(8.5f);
                        t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(e.SelectionStatus.ToString()).FontSize(8.5f);
                    }
                });
                page.Footer().AlignRight().Text($"Official Merit Record — Generated {DateTime.Now:dd MMM yyyy HH:mm}").FontSize(8);
            });
        }).GeneratePdf();
    }
}
