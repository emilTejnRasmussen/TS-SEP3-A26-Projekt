using DTO.Event;
using Service;
using Tests_UserServer.Fakes;
using Entities;
using Grpc.Core;
using Proto = Kin.Events;

namespace Tests_UserServer.Service;

public class EventServiceTests
{
    [Test]
    public async Task GetMyEventsAsync_PreservesCancelledEvents()
    {
        var eventClient = new FakeEventGrpcClient();
        var userRepository = new FakeUserRepository();
        var eventService = new EventService(eventClient, userRepository);

        eventClient.Events =
        [
            new EventOverviewResponse(
                17L,
                "Cancelled event",
                "Short description",
                "Aarhus",
                DateTime.Now.AddDays(1),
                EventStatus.Cancelled
            )
        ];

        var result = await eventService.GetMyEventsAsync(1L);

        Assert.Multiple(() =>
        {
            Assert.That(result.UpcomingEvents, Has.Count.EqualTo(1));

            Assert.That(
                result.UpcomingEvents.Single().Status,
                Is.EqualTo(EventStatus.Cancelled));
        });
    }

    [TestFixture]
    public class CancelEventAsync
    {
        private FakeEventGrpcClient eventClient = null!;
        private FakeUserRepository userRepository = null!;
        private EventService eventService = null!;

        [SetUp]
        public void SetUp()
        {
            eventClient = new FakeEventGrpcClient();
            userRepository = new FakeUserRepository();

            eventService = new EventService(
                eventClient,
                userRepository);

            eventClient.CancelResponse = new EventResponse(
                Id: 17L,
                Title: "Test event",
                ShortDescription: "Short description",
                LongDescription: "Long description",
                Location: "Aarhus",
                MaxParticipants: 10,
                DateTime: new DateTime(2030, 1, 1, 18, 0, 0),
                HostIds: [1L],
                Status: EventStatus.Cancelled
            );
        }

        [TestCase(17L, 1L)]
        [TestCase(42L, 2L)]
        [TestCase(long.MaxValue, long.MaxValue)]
        public async Task PassesEventIdAndUserIdToGrpcClient(
            long eventId,
            long userId)
        {
            await eventService.CancelEventAsync(eventId, userId);

            Assert.Multiple(() =>
            {
                Assert.That(
                    eventClient.LastCancelledEventId,
                    Is.EqualTo(eventId));

                Assert.That(
                    eventClient.LastCancellingUserId,
                    Is.EqualTo(userId));

                Assert.That(
                    eventClient.CancelCalls,
                    Is.EqualTo(1));
            });
        }

        [Test]
        public async Task ReturnsCancelledEvent()
        {
            var result = await eventService.CancelEventAsync(17L, 1L);

            Assert.Multiple(() =>
            {
                Assert.That(result,
                    Is.SameAs(eventClient.CancelResponse));

                Assert.That(result.Status,
                    Is.EqualTo(EventStatus.Cancelled));
            });
        }

        [TestCase(StatusCode.NotFound)]
        [TestCase(StatusCode.PermissionDenied)]
        [TestCase(StatusCode.FailedPrecondition)]
        [TestCase(StatusCode.Unavailable)]
        public void PropagatesGrpcException(StatusCode statusCode)
        {
            var failure = new RpcException(
                new Status(statusCode, "EventServer failure"));

            eventClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(
                async () => await eventService.CancelEventAsync(17L, 1L));

            Assert.That(exception, Is.SameAs(failure));
        }
    }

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

            protected static EventOverviewResponse CreateEvent(long id)
            {
                return new EventOverviewResponse(
                    id,
                    $"Event {id}",
                    "Short description",
                    "Aarhus",
                    new DateTime(2030, 1, 1, 12, 0, 0),
                    EventStatus.Active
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
                        async () => await eventService.GetManyAsync());

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }

    [TestFixture]
    public class BrowseEventsAsync
    {
        private FakeEventGrpcClient eventClient = null!;
        private FakeUserRepository userRepository = null!;
        private EventService eventService = null!;

        [SetUp]
        public void SetUp()
        {
            eventClient = new FakeEventGrpcClient();
            userRepository = new FakeUserRepository();

            eventService = new EventService(
                eventClient,
                userRepository);
        }

        [Test]
        public async Task PassesRequestToGrpcClient()
        {
            var request = new EventBrowseRequest
            {
                Page = 1,
                Size = 10,
                MaxParticipants = 5
            };

            await eventService.BrowseEventsAsync(request);

            Assert.Multiple(() =>
            {
                Assert.That(
                    eventClient.LastBrowseRequest,
                    Is.SameAs(request));

                Assert.That(
                    eventClient.BrowseCalls,
                    Is.EqualTo(1));
            });
        }

        [Test]
        public async Task EnrichesEventsWithHostNames()
        {
            var firstHost = userRepository.Seed(
                new User("Emil", "emil@example.com"));

            var secondHost = userRepository.Seed(
                new User("Mads", "mads@example.com"));

            var grpcEvent = CreateEvent(
                1, firstHost.Id, secondHost.Id);

            eventClient.BrowseResponse.Events.Add(grpcEvent);

            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            var item = result.Events.Single();

            Assert.Multiple(() =>
            {
                Assert.That(item.Id,
                    Is.EqualTo(1));

                Assert.That(item.Title,
                    Is.EqualTo(grpcEvent.Title));

                Assert.That(item.Hosts,
                    Is.EquivalentTo(new[]
                    {
                        new HostResponse(firstHost.Id, firstHost.Name),
                        new HostResponse(secondHost.Id, secondHost.Name)
                    }));

                Assert.That(item.DateTime,
                    Is.EqualTo(new DateTime(2030, 1, 1, 18, 0, 0)));

                Assert.That(item.Status,
                    Is.EqualTo(EventStatus.Active));
            });
        }

        [Test]
        public async Task RetrievesDistinctHostsInOneRepositoryCall()
        {
            var firstHost = userRepository.Seed(
                new User("Emil", "emil@example.com"));

            var secondHost = userRepository.Seed(
                new User("Mads", "mads@example.com"));

            eventClient.BrowseResponse.Events.Add(
                CreateEvent(1, firstHost.Id));

            eventClient.BrowseResponse.Events.Add(
                CreateEvent(2, firstHost.Id, secondHost.Id));

            await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            Assert.Multiple(() =>
            {
                Assert.That(
                    userRepository.GetManyByIdsCalls,
                    Is.EqualTo(1));

                Assert.That(
                    userRepository.LastRequestedIds,
                    Is.EquivalentTo(new[]
                    {
                        firstHost.Id,
                        secondHost.Id
                    }));
            });
        }

        [Test]
        public async Task MapsPaginationMetadata()
        {
            eventClient.BrowseResponse.Page = 1;
            eventClient.BrowseResponse.Size = 4;
            eventClient.BrowseResponse.TotalElements = 12;
            eventClient.BrowseResponse.TotalPages = 3;

            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            Assert.Multiple(() =>
            {
                Assert.That(result.Page,
                    Is.EqualTo(1));

                Assert.That(result.Size,
                    Is.EqualTo(4));

                Assert.That(result.TotalElements,
                    Is.EqualTo(12));

                Assert.That(result.TotalPages,
                    Is.EqualTo(3));

                Assert.That(result.HasNext,
                    Is.True);
            });
        }

        [Test]
        public async Task ReturnsEmptyListWhenNoEventsExist()
        {
            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            Assert.That(result.Events, Is.Empty);
        }

        [Test]
        public async Task MapsOptionalPrimaryHostId()
        {
            var host = userRepository.Seed(
                new User("Emil", "emil@example.com"));

            var grpcEvent = CreateEvent(1, host.Id);
            grpcEvent.PrimaryHostId = host.Id;

            eventClient.BrowseResponse.Events.Add(grpcEvent);

            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            Assert.That(
                result.Events.Single().PrimaryHostId,
                Is.EqualTo(host.Id));
        }

        [Test]
        public async Task ReturnsNullWhenPrimaryHostIdIsAbsent()
        {
            eventClient.BrowseResponse.Events.Add(CreateEvent(1));

            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            Assert.That(
                result.Events.Single().PrimaryHostId,
                Is.Null);
        }

        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(10, false)]
        public async Task MapsAvailableSpots(
            int availableSpots,
            bool isFullyBooked)
        {
            var grpcEvent = CreateEvent(1);
            grpcEvent.AvailableSpots = availableSpots;

            eventClient.BrowseResponse.Events.Add(grpcEvent);

            var result = await eventService.BrowseEventsAsync(
                new EventBrowseRequest());

            var item = result.Events.Single();

            Assert.Multiple(() =>
            {
                Assert.That(item.AvailableSpots,
                    Is.EqualTo(availableSpots));

                Assert.That(item.IsFullyBooked,
                    Is.EqualTo(isFullyBooked));
            });
        }

        [Test]
        public void PropagatesGrpcFailure()
        {
            var failure = new RpcException(
                new Status(StatusCode.Unavailable, "Unavailable"));

            eventClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(
                async () => await eventService.BrowseEventsAsync(
                    new EventBrowseRequest()));

            Assert.That(exception, Is.SameAs(failure));
        }

        private static Proto.EventBrowseItem CreateEvent(
            long id,
            params long[] hostIds)
        {
            var item = new Proto.EventBrowseItem
            {
                Id = id,
                Title = $"Event {id}",
                ShortDescription = "Short description",
                Location = "Aarhus",
                DateTime = "2030-01-01T18:00:00",
                AvailableSpots = 5,
                Status = Proto.EventStatus.Active
            };

            item.HostIds.AddRange(hostIds);

            return item;
        }
    }
}