namespace ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;

/// <summary>Where a document stands with the tax authority.</summary>
public enum SubmissionStatus
{
    /// <summary>Waiting to be sent: not tried yet, ETA could not be reached, or something is missing that can still be fixed (see <see cref="Submission.LastError"/>).</summary>
    Pending = 1,

    /// <summary>ETA took the document and is checking it.</summary>
    Submitted = 2,

    /// <summary>ETA accepted it: it has an ETA id.</summary>
    Valid = 3,

    /// <summary>ETA refused it, or it cannot be sent at all. It is fixed by a credit note and a new invoice.</summary>
    Rejected = 4,

    /// <summary>Withdrawn at ETA.</summary>
    Cancelled = 5
}

/// <summary>
/// One posted sales document on its way to the Egyptian tax authority: its status, what ETA answered, and the document exactly as it
/// was signed and sent. A document ETA cannot take right now stays <see cref="SubmissionStatus.Pending"/> and is tried again later,
/// further apart each time, until it goes through; the posted document in Finance never changes.
/// </summary>
public sealed class Submission : AggregateRoot<int>, ITenantOwned
{
    public const int TextMaxLength = 1000;
    public const int ReasonsMaxLength = 4000;

    /// <summary>The longest wait between two tries.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);

    private Submission() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string DocumentNumber { get; private set; } = "";

    /// <summary>"invoice" or "credit-note".</summary>
    public string Kind { get; private set; } = "";

    public SubmissionStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; }
    public DateTimeOffset? LastAttemptAt { get; private set; }

    /// <summary>Why the last try did not get through (cleared when it does).</summary>
    public string? LastError { get; private set; }

    /// <summary>ETA's reasons for refusing the document, one per line.</summary>
    public string? Reasons { get; private set; }

    /// <summary>ETA's id of the batch the document went in.</summary>
    public string? SubmissionUuid { get; private set; }

    /// <summary>ETA's id of the document, once ETA took it.</summary>
    public string? EtaUuid { get; private set; }

    /// <summary>ETA's long id, used to print the QR code and to look the document up on ETA's portal.</summary>
    public string? EtaLongId { get; private set; }

    /// <summary>The document as signed and sent (JSON), kept for good.</summary>
    public string? SignedDocument { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public int Version { get; private set; }

    public bool IsOpen => Status is SubmissionStatus.Pending or SubmissionStatus.Submitted;

    public static Submission Create(string companyCode, string documentNumber, string kind, DateTimeOffset now) => new()
    {
        CompanyCode = companyCode, DocumentNumber = documentNumber, Kind = kind, Status = SubmissionStatus.Pending, CreatedAt = now, NextAttemptAt = now
    };

    /// <summary>The wait before try number <paramref name="attempts"/> + 1: a minute, doubling, up to <see cref="MaxBackoff"/>.</summary>
    public static TimeSpan Backoff(int attempts) =>
        attempts <= 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(Math.Min(Math.Pow(2, Math.Min(attempts - 1, 10)), MaxBackoff.TotalMinutes));

    /// <summary>Nothing went to ETA this time: something is missing, or ETA could not be reached. Try again later.</summary>
    public void Failed(string error, DateTimeOffset now)
    {
        Require(SubmissionStatus.Pending, SubmissionStatus.Submitted);
        Attempts++;
        (LastAttemptAt, LastError) = (now, Trim(error, TextMaxLength));
        NextAttemptAt = now + Backoff(Attempts);
        Version++;
    }

    /// <summary>ETA took the document and will check it.</summary>
    public void Sent(string signedDocument, string submissionUuid, string etaUuid, string? longId, DateTimeOffset now)
    {
        Require(SubmissionStatus.Pending);
        Attempts++;
        (Status, SignedDocument, SubmissionUuid, EtaUuid, EtaLongId, LastError, SubmittedAt, LastAttemptAt) =
            (SubmissionStatus.Submitted, signedDocument, submissionUuid, etaUuid, longId, null, now, now);
        NextAttemptAt = now + TimeSpan.FromMinutes(1); // ask how the check went
        Version++;
    }

    /// <summary>ETA said the document is valid.</summary>
    public void Accepted(string? longId, DateTimeOffset now)
    {
        Require(SubmissionStatus.Submitted);
        (Status, DecidedAt, LastError, Reasons) = (SubmissionStatus.Valid, now, null, null);
        if (!string.IsNullOrWhiteSpace(longId)) EtaLongId = longId;
        Version++;
    }

    /// <summary>ETA refused the document, or it cannot be sent at all; <paramref name="reasons"/> say why. Final: a credit note and a new invoice fix it.</summary>
    public void Rejected(IEnumerable<string> reasons, DateTimeOffset now)
    {
        Require(SubmissionStatus.Pending, SubmissionStatus.Submitted);
        var list = reasons.Select(r => r.Trim()).Where(r => r.Length > 0).ToList();
        (Status, DecidedAt, LastError) = (SubmissionStatus.Rejected, now, null);
        Reasons = Trim(list.Count == 0 ? "ETA gave no reason." : string.Join('\n', list), ReasonsMaxLength);
        Version++;
    }

    /// <summary>ETA lets a valid document be cancelled for this long after it was sent.</summary>
    public static readonly TimeSpan CancelWindow = TimeSpan.FromHours(72);

    public bool CanCancel(DateTimeOffset now) => Status == SubmissionStatus.Valid && SubmittedAt is { } at && now - at <= CancelWindow;

    /// <summary>The owner cancelled the valid document at ETA (it said yes); <paramref name="reason"/> was given to ETA.</summary>
    public void Cancel(string reason, DateTimeOffset now)
    {
        var why = reason?.Trim() ?? "";
        if (why.Length == 0) throw new DomainException("Say why the document is cancelled.");
        if (why.Length > TextMaxLength) throw new DomainException($"The reason is at most {TextMaxLength} characters.");
        if (Status != SubmissionStatus.Valid) throw new DomainException("Only a document ETA accepted can be cancelled.");
        if (!CanCancel(now)) throw new DomainException("ETA no longer cancels this document (72 hours have passed); issue a credit note instead.");
        (Status, DecidedAt, Reasons) = (SubmissionStatus.Cancelled, now, why);
        Version++;
    }

    /// <summary>Try again now instead of at the planned time.</summary>
    public void RetryNow(DateTimeOffset now)
    {
        Require(SubmissionStatus.Pending);
        NextAttemptAt = now;
        Version++;
    }

    /// <summary>ETA says the document was withdrawn.</summary>
    public void Withdrawn(DateTimeOffset now)
    {
        Require(SubmissionStatus.Submitted, SubmissionStatus.Valid);
        (Status, DecidedAt) = (SubmissionStatus.Cancelled, now);
        Version++;
    }

    /// <summary>ETA has not decided yet: ask again a little later.</summary>
    public void StillChecking(DateTimeOffset now)
    {
        Require(SubmissionStatus.Submitted);
        (LastAttemptAt, NextAttemptAt) = (now, now + TimeSpan.FromMinutes(1));
        Version++;
    }

    /// <summary>The document went to ETA but ETA lost track of it (its id is unknown there): send it again.</summary>
    public void SendAgain(string error, DateTimeOffset now)
    {
        Require(SubmissionStatus.Submitted);
        (Status, EtaUuid, SubmissionUuid, EtaLongId, LastError, LastAttemptAt, NextAttemptAt) =
            (SubmissionStatus.Pending, null, null, null, Trim(error, TextMaxLength), now, now + Backoff(Attempts));
        Version++;
    }

    private void Require(params SubmissionStatus[] allowed)
    {
        if (!allowed.Contains(Status)) throw new DomainException($"A document that is {Status.ToString().ToLowerInvariant()} cannot change that way.");
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];
}

public sealed class SubmissionByNumberSpec : SingleResultSpecification<Submission>
{
    public SubmissionByNumberSpec(string companyCode, string number) => Query.Where(s => s.CompanyCode == companyCode && s.DocumentNumber == number);
}

/// <summary>The open submissions whose time has come, oldest first. <c>companyCode</c> null: every company's.</summary>
public sealed class DueSubmissionsSpec : Specification<Submission>
{
    public DueSubmissionsSpec(string? companyCode, DateTimeOffset now, int take) =>
        Query.Where(s => (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Submitted) && s.NextAttemptAt <= now
                         && (companyCode == null || s.CompanyCode == companyCode))
            .OrderBy(s => s.NextAttemptAt).ThenBy(s => s.Id).Take(take);
}

/// <summary>A company's submissions, newest first, untracked.</summary>
public sealed class SubmissionsPageSpec : Specification<Submission>
{
    public SubmissionsPageSpec(string companyCode, SubmissionStatus? status, int skip, int take) =>
        Query.Where(s => s.CompanyCode == companyCode && (status == null || s.Status == status))
            .OrderByDescending(s => s.Id).Skip(skip).Take(take).AsNoTracking();
}
