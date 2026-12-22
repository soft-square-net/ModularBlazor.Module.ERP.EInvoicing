using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.UnitTests;

public sealed class SubmissionRules
{
    private static readonly DateTimeOffset Now = TestClock.Start;

    private static Submission Pending() => Submission.Create("HQ", "INV-1", "invoice", Now);

    [Fact]
    public void ADocumentStartsPendingAndDueAtOnce()
    {
        var s = Pending();

        (s.Status, s.Attempts, s.NextAttemptAt, s.IsOpen).ShouldBe((SubmissionStatus.Pending, 0, Now, true));
    }

    [Fact]
    public void WaitsGrowFromAMinuteAndStopAtAnHour()
    {
        Submission.Backoff(0).ShouldBe(TimeSpan.Zero);
        Submission.Backoff(1).ShouldBe(TimeSpan.FromMinutes(1));
        Submission.Backoff(2).ShouldBe(TimeSpan.FromMinutes(2));
        Submission.Backoff(4).ShouldBe(TimeSpan.FromMinutes(8));
        Submission.Backoff(50).ShouldBe(TimeSpan.FromHours(1));
    }

    [Fact]
    public void AFailedTryKeepsItPendingAndTriesLaterEachTimeFurtherApart()
    {
        var s = Pending();

        s.Failed("ETA is down", Now);
        (s.Status, s.Attempts, s.LastError, s.NextAttemptAt).ShouldBe((SubmissionStatus.Pending, 1, "ETA is down", Now.AddMinutes(1)));
        s.Failed("ETA is down", Now.AddMinutes(1));
        s.NextAttemptAt.ShouldBe(Now.AddMinutes(3));
    }

    [Fact]
    public void ADocumentETATookIsCheckedUntilItIsValid()
    {
        var s = Pending();
        s.Failed("down", Now);

        s.Sent("{}", "sub-1", "uuid-1", "long-1", Now.AddMinutes(1));
        (s.Status, s.EtaUuid, s.LastError, s.SubmittedAt).ShouldBe((SubmissionStatus.Submitted, "uuid-1", null, Now.AddMinutes(1)));
        s.StillChecking(Now.AddMinutes(2));
        s.Status.ShouldBe(SubmissionStatus.Submitted);

        s.Accepted("long-2", Now.AddMinutes(3));
        (s.Status, s.EtaLongId, s.IsOpen, s.DecidedAt).ShouldBe((SubmissionStatus.Valid, "long-2", false, Now.AddMinutes(3)));
    }

    [Fact]
    public void ARejectionKeepsETAsReasonsAndIsFinal()
    {
        var s = Pending();

        s.Rejected(["Bad tax code (taxableItems)", "  ", "Date too old"], Now);

        (s.Status, s.Reasons, s.IsOpen).ShouldBe((SubmissionStatus.Rejected, "Bad tax code (taxableItems)\nDate too old", false));
        Should.Throw<DomainException>(() => s.Failed("again", Now));
        Should.Throw<DomainException>(() => s.Sent("{}", "s", "u", null, Now));
    }

    [Fact]
    public void ADocumentETALostIsSentAgain()
    {
        var s = Pending();
        s.Sent("{}", "sub", "uuid", null, Now);

        s.SendAgain("ETA does not know it", Now.AddMinutes(5));

        (s.Status, s.EtaUuid, s.SubmissionUuid).ShouldBe((SubmissionStatus.Pending, null, null));
    }

    [Fact]
    public void AValidDocumentIsCancelledOnlyWithAReasonAndWithin72Hours()
    {
        var s = Pending();
        Should.Throw<DomainException>(() => s.Cancel("why", Now)).Message.ShouldContain("accepted");
        s.Sent("{}", "sub", "uuid", null, Now);
        s.Accepted(null, Now.AddMinutes(1));

        s.CanCancel(Now.AddHours(71)).ShouldBeTrue();
        s.CanCancel(Now.AddHours(73)).ShouldBeFalse();
        Should.Throw<DomainException>(() => s.Cancel(" ", Now.AddHours(1))).Message.ShouldContain("why");
        Should.Throw<DomainException>(() => s.Cancel("late", Now.AddHours(73))).Message.ShouldContain("72 hours");

        s.Cancel(" Wrong customer ", Now.AddHours(2));
        (s.Status, s.Reasons, s.CanCancel(Now.AddHours(3))).ShouldBe((SubmissionStatus.Cancelled, "Wrong customer", false));
    }

    [Fact]
    public void OnlyAWaitingDocumentCanBeRetriedNow()
    {
        var s = Pending();
        s.Failed("down", Now);
        s.NextAttemptAt.ShouldBe(Now.AddMinutes(1));

        s.RetryNow(Now.AddSeconds(5));
        s.NextAttemptAt.ShouldBe(Now.AddSeconds(5));
        s.Sent("{}", "sub", "uuid", null, Now.AddSeconds(5));
        Should.Throw<DomainException>(() => s.RetryNow(Now.AddMinutes(1)));
    }

    [Fact]
    public void TheShareAddressNamesTheEnvironmentAndNeedsBothIds()
    {
        UseCases.Eta.EtaLinks.ShareUrl(Core.SettingsAggregate.EtaEnvironment.Production, "u", "l").ShouldBe("https://invoicing.eta.gov.eg/documents/u/share/l");
        UseCases.Eta.EtaLinks.ShareUrl(Core.SettingsAggregate.EtaEnvironment.Preproduction, "u", "l").ShouldBe("https://preprod.invoicing.eta.gov.eg/documents/u/share/l");
        UseCases.Eta.EtaLinks.ShareUrl(Core.SettingsAggregate.EtaEnvironment.Production, "u", null).ShouldBeNull();
    }

    [Fact]
    public void OnlyADocumentETAHasCanBeWithdrawn()
    {
        var s = Pending();
        Should.Throw<DomainException>(() => s.Withdrawn(Now));

        s.Sent("{}", "sub", "uuid", null, Now);
        s.Accepted(null, Now);
        s.Withdrawn(Now.AddHours(1));
        s.Status.ShouldBe(SubmissionStatus.Cancelled);
    }
}
