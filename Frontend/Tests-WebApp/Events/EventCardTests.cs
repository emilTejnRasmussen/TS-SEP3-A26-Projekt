using DTO.Event;
using WebApp.Components.Components;

namespace Tests_WebApp.Events;

public class EventCardTests
{
    private BunitContext ctx = null!;

    [SetUp]
    public void SetUp() => ctx = new BunitContext();

    [TearDown]
    public void TearDown() => ctx.Dispose();

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void CancelledCard_HasCancellationBadgeAndNoAvailabilityRegardlessOfOtherStates(bool past, bool full)
    {
        var cut = ctx.Render<EventCard>(parameters => parameters
            .Add(c => c.Id, 79)
            .Add(c => c.Title, "Fællesspisning")
            .Add(c => c.ShortDescription, "Mad sammen")
            .Add(c => c.DateTime, DateTime.Now.AddDays(past ? -1 : 1))
            .Add(c => c.Status, EventStatus.Cancelled)
            .Add(c => c.Location, "Aarhus")
            .Add(c => c.HostName, "Anna")
            .Add(c => c.AvailableSpots, 3)
            .Add(c => c.IsFullyBooked, full)
            .Add(c => c.IsPast, past));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".badge").TextContent, Is.EqualTo("Aflyst"));
            Assert.That(cut.Find("a").GetAttribute("href"), Is.EqualTo("/events/79"));
            Assert.That(cut.Find("a").GetAttribute("aria-label"), Does.Contain("aflyst"));
            Assert.That(cut.Find("a").ClassList, Does.Contain("cancelled"));
            Assert.That(cut.FindAll(".text-accent"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("pladser tilbage").And.Not.Contain("Fuldt booket").And.Not.Contain("Afsluttet"));
            Assert.That(cut.Find("h3").TextContent, Is.EqualTo("Fællesspisning"));
            Assert.That(cut.Markup, Does.Contain("Aarhus").And.Contain("Anna"));
        });
    }

    [Test]
    public void ActiveUpcomingCard_PreservesAvailability()
    {
        var cut = ctx.Render<EventCard>(parameters => parameters
            .Add(c => c.Id, 1).Add(c => c.Title, "Event").Add(c => c.ShortDescription, "Beskrivelse")
            .Add(c => c.DateTime, DateTime.Now.AddDays(1)).Add(c => c.Status, EventStatus.Active)
            .Add(c => c.AvailableSpots, 1));

        Assert.That(cut.Find(".badge").TextContent, Does.Contain("1 plads tilbage"));
        Assert.That(cut.Find(".badge").ClassList, Does.Contain("badge-primary"));
    }

    [Test]
    public void ActivePastCard_DerivesCompletionFromDate()
    {
        var cut = ctx.Render<EventCard>(parameters => parameters
            .Add(c => c.Id, 1).Add(c => c.Title, "Event").Add(c => c.ShortDescription, "Beskrivelse")
            .Add(c => c.DateTime, DateTime.Now.AddDays(-1)).Add(c => c.Status, EventStatus.Active));

        Assert.That(cut.Find(".badge").TextContent, Is.EqualTo("Afsluttet"));
        Assert.That(cut.Find("a").ClassList, Does.Contain("completed"));
        Assert.That(cut.Find("a").GetAttribute("aria-label"), Does.Contain("afsluttet"));
    }

    [Test]
    public void BrowseCard_ForwardsCancellationStatus()
    {
        var ev = new EventBrowseItem(79, "Fællesspisning", "Mad sammen", DateTime.Now.AddDays(1),
            "Aarhus", [new HostResponse(1, "Anna")], 5, EventStatus.Cancelled, 1);

        var cut = ctx.Render<EventBrowseCard>(parameters => parameters.Add(c => c.Event, ev));

        Assert.That(cut.Find(".badge").TextContent, Is.EqualTo("Aflyst"));
        Assert.That(cut.FindAll(".text-accent"), Is.Empty);
        Assert.That(cut.Find("a").GetAttribute("href"), Is.EqualTo("/events/79"));
    }
}
