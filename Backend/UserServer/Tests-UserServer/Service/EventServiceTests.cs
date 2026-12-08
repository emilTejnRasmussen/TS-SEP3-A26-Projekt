
using DTO.Event;
using Service;
using Tests_UserServer.Fakes;

namespace Tests_UserServer.Service;

public class EventServiceTests
{
    public class GetManyAsync
    {
        public abstract class TestContext
        {
            protected FakeEventGrpcClient eventClient = null!;
            protected FakeUserRepository userRepository = null!;
            protected EventService eventService = null!;

            [SetUp]
            public void SetUp()
            {
                eventClient = new FakeEventGrpcClient();
                userRepository = new FakeUserRepository();

                eventService = new EventService(
                    eventClient,
                    userRepository);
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
            public async Task PassesNullHostId()
            {
                await eventService.GetManyAsync();

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventClient.LastRequestedHostId,
                        Is.Null);

                    Assert.That(
                        eventClient.GetManyCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task ReturnsEmptyListWhenNoEventsExist()
            {
                var result = await eventService.GetManyAsync();

                Assert.That(result, Is.Empty);
            }

            [Test]
            public async Task ReturnsOneEvent()
            {
                eventClient.Events = [CreateEvent(1)];

                var result = await eventService.GetManyAsync();

                Assert.That(result,
                    Is.EqualTo(eventClient.Events));
            }

            [Test]
            public async Task ReturnsMultipleEvents()
            {
                eventClient.Events =
                [
                    CreateEvent(1),
                    CreateEvent(2),
                    CreateEvent(3)
                ];

                var result = await eventService.GetManyAsync();

                Assert.That(result,
                    Is.EqualTo(eventClient.Events));
            }
        }

        [TestFixture]
        public class GivenHostId : TestContext
        {
            private const long HostId = 42;

            [Test]
            public async Task PassesHostIdToGrpcClient()
            {
                await eventService.GetManyAsync(HostId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventClient.LastRequestedHostId,
                        Is.EqualTo(HostId));

                    Assert.That(
                        eventClient.GetManyCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task ReturnsEmptyListWhenNoEventsMatch()
            {
                var result =
                    await eventService.GetManyAsync(HostId);

                Assert.That(result, Is.Empty);
            }

            [Test]
            public async Task ReturnsOneMatchingEvent()
            {
                eventClient.Events = [CreateEvent(1)];

                var result =
                    await eventService.GetManyAsync(HostId);

                Assert.That(result,
                    Is.EqualTo(eventClient.Events));
            }

            [Test]
            public async Task ReturnsMultipleMatchingEvents()
            {
                eventClient.Events =
                [
                    CreateEvent(1),
                    CreateEvent(2),
                    CreateEvent(3)
                ];

                var result =
                    await eventService.GetManyAsync(HostId);

                Assert.That(result,
                    Is.EqualTo(eventClient.Events));
            }
        }

        [TestFixture]
        public class GivenGrpcClientFailure : TestContext
        {
            [Test]
            public void PropagatesException()
            {
                var failure = new InvalidOperationException(
                    "EventServer unavailable");

                eventClient.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () =>
                            await eventService.GetManyAsync());

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }
}
