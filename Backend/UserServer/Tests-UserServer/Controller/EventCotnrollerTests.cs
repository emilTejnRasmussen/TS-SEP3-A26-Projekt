
using DTO.Event;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Tests_UserServer.Fakes;
using UserAPI.Controller;

namespace Tests_UserServer.Controller;

public class EventsControllerTests
{
    public class GetMany
    {
        public abstract class TestContext
        {
            protected FakeEventService eventService = null!;
            protected EventsController controller = null!;

            [SetUp]
            public void SetUp()
            {
                eventService = new FakeEventService();
                controller = new EventsController(eventService);
            }

            protected static EventOverviewResponse CreateEvent(
                long id)
            {
                return new EventOverviewResponse(
                    id,
                    $"Event {id}",
                    "Short description",
                    "Aarhus",
                    new DateTime(2030, 1, 1, 12, 0, 0)
                );
            }
        }

        [TestFixture]
        public class GivenNoHostId : TestContext
        {
            [Test]
            public async Task PassesNullHostIdToService()
            {
                await controller.GetMany();

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastRequestedHostId,
                        Is.Null);

                    Assert.That(
                        eventService.GetManyCalls,
                        Is.EqualTo(1));
                });
            }
        }

        [TestFixture]
        public class GivenHostId : TestContext
        {
            [TestCase(1L)]
            [TestCase(42L)]
            [TestCase(long.MaxValue)]
            public async Task PassesHostIdToService(long hostId)
            {
                await controller.GetMany(hostId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastRequestedHostId,
                        Is.EqualTo(hostId));

                    Assert.That(
                        eventService.GetManyCalls,
                        Is.EqualTo(1));
                });
            }
        }

        [TestFixture]
        public class GivenNoEvents : TestContext
        {
            [Test]
            public async Task ReturnsOkWithEmptyList()
            {
                var result = await controller.GetMany();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.TypeOf<List<EventOverviewResponse>>());

                    Assert.That(
                        response.Value,
                        Is.Empty);
                });
            }
        }

        [TestFixture]
        public class GivenOneEvent : TestContext
        {
            [SetUp]
            public void SetUpEvents()
            {
                eventService.Events = [CreateEvent(1L)];
            }

            [Test]
            public async Task ReturnsOkWithEvent()
            {
                var result = await controller.GetMany();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.EqualTo(eventService.Events));
                });
            }
        }

        [TestFixture]
        public class GivenMultipleEvents : TestContext
        {
            [SetUp]
            public void SetUpEvents()
            {
                eventService.Events =
                [
                    CreateEvent(1L),
                    CreateEvent(2L),
                    CreateEvent(3L)
                ];
            }

            [Test]
            public async Task ReturnsOkWithAllEvents()
            {
                var result = await controller.GetMany();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.EqualTo(eventService.Events));
                });
            }

            [Test]
            public async Task ReturnsEventsProvidedByServiceWhenFiltered()
            {
                var result = await controller.GetMany(42L);

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastRequestedHostId,
                        Is.EqualTo(42L));

                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.EqualTo(eventService.Events));
                });
            }
        }

        [TestFixture]
        public class GivenServiceFailure : TestContext
        {
            [Test]
            public void PropagatesException()
            {
                var failure = new InvalidOperationException(
                    "Event service failure");

                eventService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await controller.GetMany());

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }
}
